'use strict';
// Only presentation clocks use this; audio scheduling still uses currentTime.
function mobileOutputTime(context){
  const now=performance.now(),current=context.currentTime;
  try{const stamp=context.getOutputTimestamp?.();
    if(context.state==='running'&&stamp?.performanceTime>0&&stamp.contextTime>=0&&now-stamp.performanceTime>=0&&now-stamp.performanceTime<500){
      return Math.min(current,stamp.contextTime+(now-stamp.performanceTime)/1000);
    }
  }catch{}
  const latency=Number.isFinite(context.outputLatency)&&context.outputLatency>0?context.outputLatency:0;
  return Math.max(0,current-Math.min(latency,1));
}
// Native host is deliberately limited to opening/saving user-selected documents.
window.chrome=window.chrome||{};
window.chrome.webview={postMessage:message=>AndroidEditor.postMessage(typeof message==='string'?message:JSON.stringify(message))};
const mobileMenu=document.createElement('div');mobileMenu.id='mobile-menu';document.body.append(mobileMenu);
const mobileToggle=document.createElement('button');mobileToggle.id='mobile-menu-toggle';mobileToggle.textContent='☰';mobileToggle.setAttribute('aria-label','メニュー');document.body.append(mobileToggle);
const mobileMessage=document.createElement('div');mobileMessage.id='mobile-status';document.body.append(mobileMessage);
function mobileStatus(text){mobileMessage.textContent=text;}
async function mobileLoadChartAudio(name){
  try{
    const bytes=await fetch('chart-audio').then(r=>r.arrayBuffer());
    if(!audioCtx)audioCtx=new (window.AudioContext||window.webkitAudioContext)({latencyHint:'interactive'});
    const buffer=await audioCtx.decodeAudioData(bytes);
    audioBuffer=buffer;extractWaveform(buffer);
    document.getElementById('audio-label').textContent='曲: '+name;
    mobileStatus('譜面と音源を読み込みました');
  }catch{mobileStatus('音源を読み込めません。メニューから選択してください');}
}
function mobileMenuClose(){mobileMenu.classList.remove('open');}
mobileToggle.onclick=()=>{refreshMobileMenu();mobileMenu.classList.toggle('open');};
let mobileTool='place';
const mobileModeButton=document.createElement('button');mobileModeButton.id='mobile-mode-toggle';mobileModeButton.textContent='配置';mobileModeButton.setAttribute('aria-label','配置と選択を切り替える');document.body.append(mobileModeButton);
function setMobileTool(tool){
  if(mobileDrag){clearTimeout(mobileDrag.timer);if(mobileDrag.started)handleMouseUp(mobileMouse(mobileDrag.start,0,true));mobileDrag=null;}
  mobileTool=tool;
  mobileModeButton.textContent=tool==='select'?'選択':tool==='pan'?'移動':'配置';mobileModeButton.classList.toggle('active',tool==='select');
  mobileStatus(tool==='select'?'長押ししてからドラッグで範囲選択':tool==='place'?'レーンをタップで配置':'スワイプで移動');
}
mobileModeButton.onclick=()=>{document.activeElement?.blur();mobileMenuClose();setMobileTool(mobileTool==='place'?'select':'place');};
const mobileMenuItems=[];
function refreshMobileMenu(){for(const item of mobileMenuItems)item.button.hidden=item.testOnly!==!!testPlay.active;}
function mobileAction(label,run,testOnly=false){const b=document.createElement('button');b.textContent=label;b.onclick=()=>{if(testOnly!==!!testPlay.active)return;document.activeElement?.blur();mobileMenuClose();run();refreshMobileMenu();};mobileMenu.append(b);mobileMenuItems.push({button:b,testOnly});return b;}
const audioPicker=document.createElement('input');audioPicker.type='file';audioPicker.accept='audio/*,.ogg,.mp3,.wav';audioPicker.hidden=true;audioPicker.onchange=()=>{if(audioPicker.files?.[0])document.getElementById('meta-song').value=audioPicker.files[0].name;loadAudioFile(audioPicker);};document.body.append(audioPicker);
mobileAction('譜面を開く',()=>{if(!hasUnsavedChanges||confirm('未保存の変更があります。別の譜面を開きますか？'))AndroidEditor.postMessage(JSON.stringify({type:'open-chart'}));});
mobileAction('音源を選ぶ',()=>audioPicker.click());
mobileAction('譜面を保存',()=>exportChart());
function mobileKey(code,ctrl=false){window.dispatchEvent(new KeyboardEvent('keydown',{code,ctrlKey:ctrl,bubbles:true,cancelable:true}));}
mobileAction('選択の詳細',()=>{document.getElementById('right-panel').classList.toggle('mobile-details-open');resizeCanvas();});
mobileAction('テスト終了',()=>exitTestPlay(),true);mobileAction('テストやり直し',()=>startTestPlay(true),true);
mobileAction('オート ON / OFF',()=>{testPlay.auto=!testPlay.auto;testPlay.held.clear();},true);mobileAction('ノーツスピード',()=>{if(testPlay.active)toggleTestSpeedMenu();},true);
refreshMobileMenu();
function mobileBack(){if(testPlay.active){exitTestPlay();return;}if(mobileMenu.classList.contains('open')){mobileMenuClose();return;}if(confirm('エディタを終了しますか？ 未保存の変更は保存されません。'))AndroidEditor.postMessage(JSON.stringify({type:'finish'}));}
function mobileMouse(e,button=0,shift=false){return{clientX:e.clientX,clientY:e.clientY,button,shiftKey:shift,ctrlKey:false,altKey:false,metaKey:false,preventDefault(){}};}
// Android-only touch layout: navigation left, chart centre, note palette right.
const mobileLeftRail=document.createElement('div');mobileLeftRail.id='mobile-left-rail';document.body.append(mobileLeftRail);
const mobileNoteDock=document.createElement('div');mobileNoteDock.id='mobile-note-dock';document.body.append(mobileNoteDock);
function mobileDockButton(parent,id,label,run){const b=document.createElement('button');b.id=id;b.textContent=label;b.onclick=()=>{document.activeElement?.blur();mobileMenuClose();run();};parent.append(b);return b;}
mobileDockButton(mobileNoteDock,'mobile-test-button','▶ テスト',()=>startTestPlay(false));
mobileNoteDock.append(mobileModeButton);
const mobilePalette=document.createElement('div');mobilePalette.className='note-type-btn';mobilePalette.id='mobile-note-palette';mobileNoteDock.append(mobilePalette);
for(const [type,label,color] of [['normal','Normal','#e8edf3'],['hold','Hold','#d4a727'],['long','Long','#b387ed'],['guide','Guide','#6fa88b'],['large','Large Notes','#6fa88b'],['largeHold','Large Hold','#d4a727'],['damage','Damage','#f05260']]){
  const b=document.getElementById('btn-'+type);b.textContent=label;b.style.setProperty('--note-color',color);b.onclick=()=>{if(type==="long"||type==="largeLong")chooseLongNoteTool(type);else setNoteType(type);mobileMenuClose();};mobilePalette.append(b);
}
mobileNoteDock.append(document.getElementById('large-note-settings'));
mobileDockButton(mobileLeftRail,'mobile-rail-undo','↶ 戻す',()=>undoLastAction());
mobileDockButton(mobileLeftRail,'mobile-rail-copy','コピー',()=>mobileKey('KeyC',true));
mobileDockButton(mobileLeftRail,'mobile-rail-paste','貼り付け',()=>mobileKey('KeyV',true));
mobileDockButton(mobileLeftRail,'mobile-rail-delete','削除',()=>{deleteSelected();mobileKey('Delete');});
mobileDockButton(mobileLeftRail,'mobile-rail-settings','⚙ 設定',()=>{document.body.classList.toggle('mobile-sidebar-hidden');resizeCanvas();});
const mobilePlayButton=mobileDockButton(mobileLeftRail,'mobile-rail-play','▶',()=>togglePlayback());
const mobileOriginalTogglePlayback=togglePlayback;
togglePlayback=()=>{
  mobileOriginalTogglePlayback();
  mobilePlayButton.textContent=isPlaying?'■':'▶';
  mobilePlayButton.setAttribute('aria-label',isPlaying?'停止':'再生');
};
mobilePlayButton.setAttribute('aria-label','再生');
const mobileSnapPanel=document.getElementById('grid-snap-sidebar');document.body.append(mobileSnapPanel);
const mobileSnapButton=mobileDockButton(document.body,'mobile-snap-toggle','SNAP '+(gridSnap*4),()=>mobileSnapPanel.classList.toggle('mobile-snap-open'));
const mobileOriginalChangeSnap=changeSnap;
changeSnap=value=>{mobileOriginalChangeSnap(value);mobileSnapButton.textContent='SNAP '+(gridSnap*4);if(value!=='custom')mobileSnapPanel.classList.remove('mobile-snap-open');};
document.body.classList.add('mobile-sidebar-hidden');
// Keep the complete note field at the original 6K width (6 x 50 CSS px).
// Dedicated lanes retain their own widths and stay in the same positions.
const mobileOriginalResizeCanvas=resizeCanvas;
resizeCanvas=()=>{
  LANE_WIDTH=300/TOTAL_LANES;
  mobileOriginalResizeCanvas();
  const available=document.getElementById('editor-container').clientWidth;
  const scale=available>0?available/(canvas.width+minimapCanvas.width+9):1;
  canvas.style.width=(canvas.width*scale)+'px';canvas.style.height=canvas.height+'px';
  minimapCanvas.style.width=(minimapCanvas.width*scale)+'px';minimapCanvas.style.height=minimapCanvas.height+'px';
  minimapCanvas.style.marginRight=(8*scale)+'px';
  document.getElementById('canvas-wrapper').style.width=available+'px';
};
const mobileLaneControls=document.createElement('div');mobileLaneControls.id='mobile-lane-controls';mobileNoteDock.append(mobileLaneControls);
let mobileLargeAnchorMode=false;
const mobileLargeMode=mobileDockButton(mobileLaneControls,'mobile-large-mode','Large',()=>{
  mobileLargeAnchorMode=!mobileLargeAnchorMode;
  if(mobileLargeAnchorMode&&currentNoteType!=='large'&&currentNoteType!=='largeHold')setNoteType('large');
  refreshMobileLaneControls();
});
const mobileLaneArrows=document.createElement('div');mobileLaneArrows.id='mobile-lane-arrows';mobileLaneControls.append(mobileLaneArrows);
function mobileLaneArrow(code){mobileKey(code,mobileLargeAnchorMode);refreshMobileLaneControls();}
const mobileLaneLeft=mobileDockButton(mobileLaneArrows,'mobile-lane-left','←',()=>mobileLaneArrow('ArrowLeft'));
const mobileLaneRight=mobileDockButton(mobileLaneArrows,'mobile-lane-right','→',()=>mobileLaneArrow('ArrowRight'));
const mobileLaneLabel=document.createElement('div');mobileLaneLabel.id='mobile-lane-label';mobileLaneControls.append(mobileLaneLabel);
function refreshMobileLaneControls(){
  mobileLargeMode.classList.toggle('active',mobileLargeAnchorMode);mobileLargeMode.setAttribute('aria-pressed',String(mobileLargeAnchorMode));
  const action=mobileLargeAnchorMode?'Largeの持つ位置':'専用レーンページ';
  mobileLaneLeft.setAttribute('aria-label',action+'を左へ');mobileLaneRight.setAttribute('aria-label',action+'を右へ');
  mobileLaneLabel.textContent=mobileLargeAnchorMode?`持つ位置 ${largeNoteAnchor+1}/${largeNoteSize}`:`レーン ${effectLanePage+1}/3`;
}
const mobileOriginalSetNoteType=setNoteType;
setNoteType=type=>{mobileOriginalSetNoteType(type);if(type!=='large'&&type!=='largeHold')mobileLargeAnchorMode=false;refreshMobileLaneControls();};
refreshMobileLaneControls();
let mobileDrag=null;
const editorPointers=new Map();
let mobilePinch=null,pinchGesture=false;
function pinchDistance(){const p=Array.from(editorPointers.values());return p.length>=2?Math.hypot(p[0].x-p[1].x,p[0].y-p[1].y):0;}
canvas.addEventListener('pointerdown',e=>{
  if(e.pointerType==='mouse')return;e.preventDefault();canvas.setPointerCapture(e.pointerId);mobileMenuClose();
  editorPointers.set(e.pointerId,{x:e.clientX,y:e.clientY});
  if(editorPointers.size>=2){
    if(mobileDrag){clearTimeout(mobileDrag.timer);if(mobileDrag.started)handleMouseUp(mobileMouse(mobileDrag.start,0,true));mobileDrag=null;}
    pinchGesture=true;mobilePinch={distance:Math.max(1,pinchDistance()),height:BEAT_HEIGHT};mobileStatus('2本指で拡大・縮小');return;
  }
  if(pinchGesture)return;
  if(mobileDrag)return;
  const drag=mobileDrag={id:e.pointerId,x:e.clientX,y:e.clientY,tool:mobileTool,start:{clientX:e.clientX,clientY:e.clientY},started:false,timer:null};
  if(mobileTool==='select'){
    drag.timer=setTimeout(()=>{if(mobileDrag!==drag||drag.tool!=='select')return;drag.started=true;handleMouseDown(mobileMouse(drag.start,0,true));mobileStatus('範囲選択中：指を動かして離してください');},400);
  }else if(mobileTool==='place'){
    drag.timer=setTimeout(()=>{if(mobileDrag!==drag||drag.tool!=='place')return;drag.tool='pan';mobileStatus('画面移動中：指を動かして離してください');},400);
  }
},{passive:false});
canvas.addEventListener('pointermove',e=>{
  if(editorPointers.has(e.pointerId))editorPointers.set(e.pointerId,{x:e.clientX,y:e.clientY});
  if(pinchGesture){e.preventDefault();if(mobilePinch&&editorPointers.size>=2)BEAT_HEIGHT=Math.max(12,Math.min(800,mobilePinch.height*pinchDistance()/mobilePinch.distance));return;}
  if(!mobileDrag||e.pointerId!==mobileDrag.id)return;e.preventDefault();
  if((mobileDrag.tool==='select'||mobileDrag.tool==='place')&&!mobileDrag.started){
    if(Math.hypot(e.clientX-mobileDrag.start.clientX,e.clientY-mobileDrag.start.clientY)<10)return;
    clearTimeout(mobileDrag.timer);mobileDrag.tool='pan';
  }
  if(mobileDrag.tool==='pan'){if(!isPlaying)viewBeat=Math.max(0,viewBeat+(e.clientY-mobileDrag.y)/BEAT_HEIGHT);document.getElementById('editor-container').scrollLeft+=mobileDrag.x-e.clientX;mobileDrag.y=e.clientY;mobileDrag.x=e.clientX;}
  else handleMouseMove(mobileMouse(e,0,mobileDrag.tool==='select'));
},{passive:false});
let mobileDialogTap=null;
document.addEventListener('click',e=>{
  const tap=mobileDialogTap;mobileDialogTap=null;
  if(tap&&performance.now()-tap.at<300&&Math.abs(e.clientX-tap.x)<3&&Math.abs(e.clientY-tap.y)<3){e.preventDefault();e.stopImmediatePropagation();}
},true);
function mobileDragEnd(e){editorPointers.delete(e.pointerId);if(pinchGesture){e.preventDefault();if(editorPointers.size<2)mobilePinch=null;if(editorPointers.size===0)pinchGesture=false;return;}if(!mobileDrag||e.pointerId!==mobileDrag.id)return;e.preventDefault();clearTimeout(mobileDrag.timer);if(mobileDrag.tool==='place'&&e.type!=='pointercancel'){markEditorDirty();handleMouseDown(mobileMouse(mobileDrag.start));handleMouseUp(mobileMouse(e));if(document.getElementById('gimmick-dialog').style.display==='flex'||document.getElementById('fever-dialog').style.display==='flex')mobileDialogTap={at:performance.now(),x:e.clientX,y:e.clientY};}else if(mobileDrag.started)handleMouseUp(mobileMouse(e,0,mobileDrag.tool==='select'));mobileDrag=null;}
canvas.addEventListener('pointerup',mobileDragEnd);canvas.addEventListener('pointercancel',mobileDragEnd);
let mobileMini=false;
minimapCanvas.addEventListener('pointerdown',e=>{if(e.pointerType==='mouse')return;e.preventDefault();minimapCanvas.setPointerCapture(e.pointerId);mobileMini=true;handleMinimapDown(mobileMouse(e));});
minimapCanvas.addEventListener('pointermove',e=>{if(mobileMini)handleMinimapMove(mobileMouse(e));});
minimapCanvas.addEventListener('pointerup',()=>{mobileMini=false;isMinimapDragging=false;});minimapCanvas.addEventListener('pointercancel',()=>{mobileMini=false;isMinimapDragging=false;});
const testTouchCanvas=document.getElementById('test-play-canvas'),testTouches=new Map();
// Match the actual touch mapping: equal-width strips across the full canvas,
// independent of the chart's camera and moving judgement lines.
const mobileOriginalDrawTestPlay=drawTestPlay;
drawTestPlay=beat=>{
  mobileOriginalDrawTestPlay(beat);
  mobileApplyTestFilter(testTouchCanvas,beat,false);
  if(testPlay.auto||!matchMedia('(pointer:coarse)').matches)return;
  const g=testTouchCanvas.getContext('2d'),w=testTouchCanvas.width,h=testTouchCanvas.height;
  g.save();g.setTransform(1,0,0,1,0,0);
  g.lineWidth=Math.max(1,w/960);g.strokeStyle='rgba(112,210,255,.65)';
  for(let lane=1;lane<=TOTAL_LANES;lane++){
    const x=(lane-1)*w/TOTAL_LANES,width=w/TOTAL_LANES;
    if(testPlay.held.has(lane)){g.fillStyle='rgba(112,210,255,.12)';g.fillRect(x,0,width,h);}
    g.strokeRect(x+g.lineWidth/2,g.lineWidth/2,width-g.lineWidth,h-g.lineWidth);
  }
  g.restore();
};
testTouchCanvas.addEventListener('pointerdown',e=>{if(!testPlay.active||testPlay.auto||testPlay.speedMenu)return;e.preventDefault();testTouchCanvas.setPointerCapture(e.pointerId);
  const r=testTouchCanvas.getBoundingClientRect(),lane=Math.min(TOTAL_LANES,Math.max(1,Math.floor((e.clientX-r.left)/r.width*TOTAL_LANES)+1));
  testTouches.set(e.pointerId,lane);if(!testPlay.held.has(lane)){testPlay.held.add(lane);hitTestLane(lane);}
},{passive:false});
function mobileRelease(e){const lane=testTouches.get(e.pointerId);testTouches.delete(e.pointerId);if(lane&&!Array.from(testTouches.values()).includes(lane)&&testPlay.held.delete(lane)&&testPlay.active)releaseTestLane(lane);}
testTouchCanvas.addEventListener('pointerup',mobileRelease);testTouchCanvas.addEventListener('pointercancel',mobileRelease);
mobileStatus('配置：タップで配置 / 長押しドラッグで移動');

