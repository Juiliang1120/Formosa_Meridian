"""Render the original welcome atlas texture from Taiwan's 2025 MOI 20 m DTM.

Usage: python3 tools/render_island.py path/to/DEM_tawiwan_V2025.tif [output.png]
Requires the unpacked .tif and .tfw, NumPy, SciPy and Pillow.
See docs/TAIPEI.md for the source and Government Open Data License v1.0.

Illustration only. We fill interior NoData holes including a missing central
mountain tile (~12.6 x 13.3 km) with harmonic interpolation. In the large gap
we borrow local relief texture from its eastern neighbor for shading. Neither
these approximations nor the decorative shallows affect the playable surveys.
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as nd
from scipy.sparse import coo_matrix
from scipy.sparse.linalg import spsolve

DEFAULT = Path(__file__).resolve().parents[1] / 'Assets/Resources/Atlas/TaiwanRelief.png'
# AtlasPoint() in WelcomeJourney uses the outer pixel edges, not grid centers.
WEST, NORTH = 136070, 2815470
WIDTH, HEIGHT, PITCH = 2304, 4096, 100


def read_grid(path):
    """Stream strips in blocks of five rows. Average only valid 20 m samples."""
    dx, ry, rx, dy, east, north = map(float, path.with_suffix('.tfw').read_text().split())
    if (dx, ry, rx, dy, east, north) != (20, 0, 0, -20, 150980, 2799160):
        raise ValueError('Expected the 2025 north-up MOI grid, TWD97 / TM2 zone 121')
    Image.MAX_IMAGE_PIXELS = 220_000_000
    with Image.open(path) as img:
        if img.format != 'TIFF' or img.mode != 'F' or img.size != (10035, 18852):
            raise ValueError('Expected the full 2025 Float32 GeoTIFF')
        tags = img.tag_v2
        if tags[259] != 1 or tags[278] != 1 or tags[339] != (3,) or tags[258] != (32,):
            raise ValueError('Expected uncompressed, single row Float32 strips')
        if tags[33550][:2] != (dx, dx) or tags[33922][:5] != (0, 0, 0, east, north):
            raise ValueError('World file differs from TIFF registration')
        offsets = tags[273]
        nodata = float(tags[42113])
        width, height = img.size

    group = PITCH // int(dx)
    heights = np.zeros(((height+group-1)//group, width//group), dtype=np.float32)
    coverage = np.zeros_like(heights)
    with path.open('rb') as stream:
        if stream.read(4) != b'II*\0':
            raise ValueError('Expected little-endian TIFF')
        for y in range(0, height, group):
            block = np.empty((min(group, height-y), width), dtype=np.float32)
            for j, row in enumerate(block):
                stream.seek(offsets[y+j])
                row[:] = np.frombuffer(stream.read(4*width), dtype='<f4')
            cells = block.reshape(len(block), -1, group)
            valid = cells != nodata
            count = valid.sum(axis=(0, 2))
            cells[~valid] = 0
            heights[y//group] = cells.sum(axis=(0, 2)) / np.maximum(count, 1)
            coverage[y//group] = count / (group * group)
    left = int(east-dx/2-WEST)//PITCH
    top = int(NORTH-north+dy/2)//PITCH
    return heights, coverage, left, top


def land_mask(h, coverage):
    labels, _ = nd.label(coverage > 0)
    main = labels == (np.argmax(np.bincount(labels.ravel())[1:])+1)
    land = nd.binary_fill_holes(main)
    holes = land & ~main
    # Solve 4h - sum(adjacent unknowns) = sum(adjacent samples) in each gap.
    y, x = np.nonzero(holes)
    key = np.zeros_like(h, dtype=np.int32)
    key[y, x] = np.arange(len(y))
    ny = y[:, None] + [-1, 1, 0, 0]
    nx = x[:, None] + [0, 0, -1, 1]
    inside = holes[ny, nx]
    row = np.broadcast_to(np.arange(len(x))[:, None], inside.shape)
    matrix = coo_matrix((-np.ones(inside.sum()), (row[inside], key[ny, nx][inside])),
                        shape=(len(y), len(y))).tocsr()
    matrix.setdiag(4)
    h[y, x] = spsolve(matrix, h[ny, nx].sum(axis=1))
    for box in nd.find_objects(nd.label(holes)[0]):
        height, width = (axis.stop-axis.start for axis in box)
        if min(height, width) < 32:
            continue
        neighbor = h[box[0], box[1].stop:box[1].stop+width]
        distance = nd.distance_transform_edt(np.pad(holes[box], 1))[1:-1, 1:-1]
        h[box] += (neighbor-nd.gaussian_filter(neighbor, 14))*np.clip(distance/13, 0, 1)*.8
    alpha = np.where(main, coverage, 0)
    alpha[nd.binary_erosion(land)] = 1
    return land, alpha


def shade(h):
    y, x = np.gradient(h, PITCH)
    return (1.1*x+.9*y+.45)/np.sqrt(1+(x*x+y*y)*2) - .45


def relief(h, land):
    # Multi-scale NW lighting preserves both major ranges and small valleys.
    h = np.maximum(h, 0)
    fine, hills, broad, massif = (nd.gaussian_filter(h, s) for s in (1.2, 3.5, 13, 36))
    local = (h-broad)*.00064 + (h-massif)*.00024
    steep = np.hypot(*np.gradient(hills, PITCH))
    value = np.clip(shade(fine)*.56 + shade(hills)*.72 + shade(broad)*.95
                    + shade(massif)*1.1 + local*.74, -1.45, 1.45)
    height = h*.84 + broad*.16 + np.clip(steep*300, 0, 130)
    stops, *colors = np.asarray([
        (0, 181, 190, 146), (24, 151, 175, 131), (120, 128, 158, 112),
        (320, 96, 143, 104), (680, 72, 125, 96), (1240, 64, 102, 85),
        (1720, 90, 119, 93), (2080, 119, 138, 104), (2400, 145, 152, 112),
        (2980, 182, 175, 143), (3400, 211, 202, 174), (4000, 234, 227, 200)
    ]).T
    rgb = np.stack([np.interp(height, stops, c) for c in colors], axis=-1).astype(np.float32)
    value *= 1 + 2.3*np.exp(-height/300)
    value += np.clip((h-fine)/(1+h/60)*.06, -.15, .15)
    rgb += np.maximum(value, 0)[..., None]*np.float32([89, 73, 52])
    rgb += np.minimum(value, 0)[..., None]*np.float32([55, 47, 28])
    rgb = np.maximum(rgb, np.float32([20, 47, 46]))
    rgb += ((h-fine)/95)[..., None]*np.float32([53, 52, 40])
    coast = nd.distance_transform_edt(np.pad(land, 1))[1:-1, 1:-1]
    edge = np.exp(-np.maximum(coast-1.5, 0)/2.15)[..., None].astype(np.float32)
    return rgb*(1-edge) + edge*np.float32([232, 237, 209])


def render(source):
    heights, coverage, left, top = read_grid(source)
    land, alpha = land_mask(heights, coverage)
    pixels = np.zeros((HEIGHT, WIDTH, 4), dtype=np.uint8)
    island = pixels[top:top+land.shape[0], left:left+land.shape[1]]
    island[..., :3] = np.clip(np.rint(relief(heights, land)), 0, 255)
    island[..., 3] = np.rint(alpha*255)
    island[~land] = 0

    distance = nd.distance_transform_edt(pixels[..., 3] == 0).astype(np.float32)
    tide = nd.gaussian_filter(distance, 3)
    opacity = .60*np.exp(-distance/4.8) + .15*np.exp(-distance/21)
    for offset, strength in [(18, .14), (40, .10), (70, .075)]:
        opacity += strength * np.exp(-.5*((tide-offset)/1.3)**2)
    opacity *= np.clip((112-distance)/18, 0, 1)
    ocean = np.empty_like(pixels)
    ocean[..., 3] = np.rint(opacity*255)
    ocean[..., :3] = (110, 210, 192)
    return Image.alpha_composite(Image.fromarray(ocean), Image.fromarray(pixels))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    parser.add_argument('output', type=Path, nargs='?', default=DEFAULT)
    args = parser.parse_args()
    render(args.source).save(args.output)
    print(f'{args.output}: {WIDTH} x {HEIGHT} pixels, {PITCH} m per pixel')
