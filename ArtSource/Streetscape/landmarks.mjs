import {band,box,cyl,cone,oval,tube,torus,exportModel} from './model.mjs';

function pole() {
  cone('concrete',[0,0,0],.193,.103,10.3,16);
  cyl('rubber',[0,0,1.005],.199,2.01);
  for(let i=0;i<5;i++) band(.201+i*.40);
  for (const z of [2.035,4.28,5.08,6.4,7.28,8.62,9.88]) cyl('steel',[0,0,z],.204-.007*z,.092);
  box('teal',[0,.17,2.61],[.215,.06,.294],.016);
  for(let j=0;j<3;j++) box('light',[0,.205,2.68-j*.071],[.131,.01,.023]);
  for(const z of [8.62,9.88]) {
    box('steel',[0,.188,z],[2.39,.145,.138]);
    for(const x of [-1.02,-.391,.391,1.02]) {
      cyl('dark',[x,.188,z+.203],.046,.304,'z',8);
      for(let j=0;j<3;j++) cone('dark',[x,.188,z+.128+.067*j],.105,.057,.061,10);
    }
    for(const s of [-1,1]) tube('steel',[[0,.129,z-.755],[s*.948,.194,z]],.035);
  }
  for(const s of [-1,1]) {
    const x=s*.49;
    for(const z of [6.4,7.28]) box('steel',[x*.67,0,z],[.581,.102,.118]);
    cyl('839591',[x,0,6.797],.314,1.039);
    for(const z of [6.314,7.13,7.336]) cyl('steel',[x,0,z],.341,.064);
    cyl('dark',[x,0,7.5],.067,.277,'z',8);
    tube('rubber',[[x,0,7.59],[s*.716,0,7.9],[s*.954,.188,8.421],[s*1.02,.188,8.948]],.022);
    tube('rubber',[[x,.24,6.85],[s*.36,.32,5.902],[0,.156,6.388]],.022);
  }
  tube('steel',[[0,0,5.08],[.872,0,5.87],[1.993,0,6.154]],.062);
  tube('steel',[[0,0,4.285],[.88,0,5.88]],.035);
  box('steel',[2.079,0,6.129],[.799,.312,.135],.054,[0,-8,0]);
  box('light',[2.097,0,6.045],[.669,.244,.078],.029,[0,-8,0]);
  exportModel('pole');
}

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
pole();
garden();
