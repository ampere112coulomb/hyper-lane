// Android camera basis, 26-degree vertical field of view and near-plane clipping.
import {clamp} from './core.mjs';
export const ease=(t,mode)=>mode===2||mode==='EASE_IN'?t*t*t:mode===3||mode==='EASE_OUT'?1-(1-t)**3:t;
function curveAt(curve,t){
  if(!curve||t<=0||t>=1)return t;
  const p=curve.points;
  if(curve.kind==='points'){
    let i=2;while(i<p.length-2&&p[i]<t)i+=2;
    const ax=p[i-2],ay=p[i-1],bx=p[i],by=p[i+1],span=bx-ax,u=(t-ax)/span,previous=Math.max(0,i-4),next=Math.min(p.length-2,i+2);
    const m0=(by-p[previous+1])/(bx-p[previous]),m1=(p[next+1]-ay)/(p[next]-ax);
    const y=(2*u*u*u-3*u*u+1)*ay+(u*u*u-2*u*u+u)*span*m0+(-2*u*u*u+3*u*u)*by+(u*u*u-u*u)*span*m1;
    return clamp(y,Math.min(ay,by),Math.max(ay,by));
  }
  const bezier=(v,a,b)=>3*(1-v)*(1-v)*v*a+3*(1-v)*v*v*b+v*v*v;
  let lo=0,hi=1;for(let i=0;i<24;i++){const mid=(lo+hi)/2;if(bezier(mid,p[0],p[2])<t)lo=mid;else hi=mid;}
  return bezier((lo+hi)/2,p[1],p[3]);
}
export function scalarAt(events,beat,initial=1){let from=initial,to=initial,start=0,duration=0,mode=1,curve=null;const at=b=>from+(to-from)*(curve?curveAt(curve,duration<=0?1:clamp((b-start)/duration,0,1)):ease(duration<=0?1:clamp((b-start)/duration,0,1),mode));for(const e of events){if(e.beat>beat)break;from=at(e.beat);to=e.value;start=e.beat;duration=e.duration||0;mode=e.mode||1;curve=e.curve||null;}return at(beat);}
export function laneTransparencyAt(events,beat,lanes){
  const from=Array(lanes).fill(0),to=Array(lanes).fill(0);let start=0,duration=0;
  for(const e of events){if(e.beat>beat)break;const progress=duration<=0?1:clamp((e.beat-start)/duration,0,1);for(let i=0;i<lanes;i++){from[i]+=(to[i]-from[i])*progress;to[i]=e.targets[i];}start=e.beat;duration=e.duration;}
  const progress=duration<=0?1:clamp((beat-start)/duration,0,1);return from.map((v,i)=>v+(to[i]-v)*progress);
}
export function lineAt(events,beat,lanes){
  return Array.from({length:lanes},(_,i)=>{
    let from=0,active=null;
    const at=b=>!active?from:active.ramp?from+((active.positions[i]??0)-from)*positionProgress(active,b):(b<active.beat+active.duration?(active.positions[i]??0):0);
    for(const event of events){if(event.beat>beat)break;if(event.positions[i]===null)continue;from=at(event.beat);active=event}return at(beat);
  });
}
function positionProgress(event,beat){let t=event.duration<=0?1:clamp((beat-event.beat)/event.duration,0,1);const curve=event.curve;if(curve?.kind==='bezier'&&curve.points.length===4){const [x1,y1,x2,y2]=curve.points,bezier=(v,a,b)=>3*(1-v)**2*v*a+3*(1-v)*v*v*b+v**3;let lo=0,hi=1;for(let i=0;i<24;i++){const mid=(lo+hi)/2;if(bezier(mid,x1,x2)<t)lo=mid;else hi=mid;}return bezier((lo+hi)/2,y1,y2);}if(curve?.kind==='points'){const a=curve.points;for(let i=2;i<a.length;i+=2)if(t<=a[i]){const u=(t-a[i-2])/(a[i]-a[i-2]);return clamp(a[i-1]+(a[i+1]-a[i-1])*u,0,1);}}return ease(t,event.motion);}
export function lanePositionAt(events,beat,lanes){
  return Array.from({length:lanes},(_,i)=>{
    let from=[0,0],active=null;
    const at=b=>active?from.map((v,axis)=>v+(active.pairs[i][axis]-v)*positionProgress(active,b)):from;
    for(const event of events){if(event.beat>beat)break;if(!event.pairs[i])continue;from=at(event.beat);active=event}return at(beat);
  });
}
const add=(a,b)=>a.map((v,i)=>v+b[i]),sub=(a,b)=>a.map((v,i)=>v-b[i]),mul=(a,s)=>a.map(v=>v*s),dot=(a,b)=>a.reduce((s,v,i)=>s+v*b[i],0),cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]],norm=a=>{const l=Math.sqrt(dot(a,a));return l>0&&Number.isFinite(l)?mul(a,1/l):[0,0,1];};
const look=p=>{const [x,y,z]=[-p[0],-p[1],5-p[2]],l=Math.max(1e-9,Math.hypot(x,y,z));return [...p.slice(0,3),Math.asin(y/l)*180/Math.PI,Math.atan2(x,z)*180/Math.PI,0];};
export function foldedLanePoint(x,y,lanes,amount,lane){
  if(lanes<3||Math.abs(amount)<.00001)return [x,y];
  const width=2.3/lanes,turn=2*Math.PI/lanes*Math.abs(amount)/100;
  const angle=i=>Math.sign(amount)*(i-(lanes-1)/2)*turn;
  let px=0,py=0;
  for(let i=0;i<lanes;i++){
    const a=angle(i),distance=(i<lane?width:0)-width/2;
    px+=Math.cos(a)*distance;py+=Math.sin(a)*distance;
  }
  const a=angle(lane),distance=x+1.15-lane*width;
  return [px+Math.cos(a)*distance-Math.sin(a)*y,py+Math.sin(a)*distance+Math.cos(a)*y];
}
export class Projection{
  constructor(events,beat){let from=[0,2.5,-6,0,0,0],to=from.slice(),start=0,duration=0,mode=1,advanced=false,returning=false;const at=b=>from.map((v,i)=>v+(to[i]-v)*ease(duration<=0?1:clamp((b-start)/duration,0,1),mode));for(const e of events){if(e.beat>beat)break;from=at(e.beat);if(e.advanced&&!advanced)from=look(from);returning=advanced&&!e.advanced;to=e.advanced?e.pose:look(e.pose);advanced=e.advanced;start=e.beat;duration=e.duration;mode=e.mode;}
    const p=at(beat);advanced||=returning&&duration>0&&beat<start+duration;this.camera=p.slice(0,3);const rx=p[3]*Math.PI/180,ry=p[4]*Math.PI/180;this.forward=advanced?norm([Math.cos(rx)*Math.sin(ry),Math.sin(rx),Math.cos(rx)*Math.cos(ry)]):norm([-p[0],-p[1],5-p[2]]);this.right=norm([-this.forward[2],0,this.forward[0]]);this.up=cross(this.right,this.forward);if(advanced&&Math.abs(p[5])>.0001){const a=p[5]*Math.PI/180,r=this.right;this.right=add(mul(r,Math.cos(a)),mul(this.up,Math.sin(a)));this.up=sub(mul(this.up,Math.cos(a)),mul(r,Math.sin(a)));}
  }
  depth(v){return dot(sub(v,this.camera),this.forward);}
  project(v){const r=sub(v,this.camera),d=dot(r,this.forward);if(d<=.1)return null;const focal=540/Math.tan(Math.PI*13/180);return [960+dot(r,this.right)*focal/d,540-dot(r,this.up)*focal/d];}
  clip(v){if(this.lanes){const lane=this.activeLane??clamp(Math.floor((v[0]+1.15)/(2.3/this.lanes)),0,this.lanes-1);const [x,y]=foldedLanePoint(v[0],v[1],this.lanes,this.fold,lane),shift=this.lanePosition?.[this.lanes-1-lane];v=[x+(shift?.[0]??0),y+(shift?.[1]??0),v[2]];}const r=sub(v,this.camera),d=dot(r,this.forward),t=Math.tan(Math.PI*13/180);return [dot(r,this.right)/t/(1920/1080),dot(r,this.up)/t,(200.1/199.9)*d-40/199.9,d];}
  polygon(vertices){const out=[];for(let i=0;i<vertices.length;i++){const a=vertices[i],b=vertices[(i+1)%vertices.length],da=this.depth(a),db=this.depth(b);if(da>=.10001)out.push(a);if((da>=.10001)!==(db>=.10001))out.push(add(a,mul(sub(b,a),(.10001-da)/(db-da))));}return out.map(v=>this.project(v));}
  depthFraction(f){if(f<=0)return 0;if(f>=1)return 45;const near=this.project([0,0,0]),far=this.project([0,0,45]);if(!near||!far||Math.abs(far[1]-near[1])<1)return 45*f;const target=near[1]+(far[1]-near[1])*f;let lo=0,hi=45;for(let i=0;i<18;i++){const m=(lo+hi)/2,y=this.project([0,0,m]);if(!y)break;if((y[1]-target)*(far[1]-near[1])<0)lo=m;else hi=m;}return (lo+hi)/2;}
}
export function touchRect(lanes,lane,width,height,percent=50){const zw=(1920-32-32*(lanes-1))/lanes,left=16+lane*(zw+32),p=clamp(percent,0,100),zh=p<=50?448*p/50:448+616*(p-50)/50;return [left*width/1920,(1064-zh)*height/1080,(left+zw)*width/1920,1064*height/1080];}
export function touchLane(lanes,x,y,width,height,percent){for(let i=0;i<lanes;i++){const [l,t,r,b]=touchRect(lanes,i,width,height,percent);if(x>=l&&x<r&&y>=t&&y<b)return i+1;}return null;}
