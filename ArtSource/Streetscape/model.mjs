// Sculta works in metres here. Z up, vehicles point along +Y, ground pivot.
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { execFileSync } from 'node:child_process';

const dir = process.argv[2] || 'output';
mkdirSync(dir, { recursive: true });
const palette = {
  rubber:'20262d', seat:'392e2d', dark:'263741', steel:'839299', chrome:'ced8d9',
  mirror:'a6c6ce', glass:'234158', light:'fff5d2', red:'df3d26', amber:'fca227',
  mint:'89d6c7', teal:'267575', blue:'1261b8', edge:'2683de', navy:'123a70',
  bark:'685242', trunk:'80654c', ground:'728844', concrete:'b5b3a5', yellow:'ffbc18'
};
const lines = [];
const num = v => +v.toFixed(5);
const vec = a => '(' + a.map(num).join(',') + ')';
const move = p => ' | move' + vec(p);
const rot = a => a ? ' | rot' + vec(a) : '';
function part(k, shape) {
  const c = palette[k] || k;
  if (!/^[a-f0-9]{6}$/.test(c)) throw Error(k);
  const rgb = c.match(/../g).map(x => parseInt(x,16)/255);
  lines.push('p'+lines.length+' = '+shape+' | mat("m_'+k+'",color='+vec(rgb)+')');
}
export function box(k,p,size,b=0,angle) {
  part(k,'box'+vec(size)+(b?' | bevel(all,'+b+',segs=1)':'')+rot(angle)+move(p));
}
export function cyl(k,p,r,h,axis='z',s=16) {
  part(k,'cyl('+num(r)+','+num(h)+',axis='+axis+',segs='+s+')'+move(p));
}
// Factor the shear z += 0.53*y into two rotations and a scale.
// This keeps the warning paint flush over the entire circumference.
export function band(z) {
  part('yellow','cyl(.203,.164,segs=16) | rot(-37.57889,0,0) | scale(1,1.29952,.76952) | rot(52.42111,0,0)'+move([0,0,z]));
}
export function cone(k,p,r,b,h,s=10) {
  part(k,'cone('+[r,b,h].map(num)+',segs='+s+',z0=0)'+move(p));
}
export function tube(k,path,r,s=6) {
  part(k,'tube(['+path.map(vec)+'],r='+num(r)+',segs='+s+')');
}
export function oval(k,p,size,angle,sub=1) {
  part(k,'icosphere(1,subdiv='+sub+')'+rot(angle)+' | scale'+vec(size)+move(p));
}
export function torus(k,p,r,t,angle,s=24) {
  part(k,'torus('+num(r)+','+num(t)+',segs='+s+',rings=8)'+rot(angle)+move(p));
}
// Parallel horizontal sections [height, half width, back, front, corner chamfer].
export function shell(k,sections,finish='') {
  const rings=sections.map(([z,w,a,b,r])=>'('+num(z)+',['+
    [[-w+r,a],[w-r,a],[w,a+r],[w,b-r],[w-r,b],[-w+r,b],[-w,b-r],[-w,a+r]].map(vec)+'])');
  part(k,'loft(['+rings+'])'+finish);
}
export function exportModel(name, size) {
  if (size) lines.forEach((line,i) => { lines[i]=line.replace(' | mat(', ' | scale'+vec(size)+' | mat('); });
  const base=join(dir,name);
  writeFileSync(base+'.sculta',lines.join('\n')+'\n');
  console.log(name, lines.length);
  lines.length=0;
  const args=['eval','--scene','--pivot','origin','--out',base+'.glb',base+'.sculta'];
  try {
    const log=process.env.SCULTA
      ? execFileSync(process.execPath,[process.env.SCULTA,...args])
      : execFileSync('npx',['--yes','sculta-3d@0.6.0',...args]);
    if (!log.toString().startsWith('OK') || /WT=(?!ok)/.test(log)) throw Error(name+' mesh check failed');
  } catch(e) {
    console.error(e.stdout?.toString().slice(-600) || e.message);
    process.exit(1);
  }
}