// Use the same event replacement/ramp semantics as MobileFilters.At in the game.
function mobileFilterAt(events,beat){
  let active=null,from=0;
  const strength=(f,initial,b)=>!f?0:f.ramp?initial+(f.strength-initial)*(f.duration<=0?1:Math.max(0,Math.min(1,(b-f.beat)/f.duration))):b<f.beat+f.duration?f.strength:0;
  for(const event of events){
    if(event.beat>beat)break;
    const previous=strength(active,from,event.beat);
    from=active&&active.kind===event.kind&&active.background===event.background?previous:0;active=event;
  }
  if(!active)return null;
  const value=strength(active,from,beat);return value!==0?{...active,strength:value}:null;
}
function mobileActiveFilters(events,beat,background){
  const groups=new Map();
  for(const event of events){
    if(event.background!==background||event.kind==='FPS')continue;
    if(!groups.has(event.kind))groups.set(event.kind,[]);
    groups.get(event.kind).push(event);
  }
  return [...groups.values()].map(group=>mobileFilterAt(group,beat)).filter(Boolean).sort((a,b)=>a.beat-b.beat);
}
function mobileFilterEvents(){
  return layerData(currentDifficulty,1).changeEvents.filter(e=>e.type==='FILTER'||e.type==='GLITCH').map(e=>{
    const legacy=e.type==='GLITCH',p=String(e.val).split(',').map(x=>x.trim().toUpperCase());
    const kind=legacy?'GLITCH':p[0],value=Number(p[legacy?0:1])||0;
    return{beat:e.beat,kind,strength:Math.max(kind==='BRIGHTNESS'||kind==='FISHEYE'?-100:0,kind==='FPS'?value:Math.min(100,value)),duration:legacy&&p.length<2?Infinity:Math.max(0,Number(p[legacy?1:2])||0),ramp:!legacy&&p[3]==='RAMP',background:!legacy&&p[4]==='BACKGROUND'};
  }).sort((a,b)=>a.beat-b.beat);
}
const mobileFilterStartTest=startTestPlay;
startTestPlay=(...args)=>{mobileTrailHistory=[null,null];mobileResetGpuTrail();starTravel=[0];starPulses=[];testPlay.filterEvents=mobileFilterEvents();return mobileFilterStartTest(...args);};
const mobileFilterExitTest=exitTestPlay;
exitTestPlay=(...args)=>{mobileTrailHistory=[null,null];mobileResetGpuTrail();return mobileFilterExitTest(...args);};
window.testPlayFilterBackground=(canvas,beat)=>mobileApplyTestFilter(canvas,beat,true);
let mobileFilterGpu=null,mobileFilterGpuFailed=false;
let mobileTrailHistory=[null,null];
let mobileGpuTrail=null;
function mobileResetGpuTrail(){
  if(!mobileGpuTrail)return;
  const gl=mobileFilterGpu?.gl;
  if(gl)for(const slot of mobileGpuTrail.slots)if(slot){gl.deleteTexture(slot.texture);gl.deleteFramebuffer(slot.framebuffer);}
  mobileGpuTrail=null;
}
function mobileCreateFilterGpu(){
  const surface=document.createElement('canvas'),gl=surface.getContext('webgl',{alpha:false,antialias:false,preserveDrawingBuffer:false});
  if(!gl)throw new Error('WebGL unavailable');
  function shader(type,source){const s=gl.createShader(type);gl.shaderSource(s,source);gl.compileShader(s);if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw new Error(gl.getShaderInfoLog(s));return s;}
  const program=gl.createProgram();
  gl.attachShader(program,shader(gl.VERTEX_SHADER,'attribute vec2 pos;varying vec2 uv;void main(){gl_Position=vec4(pos,0.,1.);uv=pos*.5+.5;}'));
  gl.attachShader(program,shader(gl.FRAGMENT_SHADER,`precision mediump float;
    varying vec2 uv;uniform sampler2D image;uniform vec2 texel;uniform int mode;uniform float amount,time,opacity;
    vec3 at(vec2 p){return texture2D(image,clamp(p,vec2(0.),vec2(1.))).rgb;}
    vec3 bright(vec2 p){vec3 c=at(p);return c*smoothstep(.48,.82,max(max(c.r,c.g),c.b));}
    float rnd(float n){return fract(sin(n*12.9898)*43758.5453);}
    void main(){vec2 p=uv;vec3 c=at(p);
      if(mode==0)c=mix(c,vec3(dot(c,vec3(.299,.587,.114))),amount);
      else if(mode==1)c=mix(c,1.-c,amount);
      else if(mode==2){vec2 dx=vec2(texel.x*5.,0.),dy=vec2(0.,texel.y*5.);vec3 b=bright(p)*.4+(bright(p+dx)+bright(p-dx)+bright(p+dy)+bright(p-dy))*.15;c+=b*amount*2.5;}
      else if(mode==6){vec2 s=texel*(1.+amount*79.);c=at((floor(p/s)+.5)*s);}
      else if(mode==7){if(mod(floor(p.y/texel.y),4.)<2.)c=mix(c,vec3(0.,8./255.,18./255.),amount*210./255.);}
      else if(mode==8){
        float tick=floor(time*60.),saturation=clamp((amount-.55)/.45,0.,1.);
        float broadBand=floor(p.y*36.),fineBand=floor(p.y*160.);
        float broadShift=(rnd(broadBand*2.31+tick*17.17)*2.-1.)*(.015+.20*saturation)*saturation;
        float fineActive=step(rnd(fineBand*5.13+tick*29.27),.02+amount*.16);
        float fineShift=(rnd(fineBand*7.19+tick*43.71)*2.-1.)*.05*amount*fineActive;
        float shift=broadShift+fineShift;
        vec2 q=vec2(clamp(p.x-shift,0.,1.),p.y);
        float displaced=clamp(saturation+fineActive*.75,0.,1.);
        c=mix(c,at(q),displaced);
        float chroma=step(.5,rnd(fineBand*11.41+tick*13.31))*fineActive*.30+step(.28,rnd(broadBand*3.37+tick*19.13))*saturation*.30;
        float offset=.001+amount*.01;
        c=mix(c,at(q+vec2(offset,0.))*vec3(.08,.92,1.),chroma);
        c=mix(c,at(q-vec2(offset,0.))*vec3(1.,.18,.69),chroma*.8);
        float line=fineActive*step(.93,rnd(fineBand*13.3+tick*31.7))*step(.3,rnd(floor(p.x*8.)+fineBand));
        c=mix(c,vec3(.2,.85,1.),line*amount*.12);
      }
      else if(mode==9)c=mix(c,amount>=0.?vec3(1.):vec3(0.),abs(amount));
      else if(mode==11){vec2 q=p-vec2(.5);vec2 d=q*(.35+dot(q,q)*4.)*amount*.09;c=vec3(at(p+d).r,c.g,at(p-d).b);}
      else if(mode==12){float aspect=texel.y/texel.x;vec2 q=(p-vec2(.5))*2.;q.x*=aspect;float k=amount>=0.?amount*.12:amount*.08;vec2 src=q/max(.2,1.+k*dot(q,q));src.x/=aspect;c=at(src*.5+.5);}
      else if(mode==13){vec2 ray=p-vec2(.5);vec3 sum=vec3(0.);for(int i=0;i<6;i++){float t=float(i)/5.;sum+=at(vec2(.5)+ray*(1.-t*amount*.04));}c=sum/6.;}
      gl_FragColor=vec4(c,opacity);
    }`));
  gl.linkProgram(program);if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw new Error(gl.getProgramInfoLog(program));gl.useProgram(program);
  const buffer=gl.createBuffer();gl.bindBuffer(gl.ARRAY_BUFFER,buffer);gl.bufferData(gl.ARRAY_BUFFER,new Float32Array([-1,-1,1,-1,-1,1,1,1]),gl.STATIC_DRAW);
  const pos=gl.getAttribLocation(program,'pos');gl.enableVertexAttribArray(pos);gl.vertexAttribPointer(pos,2,gl.FLOAT,false,0,0);
  function createTexture(){const texture=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,texture);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);return texture;}
  const texture=createTexture(),buffers=[0,1].map(()=>({texture:createTexture(),framebuffer:gl.createFramebuffer()}));
  const inputCanvas=document.createElement('canvas'),overlay=document.getElementById('test-play-overlay'),help=document.getElementById('test-play-help');
  surface.style.cssText='position:absolute;inset:0;width:100%;height:100%;pointer-events:none;display:none';overlay.insertBefore(surface,help);
  return{surface,gl,program,texture,buffers,inputCanvas,width:0,height:0,uniforms:{image:gl.getUniformLocation(program,'image'),mode:gl.getUniformLocation(program,'mode'),amount:gl.getUniformLocation(program,'amount'),texel:gl.getUniformLocation(program,'texel'),time:gl.getUniformLocation(program,'time'),opacity:gl.getUniformLocation(program,'opacity')}};
}
function mobileApplyAfterimage(canvas,strength,background,source=canvas,transparent=false){
  const index=background?0:1,now=testSongSeconds(),w=canvas.width,h=canvas.height;
  if(!Number.isFinite(now)||w<2||h<2){mobileTrailHistory[index]=null;return;}
  let history=mobileTrailHistory[index];
  if(history&&(history.width!==w||history.height!==h||now<history.lastTime-.03||now-history.lastTime>2))history=mobileTrailHistory[index]=null;
  if(strength>0){
    history??={width:w,height:h,slots:Array(6).fill(null),next:0,lastCapture:-Infinity,lastTime:now,lifetime:.01};
    history.lifetime=Math.max(.01,Math.min(1,strength/100));
    const interval=Math.max(.03,history.lifetime/6);
    if(now-history.lastCapture>=interval){
      let slot=history.slots[history.next];
      if(!slot){const snapshot=document.createElement('canvas');snapshot.width=w;snapshot.height=h;slot={canvas:snapshot,time:now};history.slots[history.next]=slot;}
      const snapshotContext=slot.canvas.getContext('2d');snapshotContext.clearRect(0,0,w,h);snapshotContext.drawImage(source,0,0,w,h);slot.time=now;
      history.next=(history.next+1)%history.slots.length;
      history.lastCapture=now;
    }
    mobileTrailHistory[index]=history;
  }
  if(!history)return;
  const g=canvas.getContext('2d');let visible=false;
  g.save();g.setTransform(1,0,0,1,0,0);if(transparent)g.clearRect(0,0,w,h);
  for(let order=0;order<history.slots.length;order++){
    const slot=history.slots[(history.next+order)%history.slots.length];if(!slot)continue;
    const age=now-slot.time;if(age<0||age>=history.lifetime)continue;
    visible=true;if(age<.01)continue;
    g.globalAlpha=.24*(1-age/history.lifetime);g.drawImage(slot.canvas,0,0,w,h);
  }
  g.restore();history.lastTime=now;
  if(strength<=0&&!visible)mobileTrailHistory[index]=null;
}
function mobileCompositeGpuTrail(gpu,input,strength,seconds){
  const {gl,uniforms}=gpu,w=gpu.width,h=gpu.height;
  if(!Number.isFinite(seconds))return;
  let history=mobileGpuTrail;
  if(history&&(history.width!==w||history.height!==h||seconds<history.lastTime-.03||seconds-history.lastTime>2)){mobileResetGpuTrail();history=null;}
  if(strength>0){
    history??={width:w,height:h,slots:Array(6).fill(null),next:0,lastCapture:-Infinity,lastTime:seconds,lifetime:.01};
    history.lifetime=Math.max(.01,Math.min(1,strength/100));
    const interval=Math.max(.03,history.lifetime/6);
    if(seconds-history.lastCapture>=interval){
      let slot=history.slots[history.next];
      if(!slot){
        const texture=gl.createTexture(),framebuffer=gl.createFramebuffer();
        gl.bindTexture(gl.TEXTURE_2D,texture);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
        gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
        gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,w,h,0,gl.RGBA,gl.UNSIGNED_BYTE,null);
        gl.bindFramebuffer(gl.FRAMEBUFFER,framebuffer);gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,texture,0);
        slot={texture,framebuffer,time:seconds};history.slots[history.next]=slot;
      }
      gl.bindFramebuffer(gl.FRAMEBUFFER,slot.framebuffer);gl.bindTexture(gl.TEXTURE_2D,input);
      gl.uniform1i(uniforms.mode,-1);gl.uniform1f(uniforms.opacity,1);
      gl.drawArrays(gl.TRIANGLE_STRIP,0,4);slot.time=seconds;
      history.next=(history.next+1)%history.slots.length;history.lastCapture=seconds;
    }
    mobileGpuTrail=history;
  }
  if(!history)return;
  gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.enable(gl.BLEND);gl.blendFunc(gl.SRC_ALPHA,gl.ONE_MINUS_SRC_ALPHA);
  let visible=false;
  for(let order=0;order<history.slots.length;order++){
    const slot=history.slots[(history.next+order)%history.slots.length];if(!slot)continue;
    const age=seconds-slot.time;if(age<.01||age>=history.lifetime)continue;
    visible=true;gl.bindTexture(gl.TEXTURE_2D,slot.texture);
    gl.uniform1i(uniforms.mode,-1);gl.uniform1f(uniforms.opacity,.24*(1-age/history.lifetime));
    gl.drawArrays(gl.TRIANGLE_STRIP,0,4);
  }
  gl.disable(gl.BLEND);gl.uniform1f(uniforms.opacity,1);history.lastTime=seconds;
  if(strength<=0&&!visible)mobileResetGpuTrail();
}
let mobileBloomLayer=null;
let mobileGlitchLayer=null;
function mobileDrawGlitchFast(canvas,strength,seconds){
  if(strength<=0)return;
  mobileGlitchLayer??={source:document.createElement('canvas'),cyan:document.createElement('canvas'),magenta:document.createElement('canvas')};
  const {source,cyan,magenta}=mobileGlitchLayer,w=canvas.width,h=canvas.height;
  const scale=Math.min(1,1280/w,720/h),sw=Math.max(2,Math.round(w*scale)),sh=Math.max(2,Math.round(h*scale));
  for(const layer of [source,cyan,magenta])if(layer.width!==sw||layer.height!==sh){layer.width=sw;layer.height=sh;}
  const sourceContext=source.getContext('2d'),g=canvas.getContext('2d');
  sourceContext.setTransform(1,0,0,1,0,0);sourceContext.clearRect(0,0,sw,sh);sourceContext.drawImage(canvas,0,0,sw,sh);
  const saturation=Math.max(0,Math.min(1,(strength-55)/45));
  if(strength>=5){
    for(const [layer,color] of [[cyan,'#14ebff'],[magenta,'#ff23af']]){
      const context=layer.getContext('2d');context.setTransform(1,0,0,1,0,0);
      context.clearRect(0,0,sw,sh);context.drawImage(source,0,0);
      context.globalCompositeOperation='multiply';context.fillStyle=color;context.fillRect(0,0,sw,sh);
      context.globalCompositeOperation='source-over';
    }
  }
  let seed=(Math.floor(Math.max(0,seconds)*60)*7919+864)|0;
  const random=()=>((seed=Math.imul(seed,1664525)+1013904223|0)>>>0)/4294967296;
  const next=(low,high)=>low+Math.floor(random()*Math.max(1,high-low));
  const strip=(layer,y,height,shift,alpha)=>{
    const left=Math.max(0,shift),from=Math.max(0,-shift),width=w-Math.abs(shift);
    if(width<=0||height<=0)return;
    g.globalAlpha=alpha;g.drawImage(layer,from*sw/w,y*sh/h,width*sw/w,height*sh/h,left,y,width,height);
  };
  g.save();g.setTransform(1,0,0,1,0,0);
  if(saturation>0){
    const broadShift=Math.max(1,Math.floor(w*(.015+.20*saturation)));
    for(let y=0;y<h;){
      const height=Math.min(h-y,next(Math.max(3,Math.floor(h/85)),Math.max(4,Math.floor(h/22))));
      const shift=next(-broadShift,broadShift+1);
      strip(source,y,height,shift,(80+175*saturation)/255);
      if(random()<saturation){
        const offset=Math.max(2,Math.floor(w*(.004+.028*saturation))),alpha=(45+125*saturation)/255;
        strip(cyan,y,height,shift+offset,alpha);
        strip(magenta,y,height,shift-offset,alpha);
      }
      y+=height;
    }
  }
  const bandCount=Math.max(3,Math.min(28,3+Math.floor(strength/4)));
  const maxShift=Math.max(1,Math.round(w*.0005*strength));
  for(let i=0;i<bandCount;i++){
    const y=next(0,h),height=Math.min(h-y,next(1,Math.max(3,Math.floor(h*(.0015+strength*.00008)))+1));
    const shift=next(-maxShift,maxShift+1)||1;
    strip(source,y,height,shift,i%4===0?1:180/255);
    if(strength>=5&&i%2===0){
      const offset=Math.max(2,Math.floor(w*(.001+strength*.00008))),alpha=Math.min(170,40+strength*1.2)/255;
      strip(cyan,y,height,shift+offset,alpha);
      strip(magenta,y,height,shift-offset,alpha);
    }
  }
  const scanlines=Math.max(1,Math.min(20,Math.floor(strength/5)));
  for(let i=0;i<scanlines;i++){
    const y=next(0,h),height=next(1,Math.max(2,Math.floor(h*.003))),x=next(0,w);
    const width=Math.min(w-x,next(Math.max(2,Math.floor(w/20)),Math.max(3,Math.floor(w/2))));
    g.globalAlpha=Math.min(65,10+strength*.5)/255;
    g.fillStyle=['#14ebff','#ff28af','#f5f5ff'][i%3];g.fillRect(x,y,width,height);
  }
  g.restore();
}
function mobileDrawBloomFast(canvas,strength){
  mobileBloomLayer??={source:document.createElement('canvas'),blurred:document.createElement('canvas')};
  const w=Math.max(2,Math.round(canvas.width/4)),h=Math.max(2,Math.round(canvas.height/4));
  const {source,blurred}=mobileBloomLayer;
  if(source.width!==w||source.height!==h){source.width=blurred.width=w;source.height=blurred.height=h;}
  const src=source.getContext('2d'),blur=blurred.getContext('2d'),g=canvas.getContext('2d');
  src.setTransform(1,0,0,1,0,0);src.clearRect(0,0,w,h);src.filter='brightness(2.2) contrast(3)';src.drawImage(canvas,0,0,w,h);src.filter='none';
  blur.setTransform(1,0,0,1,0,0);blur.clearRect(0,0,w,h);blur.filter='blur(2px)';blur.drawImage(source,0,0);blur.filter='none';
  g.save();g.setTransform(1,0,0,1,0,0);g.globalCompositeOperation='screen';g.globalAlpha=Math.max(0,Math.min(1,strength/100*.7));g.drawImage(blurred,0,0,canvas.width,canvas.height);g.restore();
}
function mobileApplyTestFilter(canvas,beat,background){
  const active=mobileActiveFilters(testPlay.filterEvents||[],beat,background);
  const afterimage=active.find(filter=>filter.kind==='AFTERIMAGE');
  if(!active.length&&!(background?mobileTrailHistory[0]:mobileGpuTrail)){
    if(!background&&mobileFilterGpu)mobileFilterGpu.surface.style.display='none';
    return;
  }
  if(active.length===1&&active[0].kind==='GLITCH'&&!(background?mobileTrailHistory[0]:mobileGpuTrail)){
    if(!background&&mobileFilterGpu)mobileFilterGpu.surface.style.display='none';
    mobileDrawGlitchFast(canvas,active[0].strength,testSongSeconds());
    return;
  }
  if(active.length===1&&active[0].kind==='BRIGHTNESS'&&!(background?mobileTrailHistory[0]:mobileGpuTrail)){
    if(!background&&mobileFilterGpu)mobileFilterGpu.surface.style.display='none';
    const g=canvas.getContext('2d'),strength=active[0].strength;
    g.save();g.setTransform(1,0,0,1,0,0);
    g.globalAlpha=Math.min(1,Math.abs(strength)/100);
    g.fillStyle=strength>0?'#fff':'#000';g.fillRect(0,0,canvas.width,canvas.height);
    g.restore();
    return;
  }
  if(!background&&active.length===1&&active[0].kind==='BLOOM'&&!mobileGpuTrail){
    if(mobileFilterGpu)mobileFilterGpu.surface.style.display='none';
    mobileDrawBloomFast(canvas,active[0].strength);
    return;
  }
  const g=canvas.getContext('2d'),w=canvas.width,h=canvas.height;
  g.save();g.setTransform(1,0,0,1,0,0);g.globalAlpha=1;
  try{
    const effects=active.filter(filter=>filter.kind!=='AFTERIMAGE');
    if(effects[0]?.kind==='GLITCH')mobileDrawGlitchFast(canvas,effects.shift().strength,testSongSeconds());
    if((effects.length||(!background&&(afterimage?.strength||mobileGpuTrail)))&&!mobileFilterGpuFailed){
      mobileFilterGpu??=mobileCreateFilterGpu();
      const gpu=mobileFilterGpu,{surface,gl,program,texture,buffers,uniforms,inputCanvas}=gpu;
      const costly=effects.some(filter=>filter.kind==='RADIAL_BLUR'||filter.kind==='BLOOM');
      const scale=effects.some(f=>f.kind==='RADIAL_BLUR'||f.kind==='CHROMATIC')?1:background?.35:effects.length>=3?.35:effects.length>=2?.45:costly?.45:effects[0]?.kind==='GLITCH'?.6:Math.min(1,960/w,720/h),tw=Math.max(2,Math.round(w*scale)),th=Math.max(2,Math.round(h*scale));
      if(gpu.width!==tw||gpu.height!==th){
        mobileResetGpuTrail();surface.width=tw;surface.height=th;inputCanvas.width=tw;inputCanvas.height=th;gpu.width=tw;gpu.height=th;
        for(const buffer of buffers){
          gl.bindTexture(gl.TEXTURE_2D,buffer.texture);
          gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,tw,th,0,gl.RGBA,gl.UNSIGNED_BYTE,null);
          gl.bindFramebuffer(gl.FRAMEBUFFER,buffer.framebuffer);
          gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,buffer.texture,0);
          if(gl.checkFramebufferStatus(gl.FRAMEBUFFER)!==gl.FRAMEBUFFER_COMPLETE)throw new Error('Filter framebuffer unavailable');
        }
        gl.bindFramebuffer(gl.FRAMEBUFFER,null);
      }
      gl.viewport(0,0,tw,th);gl.useProgram(program);
      gl.uniform1i(uniforms.image,0);gl.uniform2f(uniforms.texel,1/tw,1/th);
      gl.uniform1f(uniforms.opacity,1);
      gl.uniform1f(uniforms.time,testPlay.active?testSongSeconds():beat);
      if(tw!==w||th!==h){const inputContext=inputCanvas.getContext('2d');inputContext.clearRect(0,0,tw,th);inputContext.drawImage(canvas,0,0,tw,th);}
      gl.bindTexture(gl.TEXTURE_2D,texture);
      gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,true);
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,tw===w&&th===h?canvas:inputCanvas);
      gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,false);
      let input=texture;
      for(let i=0;i<effects.length;i++){
        const filter=effects[i],output=buffers[i%2];
        gl.bindFramebuffer(gl.FRAMEBUFFER,output.framebuffer);gl.bindTexture(gl.TEXTURE_2D,input);
        gl.uniform1i(uniforms.mode,{MONO:0,INVERT:1,BLOOM:2,MOSAIC:6,SCANLINE:7,GLITCH:8,BRIGHTNESS:9,CHROMATIC:11,FISHEYE:12,RADIAL_BLUR:13}[filter.kind]??-1);
        gl.uniform1f(uniforms.amount,filter.strength/100);
        gl.drawArrays(gl.TRIANGLE_STRIP,0,4);input=output.texture;
      }
      gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.bindTexture(gl.TEXTURE_2D,input);
      gl.uniform1i(uniforms.mode,-1);gl.uniform1f(uniforms.amount,0);
      gl.drawArrays(gl.TRIANGLE_STRIP,0,4);
      if(background)g.drawImage(surface,0,0,w,h);
      else{
        surface.style.display='block';
        surface.style.mixBlendMode='normal';
        if(afterimage?.strength||mobileGpuTrail)mobileCompositeGpuTrail(gpu,input,afterimage?.strength||0,testSongSeconds());
      }
    }
    if(background||mobileFilterGpuFailed)mobileApplyAfterimage(canvas,afterimage?.strength||0,background);
  }catch(error){mobileFilterGpuFailed=true;if(!background&&mobileFilterGpu)mobileFilterGpu.surface.style.display='none';mobileStatus('フィルター描画エラー: '+error.message);}
  finally{g.restore();}
}

