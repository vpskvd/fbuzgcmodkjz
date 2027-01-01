let clip,video,editing=false,exporting=false,full=false,lo=0,hi=0,crop,aspect=0,idleTimer,backPage,backScroll;
let libraryView=null,leavingPlayer=false;
function leavePlayer(){
 if(!video||leavingPlayer||exporting)return;
 if(editing)return confirmBox('Close Editor?','Your selection and crop will be lost.','Continue',()=>leavePlayerNow());
 leavePlayerNow()
}
function leavePlayerNow(){
 if(!video||leavingPlayer)return;
 const root=document.documentElement;
 const back=()=>go(backPage,null,true);
 if(!motionTime('--page'))return back();
 leavingPlayer=true;
 transition?.skipTransition();root.classList.remove('clips-only');hideTip();closeChoices();dismiss();
 suspendPlayer();hideNativeStrip();
 // Resizing the host during a full-screen export aborts a view transition.
 // End the visual transition before asking Windows to restore the bounds.
 if(full||!document.startViewTransition){
  const exit=$('#work').animate([{opacity:1},{opacity:0}],{duration:motionTime('--open'),easing:'ease-in'});
  const finish=()=>{leavingPlayer=false;if(page==='watch')back()};
  exit.finished.then(finish,finish);return
 }
 root.classList.add('leaving-player');
 const current=transition=document.startViewTransition(back);
 current.ready.catch(()=>{});
 current.finished.finally(()=>{
  if(transition===current)transition=null;
  root.classList.remove('leaving-player');leavingPlayer=false
 })
}
function player(c,edit){
 if(!c||leavingPlayer||video)return;
 hideTip();
 if(page==='library'){
  const node=$('#view');
  libraryView={node,clips,stars,onlyStar,game,search,sort,scroll:node.querySelector('#results').scrollTop};
  const next=document.createElement('div');next.id='view';node.replaceWith(next)
 }
 observer.disconnect();backPage=page;backScroll=libraryView?.scroll??$('main').scrollTop;page='watch';clip=c;editing=false;nav();
 closeChoices();
 const title='<div class="grow film-title"><h2 class="trim" data-tip="'+esc(gameTitle(c.game))+'">'+esc(gameName(c.game))+'</h2><small class="trim" id="res"></small></div>';
 const speed=choice('',1,[.25,.5,.75,1,1.25,1.5,1.75,2].map(n=>[n,n+'×']),'Playback speed','rate');
 const ratio=choice('',0,[[0,'Free'],[16/9,'16:9'],[4/3,'4:3'],[9/16,'9:16'],[1,'1:1']],'Aspect ratio','ratio');
 const seconds=(id,label,min)=>'<label>'+label+'<span class="seconds"><input id="'+id+'" type="number" step=".01" min="'+min+'" aria-label="'+label+' in seconds"><span>s</span></span></label>';
 const cropMarks=['nw','ne','sw','se'].map(side=>'<i data-side="'+side+'"><svg aria-hidden="true" viewBox="0 0 22 22"><path d="M1 16V11A10 10 0 0 1 11 1H16"/></svg></i>').join('')+
  ['n','e','s','w'].map(side=>'<i class="edge-grip" data-side="'+side+'"></i>').join('');
 $('#view').classList.remove('library-view');
 $('#view').innerHTML=
  '<div class="movie-head split">'+title+'<div class="bar" id="movieActions"></div></div>'+
  '<div class="viewport"><div class="stage"><video playsinline preload="auto"></video><div id="crop" hidden tabindex="0" role="group" aria-label="Crop area. Arrow keys move, Shift plus arrow keys resize.">'+cropMarks+'</div><span class="trim-stamp" aria-hidden="true"></span><div id="playerError">Opening video…</div></div></div>'+
  '<div class="deck surface"><div class="playerbar">'+btn('play','','play','square bare primary','','aria-label="Play or pause"')+
  '<time id="elapsed">00:00</time><input type="range" min="0" max="1" step="0.001" value="0" id="seek" aria-label="Position"><time id="total">--:--</time>'+
  '<div class="ratio bar" hidden>'+ratio+'</div>'+
  ib('mute','sound','Mute or unmute')+'<input type="range" id="volume" min="0" max="1" step="0.01" aria-label="Volume">'+speed+ib('full','expand','Full screen')+'</div>'+
  '<div id="edit" hidden><div class="track"><div class="frames"><div id="band"></div></div><div id="head" hidden></div><button id="a" aria-label="Start of selection"></button><button id="b" aria-label="End of selection"></button></div>'+
  '<div class="rangeTime"><div class="bounds">'+seconds('from','Start',0)+seconds('to','End',.15)+'</div><span class="duration">Duration <time id="length" aria-label="Selection duration"></time></span>'+ib('resetEdit','undo','Reset trim and crop')+'</div></div>'+
  '<div class="row" id="task" hidden><progress class="grow" max="100"></progress><span id="pct"></span>'+btn('cancel','Cancel')+'</div></div>';
 const v=video=$('video');playAnchor=selectedAt=seekTarget=null;stripLayout.observe($('.track'));movieActions();refreshFull();
 v.volume=Math.min(1,Math.max(0,Number(localStorage.getItem('vol')??1)||0));v.muted=localStorage.getItem('mute')==='1';volumeUI();
 v.onvolumechange=()=>{if(video===v)volumeUI()};
 v.onloadedmetadata=()=>{
  if(video!==v)return;
  $('.viewport').style.setProperty('--aspect',v.videoWidth/v.videoHeight);
  $('#playerError').hidden=true;$('#total').textContent=time(Math.round(v.duration));$('#seek').max=v.duration;fillTrack('#seek');
  resolution();
  movieActions();if(edit)editMode(true);
 };
 v.onerror=()=>{if(v===video){$('#playerError').hidden=false;$('#playerError').textContent='Could not open MP4. Check the codec and file permissions.';movieActions()}};
 v.ontimeupdate=()=>{if(video===v&&v.paused&&!scrub)position()};
 // Consume a requested time once. Playback advancing after a completed seek
 // must never cause a second seek to the same point while the thumb is held.
 const seek=$('#seek');
 let queuedSeek=false,resumeSeek=false,heldKey=false;
 // A drag previews silent frames. Preserve the user's actual mute and
 // volume settings, and let the media element resume after the final seek.
 function finishSeek(resume){
  heldKey=false;
  if(video!==v||seekTarget===null)return;
  const target=seekTarget;
  seekTarget=null;queuedSeek=false;
  const restart=resume&&resumeSeek&&video===v&&target<v.duration;
  resumeSeek=false;
  if(Math.abs(v.currentTime-target)>.001)v.currentTime=target;
  if(restart)v.play().catch(()=>{})
 }
 v.cancelSeek=()=>finishSeek(false);
 function seekOnce(){
  if(!queuedSeek||seekTarget===null||v.seeking)return;
  queuedSeek=false;
  if(Math.abs(v.currentTime-seekTarget)>.001)v.currentTime=seekTarget
 }
 v.onseeked=()=>{
  if(video!==v)return;
  if(scrub)flushPreview(v);
  else seekOnce()
 };
 v.onpause=v.onplay=()=>{if(v===video){$('[data-do=play]').innerHTML=icon(v.paused?'play':'pause',true);showControls();tickPlayback(v)}};
 v.onclick=play;$('.stage').ondblclick=e=>{if(!e.target.closest('#crop')&&!exporting)send('full')};
 $('#volume').oninput=e=>{
  if(v.volume>0)audibleVolume=v.volume;
  v.volume=+e.target.value;v.muted=false;fillTrack('#volume')
 };
 seek.oninput=e=>{
  if(!v.readyState||video!==v)return;
  if(seekTarget===null){resumeSeek=!v.paused;v.pause()}
  seekTarget=+e.target.value;
  position(seekTarget);
  queuedSeek=true;seekOnce()
 };
 seek.onkeydown=e=>{
  if(['ArrowLeft','ArrowRight','ArrowUp','ArrowDown','Home','End','PageUp','PageDown'].includes(e.key))heldKey=true
 };
 seek.onchange=()=>{if(!heldKey)finishSeek(true)};
 seek.onkeyup=()=>{if(heldKey)finishSeek(true)};
 seek.onpointerup=seek.onpointercancel=seek.onlostpointercapture=seek.onblur=()=>finishSeek(true);
 $('#rate').onchange=e=>v.playbackRate=+e.target.value;
 $('#ratio').onchange=e=>setAspect(+e.target.value);
 for(const id of ['from','to'])$('#'+id).onchange=e=>trim(id==='from',e.target.valueAsNumber);
 for(const id of ['a','b'])$('#'+id).onkeydown=e=>{if(['ArrowLeft','ArrowRight','ArrowUp','ArrowDown'].includes(e.key)){e.preventDefault();e.stopPropagation();trim(id==='a',(id==='a'?lo:hi)+(e.key==='ArrowRight'||e.key==='ArrowUp'?.05:-.05))}};
 $('.track').onpointerdown=trackDrag;
 $('#crop').onpointerdown=cropDrag;$('#crop').onkeydown=moveCrop;
 previewSurface(v);
 v.src=c.url;
 if(!edit)v.play().catch(()=>{});
}
// A 1080p frame in the 800px player spans >2 source pixels per axis.
// Average exact pairs first; leave the fractional scale to the compositor.
// No edge enhancement, readback or filter changes during pause or scrub.
function previewLevels(v){
 let layers=[],callback=0,disabled=false;
 function reset(){
  if(callback)v.cancelVideoFrameCallback(callback);
  callback=0;
  for(const ctx of layers){ctx.canvas.remove();ctx.canvas.width=0}
  layers=[];v.classList.remove('sampled')
 }
 function draw(){
  if(video!==v||v.readyState<2||!layers.length)return;
  try{
   let src=v;
   for(const ctx of layers){
    ctx.drawImage(src,0,0,ctx.canvas.width,ctx.canvas.height);
    src=ctx.canvas
   }
   src.hidden=false
  }catch{disabled=true;reset()}
 }
 function next(){
  callback=0;draw();
  if(layers.length&&video===v)callback=v.requestVideoFrameCallback(next)
 }
 function fit(width,height){
  if(disabled||!v.requestVideoFrameCallback)return;
  const sizes=[];
  let w=v.videoWidth,h=v.videoHeight;
  // At 125% DPI, a 1080p window is 980px wide and the editor is 882px.
  // Allow the small rounding margin to keep the same 960px layer in both.
  while(w>=1.95*width&&h>=1.95*height&&sizes.length<3&&width>=2&&height>=2){
   w=Math.ceil(w/2);h=Math.ceil(h/2);sizes.push([w,h])
  }
  if(sizes.length===layers.length&&sizes.every(([x,y],i)=>layers[i].canvas.width===x&&layers[i].canvas.height===y))return;
  reset();
  if(!sizes.length)return;
  for(const [x,y] of sizes){
   const canvas=document.createElement('canvas');
   canvas.width=x;canvas.height=y;
   const ctx=canvas.getContext('2d',{alpha:false});
   if(!ctx){disabled=true;reset();return}
   ctx.imageSmoothingEnabled=true;ctx.imageSmoothingQuality='low'; // bilinear at 2x2 centres
   canvas.addEventListener('contextlost',()=>{if(layers.includes(ctx)){disabled=true;reset()}});
   layers.push(ctx)
  }
  const last=layers.at(-1).canvas;
  last.hidden=true;last.className='preview';last.setAttribute('aria-hidden','true');
  v.after(last);v.classList.add('sampled');next()
 }
 v.addEventListener('loadeddata',draw);v.addEventListener('seeked',draw);
 return {fit,dispose(){
  reset();v.removeEventListener('loadeddata',draw);v.removeEventListener('seeked',draw)
 }}
}
let releasePreview;
function previewSurface(v){
 const stage=$('.stage'),viewport=$('.viewport'),levels=previewLevels(v);
 function fit(){
  if(video!==v||!v.videoWidth)return;
  const rect=viewport.getBoundingClientRect(),dpr=devicePixelRatio;
  const factor=Math.min(rect.width*dpr/v.videoWidth,rect.height*dpr/v.videoHeight);
  if(factor<=0)return;
  const w=Math.max(1,Math.round(v.videoWidth*factor)),h=Math.max(1,Math.round(v.videoHeight*factor));
  // Snap the origin as well as both dimensions to physical pixels.
  const align=(start,size,n)=>(Math.round((start+size/2)*dpr-n/2)/dpr-start)+'px';
  Object.assign(stage.style,{placeSelf:'start',left:align(rect.left,rect.width,w),top:align(rect.top,rect.height,h),width:w/dpr+'px',height:h/dpr+'px'});
  levels.fit(w,h);
 }
 // Layout changes during fullscreen and edit transitions can trigger a
 // second resize in the same frame. Coalesce before writing stage bounds.
 let fitFrame=0;
 const observer=new ResizeObserver(()=>{
  cancelAnimationFrame(fitFrame);
  if($('.deck')?.swapMotion?.playState==='running'){fit();return}
  fitFrame=requestAnimationFrame(fit)
 });
 observer.observe(viewport);
 v.addEventListener('loadedmetadata',fit);
 v.fitStage=fit;
 let box;
 function inspect(e){
  const w=v.videoWidth/devicePixelRatio,h=v.videoHeight/devicePixelRatio;
  const offset=(p,size,source)=>Math.round(clamp(p*source/size-size/2,0,Math.max(0,source-size))*devicePixelRatio)/devicePixelRatio;
  Object.assign(v.style,{width:w+'px',height:h+'px',left:-offset(e.clientX-box.x,box.width,w)+'px',top:-offset(e.clientY-box.y,box.height,h)+'px'})
 }
 function normal(){
  if(!box)return;
  box=null;stage.classList.remove('inspect');v.removeAttribute('style')
 }
 stage.addEventListener('pointerdown',e=>{
  if(e.button!==2||exporting||scrub||v.readyState<2||v.videoWidth<=stage.clientWidth*devicePixelRatio)return;
  e.preventDefault();e.stopPropagation();stage.setPointerCapture(e.pointerId);
  box=stage.getBoundingClientRect();stage.classList.add('inspect');inspect(e)
 },true);
 stage.onpointermove=e=>{if(box)inspect(e)};
 stage.onpointerup=stage.onpointercancel=stage.onlostpointercapture=normal;
 stage.oncontextmenu=e=>e.preventDefault();
 window.addEventListener('blur',normal);window.addEventListener('resize',normal);
 releasePreview=()=>{normal();levels.dispose();cancelAnimationFrame(fitFrame);observer.disconnect();v.removeEventListener('loadedmetadata',fit);window.removeEventListener('blur',normal);window.removeEventListener('resize',normal)}
}
function movieActions(){
 if(!clip)return;
 const id=clip.id;
 $('#movieActions').innerHTML=exporting?'<small>Exporting MP4</small>':editing?
 btn('endEdit','Cancel','','bare')+btn('export','Save','','save-copy','Save an edited copy'):
 ib('star:'+id,'star','Favorite',stars.includes(id)?'accent':'')+ib('reveal:'+id,'folder','Show in folder')+ib('delete:'+id,'bin','Move to bin')+btn('beginEdit','Edit','','', 'Trim and crop video',video.duration>=.15&&!video.error?'':'disabled');
}
function fillTrack(id){
 const input=$(id);
 const percent=100*(input.value-input.min)/Math.max(.001,input.max-input.min);
 input.style.setProperty('--fill',Math.min(100,Math.max(0,percent))+'%')
}
function toggleMute(){
 if(!video)return;
 // A zero gain slider and the media mute flag sound identical to the user.
 if(video.volume===0){
  const last=audibleVolume;
  video.volume=last>0&&last<=1?last:.5;
  video.muted=false
 }else video.muted=!video.muted
}
let audibleVolume=Number(localStorage.getItem('audibleVolume')),volumeTimer;
function volumeUI(){
 if(!video)return;
 const {volume,muted}=video;
 if(volume>0)audibleVolume=volume;
 clearTimeout(volumeTimer);
 volumeTimer=setTimeout(()=>{
  if(audibleVolume>0)localStorage.setItem('audibleVolume',audibleVolume);
  localStorage.setItem('vol',volume);localStorage.setItem('mute',muted?1:0)
 },100);
 const gain=$('#volume'),mute=$('[data-do=mute]'),glyph=muted||!volume?'mute':'sound';
 if(+gain.value!==(muted?0:volume))gain.value=muted?0:volume;
 fillTrack('#volume');
 if(mute.dataset.glyph!==glyph){mute.dataset.glyph=glyph;mute.innerHTML=icon(glyph)}
}
let playbackFrame=0,selectedAt=null,seekTarget=null,playAnchor=null;
function tickPlayback(v){
 cancelAnimationFrame(playbackFrame);
 if(video!==v||v.paused||scrub)return;
 if(v.seeking||seekTarget!==null){playbackFrame=requestAnimationFrame(()=>tickPlayback(v));return}
 if(editing&&v.currentTime>=hi){
  v.pause();v.currentTime=hi;position(hi);return
 }
 position();playbackFrame=requestAnimationFrame(()=>tickPlayback(v))
}
function resolution(){
 if(!video||!video.videoWidth)return;
 const dims=editing&&crop?evenCrop():{width:video.videoWidth,height:video.videoHeight};
 $('#res').textContent=dims.width+' × '+dims.height+(editing?'':'  ·  '+size(clip.bytes))
}
function position(at=seekTarget??selectedAt??video.currentTime){
 const label=time(!editing&&at>=video.duration?Math.round(at):at,editing);
 if($('#elapsed').textContent!==label)$('#elapsed').textContent=label;
 if(editing){
  const marker=$('#head');
  if(!scrub&&playAnchor!==null)marker.hidden=at<=lo||at>=hi;
  if(!marker.hidden&&!scrub?.native)marker.style.transform='translate3d('+(stripWidth*at/video.duration-1)+'px,0,0)';
  syncNativeStrip()
 }
 else{if(seekTarget===null)$('#seek').value=at;fillTrack('#seek')}
}
function play(){
 if(!video||video.error||exporting||scrub||seekTarget!==null)return;
 if(video.paused){
  if(!editing)selectedAt=null;
  if(editing){
   const at=selectedAt??video.currentTime;
   const restart=playAnchor!==null&&playAnchor>=lo&&playAnchor<hi-.01?playAnchor:lo;
   const start=at<lo||at>=hi-.001||video.ended?restart:at;
   selectedAt=null;
   if(Math.abs(video.currentTime-start)>.0001)video.currentTime=start
  }
  const current=video;
  current.play().catch(error=>{
   if(current===video&&error.name!=='AbortError')toast('Video unavailable.',true)
  })
 }else video.pause()
}
function suspendPlayer(){
 if(!video)return;
 video.cancelSeek();
 if(scrub)scrub.resume=false;
 video.pause()
}
function closePlayer(){
 hideNativeStrip();stripReady=false;
 stopScrub();releasePreview?.();releasePreview=null;stripLayout.disconnect();selectedAt=seekTarget=null;cancelAnimationFrame(playbackFrame);
 if(full)send('exitFull');full=false;
 if(video){const old=video;video=null;old.pause();old.removeAttribute('src');old.load()}
 clip=null;editing=false;clearTimeout(idleTimer);document.body.classList.remove('idle','full','watching')
}
function controlHeight(){
 const deck=$('.deck'),height=deck.getBoundingClientRect().height;
 deck.swapMotion?.cancel();
 return height
}
function revealControls(before){
 const duration=motionTime('--open');
 if(!duration)return;
 const deck=$('.deck'),height=deck.getBoundingClientRect().height;
 // Change the available viewport, never stretch a screenshot of the video.
 // The DOM timeline tracks the deck until its sibling HWND can sit still.
 const keyframes=full?[{opacity:0},{opacity:1}]:
  [{height:before+'px',opacity:.25,overflow:'clip'},{height:height+'px',opacity:1,overflow:'clip'}];
 const motion=deck.swapMotion=deck.animate(keyframes,{duration,easing:'cubic-bezier(.22,.62,.25,1)'});
 video?.fitStage?.();
 motion.onfinish=()=>{
  if(deck.isConnected&&deck.swapMotion===motion){video?.fitStage?.();scheduleStrip()}
 };
 for(const node of $$('#movieActions,#crop:not([hidden])')){
  node.swapMotion?.cancel();
  node.swapMotion=node.animate([{opacity:0},{opacity:1}],{duration,easing:'ease-out'})
 }
}
function editMode(on){
 if(!video||leavingPlayer||exporting)return;
 hideNativeStrip();stripReady=false;
 if(on&&(!video.duration||video.duration<.15))return;
 const before=controlHeight();
 video.cancelSeek();stopScrub();playAnchor=selectedAt=seekTarget=null;video.pause();editing=on;$('#edit').hidden=$('#crop').hidden=!editing;
 $('.deck').classList.toggle('cutting',on);
 $('.ratio').hidden=!on;
 $('#seek').hidden=on;showControls();refreshFull();
 $('#total').textContent=time(on?video.duration:Math.round(video.duration),on);
 if(on){resetEdit();buildStrip()}else{resolution()}
 movieActions();position();revealControls(before)
}
// Windows owns the active timeline. Keep a DOM fallback for loading, popups
// and unavailable native surfaces, with the same selection and time model.
let stripEpoch=0,stripSerial=0,nativeShown=false,stripJob=0,stripKey='',stripReady=false,lastSync='';
function hideNativeStrip(){
 cancelAnimationFrame(stripJob);stripJob=0;
 if(nativeShown)send('trimHide');
 nativeShown=false;stripKey='';lastSync='';
}
function stripState(){
 return {epoch:stripEpoch,serial:stripSerial,lo:lo/video.duration,hi:hi/video.duration,
  head:$('#head').hidden?-1:clamp((selectedAt??video.currentTime)/video.duration,0,1)}
}
function syncNativeStrip(){
 if(!nativeShown||scrub||!editing||!video?.duration)return;
 const s=stripState();
 const pixel=s.head<0?-1:Math.round(s.head*stripWidth*devicePixelRatio*2);
 const sig=[s.epoch,s.serial,s.lo,s.hi,pixel].join('|');
 if(sig===lastSync)return;
 lastSync=sig;send('trimSync',s)
}
function scheduleStrip(){
 if(!editing||exporting||!video||!stripReady){hideNativeStrip();return}
 if(stripJob)return;
 stripJob=requestAnimationFrame(()=>{
  stripJob=0;
  if(leavingPlayer||!editing||exporting||!video?.duration||!stripReady||$('.deck').swapMotion?.playState==='running'||$('dialog[open],#choices:not([hidden]),#pop:not([hidden])')){hideNativeStrip();return}
  const area=$('.frames').getBoundingClientRect(),scale=devicePixelRatio,css=getComputedStyle(document.documentElement);
  const x=Math.round(area.left*scale),y=Math.round(area.top*scale),width=Math.round(area.right*scale)-x,height=Math.round(area.bottom*scale)-y;
  const [surface,accent,hot,ink,track]=['--surface','--accent','--accent-hover','--ink','--track'].map(k=>css.getPropertyValue(k).trim());
  const key=[x,y,width,height,scale,surface].join(',');
  if(nativeShown&&stripKey===key)return;
  if(!width||!height)return;
  if(scrub)return;
  measureStrip();drawBounds();
  stripKey=key;stripSerial=0;stripEpoch++;nativeShown=true;
  send('trimShow',{...stripState(),x,y,width,height,scale,surface,accent,hot,ink,track,minimum:.15/video.duration,id:clip.id})
 })
}
const stripObserver=new MutationObserver(()=>{if(editing)scheduleStrip()});
for(const el of [$('dialog'),$('#choices'),$('#pop'),document.documentElement])
 stripObserver.observe(el,{attributes:true,attributeFilter:['open','hidden','data-tone']});
