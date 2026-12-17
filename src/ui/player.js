let clip,video,editing=false,exporting=false,full=false,lo=0,hi=0,crop,aspect=0,idleTimer,backPage,backScroll;
function player(c,edit){
 backPage=page;backScroll=($('#results')||$('main')).scrollTop;page='watch';clip=c;editing=false;nav();
 closeChoices();
 const title='<div class="grow film-title"><h2 class="trim" data-tip="'+esc(gameTitle(c.game))+'">'+esc(gameName(c.game))+'</h2><small class="trim" id="res"></small></div>';
 const speed=choice('',1,[.25,.5,.75,1,1.25,1.5,1.75,2].map(n=>[n,n+'×']),'Playback speed','rate');
 const ratio=choice('',0,[[0,'Free'],[16/9,'16:9'],[4/3,'4:3'],[9/16,'9:16'],[1,'1:1']],'Aspect ratio','ratio');
 const seconds=(id,label,min)=>'<label>'+label+'<span class="seconds"><input id="'+id+'" type="number" step=".01" min="'+min+'" aria-label="'+label+' in seconds"><span>s</span></span></label>';
 const cropMarks=['nw','ne','sw','se'].map(side=>'<i data-side="'+side+'"><svg aria-hidden="true" viewBox="0 0 22 22"><path d="M1 16V11A10 10 0 0 1 11 1H16"/></svg></i>').join('');
 $('#view').classList.remove('library-view');
 $('#view').innerHTML=
  '<div class="movie-head split">'+title+'<div class="bar" id="movieActions"></div></div>'+
  '<div class="viewport"><div class="stage"><video playsinline preload="auto"></video><div id="crop" hidden tabindex="0" role="group" aria-label="Crop area. Arrow keys move, Shift plus arrow keys resize.">'+cropMarks+'</div><span class="trim-stamp" aria-hidden="true"></span><div id="playerError">Opening video…</div></div></div>'+
  '<div class="deck surface"><div class="playerbar">'+ib('play','play','Play or pause','primary')+
  '<time id="elapsed">00:00</time><input type="range" min="0" max="1" step="0.001" value="0" id="seek" aria-label="Position"><time id="total">--:--</time>'+
  '<div class="ratio bar" hidden>'+ratio+'</div>'+
  ib('mute','sound','Mute or unmute')+'<input type="range" id="volume" min="0" max="1" step="0.01" aria-label="Volume">'+speed+ib('full','expand','Full screen')+'</div>'+
  '<div id="edit" hidden><div class="track"><div class="frames"><canvas aria-hidden="true"></canvas><div class="film-mask"></div><div class="film-mask end"></div><div id="band"></div></div><div id="head" hidden></div><button id="a" aria-label="Start of selection"></button><button id="b" aria-label="End of selection"></button></div>'+
  '<div class="rangeTime"><div class="bounds">'+seconds('from','Start',0)+seconds('to','End',.15)+'</div><span class="duration">Duration <time id="length" aria-label="Selection duration"></time></span>'+ib('resetEdit','undo','Reset trim and crop')+'</div></div>'+
  '<div class="row" id="task" hidden><progress class="grow" max="100"></progress><span id="pct"></span>'+btn('cancel','Cancel')+'</div></div>';
 const v=video=$('video');playAnchor=selectedAt=seekTarget=null;stripLayout.observe($('.track'));movieActions();refreshFull();
 v.volume=Math.min(1,Math.max(0,Number(localStorage.getItem('vol')??1)||0));v.muted=localStorage.getItem('mute')==='1';volumeUI();
 v.onvolumechange=()=>{if(video===v)volumeUI()};
 v.onloadedmetadata=()=>{
  if(video!==v)return;
  $('.viewport').style.setProperty('--aspect',v.videoWidth/v.videoHeight);
  $('#playerError').hidden=true;$('#total').textContent=time(v.duration);$('#seek').max=v.duration;fillTrack('#seek');
  resolution();
  movieActions();if(edit)editMode(true);
 };
 v.onerror=()=>{if(v===video){$('#playerError').hidden=false;$('#playerError').textContent='Could not open MP4. Check the codec and file permissions.';movieActions()}};
 v.ontimeupdate=()=>{if(video===v&&v.paused&&!scrub)position()};
 // Consume a requested time once. Playback advancing after a completed seek
 // must never cause a second seek to the same point while the thumb is held.
 let queuedSeek=false;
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
 v.onclick=play;$('.stage').ondblclick=e=>{if(!e.target.matches('i')&&!exporting)send('full')};
 $('#volume').oninput=e=>{
  if(v.volume>0)audibleVolume=v.volume;
  v.volume=+e.target.value;v.muted=false;fillTrack('#volume')
 };
 $('#seek').oninput=e=>{
  if(!v.readyState)return;
  seekTarget=+e.target.value;
  position(seekTarget);
  queuedSeek=true;seekOnce()
 };
 const seek=$('#seek');
 seek.onchange=seek.onpointercancel=seek.onblur=()=>{
  if(seekTarget!==null&&Math.abs(v.currentTime-seekTarget)>.001)v.currentTime=seekTarget;
  queuedSeek=false;seekTarget=null
 };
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
// Use the same compositor-backed surface for every frame, including seeks.
// Only an explicit secondary-button hold changes the presentation size.
let releasePreview;
function previewSurface(v){
 const stage=$('.stage'),viewport=$('.viewport');
 // Size against the available physical pixels once per layout change. Keep the
 // same filter and bounds through an entire drag, including asynchronous seeks.
 function fit(){
  if(video!==v||!v.videoWidth)return;
  const rect=viewport.getBoundingClientRect(),dpr=devicePixelRatio;
  const fitted=full&&editing&&!exporting;
  const factor=Math.min(rect.width*dpr/v.videoWidth,rect.height*dpr/v.videoHeight);
  stage.classList.toggle('fitted-edit',fitted&&factor<.98);
  if(!fitted||factor<=0){
   stage.style.removeProperty('width');stage.style.removeProperty('height');
   return
  }
  const w=Math.round(v.videoWidth*factor),h=Math.round(v.videoHeight*factor);
  stage.style.width=w/dpr+'px';stage.style.height=h/dpr+'px'
 }
 const observer=new ResizeObserver(fit);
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
 releasePreview=()=>{normal();observer.disconnect();v.removeEventListener('loadedmetadata',fit);window.removeEventListener('blur',normal);window.removeEventListener('resize',normal)}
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
 const label=time(at,editing);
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
 if(!video||video.error||exporting||scrub)return;
 if(video.paused){
  if(!editing)selectedAt=null;
  if(editing){
   const at=selectedAt??video.currentTime;
   const restart=playAnchor!==null&&playAnchor>=lo&&playAnchor<hi-.01?playAnchor:lo;
   const start=at<lo||at>=hi-.001||video.ended?restart:at;
   selectedAt=null;
   if(Math.abs(video.currentTime-start)>.0001)video.currentTime=start
  }
  video.play().catch(()=>toast('Video unavailable.',true))
 }else video.pause()
}
function closePlayer(){
 hideNativeStrip();stripReady=false;
 stopScrub();releasePreview?.();releasePreview=null;stripLayout.disconnect();selectedAt=seekTarget=null;stopStrip();cancelAnimationFrame(playbackFrame);
 if(full)send('exitFull');full=false;
 if(video){const old=video;video=null;old.pause();old.removeAttribute('src');old.load()}
 clip=null;editing=false;clearTimeout(idleTimer);document.body.classList.remove('idle','full','watching')
}
function editMode(on){
 hideNativeStrip();stripReady=false;
 if(on&&(!video.duration||video.duration<.15))return;
 stopScrub();playAnchor=selectedAt=seekTarget=null;video.pause();editing=on;$('#edit').hidden=$('#crop').hidden=!editing;
 $('.deck').classList.toggle('cutting',on);
 $('.ratio').hidden=!on;
 $('#seek').hidden=on;showControls();refreshFull();
 $('#total').textContent=time(video.duration,on);
 if(on){resetEdit();buildStrip()}else{stopStrip();resolution()}
 movieActions();position()
}
// Windows owns the active filmstrip. Keep a DOM fallback for loading, popups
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
  if(!editing||exporting||!video?.duration||!stripReady||$('dialog[open],#choices:not([hidden]),#pop:not([hidden])')){hideNativeStrip();return}
  const area=$('.frames').getBoundingClientRect(),scale=devicePixelRatio,css=getComputedStyle(document.documentElement);
  const x=Math.round(area.left*scale),y=Math.round(area.top*scale),width=Math.round(area.right*scale)-x,height=Math.round(area.bottom*scale)-y;
  const [surface,accent,hot,ink]=['--surface','--accent','--accent-hover','--ink'].map(k=>css.getPropertyValue(k).trim());
  const key=[x,y,width,height,scale,surface].join(',');
  if(nativeShown&&stripKey===key)return;
  if(!width||!height)return;
  if(scrub)return;
  measureStrip();drawBounds();
  stripKey=key;stripSerial=0;stripEpoch++;nativeShown=true;
  send('trimShow',{...stripState(),x,y,width,height,scale,surface,accent,hot,ink,minimum:.15/video.duration,id:clip.id})
 })
}
const stripObserver=new MutationObserver(()=>{if(editing)scheduleStrip()});
for(const el of [$('dialog'),$('#choices'),$('#pop'),document.documentElement])
 stripObserver.observe(el,{attributes:true,attributeFilter:['open','hidden','data-tone']});
