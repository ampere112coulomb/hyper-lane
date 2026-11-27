// Android camera basis, 26-degree vertical field of view and near-plane clipping.
import {clamp} from './core.mjs';
export const ease=(t,mode)=>mode===2||mode==='EASE_IN'?t*t*t:mode===3||mode==='EASE_OUT'?1-(1-t)**3:t;
export function scalarAt(events,beat,initial=1){let from=initial,to=initial,start=0,duration=0,mode=1;const at=b=>from+(to-from)*ease(duration<=0?1:clamp((b-start)/duration,0,1),mode);for(const e of events){if(e.beat>beat)break;from=at(e.beat);to=e.value;start=e.beat;duration=e.duration||0;mode=e.mode||1;}return at(beat);}
export function laneTransparencyAt(events,beat,lanes){
  const from=Array(lanes).fill(0),to=Array(lanes).fill(0);let start=0,duration=0;
  for(const e of events){if(e.beat>beat)break;const progress=duration<=0?1:clamp((e.beat-start)/duration,0,1);for(let i=0;i<lanes;i++){from[i]+=(to[i]-from[i])*progress;to[i]=e.targets[i];}start=e.beat;duration=e.duration;}
  const progress=duration<=0?1:clamp((beat-start)/duration,0,1);return from.map((v,i)=>v+(to[i]-v)*progress);
}
export function lineAt(events,beat,lanes){let from=Array(lanes).fill(0),active=null;const at=b=>!active?from.slice():from.map((v,i)=>active.ramp?v+((active.positions[i]||0)-v)*ease(active.duration<=0?1:clamp((b-active.beat)/active.duration,0,1),active.motion):(b<active.beat+active.duration?active.positions[i]||0:0));for(const e of events){if(e.beat>beat)break;from=at(e.beat);active=e;}return at(beat);}
const add=(a,b)=>a.map((v,i)=>v+b[i]),sub=(a,b)=>a.map((v,i)=>v-b[i]),mul=(a,s)=>a.map(v=>v*s),dot=(a,b)=>a.reduce((s,v,i)=>s+v*b[i],0),cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]],norm=a=>{const l=Math.sqrt(dot(a,a));return l>0&&Number.isFinite(l)?mul(a,1/l):[0,0,1];};
const look=p=>{const [x,y,z]=[-p[0],-p[1],5-p[2]],l=Math.max(1e-9,Math.hypot(x,y,z));return [...p.slice(0,3),Math.asin(y/l)*180/Math.PI,Math.atan2(x,z)*180/Math.PI,0];};
export class Projection{
  constructor(events,beat){let from=[0,2.5,-6,0,0,0],to=from.slice(),start=0,duration=0,mode=1,advanced=false,returning=false;const at=b=>from.map((v,i)=>v+(to[i]-v)*ease(duration<=0?1:clamp((b-start)/duration,0,1),mode));for(const e of events){if(e.beat>beat)break;from=at(e.beat);if(e.advanced&&!advanced)from=look(from);returning=advanced&&!e.advanced;to=e.advanced?e.pose:look(e.pose);advanced=e.advanced;start=e.beat;duration=e.duration;mode=e.mode;}
    const p=at(beat);advanced||=returning&&duration>0&&beat<start+duration;this.camera=p.slice(0,3);const rx=p[3]*Math.PI/180,ry=p[4]*Math.PI/180;this.forward=advanced?norm([Math.cos(rx)*Math.sin(ry),Math.sin(rx),Math.cos(rx)*Math.cos(ry)]):norm([-p[0],-p[1],5-p[2]]);this.right=norm([-this.forward[2],0,this.forward[0]]);this.up=cross(this.right,this.forward);if(advanced&&Math.abs(p[5])>.0001){const a=p[5]*Math.PI/180,r=this.right;this.right=add(mul(r,Math.cos(a)),mul(this.up,Math.sin(a)));this.up=sub(mul(this.up,Math.cos(a)),mul(r,Math.sin(a)));}
  }
  depth(v){return dot(sub(v,this.camera),this.forward);}
  project(v){const r=sub(v,this.camera),d=dot(r,this.forward);if(d<=.1)return null;const focal=540/Math.tan(Math.PI*13/180);return [960+dot(r,this.right)*focal/d,540-dot(r,this.up)*focal/d];}
  clip(v){const r=sub(v,this.camera),d=dot(r,this.forward),t=Math.tan(Math.PI*13/180);return [dot(r,this.right)/t/(1920/1080),dot(r,this.up)/t,(200.1/199.9)*d-40/199.9,d];}
  polygon(vertices){const out=[];for(let i=0;i<vertices.length;i++){const a=vertices[i],b=vertices[(i+1)%vertices.length],da=this.depth(a),db=this.depth(b);if(da>=.10001)out.push(a);if((da>=.10001)!==(db>=.10001))out.push(add(a,mul(sub(b,a),(.10001-da)/(db-da))));}return out.map(v=>this.project(v));}
  depthFraction(f){if(f<=0)return 0;if(f>=1)return 45;const near=this.project([0,0,0]),far=this.project([0,0,45]);if(!near||!far||Math.abs(far[1]-near[1])<1)return 45*f;const target=near[1]+(far[1]-near[1])*f;let lo=0,hi=45;for(let i=0;i<18;i++){const m=(lo+hi)/2,y=this.project([0,0,m]);if(!y)break;if((y[1]-target)*(far[1]-near[1])<0)lo=m;else hi=m;}return (lo+hi)/2;}
}
export function touchRect(lanes,lane,width,height,percent=50){const zw=(1920-32-32*(lanes-1))/lanes,left=16+lane*(zw+32),p=clamp(percent,0,100),zh=p<=50?448*p/50:448+616*(p-50)/50;return [left*width/1920,(1064-zh)*height/1080,(left+zw)*width/1920,1064*height/1080];}
export function touchLane(lanes,x,y,width,height,percent){for(let i=0;i<lanes;i++){const [l,t,r,b]=touchRect(lanes,i,width,height,percent);if(x>=l&&x<r&&y>=t&&y<b)return i+1;}return null;}