// Use the same sprite atlas as the Web game in the editor's test play.
const testPlaySkinAtlas=new Image();
testPlaySkinAtlas.src='assets/atlas.png';
const testPlaySkinRects={normalWhite:[0,0,128,128],normalBlue:[128,0,128,128],hold:[256,0,128,128],longStart:[384,0,128,128],longEnd:[512,0,128,128],damage:[640,0,128,128],holdEnd:[768,0,128,128],longLeft:[0,131,128,122],longCenter:[128,131,128,122],longRight:[256,131,128,122],largeLeft:[0,256,128,128],largeCenter:[128,256,128,128],largeRight:[256,256,128,128]};
const testPlaySkinTextures=new Map();
window.testPlaySkinTexture=function(name){
  if(!testPlaySkinAtlas.complete||!testPlaySkinAtlas.naturalWidth)return null;
  if(testPlaySkinTextures.has(name))return testPlaySkinTextures.get(name);
  const parts=name==='longBody'?['longLeft','longCenter','longRight']:name==='large'?['largeLeft','largeCenter','largeRight']:[name];
  if(parts.some(part=>!testPlaySkinRects[part]))return null;
  const canvas=document.createElement('canvas');canvas.width=384;canvas.height=128;
  const g=canvas.getContext('2d');
  parts.forEach((part,index)=>{const [x,y,w,h]=testPlaySkinRects[part];g.drawImage(testPlaySkinAtlas,x,y,w,h,index*128,0,parts.length===1?384:128,128);});
  testPlaySkinTextures.set(name,canvas);return canvas;
};

