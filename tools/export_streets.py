"""Pack the flat Sculta glTF scenes into Unity meshes. Python 3, numpy and scipy."""
import json
import struct
from pathlib import Path

import numpy as np
from scipy.spatial.transform import Rotation


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'ArtSource/Streetscape/glb'
DEST = ROOT / 'Assets/Resources/Atlas'
TREES = ['banyan', 'camphor', 'flame', 'blackboard', 'goldenrain']
FLOWERS = {'cf3e28', 'f06428', 'f58334', 'b13423'}
FRUIT = {'da7a50', 'f6ae55', 'db6955', 'f5c247'}


def finish(name, key):
    # Kind byte shared with FleetFinish.shader.
    if name in TREES:
        if key in ('trunk', 'bark'):
            return 0
        if key in FLOWERS:
            return 7
        if key in FRUIT:
            return 8
        return 9 if name in ('banyan', 'camphor', 'blackboard') else 6
    if name in ('wind-garden', 'pole'):
        return 5 if key == 'light' else 0
    return {'mint': 1, 'blue': 1, 'glass': 2, 'chrome': 3, 'red': 4, 'light': 5}.get(key, 0)


def parts(name):
    data = (SOURCE / (name + '.glb')).read_bytes()
    magic, version, size, length, tag = struct.unpack_from('<4sIII4s', data)
    if (magic, version, size, tag) != (b'glTF', 2, len(data), b'JSON'):
        raise ValueError(name)
    doc = json.loads(data[20:20+length])
    binary = memoryview(data)[28+length:]

    def read(i):
        a = doc['accessors'][i]
        view = doc['bufferViews'][a['bufferView']]
        if 'byteStride' in view or 'sparse' in a:
            raise ValueError('Expected contiguous Sculta data')
        offset = view.get('byteOffset', 0) + a.get('byteOffset', 0)
        dtype = {5123: '<u2', 5125: '<u4', 5126: '3<f4'}[a['componentType']]
        return np.frombuffer(binary, dtype=dtype, count=a['count'], offset=offset)

    for i in doc['scenes'][doc.get('scene', 0)]['nodes']:
        node = doc['nodes'][i]
        if 'children' in node or 'matrix' in node:
            raise ValueError('Expected flat TRS nodes')
        rot = Rotation.from_quat(node.get('rotation', [0, 0, 0, 1])).as_matrix()
        mat = rot @ np.diag(node.get('scale', [1]*3))
        for p in doc['meshes'][node['mesh']]['primitives']:
            attr = p['attributes']
            pos = (read(attr['POSITION']) @ mat.T + node.get('translation', [0]*3)) * [1, 1, -1]
            normals = read(attr['NORMAL']) @ np.linalg.inv(mat) * [1, 1, -1]
            normals /= np.linalg.norm(normals, axis=1)[:, None]
            material = doc['materials'][p['material']]
            rgb = np.array(material['pbrMetallicRoughness']['baseColorFactor'][:3])
            srgb = np.where(rgb < .0031308, rgb*12.92, 1.055*rgb**(1/2.4)-.055)
            kind = finish(name, material['name'].removeprefix('m_'))
            yield pos, normals, read(p['indices']).reshape(-1, 3)[:, ::-1], [*np.rint(srgb*255), kind]


def distant(name):
    # Keep the original crown centres and layer heights. Omit tiny sprays and roots.
    axes = np.array([[1,0,0], [0,0,1], [-1,0,0], [0,0,-1], [0,1,0], [0,-1,0]])
    faces = np.array([[j, 4, (j+1)%4] for j in range(4)] + [[(j+1)%4, 5, j] for j in range(4)])
    crown = 0
    for pos, normals, indices, rgba in parts(name):
        if rgba[3] == 0:
            if np.ptp(pos[:, 1]) > 3 and len(indices) <= 36:
                yield pos, normals, indices, rgba
        elif rgba[3] not in (7, 8):
            r = np.ptp(pos, axis=0)/2
            points = pos.min(0)+r+axes*r*1.18
            # A small seasonal patch on the upper crown remains visible from
            # the planning view without drawing individual flowers or fruit.
            if name in ('flame', 'goldenrain'):
                i = crown % 4
                crown += 1
                yield points, axes, faces[[i]], ([240, 100, 40, 7] if name == 'flame'
                                                else [237, 151, 91, 8])
                yield points, axes, np.delete(faces, i, axis=0), rgba
            else:
                yield points, axes, faces, rgba


def pack(filename, models):
    with (DEST / filename).open('wb') as out:
        out.write(struct.pack('<4sI', b'STR1', len(models)))
        for name, lod in models:
            vertices, indices, base = [], [], 0
            for pos, normal, tris, rgba in (distant if lod else parts)(name):
                if not np.isfinite(pos).all() or not np.isfinite(normal).all() or tris.max() >= len(pos):
                    raise ValueError(name)
                v = np.empty(len(pos), dtype='3<f4,3<f4,4u1')
                v['f0'], v['f1'], v['f2'] = pos, normal, rgba
                vertices.append(v)
                indices.append(tris.astype(int)+base)
                base += len(pos)
            points = np.concatenate(vertices)
            faces = np.concatenate(indices)
            if base > 65535 or not len(faces):
                raise ValueError(name)
            print(name, len(faces), points['f0'].min(0).round(2), points['f0'].max(0).round(2))
            out.write(struct.pack('<II', base, faces.size))
            out.write(points.tobytes())
            out.write(faces.astype('<u2').tobytes())


if __name__ == '__main__':
    pack('TaiwanFleet.bytes', [('scooter', False), ('blue-truck', False)])
    pack('StreetProps.bytes', [(n, False) for n in TREES+['pole', 'wind-garden']] +
         [(n, True) for n in TREES])
