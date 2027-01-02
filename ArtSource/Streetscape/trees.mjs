import {cone,oval,tube,exportModel} from './model.mjs';

// Repeatable botanical silhouettes. Ring parameters are count, spread, height,
// horizontal crown radius and vertical crown radius, in metres.
function tree(name,seed,radius,height,colors,layers,flowers) {
  function rand() {
    seed=(Math.imul(seed,1664525)+1013904223)>>>0;
    return seed/4294967296;
  }
  cone('trunk',[0,0,0],radius,radius*.39,height,9);
  for(let i=0;i<5;i++) {
    const a=i*2*Math.PI/5;
    tube('bark',[[0,0,radius*2.3],[radius*1.45*Math.cos(a),radius*1.45*Math.sin(a),radius*.32]],radius*.35,5);
  }
  for(const [count,spread,z,w,h] of layers) {
    const start=rand()*Math.PI*2;
    for(let i=0;i<count;i++) {
      const a=start+(i+.24*rand())*Math.PI*2/count;
      const d=spread*(.89+rand()*.22);
      const x=d*Math.cos(a), y=d*Math.sin(a), top=z+(.5-rand())*h*.48;
      if(d>.1) {
        const joint=Math.min(height*.94,top-h*.61-1.05);
        tube('trunk',[[0,0,joint],[x*.54,y*.54,top-h*.7],[x,y,top]],Math.min(.126,radius*.39),5);
      }
      oval(colors[Math.floor(rand()*colors.length)],[x,y,top],
        [w*(.88+.21*rand()),w*(.86+.2*rand()),h],[rand()*36,i*29,a*57]);
      if(name==='banyan' && i%2===0 && d>2) {
        for(let j=0;j<3;j++) {
          const start=top-h-.48-1.24*rand();
          cone('bark',[x*.84+j*.108,y*.87,start],.018,.046,top-start,5);
        }
      }
      if(flowers && d>0) {
        for(let j=0;j<6;j++) {
          const t=a+(rand()-.5)*3.3, b=(.24+.59*rand())*w;
          const size=(.16+.16*rand())*w;
          oval(flowers[j%flowers.length],[x+b*Math.cos(t),y+b*Math.sin(t),top+.84*h*Math.sqrt(1-(b/w)**2)],
            [size,size*.93,size*.82],[i*41,j*19,t*47],0);
        }
      }
    }
  }
  exportModel(name);
}
tree('banyan',108,.44,4.2,['23533f','306745','3b7244','416841'],
  [[8,2.18,4.16,1.78,1.23],[4,1.29,5.39,1.83,1.32],[1,0,6.02,1.73,1.12]]);
tree('camphor',109,.255,5.6,['37754a','548344','75a148','509244'],
  [[5,1.55,4.7,1.52,1.67],[5,1.26,6.18,1.47,1.71],[1,0,7.46,1.74,1.55]]);
tree('flame',110,.253,3.88,['476d34','639337','769e44'],
  [[8,2.5,4.24,1.72,.78],[4,1.15,4.93,1.84,.88]],['cf3e28','f06428','f58334','b13423']);
tree('blackboard',111,.207,9.18,['204d42','315d44','386943','54834b'],
  [[5,1.27,4.16,1.18,.83],[5,1.13,5.84,1.26,.93],[4,.96,7.51,1.21,.92],[3,.56,9,1.05,1.15]]);
tree('goldenrain',112,.204,4.4,['657e37','819339','849d47','acaa48'],
  [[5,1.61,4.65,1.48,1.16],[4,1.06,5.91,1.45,1.21],[2,.47,6.79,1.13,.92]],['da7a50','f6ae55','db6955','f5c247']);