const testPlayBackgroundImage=new Image();
testPlayBackgroundImage.src='../hyper-lane-background.png';
const testPlayParticleSprite=document.createElement('canvas');
testPlayParticleSprite.width=testPlayParticleSprite.height=32;
{
  const g=testPlayParticleSprite.getContext('2d'),gradient=g.createRadialGradient(16,16,0,16,16,16);
  gradient.addColorStop(0,'rgba(185,205,255,1)');gradient.addColorStop(.25,'rgba(150,190,250,.45)');gradient.addColorStop(1,'rgba(150,190,250,0)');
  g.fillStyle=gradient;g.fillRect(0,0,32,32);
}
const testPlayParticleStart=performance.now();
window.testPlayDrawBackground=function(canvas){
  if(!testPlayBackgroundImage.complete||!testPlayBackgroundImage.naturalWidth)return;
  const g=canvas.getContext('2d'),scale=Math.max(canvas.width/testPlayBackgroundImage.width,canvas.height/testPlayBackgroundImage.height);
  const w=testPlayBackgroundImage.width*scale,h=testPlayBackgroundImage.height*scale;
  const time=performance.now()/1000,phase=time%5;
  g.save();g.globalAlpha=.25+(phase<2?.075*(1-Math.cos(Math.PI*phase)):0);
  g.drawImage(testPlayBackgroundImage,(canvas.width-w)/2,(canvas.height-h)/2,w,h);
  const elapsed=(performance.now()-testPlayParticleStart)/1000;
  for(let i=0;i<48;i++){
    const duration=16+(i*17%15),age=(elapsed/duration+i*.61803398875)%1,wave=elapsed*(.55+i%5*.065)+i*2.399963;
    const anchor=i*.7548776662%1,x=canvas.width*(.025+.95*anchor)+Math.sin(wave)*canvas.width*(.009+i%4*.003),y=canvas.height*(1.04-age*1.12);
    if(y<0||y>canvas.height)continue;
    const fade=Math.min(1,age/.12,(1-age)/.18),radius=Math.max(.6,canvas.height/1080)*(1.3+i%5*.4);
    g.globalAlpha=Math.max(0,95*fade*(.8+.2*Math.sin(wave*.7)))/255;
    g.drawImage(testPlayParticleSprite,x-radius*3,y-radius*3,radius*6,radius*6);
  }
  g.restore();
};

