const assert=require('node:assert/strict');
const {chromium}=require('./browser-runtime.cjs');
(async()=>{
 const browser=await chromium.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true,args:['--enable-unsafe-swiftshader']});
 try{
  const page=await browser.newPage({viewport:{width:1440,height:900}}),errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.goto('http://127.0.0.1:8787/editor/');
  await page.waitForFunction(()=>typeof importChartText==='function'&&typeof exportChart==='function');
  const result=await page.evaluate(()=>{
   const src='TITLE: Web Offset Test\nBPM: 120\nCHART_OFFSET: 2.000\nLANES: 4\nDIFFICULTY: Easy\nLEVEL: 3\nCHANGE: 0, LANE_VIS, 0;25;50;100,2\n1,1';
   importChartText(src,'chart.2d');switchDifficulty('Easy',false);
   const offset=document.getElementById('meta-chart-offset').value;
   const at2=laneTransparencyAtBeat(2);
   let saved=null;
   window.chrome.webview.postMessage=message=>{const data=JSON.parse(message);if(data.type==='save-chart')saved=data.text;};
   exportChart();
   return {offset,at2,saved,types:changeEvents.map(e=>e.type),title:document.getElementById('meta-title').value};
  });
  assert.equal(result.offset,'2000');
  assert.deepEqual(result.at2,[0,.25,.5,1]);
  assert.ok(result.saved.includes('CHART_OFFSET: 2.000'));
  assert.ok(result.saved.includes('LANE_VIS, 0;25;50;100,2'));
  assert.deepEqual(errors,[]);
  await page.goto('http://127.0.0.1:8787/play/');
  const alphas=await page.evaluate(async()=>{
   const {GPU}=await import('./gpu.mjs');
   const {parseChart,Session,Profile}=await import('./core.mjs');
   const canvas=document.createElement('canvas');canvas.style='width:960px;height:540px';document.body.append(canvas);
   const gpu=new GPU(canvas);await gpu.load();const chart=parseChart('TITLE: Opacity test\nBPM: 120\nLANES: 4\nDIFFICULTY: EASY\nCHANGE: 0,LANE_VIS,0;25;50;100,2\n1,1'),diff=chart.difficulties[0];
   const session=new Session(diff),settings=new Profile({getItem:()=>null,setItem:()=>{}}).data.settings;
   const alphas=[],original=gpu.quad.bind(gpu);
   gpu.quad=(...args)=>{if(args[3]===-12&&args[4]===52&&args[5]===.004)alphas.push(args[7]);return original(...args);};
   gpu.draw({chart,diff,session,seconds:1,settings,held:new Set()});
   const delayed=parseChart('BPM: 120\nCHART_OFFSET: 2\nDIFFICULTY: EASY\n0,1'),d=delayed.difficulties[0],ses=new Session(d);
   let sprites=0;gpu.sprite=()=>{sprites++};
   gpu.draw({chart:delayed,diff:d,session:ses,seconds:-2,settings,held:new Set()});const before=sprites;
   gpu.draw({chart:delayed,diff:d,session:ses,seconds:-1,settings,held:new Set()});const after=sprites;
   canvas.remove();return {alphas:alphas.slice(0,4),before,after};
  });
  assert.deepEqual(alphas.alphas,[1,.75,.5,0]);
  assert.equal(alphas.before,0);
  assert.ok(alphas.after>0);
  assert.deepEqual(errors,[]);
  console.log('PASS Web editor import/export and game lane-opacity rendering, no page errors');
 }finally{await browser.close();}
})().catch(e=>{console.error(e);process.exit(1)});