function nativeDrag(d){
 if(!video||!editing||exporting||d.epoch!==stripEpoch||(!nativeShown&&!scrub?.native))return;
 if(d.phase==='sheet'){if(nativeShown)sheetImage(d);return}
 if(d.phase==='fallback'){
  if(nativeShown&&!scrub)fallbackStrip(video);
  else if(scrub?.native)scrub.fallback=true;
  return
 }
 const v=video;
 if(d.phase==='begin'){
  if(scrub)return;
  stripSerial=d.serial;
  const id=d.id==='seek'?'':d.id;
  const bar=$('.track');
  scrub={native:true,id,bar,original:selectedAt??v.currentTime,resume:!v.paused,selected:!$('#head').hidden,frame:0,timer:0,pending:null};
  cancelAnimationFrame(playbackFrame);
  if(id)v.pause();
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
 if(state.fallback)fallbackStrip(v);
 else{scheduleStrip();syncNativeStrip()}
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
 if(resume&&at<hi){
  if(v.paused)play();
  else{selectedAt=null;tickPlayback(v)}
 }else if(!v.paused)v.pause()
}
let stripVideo=null,stripImage=null;
function buildStrip(){
 stopStrip();
 stripReady=true;
 scheduleStrip()
}
function sheetImage(d){
 const canvas=$('.frames canvas');
 const image=stripImage=new Image();
 image.onload=()=>{
  if(stripImage!==image||d.epoch!==stripEpoch||!canvas.isConnected)return;
  stripImage=null;
  canvas.width=image.width;canvas.height=image.height;
  canvas.getContext('2d',{alpha:false}).drawImage(image,0,0);
  canvas.dataset.frames=String(d.frames);canvas.classList.add('ready')
 };
 image.src='data:image/png;base64,'+d.image
}
function stopStrip(){
 stripImage=null;
 const decoder=stripVideo;if(!decoder)return;
 stripVideo=null;decoder.onseeked=decoder.onloadedmetadata=decoder.onerror=null;
 decoder.removeAttribute('src');decoder.load()
}
// A separate muted decoder seeks through the source without disturbing playback.
// The strip is a single small bitmap. Only one seek can be outstanding.
function fallbackStrip(source){
 hideNativeStrip();stripReady=false;
 stopStrip();
 const canvas=$('.frames canvas');
 const ctx=canvas.getContext('2d',{alpha:false});
 if(!ctx||!source.videoWidth||!canvas.clientHeight)return;
 const count=clamp(Math.round(canvas.clientWidth/Math.max(1,canvas.clientHeight)/1.5),7,15),h=Math.ceil(canvas.clientHeight*Math.max(2,devicePixelRatio)),w=Math.max(1,Math.round(h*canvas.clientWidth/Math.max(1,canvas.clientHeight)/count)),scale=Math.max(w/source.videoWidth,h/source.videoHeight);
 canvas.classList.remove('ready');delete canvas.dataset.frames;
 canvas.width=w*count;canvas.height=h;ctx.imageSmoothingQuality='high';
 const dw=source.videoWidth*scale,dh=source.videoHeight*scale;
 const decoder=stripVideo=document.createElement('video');
 let i=0;
 function seek(){
  if(stripVideo!==decoder||!canvas.isConnected)return;
  decoder.currentTime=source.duration*(i+.5)/count
 }
 decoder.muted=true;decoder.preload='metadata';
 decoder.onloadedmetadata=seek;
 decoder.onerror=()=>{if(stripVideo===decoder)stopStrip()};
 decoder.onseeked=()=>{
  if(stripVideo!==decoder||video!==source)return;
  ctx.save();ctx.beginPath();ctx.rect(i*w,0,w,h);ctx.clip();
  ctx.drawImage(decoder,i*w+(w-dw)/2,(h-dh)/2,dw,dh);ctx.restore();
  canvas.dataset.frames=String(++i);
  if(i===count){canvas.classList.add('ready');stopStrip()}
  else seek()
 };
 decoder.src=source.currentSrc||source.src
}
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
 $('.film-mask').style.transform='scaleX('+((x+stripGrip)/w)+')';
 $('.film-mask.end').style.transform='scaleX('+((stripWidth-y+stripGrip)/w)+')'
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
 // Cache the moving layers. The opposite mask and grip are stationary.
 const grip=id&&$('#'+id).style,mask=id&&$(id==='a'?'.film-mask':'.film-mask.end').style,band=$('#band').style;
 const width=stripWidth+2*stripGrip,unit=stripWidth/v.duration;
 const fixed=(id==='a'?hi:lo)*unit;
 if(id)head.hidden=true;
 const raw=window.isSecureContext&&'onpointerrawupdate' in window;
 if(resume&&id)v.pause();
 bar.setPointerCapture(e.pointerId);
 bar.dataset.drag=id||'seek';
 function render(px){
  if(!id){head.style.transform='translate3d('+(px-1)+'px,0,0)';return}
  const left=id==='a'?px:fixed;
  grip.transform='translate3d('+px+'px,0,0)';
  mask.transform='scaleX('+(((id==='a'?px:stripWidth-px)+stripGrip)/width)+')';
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
 else{
  const west=side.includes('w'),north=side.includes('n'),x=b.x+(west?b.width:0),y=b.y+(north?b.height:0);
  let mx=west?x:W-x,my=north?y:H-y;
  let w=clamp(b.width+dx*(west?-1:1),16,mx),h=clamp(b.height+dy*(north?-1:1),16,my);
  if(aspect){w=clamp(Math.abs(dx)>=Math.abs(dy)?w:h*aspect,Math.max(16,16*aspect),Math.min(mx,my*aspect));h=w/aspect}
  crop={x:west?x-w:x,y:north?y-h:y,width:w,height:h}
 }
 layoutCrop()
}
function cropDrag(e){
 if(e.button!==0)return;
 const box=$('#crop'),s=scaleVideo(),b={...crop};box.setPointerCapture(e.pointerId);box.classList.add('moving');
 box.onpointermove=p=>adjust(b,e.target.dataset.side,(p.clientX-e.clientX)/s,(p.clientY-e.clientY)/s);
 box.onlostpointercapture=()=>{box.onpointermove=null;box.classList.remove('moving')}
}
function moveCrop(e){
 const vec={ArrowUp:[0,-2],ArrowDown:[0,2],ArrowRight:[2,0],ArrowLeft:[-2,0]}[e.key];if(!vec)return;
 e.preventDefault();e.stopPropagation();adjust(crop,e.shiftKey?'se':'',...vec)
}
function progress(val){
 if(!clip)return;exporting=val!==null;showControls();
 if(exporting){hideNativeStrip();stopStrip()}
 $('.ratio').hidden=exporting||!editing;
 $('.playerbar').hidden=exporting;$('#task').hidden=!exporting;$('#edit').hidden=exporting||!editing;
 $('#crop').hidden=exporting||!editing;video?.fitStage?.();
 if(!exporting&&editing)buildStrip();
 $('#pct').textContent=Math.round(val)+'%';$('progress').value=val;
 $('[data-do=return]').disabled=exporting;movieActions();layoutCrop();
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
 if(e.key==='Escape'){if(full)send('exitFull');else if(editing)editMode(false);else go(backPage);return}
 if(e.ctrlKey||e.altKey||e.metaKey||scrub)return;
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