const starMod=(value,period)=>(value%period+period)%period;
function starSeed(index,row,side){
  let seed=(Math.imul(index,747796405)+Math.imul(row,2891336453)+(side<0?12582917:98764321))>>>0;
  seed=Math.imul(seed^(seed>>>16),2246822519)>>>0;
  return (seed^(seed>>>13))>>>0;
}
function starFragment(id,side,depth,beat){
  const seed=starSeed(id,7,side);
  return{x:side*(3.6+(seed%1000)*.0035),y:-.7+((seed>>>10)%1000)*.0045+.13*Math.sin(beat*.17+id),z:52-starMod(depth+id*2.6,56)};
}
let starTravel=[0];
let starPulses=[];
function starTravelAt(beat){
  const step=1/64,scroll=getTestPlayScrollPos,ns=getTestPlayNsMultiplierAt;
  if(beat<=0)return (scroll(beat)-scroll(0))*Math.max(ns(0),.1);
  const index=Math.floor(beat/step);
  while(starTravel.length<=index){const b=(starTravel.length-1)*step;starTravel.push(starTravel.at(-1)+(scroll(b+step)-scroll(b))*Math.max(ns(b+step/2),.1));}
  const b=index*step;
  return starTravel[index]+(scroll(beat)-scroll(b))*Math.max(ns(b+step/2),.1);
}
window.testPlayDrawConstellations=function({g,project,beat,speed,visibility}){
  if(!visibility||visibility<=0)return;
  const depth=starTravelAt(beat)*speed*10;
  if(!Number.isFinite(depth))return;
  g.save();g.lineCap='round';
  for(const side of [-1,1])for(let id=0;id<24;id++){
    const p=starFragment(id,side,depth,beat),fade=Math.max(0,Math.min(1,(p.z+4)/5))*Math.max(0,Math.min(1,(56-p.z)/8))*visibility;
    if(fade<=0)continue;
    const angle=beat*.12+id*1.7,radius=.09+(id%4)*.025;
    const world=[0,2.1,4.2].map((v,i)=>({x:p.x+Math.cos(angle+v)*radius,y:p.y+Math.sin(angle+v)*radius,z:p.z+[0,.08,-.08][i]}));
    const points=world.map(project);if(points.some(point=>!point))continue;
    const color=id%3===0?[165,122,248]:[91,184,242],alpha=(id%3===0?100:105)/255*fade;
    g.beginPath();g.moveTo(points[0].x,points[0].y);g.lineTo(points[1].x,points[1].y);g.lineTo(points[2].x,points[2].y);g.closePath();
    g.fillStyle=`rgba(${color.join(',')},${32/255*fade})`;g.fill();
    g.strokeStyle=`rgba(${color.join(',')},${alpha})`;g.lineWidth=Math.max(.5,Math.min(2,Math.abs(points[1].x-points[0].x)*.035));g.stroke();
  }
  const seconds=testSongSeconds();
  starPulses=starPulses.filter(pulse=>seconds>=pulse.at&&seconds-pulse.at<.8).slice(-64);
  for(const pulse of starPulses){
    const age=seconds-pulse.at,alpha=Math.pow(1-age/.8,1.3)*visibility;
    for(let hop=0;hop<pulse.nodes.length-1;hop++){
      const a=starFragment(pulse.nodes[hop],pulse.side,depth,beat),b=starFragment(pulse.nodes[hop+1],pulse.side,depth,beat);
      if(Math.hypot(a.x-b.x,a.y-b.y,a.z-b.z)>7)break;
      const pa=project(a),pb=project(b);if(!pa||!pb)continue;
      g.beginPath();g.moveTo(pa.x,pa.y);g.lineTo(pb.x,pb.y);g.lineWidth=3;g.strokeStyle=`rgba(120,202,255,${45/255*alpha})`;g.stroke();
      g.lineWidth=1;g.strokeStyle=`rgba(210,245,255,${240/255*alpha})`;g.stroke();
    }
  }
  let activeLongs=0;
  for(const state of testPlay.states?.values()||[]){
    const note=state.note;if(note?.type!=='long'||!state.started||state.done||activeLongs++>=32)continue;
    const side=note.lane<=TOTAL_LANES/2?1:-1,id=(testPlay.playNotes.indexOf(note)>>>0)%24;
    const end=starFragment(id,side,depth,beat),start={x:side*3.4,y:.1,z:-2},growth=Math.max(0,Math.min(1,(beat-note.beat)/4+.08));
    g.beginPath();let began=false;
    for(let segment=0;segment<=24;segment++){
      const t=segment/24*growth,p=project({x:start.x+(end.x-start.x)*t,y:start.y+(end.y-start.y)*t+Math.sin(t*Math.PI)*(.35+.08*Math.sin(beat*.4)),z:start.z+(end.z-start.z)*t});
      if(!p)continue;if(!began){g.moveTo(p.x,p.y);began=true;}else g.lineTo(p.x,p.y);
    }
    g.lineWidth=1;g.strokeStyle=`rgba(145,211,255,${.35*visibility})`;g.stroke();
  }
  g.restore();
};