function nativeDrag(d){
 if(!video||!editing||exporting||d.epoch!==stripEpoch||(!nativeShown&&!scrub?.native))return;
 const v=video;
 if(d.phase==='begin'){
  if(scrub)return;
  stripSerial=d.serial;
  const id=d.id==='seek'?'':d.id;
  const bar=$('.track');
  scrub={native:true,id,bar,original:selectedAt??v.currentTime,resume:!v.paused,selected:!$('#head').hidden,frame:0,timer:0,pending:null};
  cancelAnimationFrame(playbackFrame);
  v.pause();
  bar.dataset.drag=d.id
 }
 const state=scrub;
 if(!state?.native||stripSerial!==d.serial)return;
 const at=d.at*v.duration;
 if(state.id){
  setBoundary(state.id==='a',at);
  $('#head').hidden=true;
  if(d.phase==='end')drawBounds();
  rangeLabels(at)
 }
 else{$('#head').hidden=false;position(at)}
 $('.trim-stamp').textContent=time(at,true);
 if(d.phase!=='end'){state.pending=at;flushPreview(v);return}
 finishTrack(state,v,at);
 scheduleStrip();syncNativeStrip()
}
function finishTrack(state,v,target){
 const {id,selected,resume,original}=state;
 const at=clamp(id?original:target,lo,hi);
 stopScrub();
 if(id)rangeLabels(at);
 if(!id)playAnchor=at;
 else if(playAnchor!==null)playAnchor=clamp(playAnchor,lo,hi);
 selectedAt=at;
 if(Math.abs(v.currentTime-at)>.0001)v.currentTime=at;
 if(id)$('#head').hidden=!selected||at<=lo||at>=hi;
 position(at);showControls();
 if(resume&&at<hi)play()
}
function buildStrip(){stripReady=true;scheduleStrip()}
function resetEdit(){playAnchor=selectedAt=null;lo=0;hi=video.duration;$('#ratio').value=0;syncChoice($('#ratio'));setAspect(0);rangeUI()}
let stripWidth=0,stripGrip=0;
const stripLayout=new ResizeObserver(()=>requestAnimationFrame(()=>{
 if(!editing||!video?.duration||scrub)return;
 measureStrip();drawBounds();position();scheduleStrip()
}));
function measureStrip(){
 const rect=$('.track').getBoundingClientRect();
 stripWidth=rect.width;stripGrip=rect.left-$('.frames').getBoundingClientRect().left;
 return rect
}
function drawBounds(){
 if(!stripWidth)return;
 const x=lo*stripWidth/video.duration,y=hi*stripWidth/video.duration,w=stripWidth+2*stripGrip;
 $('#a').style.transform='translate3d('+x+'px,0,0)';
 $('#b').style.transform='translate3d('+y+'px,0,0)';
 $('#band').style.transform='translate3d('+(x+stripGrip)+'px,0,0) scaleX('+((y-x)/w)+')';


}
function rangeUI(at=video.currentTime,hide=true){
 if(hide)$('#head').hidden=true;
 drawBounds();rangeLabels(at)
}
function rangeLabels(at){
 if(!scrub||scrub.id==='a')$('#from').value=lo.toFixed(2);
 if(!scrub||scrub.id==='b')$('#to').value=hi.toFixed(2);
 $('#length').textContent=time(hi-lo,true);position(at)
}
const clamp=(v,l,h)=>Math.max(l,Math.min(v,h));
function setBoundary(left,t){
 if(left)lo=clamp(t,0,hi-.15);
 else hi=clamp(t,lo+.15,video.duration)
}
function trim(left,t){
 if(!Number.isFinite(t)){rangeUI();return}
 video.pause();setBoundary(left,t);
 const at=clamp(selectedAt??video.currentTime,lo,hi);
 if(playAnchor!==null)playAnchor=clamp(playAnchor,lo,hi);
 if(selectedAt!==null)selectedAt=at;
 if(at!==video.currentTime)video.currentTime=at;
 rangeUI(at,at<=lo||at>=hi)
}
// Update the composited strip from pointer events. Seek only once per
// display frame and keep at most one outstanding preview decode.
let scrub=null;
function flushPreview(v){
 const state=scrub;
 if(!state||state.timer||state.pending===null||v.seeking)return;
 const at=state.pending;state.pending=null;
 if(Math.abs(at-v.currentTime)>.001)v.currentTime=at
}
// Queue media work after the visual frame. Never put a seek or a canvas
// draw on the input path. Reuse an outstanding task with the latest time.
function queueReadout(state,v){
 if(state.frame)return;
 state.frame=requestAnimationFrame(()=>{
  state.frame=0;
  if(scrub!==state||video!==v)return;
  const at=state.at;
  if(state.id)rangeLabels(at);
  else position(at);
  state.stamp.textContent=time(at,true);
  state.pending=at;
  if(!state.timer&&!v.seeking)state.timer=setTimeout(()=>{
   state.timer=0;
   if(state===scrub&&video===v)flushPreview(v)
  },0)
 })
}
function stopScrub(){
 if(!scrub)return;
 const {bar,frame,timer}=scrub;scrub=null;
 cancelAnimationFrame(frame);clearTimeout(timer);
 bar.onpointerrawupdate=bar.onpointermove=bar.onpointerup=bar.onpointercancel=bar.onlostpointercapture=null;
 delete bar.dataset.drag;
}
function trackDrag(e){
 if(!e.isPrimary||e.button!==0||!video.duration||exporting||scrub)return;
 if(nativeShown)hideNativeStrip();
 const v=video,resume=!v.paused;
 cancelAnimationFrame(playbackFrame);
 const bar=$('.track'),box=measureStrip(),head=$('#head'),stamp=$('.trim-stamp');
 const timeAt=x=>clamp((x-box.left)/box.width,0,1)*v.duration;
 const t0=timeAt(e.clientX);
 const id=['a','b'].includes(e.target.id)?(Math.abs(t0-lo)<Math.abs(t0-hi)?'a':'b'):'';
 const initial=id==='a'?lo:hi,original=selectedAt??v.currentTime,selected=!head.hidden;
 const state=scrub={bar,id,stamp,frame:0,timer:0,original,selected,resume,pending:null,x:null,at:0};
 // Cache the moving layers. The opposite grip is stationary.
 const grip=id&&$('#'+id).style,band=$('#band').style;
 const width=stripWidth+2*stripGrip,unit=stripWidth/v.duration;
 const fixed=(id==='a'?hi:lo)*unit;
 if(id)head.hidden=true;
 const raw=window.isSecureContext&&'onpointerrawupdate' in window;
 v.pause();
 bar.setPointerCapture(e.pointerId);
 bar.dataset.drag=id||'seek';
 function render(px){
  if(!id){head.style.transform='translate3d('+(px-1)+'px,0,0)';return}
  const left=id==='a'?px:fixed;
  grip.transform='translate3d('+px+'px,0,0)';

  band.transform='translate3d('+(left+stripGrip)+'px,0,0) scaleX('+(Math.abs(fixed-px)/width)+')'
 }
 function paint(x){
  if(state.x===x)return;
  state.x=x;
  if(id)setBoundary(id==='a',initial+(x-e.clientX)*v.duration/box.width);
  const at=id==='a'?lo:id==='b'?hi:clamp(timeAt(x),lo,hi);
  state.at=at;
  if(!id)head.hidden=Math.min(at-lo,hi-at)*unit<=1;
  render(at*unit);
  queueReadout(state,v)
 }
 // Some hosts expose raw updates but dispatch only ordinary pointer moves.
 let lastRaw=-1;
 if(raw)bar.onpointerrawupdate=p=>{
  if(p.pointerId!==e.pointerId)return;
  lastRaw=p.timeStamp;paint(p.clientX)
 };
 bar.onpointermove=p=>{
  if(p.pointerId===e.pointerId&&p.timeStamp>lastRaw)paint(p.clientX)
 };
 bar.onpointerup=bar.onpointercancel=bar.onlostpointercapture=p=>{
  if(p.pointerId!==e.pointerId||scrub!==state)return;
  if(p.type==='pointerup')paint(p.clientX);
  finishTrack(state,v,timeAt(state.x));scheduleStrip()
 };
 paint(e.clientX)
}
function setAspect(r){
 aspect=r;let w=video.videoWidth,h=video.videoHeight;
 if(r){w=Math.min(w,h*r);h=w/r}
 crop={x:(video.videoWidth-w)/2,y:(video.videoHeight-h)/2,width:w,height:h};layoutCrop()
}
function scaleVideo(){return Math.min(video.clientWidth/video.videoWidth,video.clientHeight/video.videoHeight)}
function evenCrop(){
 const even=n=>Math.floor(n/2)*2;
 return {x:even(crop.x),y:even(crop.y),width:even(crop.width),height:even(crop.height)}
}
function layoutCrop(){
 if(!video||!editing)return;
 const pct=(n,total)=>100*n/total+'%';
 const W=video.videoWidth,H=video.videoHeight;
 $('#crop').classList.toggle('full-frame',crop.width===W&&crop.height===H);
 Object.assign($('#crop').style,{left:pct(crop.x,W),top:pct(crop.y,H),width:pct(crop.width,W),height:pct(crop.height,H)});
 resolution();
}
function adjust(b,side,dx,dy){
 const W=video.videoWidth,H=video.videoHeight;
 if(!side)crop={...b,x:clamp(b.x+dx,0,W-b.width),y:clamp(b.y+dy,0,H-b.height)};
 else if(side.length===1){
  // Move only the selected edge. In locked mode preserve the centre
  // on the other axis, with the opposite edge fixed in source pixels.
  const horizontal=side==='w'||side==='e',reverse=side==='w'||side==='n';
  const origin=horizontal?b.x:b.y,length=horizontal?b.width:b.height;
  const fixed=reverse?origin+length:origin;
  const center=horizontal?b.y+b.height/2:b.x+b.width/2;
  const ratio=aspect?(horizontal?aspect:1/aspect):0;
  let max=reverse?fixed:(horizontal?W:H)-fixed;
  if(ratio)max=Math.min(max,2*Math.min(center,(horizontal?H:W)-center)*ratio);
  const min=Math.max(16,Math.ceil(40/scaleVideo()))*Math.max(1,ratio);
  const size=clamp(length+(reverse?-1:1)*(horizontal?dx:dy),Math.min(min,max),max);
  const start=reverse?fixed-size:fixed;
  if(horizontal)crop={x:start,width:size,y:ratio?center-size/ratio/2:b.y,height:ratio?size/ratio:b.height};
  else crop={y:start,height:size,x:ratio?center-size/ratio/2:b.x,width:ratio?size/ratio:b.width}
 }
 else{
  const west=side.includes('w'),north=side.includes('n'),x=b.x+(west?b.width:0),y=b.y+(north?b.height:0);
  let mx=west?x:W-x,my=north?y:H-y;
  const min=Math.max(16,Math.ceil(40/scaleVideo()));
  let w=clamp(b.width+dx*(west?-1:1),Math.min(min,mx),mx),h=clamp(b.height+dy*(north?-1:1),Math.min(min,my),my);
  if(aspect){
   const upper=Math.min(mx,my*aspect);
   w=clamp(Math.abs(dx)>=Math.abs(dy)?w:h*aspect,Math.min(upper,Math.max(min,min*aspect)),upper);
   h=w/aspect
  }
  crop={x:west?x-w:x,y:north?y-h:y,width:w,height:h}
 }
 layoutCrop()
}
function cropDrag(e){
 if(e.button!==0||!e.isPrimary||!editing||exporting)return;
 const box=$('#crop'),s=scaleVideo(),b={...crop};box.setPointerCapture(e.pointerId);box.classList.add('moving');
 const side=e.target.dataset.side;
 box.onpointermove=p=>{if(p.pointerId===e.pointerId)adjust(b,side,(p.clientX-e.clientX)/s,(p.clientY-e.clientY)/s)};
 box.onlostpointercapture=()=>{box.onpointermove=null;box.classList.remove('moving')}
}
function moveCrop(e){
 const vec={ArrowUp:[0,-2],ArrowDown:[0,2],ArrowRight:[2,0],ArrowLeft:[-2,0]}[e.key];if(!vec)return;
 e.preventDefault();e.stopPropagation();adjust(crop,e.shiftKey?'se':'',...vec)
}
function progress(val){
 if(!clip||leavingPlayer)return;const changed=exporting!==(val!==null);exporting=val!==null;showControls();
 if(!changed){$('#pct').textContent=Math.round(val)+'%';$('progress').value=val;return}
 const before=controlHeight();
 if(exporting){hideNativeStrip()}
 $('.ratio').hidden=exporting||!editing;
 $('.playerbar').hidden=exporting;$('#task').hidden=!exporting;$('#edit').hidden=exporting||!editing;
 $('#crop').hidden=exporting||!editing;video?.fitStage?.();
 if(!exporting&&editing)buildStrip();
 $('#pct').textContent=Math.round(val)+'%';$('progress').value=val;
 $('[data-do=return]').disabled=exporting;movieActions();layoutCrop();revealControls(before);
}
function refreshStrip(){
 if(!video||!editing||exporting)return;
 if(!stripReady)buildStrip();
 else scheduleStrip()
}
function refreshFull(){
 video?.fitStage?.();
 const b=$('.playerbar [data-do=full]');if(!b)return;
 b.innerHTML=icon(full?'restore':'expand');
 b.dataset.tip=full?'Exit full screen · Esc':'Full screen · F';
 b.setAttribute('aria-label',b.dataset.tip);b.setAttribute('aria-pressed',String(full))
}
function showControls(){
 clearTimeout(idleTimer);document.body.classList.remove('idle');
 if(!video||!full||editing||exporting)return;
 idleTimer=setTimeout(()=>{
  if(!video||!full||editing||exporting)return;
  if(activeChoice||scrub||$('dialog').open||$('.deck :active')){showControls();return}
  document.body.classList.add('idle')
 },2000)
}
for(const type of ['pointermove','pointerdown','pointerup','keydown','focusout']){
 document.addEventListener(type,()=>{if(video&&full&&!editing&&!scrub)showControls()},true)
}
// Capture before input and list handlers. A repeated key must not also leave the editor.
window.addEventListener('keydown',e=>{
 if(e.key!=='Escape'||!video||$('dialog').open)return;
 if(e.repeat){e.preventDefault();e.stopImmediatePropagation();return}
 if(full){
  e.preventDefault();e.stopImmediatePropagation();closeChoices();send('exitFull')
 }
},true);
let resizeTimer;
window.addEventListener('resize',()=>{
 hideNativeStrip();scheduleStrip();layoutCrop();
 clearTimeout(resizeTimer);
 if(editing)resizeTimer=setTimeout(refreshStrip,140)
});
function playerKey(e){
 if(!video||exporting)return;
 if(e.key==='Escape'){if(full)send('exitFull');else if(editing)editMode(false);else leavePlayer();return}
 if(e.ctrlKey||e.altKey||e.metaKey||scrub)return;
 if(e.target.id==='seek'&&e.code==='Space'){e.preventDefault();play();return}
 if(e.target.matches('input,select')||e.target.matches('button')&&e.code==='Space')return;
 switch(e.code){
  case 'Space':case 'KeyK':play();break;
  case 'KeyM':toggleMute();break;
  case 'KeyF':send('full');break;
  case 'ArrowLeft':case 'ArrowRight':
   if(video.duration&&!scrub){
    const t=clamp(video.currentTime+(e.code==='ArrowLeft'?-1:1)*(e.shiftKey?.1:5),editing?lo:0,editing?hi:video.duration);
    selectedAt=editing&&video.paused?t:null;if(editing)playAnchor=t;
    video.currentTime=t;position(t)
   }
   break;
  default:return
 }
 e.preventDefault();showControls()
}
