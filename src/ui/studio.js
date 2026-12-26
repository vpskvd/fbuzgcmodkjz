let page='home',cfg,startup,registered,running=false,version,hw={monitors:[],mics:[],count:0,dxgi:false,perApp:false},busy=null;
let applying=false;
let state='stopped',stats={},activeGame='';
const sysTheme=matchMedia('(prefers-color-scheme: dark)');
function theme(s){
 const r=document.documentElement.dataset;
 r.tone=s.theme==='system'?sysTheme.matches?'dark':'light':s.theme;if(theme.current!==r.tone){
  document.documentElement.classList.add('theme-swap');
  void document.documentElement.offsetWidth;
  requestAnimationFrame(()=>requestAnimationFrame(()=>document.documentElement.classList.remove('theme-swap')))
 }
 if(theme.current===r.tone)return;
 theme.current=r.tone;
 const style=getComputedStyle(document.documentElement);
 send('theme',{dark:r.tone==='dark',frame:['--rail','--base'].map(k=>style.getPropertyValue(k).trim()),colors:['--surface','--hover','--text','--line','--quiet'].map(k=>style.getPropertyValue(k).trim())})
}
sysTheme.onchange=()=>theme(draft||cfg);
const libraryLinks=[['allClips','All Clips','film'],['favorites','Favorites','star']];
const settingLinks=[['section:games','Games','game'],['section:audio','Audio','headphones'],['section:app','Application','controls']];
const routes=[['Capture',[['home','Replay','record'],['settings','Settings','settings']]],['Media',[['library','Library','library'],['section:storage','Storage','drive']]]];
const branches={settings:['preferences',settingLinks],library:['collections',libraryLinks]};
const stateNames={recording:'Recording',stopped:'Off',paused:'Paused','waiting for game':'Waiting For Game','replay ready':'Replay Ready','restarting capture':'Connecting','capture unavailable':'No Signal',error:'Error'};
function navButton([a,t,k]){
 const branch=branches[a];
 return '<button data-do="'+a+'" aria-label="'+t+'" '+(branch?'aria-controls="'+branch[0]+'" aria-expanded="false"':'')+'>'+icon(k)+'<span>'+t+'</span></button>'+
 (branch?'<div class="branch" id="'+branch[0]+'" inert><div>'+branch[1].map(navButton).join('')+'</div></div>':'')
}
function nav(){
 if(!$('nav').childElementCount){
  $('nav').innerHTML=routes.map(([label,rows])=>'<div class="navgroup"><h2>'+label+'</h2>'+rows.map(navButton).join('')+'</div>').join('');
  $('.tools').innerHTML=ib('find','search','Search · Ctrl+K','searchIcon')+ib('min','min','Minimize')+ib('close','close','Close','windowClose')
 }
 document.body.classList.toggle('watching',page==='watch');
 const active=page==='settings'?'section:'+tab:page==='home'?'home':onlyStar?'favorites':'allClips';
 for(const [name,[id,items]] of Object.entries(branches)){
  const open=items.some(([key])=>key===active);
  $('#'+id).inert=!open;
  $('nav [data-do='+name+']').setAttribute('aria-expanded',open)
 }
 for(const item of $$('nav button')){
  if(item.dataset.do===active)item.setAttribute('aria-current','page');
  else item.removeAttribute('aria-current')
 }
 toolbar();statusLabel()
}
function toolbar(){
 const kind=page==='watch'||page==='library'?page:'settings',bar=$('.toolbar');
 if(bar.dataset.kind!==kind){
  bar.dataset.kind=kind;
  bar.innerHTML=kind==='watch'?btn('return','Library','','routeBtn'):kind==='library'?btn('home','Replay','','routeBtn'):
   '<div class="sourceGroup">'+ib('apply','save','Save settings · Ctrl+S','commitKey')+
   select('captureTarget',draft.captureTarget,[['Display','Display'],['SpecificWindows','Game Window']],'Video Source')+'</div>'+
   ib('revert','undo','Discard changes')
 }
 const source=bar.querySelector('select');
 if(source){source.value=draft.captureTarget;syncChoice(source);enableApply()}
}
function statusLabel(){
 const label=$('#live');
 label.hidden=!running;
 const text=stateNames[state]||'Recording';
 if(!running){if(label.firstElementChild)label.replaceChildren();return}
 if(!label.firstElementChild)label.append(document.createElement('span'));
 if(label.firstElementChild.textContent!==text)label.firstElementChild.textContent=text
}
const line=(name,action,help='')=>'<div class="control" '+(help?'data-help="'+esc(help)+'"':'')+'><span>'+esc(name)+'</span>'+action+'</div>';
const info=(id,v='—')=>'<span class="info trim" id="'+id+'">'+esc(v)+'</span>';
const box=(title,html)=>'<section><h2>'+title+'</h2><div class="surface">'+html+'</div></section>';
function slide(k,s,min,max,label,unit=''){
 const val=s[k],pct=(val-min)/(max-min)*100;
 return '<div class="slide"><input type="range" min="'+min+'" max="'+max+'" value="'+val+'" aria-label="'+label+'" data-slide="'+k+'" style="--fill:'+pct+'%"><input type="number" min="'+min+'" max="'+max+'" value="'+val+'" data-key="'+k+'" aria-label="'+label+'">'+(unit?'<span class="unit">'+esc(unit)+'</span>':'')+'</div>'
}
function home(){
 const s=draft,game=s.captureTarget==='SpecificWindows';
 const monitorList=hw.monitors.map((n,i)=>[i,(i+1)+' · '+n.replace('primary - ','').replace(/(\d)x(\d)/,'$1×$2')]);
 if(!hw.monitors[s.captureMonitorIndex])monitorList.push([s.captureMonitorIndex,'Unavailable']);
 const drop=(key,values,label)=>select(key,s[key],values,label);
 const target=game?line('Games',btn('section:games','','chev','jump','Game settings')):line('Display',drop('captureMonitorIndex',monitorList,'Display'));
 const method=game?line('Client Area Only',toggle('captureClientArea',s.captureClientArea,'Client Area Only'),'Exclude the window frame and title bar'):line('Capture Method',drop('captureMethod',[['Auto','Auto'],['Wgc','WGC'],...(hw.dxgi||s.captureMethod==='Dxgi'?[['Dxgi','DXGI']]:[])],'Capture Method'),'Auto prefers DXGI. With WGC you may see the border from Windows.');
 const rows=line('Instant Replay','<input type="checkbox" class="switch" role="switch" aria-label="Start or stop capture" data-do="start" id="arm">','Buffer the selected display or game with the chosen audio sources')+target+method+
 line('Mouse Cursor',toggle('captureCursor',s.captureCursor,'Include cursor'))+
 line('Duration',slide('replayDurationSeconds',s,5,600,'Replay duration in seconds'),'5–600 seconds, up to 1 GB of video')+
 (game?line('Related Windows',toggle('captureSecondaryWindows',s.captureSecondaryWindows,'Related Windows')):line('Notifications',toggle('notify',s.notify,'Desktop notifications')));
 const media=line('Quality',drop('qualityPreset',['Low','Balanced','High'].map(v=>[v,quality(v)]),'Quality'),'Higher quality uses more disk space. At 1080p and 60 FPS, Low targets 10 Mbps, Balanced 20 and High 30.')+
 line('Frame Rate',drop('frameRate',[30,60,120].map(v=>[v,v+' FPS']),'Frame Rate'),'Higher frame rates make fast motion smoother and require more encoding power.')+
 line('Encoder',drop('encoderChoice',[['Auto','Auto'],['Hardware','GPU'],['Software','CPU']],'Encoder'),'Auto prefers the GPU when supported. If the hardware encoder is unavailable, Retracement can use the CPU.')+
 line(game?'Game Audio':'System Audio',toggle('recordSystemAudio',s.recordSystemAudio,'Record audio'))+
 line('Microphone',toggle('recordMicrophone',s.recordMicrophone,'Record microphone'))+
 line('Audio Sources',btn('section:audio','','chev','jump','Audio settings'));
 const runtime=line('Status',info('sessionState'))+
 line('Buffered','<div class="meter"><progress max="'+s.replayDurationSeconds+'" value="0" aria-label="Buffer duration"></progress><span class="mono" id="clock">00:00</span></div>')+
 line('Memory',info('memory'),'Total packet size in the replay buffer')+
 line('Dropped Frames',info('drops'),'Dropped Frames out of all frames')+
 line('Shortcut',btn('pick',picking?'Press Keys…':keyNames(s).join(' + '),'','hotkey','Change shortcut'))+
 line('Save Clip',btn('save','Save','','action','Save the current buffer','disabled'));
 const disk=line('Clips Folder',btn('section:storage','','chev','jump',s.saveDestination))+
 line('Clips',info('clipCount'))+line('Used',info('used'))+line('Free',info('free'))+
 line('Reserve',slide('reserveGb',s,0,1000,'Disk reserve in GB'),'Keep this much space free after saving a clip, in GB.')+
 line('Library',btn('folder','Open Folder','','outline','Open clips folder'));
 return '<div class="workspace">'+box('Main',rows)+box('Video And Audio',media)+box('Replay Buffer',runtime)+box('Storage',disk)+'</div><div id="alert" role="status"><span></span></div>'
}
function diskInfo(){
 if($('#usage'))$('#usage').textContent=usage();if(!$('#clipCount'))return;
 $('#clipCount').textContent=clips?.length??'…';
 $('#used').textContent=clips?size(clips.reduce((a,c)=>a+c.bytes,0)):'…';$('#free').textContent=size(free);
 $('#free').classList.toggle('bad',free>=0&&free<draft.reserveGb*1073741824)
}
function sources(){
 if(page!=='home')return;
 const y=$('main').scrollTop;
 if(!$('.workspace'))$('#view').innerHTML=home();
 else refreshRows();
 $('main').scrollTop=y;diskInfo();update()
}
// Refresh only conditional or changed rows. Persistent inputs keep their
// current transition, focus and drag state during hardware updates.
function refreshRows(){
 const next=document.createElement('template');next.innerHTML=home();
 const current=$$('.workspace .control');
 next.content.querySelectorAll('.control').forEach((row,i)=>{
  const old=current[i];
  if(row.querySelector('.info, .meter, #arm, [data-do=save]'))return;
  const before=old.querySelector('[data-key]'),after=row.querySelector('[data-key]');
  if(before&&after&&before.dataset.key===after.dataset.key){
   if(before.type==='checkbox'){
    before.checked=after.checked;old.firstElementChild.textContent=row.firstElementChild.textContent;return
   }
   if(before.matches('select')){
    if(before.innerHTML!==after.innerHTML)before.innerHTML=after.innerHTML;
    before.value=after.value;syncChoice(before);return
   }
   if(before.matches('input[type=number]')&&before.value===after.value)return
  }
  if(old.innerHTML!==row.innerHTML)old.replaceWith(row)
 })
}
function update(){
 statusLabel();enableApply();
 if(!$('#clock'))return;
 const waiting=state==='waiting for game';
 const t=(running?cfg:draft).replayDurationSeconds||0,sec=waiting?0:Math.min(t,(stats.ms||0)/1000);
 $('#clock').textContent=time(sec);$('.meter progress').max=Math.max(1,t);$('.meter progress').value=sec;
 const text=!applying&&busy||activeGame&&state==='recording'&&gameName(activeGame)||stateNames[state]||'Waiting';
 $('#sessionState').textContent=text;
 const statusRow=$('#sessionState').closest('.control');
 const title=activeGame&&state==='recording'?gameTitle(activeGame):text;
 const encoder={1:'CPU',2:'GPU',4:'GPU · D3D11'}[stats.encoder]||'';
 if(running&&!waiting&&stats.active){
  const detail=[title,(stats.method?'DXGI':'WGC')+'  ·  H.264 '+encoder];
  if(Number.isFinite(stats.frames))detail.push(stats.frames+' frames');
  statusRow.dataset.help=detail.join('\n')
 }else if(state==='replay ready')statusRow.dataset.help='Save the last replay before the next game starts.';
 else delete statusRow.dataset.help;
 $('#sessionState').classList.toggle('accent',state==='recording');
 $('#memory').textContent=running?size(waiting?0:stats.bytes||0):'—';
 $('#drops').textContent=!waiting&&stats.active&&Number.isFinite(stats.frames)&&Number.isFinite(stats.dropped)?stats.dropped+' / '+(stats.frames+stats.dropped):'—';
 const arm=$('#arm');arm.checked=running;arm.disabled=!!busy;
 $('[data-do=save]').disabled=!running||sec<.5||!!busy;
 const alert=$('#alert');
 let message=waiting?'':stats.micHr?'Microphone error. Check the device.':stats.audioHr?'Audio source unavailable.':state==='paused'?'Game minimized. Audio and video paused.':state==='error'||state==='capture unavailable'?'No frames received. Check the source and restart capture.':'';
 if(!registered&&!dirty)message='Shortcut in use. Choose another in Application.';
 alert.firstElementChild.textContent=message;alert.classList.toggle('emptyHint',!message)
}
function go(next,which,force=false){
 if(next==='settings'&&which==='video')next='home';
 if(exporting)return toast('Finish or cancel the export first.',true);
 if(!force&&page==='watch'&&editing)return confirmBox('Close Editor?','Your selection and crop will be lost.','Close',()=>go(next,which,true));
 closeChoices();dismiss();
 const restore=page==='watch'&&backPage===next;
 const saved=libraryView;libraryView=null;
 if(page==='watch')closePlayer();
 observer.disconnect();picking=false;
 if(!draft){beginPrefs(which||'video');theme(cfg)}
 if(next==='settings')tab=which||'app';
 pendingFavorite=null;page=next;nav();$('main').scrollTop=0;
 const view=$('#view');
 if(restore&&saved&&next==='library'){
  view.replaceWith(saved.node);
  const unchanged=saved.clips===clips&&saved.stars===stars&&saved.onlyStar===onlyStar&&saved.game===game&&saved.search===search&&saved.sort===sort;
  if(unchanged){
   for(const tile of $$('[data-clip]')){
    const data=details.get(tile.dataset.clip);
    if(data&&!tile.querySelector('img'))onMeta(data);
    else if(!data)observer.observe(tile)
   }
  }else{
   $('.heading h1').textContent=onlyStar?'Favorites':'All Clips';
   $('#search').value=search;$('#sort').value=sort;drawClips()
  }
  $('#results').scrollTop=backScroll;
  return
 }
 view.className='';
 if(page!=='home')view.replaceChildren();
 if(page==='settings')paintPrefs();
 else if(page==='home')sources();
 else{view.classList.add('library-view');view.innerHTML=listing();drawClips()}
 if(restore)($('#results')||$('main')).scrollTop=backScroll;
}
function stopBox(){
 if(!running)return;
 confirmBox('Stop Capture?','Unsaved replay footage will be lost. Saved clips will stay in your library.','Stop',()=>send('stop'),true)
}
let pendingFavorite=null;
function run(el){
 const [op,v,val]=el.dataset.do.split(':'),r=el.getBoundingClientRect();
 dismiss();
 switch(op){
 case 'accept':closeConfirmation(true);break;
 case 'dismiss':closeConfirmation(false);break;
 case 'dismissToast':$('#toast').hidden=true;break;
 case 'home':if(page!=='home')route(()=>go('home'));break;
 case 'library':case 'allClips':case 'favorites':{
  if(['library','watch'].includes(page)&&op==='library'&&el.closest('nav')){
   break
  }
  if(exporting)return toast('Finish or cancel the export first.',true);
  const favorite=op==='favorites';
  if(page==='library'){
   if((pendingFavorite??onlyStar)===favorite)break;
   pendingFavorite=favorite;
   hideTip();
   route(()=>{
    if(pendingFavorite!==favorite)return;
    pendingFavorite=null;
    if(page!=='library')return;
    onlyStar=favorite;
    nav();
    $('#view .heading h1').textContent=favorite?'Favorites':'All Clips';
    limit=48;
    drawClips();
    $('#results').scrollTop=0;
   },true);
   break
  }
  const target=()=>route(()=>{
   onlyStar=favorite;game=search='';limit=48;go('library',null,false)
  });

  if(editing)return confirmBox('Close Editor?','Your selection and crop will be lost.','Continue',()=>{editing=false;target()});
  target();break}
 case 'settings':if($('#preferences').inert)route(()=>go('settings','games'));break;
 case 'jump':jumpResult(+v);break;
 case 'checkUpdate':send('checkUpdate');break;
 case 'update':requestUpdate();break;
 case 'cancelUpdate':el.disabled=true;send('cancelUpdate');break;
 case 'find':finder();break;
 case 'closeFind':$('.searchIcon')?.focus();break;
 case 'min':case 'close':
  if(dirty&&!busy)saveSettings(true);
  if(op==='close'&&!draft.closeToTray&&(dirty||saveError||editing))
   return confirmBox('Close Retracement?','Unsaved changes will be lost.','Close',()=>send(op));
  send(op);break;
 case 'prefs':go('settings',v);break;

 case 'start':
  if(running){el.checked=true;stopBox()}
  else if(dirty){el.checked=false;saveSettings(false,true)}
  else{el.checked=false;send('start')}break;
 case 'askStop':stopBox();break;
 case 'section':if(page!=='settings'||tab!==v)route(()=>go('settings',v));break;
 case 'set':
  if(v==='systemAudioMode')selectAudioMode(val);
  else change(v,typeof draft[v]==='number'?Number(val):val);break;
 case 'apply':saveSettings(false);break;
 case 'revert':if(!applying){beginPrefs(tab);theme(cfg);go(page,tab,true)}break;
 
 case 'pick':picking=!picking;paintPrefs();break;
 case 'addGame':addRule();break;
 case 'delGame':change('specificWindows',draft.specificWindows.filter((_,i)=>i!==+v));break;
 case 'addApp':addApp();break;
 case 'reset':game=search='';sort='new';onlyStar=false;go('library');break;
 
 case 'more':limit+=48;drawClips();break;
 case 'options':clipOptions(v,r.left-190,r.bottom+4);break;
 case 'open':case 'edit':if(getClip(v)){

   if(exporting)return toast('Finish or cancel the export first.',true);
   if(page==='watch'&&editing)return confirmBox('Close Editor?','Your selection and crop will be lost.','Continue',()=>{go('library',null,true);player(getClip(v),op==='edit')});if(page!=='library')go('library');player(getClip(v),op==='edit')
  }break;
 case 'delete':deleteClip(v);break;
 case 'return':leavePlayer();break;
 case 'play':play();break;
 case 'mute':toggleMute();break;
 case 'beginEdit':editMode(true);break;
 case 'endEdit':editMode(false);break;
 case 'resetEdit':resetEdit();break;
 case 'export':video.pause();send('export',{id:clip.id,start:lo,end:hi,crop:evenCrop()});break;
 case 'reveal':case 'star':send(op,{id:v});break;
 case 'save':case 'scan':case 'folder':case 'apps':case 'hardware':case 'browse':case 'cancel':case 'full':case 'tray':case 'exit':send(op);break;
 }
}
document.addEventListener('click',e=>{let b=e.target.closest('[data-do]')||e.target.closest('.control')?.querySelector('button.jump');if(b&&!b.disabled)run(b)});
document.addEventListener('keydown',e=>{
 if($('dialog').open||leavingPlayer)return;
 if(picking)return pickKey(e);
 if(e.altKey)return;
 if(!$('#pop').hidden&&!$('#pop').inert&&e.key==='Escape'){dismiss();return}
 if(e.ctrlKey&&e.code==='KeyK'&&!full){e.preventDefault();finder();return}
 if(page==='watch')return playerKey(e);
 if(e.ctrlKey&&e.code==='KeyF'&&page==='library'){e.preventDefault();$('#search').focus()}
 if(e.ctrlKey&&e.code==='KeyS'&&['settings','home'].includes(page)){e.preventDefault();if(!e.repeat)saveSettings(false)}
 if(e.key==='Enter'&&e.target.id==='audioExe')addApp();
 if(e.key==='Enter'&&e.target.id==='gameKey')addRule();
 if(e.key==='Escape'&&page==='settings')go('home')
});
chrome.webview.addEventListener('message',e=>{
 const {type,data:d}=e.data;
 switch(type){
 case 'trimDrag':nativeDrag(d);break;
 case 'trimLayout':stripKey='';scheduleStrip();break;
 case 'trayType':prepareTray(d);break;
 case 'profile':{
  const fresh=!cfg;cfg=d.config;startup=d.startup;registered=d.registered;stars=d.stars;running=d.running;version=d.version;
  if(fresh)go('home');
  else if(!dirty&&!applying){beginPrefs(tab);theme(cfg);toolbar();paintPrefs()}
  break}
 case 'hardware':
  hw=d;
  if(!$('.slide input:focus')&&!activeChoice)sources();
  if(page==='settings'&&tab==='audio'&&!activeChoice){
   if($('.slide input:focus')){
    // Update device choices without interrupting an active strength adjustment.
    const tpl=document.createElement('template');tpl.innerHTML=preferences();
    for(const id of ['[data-key=microphone]','[data-do=hardware]']){
     const row=$(id)?.closest('.setting');if(row)row.replaceWith(tpl.content.querySelector(id).closest('.setting'))
    }
   }else if($('#audioExe')){
    // Keep application selection, input focus and scroll intact on mic refresh.
    const voice=$('[data-key=recordMicrophone]').closest('section');
    const template=document.createElement('template');template.innerHTML=preferences();
    voice.replaceWith(template.content.querySelector('[data-key=recordMicrophone]').closest('section'))
   }else paintPrefs()
  }
  break;
 case 'state':stats=d.stats;state=d.state;activeGame=d.game;running=state!=='stopped';update();break;
 case 'library':{
  setTitles(d.titles);clips=d.clips;free=d.free;
  // A refresh should retry unavailable files and stop holding removed previews.
  const current=new Set(clips.map(c=>c.id));
  for(const [id,meta] of details)if(meta.error||!current.has(id))details.delete(id);
  for(const id of pending)if(!current.has(id))pending.delete(id);
  drawClips();break
 }
 case 'meta':onMeta(d);break;
 case 'apps':apps=d;if(page==='settings'&&tab==='audio'&&$('.rules')){ const before=$('.prefs .surface').getBoundingClientRect().height;$('.rules').innerHTML=appList();animateAudioHeight(before) }break;
 case 'folder':if(page==='settings')change('saveDestination',d);break;
 case 'applied':
  applying=false;
  dirty=autoStart!==startup||JSON.stringify(draft)!==JSON.stringify(cfg);
  if(page==='settings'&&tab==='app')$('.prefs [data-do=pick]').closest('.setting').dataset.help=shortcutNote();
  diskInfo();update();
  if(queuedCommit&&!busy){const target=queuedCommit;queuedCommit=null;saveSettings(false,target.start)}
  else if(dirty)scheduleSave();break;
 case 'updateState':release=d;paintUpdate();enableApply();break;
 case 'updateProgress':showUpdateProgress(d);break;
 case 'stars':stars=d;drawClips();movieActions();break;
 case 'busy':busy=d;
  if(!busy&&!applying&&queuedCommit){const target=queuedCommit;queuedCommit=null;saveSettings(false,target.start)}
  else if(!busy&&dirty&&!applying&&!saveError)scheduleSave();
  update();break;
 case 'deleted':if(page==='watch'&&clip?.id===d)go('library',null,true);break;
 case 'progress':progress(d);break;
 case 'exported':exporting=false;editing=false;search=game='';onlyStar=false;sort='new';backScroll=0;backPage='library';leavePlayerNow();break;
 case 'full':full=d;document.body.classList.toggle('full',d);closeChoices();refreshFull();showControls();requestAnimationFrame(()=>{layoutCrop();scheduleStrip()});break;
 case 'suspend':
  suspendPlayer();
  observer.disconnect();pending.clear();details.clear();
  $$('.poster img').forEach(img=>img.remove());
  break;
 case 'navigate':go(d);break;
 case 'askStop':stopBox();break;
 case 'notice':
  if(d.error&&applying){applying=false;saveError=true;queuedCommit=null;enableApply()}
  if(d.desktop){if(d.show)desktopNotice(d);break}
  toast(d.text,d.error,d.saved);break;
 }
});
send('ready');