window.testPlayStarJudge=function(note,grade){
  if(!note||note.type==='guide'||note.type==='damage'||grade>=4)return;
  const index=testPlay.playNotes.indexOf(note),side=note.lane<=TOTAL_LANES/2?1:-1;
  if(index<0)return;
  const beat=testCurrentBeat(),depth=starTravelAt(beat)*testPlay.speed*10,id=((index*7+note.lane*3)>>>0)%24;
  const points=Array.from({length:24},(_,i)=>starFragment(i,side,depth,beat)),nodes=[id];
  while(nodes.length<5){let next=-1,closest=7;for(let i=0;i<24;i++){
    if(nodes.includes(i))continue;
    const a=points[nodes.at(-1)],b=points[i],distance=Math.hypot(a.x-b.x,a.y-b.y,a.z-b.z);
    if(distance<closest){closest=distance;next=i;}
  }if(next<0)break;nodes.push(next);}
  if(nodes.length>1){if(starPulses.length>=64)starPulses.shift();starPulses.push({side,at:testSongSeconds(),nodes});}
};

window.drawMobileSideLights=function(poly,scroll,speed,ns){
  const scale=speed*10*Math.max(ns,.1);
  if(!Number.isFinite(scroll)||!Number.isFinite(scale)||scale<=0)return;
  const spacing=4.8/Math.max(speed*10,.01),first=Math.floor((scroll-12/scale)/spacing),count=Math.min(160,Math.ceil(64/scale/spacing)+2);
  for(const side of [-1,1])for(let i=0;i<count;i++){
    const index=first+i;
    let seed=(Math.imul(index,747796405)+(side<0?2891336453:12582917))>>>0;
    seed=Math.imul(seed^(seed>>>16),2246822519)>>>0;seed=(seed^(seed>>>13))>>>0;
    const z=(index*spacing-scroll)*scale;
    const length=3*(.65+(seed%1000)/1000*1.7),near=Math.max(-11,z),far=Math.min(51,z+length);
    if(far<=near)continue;
    const x=side*(1.65+((seed>>>10)%1000)/1000*3.2),fade=Math.max(0,Math.min(1,(z+11)/5))*Math.max(0,Math.min(1,(51-z)/10));
    const alpha=fade*(48+(seed>>>22)%36)/255,width=.006+(seed%7)*.001;
    for(let part=0;part<3;part++){
      const a=near+(far-near)*part/3,b=near+(far-near)*(part+1)/3;
      poly([{x:x-width,y:0,z:a},{x:x+width,y:0,z:a},{x:x+width,y:0,z:b},{x:x-width,y:0,z:b}],`rgba(160,225,255,${alpha*(1-(part+.5)/3)})`);
    }
  }
};

