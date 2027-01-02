import {box,cyl,oval,tube,torus,exportModel} from './model.mjs';

function garden() {
  const pt=(r,t,z)=>[r*Math.cos(t),r*Math.sin(t),z];
  const tau=2*Math.PI;
  cyl('b9ae96',[0,0,.088],7,.176,'z',64);
  cyl('ground',[0,0,.19],6.72,.059,'z',64);
  cyl('ddd2b7',[0,0,.251],3.21,.135,'z',48);
  cyl('355958',[0,0,.426],2.35,.283,'z',48);
  cyl('357c7f',[0,0,.58],2.27,.048,'z',48);
  torus('efb258',[0,0,.57],2.314,.049,null,48);
  cyl('d1c6ad',[0,0,.676],1.19,.16,'z',32);
  // Three bent fins spiral up around a sunlit pearl.
  for(let i=0;i<3;i++) {
    const a=tau*i/3,path=[],rim=[];
    for(let j=0;j<=14;j++) {
      const f=j/14,t=a+2.8*f,r=.57+1.03*Math.sin(f*Math.PI);
      path.push(pt(r,t,.76+4.47*f));
      rim.push(pt(r+.27,t,.76+4.47*f));
    }
    tube(['15878c','63c7bd','235976'][i],path,.284,9);
    tube('e9be68',rim,.043,6);
  }
  oval('f1a437',[0,0,5.734],[.739,.739,.739],[0,0,0],2);
  for(let j=0;j<6;j++) {
    const angle=tau*j/6;
    for(let i=0;i<6;i++) {
      const f=i/5, t=angle+.127+.711*f, r=3.81+1.72*f;
      oval(['294e36','43682d','67923d'][i%3],pt(r,t,.529),[.639,.679,.417],[11,3,i*31]);
      for(let k=0;k<2;k++) {
        oval(['f6b735','ffe39c','e77c47'][j%3],pt(r+.697,t+k*.065,.435),[.306,.332,.268],[k*18,25,31*i],0);
      }
    }
    box('d4c2a1',pt(4.919,angle-.058,.235),[3.138,.272,.056],0,[0,0,(angle-.058)*180/Math.PI]);
  }
  exportModel('wind-garden');
}
garden();