// Use the same range-selection handlers as mouse input on the filter detail canvas.
const touchFilterCanvas = document.getElementById('filter-lane-canvas');
if (touchFilterCanvas) {
  let detailPointer = null;
  const detailSelect = document.getElementById('filter-touch-select');
  detailSelect.hidden = false;
  detailSelect.addEventListener('click',()=>detailSelect.setAttribute('aria-pressed',String(detailSelect.getAttribute('aria-pressed')!=='true')));
  touchFilterCanvas.style.touchAction = 'none';
  const sendDetailMouse=(target,type,e,shift)=>target.dispatchEvent(new MouseEvent(type,{
    bubbles:true,cancelable:true,clientX:e.clientX,clientY:e.clientY,button:0,shiftKey:shift
  }));
  touchFilterCanvas.addEventListener('pointerdown',e=>{
    if(e.pointerType==='mouse'||detailPointer)return;
    e.preventDefault();
    touchFilterCanvas.setPointerCapture(e.pointerId);
    detailPointer={id:e.pointerId,select:detailSelect.getAttribute('aria-pressed')==='true',
      startX:e.clientX,startY:e.clientY,lastX:e.clientX,lastY:e.clientY,dragged:false};
    if(detailPointer.select)sendDetailMouse(touchFilterCanvas,'mousedown',e,true);
  });
  touchFilterCanvas.addEventListener('pointermove',e=>{
    const pointer=detailPointer;
    if(pointer?.id!==e.pointerId)return;
    if(pointer.select){sendDetailMouse(window,'mousemove',e,true);return;}
    if(!pointer.dragged&&Math.hypot(e.clientX-pointer.startX,e.clientY-pointer.startY)<6)return;
    pointer.dragged=true;
    const dx=e.clientX-pointer.lastX,dy=e.clientY-pointer.lastY;
    pointer.lastX=e.clientX;pointer.lastY=e.clientY;
    touchFilterCanvas.parentElement.scrollLeft-=dx;
    if(!isPlaying){
      const rect=touchFilterCanvas.getBoundingClientRect();
      viewBeat=Math.max(0,viewBeat+dy*touchFilterCanvas.height/(rect.height*BEAT_HEIGHT));
      document.getElementById('current-beat-disp').textContent=viewBeat.toFixed(2);
    }
  });
  function finishTouchDetail(e){
    if(detailPointer?.id!==e.pointerId)return;
    const {select,dragged}=detailPointer;detailPointer=null;
    if(e.type==='pointercancel'){filterSelection=null;return;}
    if(select)sendDetailMouse(window,'mouseup',e,true);
    else if(!dragged)sendDetailMouse(touchFilterCanvas,'mousedown',e,false);
  }
  touchFilterCanvas.addEventListener('pointerup',finishTouchDetail);
  touchFilterCanvas.addEventListener('pointercancel',finishTouchDetail);
}
