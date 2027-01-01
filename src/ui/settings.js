let draft,autoStart,tab='video',picking=false,apps=null,dirty=false;
function keyNames(c){
 const v=c.hotkeyVk;
 return [c.hotkeyModifiers&2?'Ctrl':'',c.hotkeyModifiers&1?'Alt':'',c.hotkeyModifiers&4?'Shift':'',c.hotkeyModifiers&8?'Win':'',v>=112?'F'+(v-111):String.fromCharCode(v)].filter(Boolean);
}
const monitorName=i=>hw.monitors[i]?.replace('primary - ','Primary · ').replace(/(\d)x(\d)/,'$1×$2')||'Display '+(i+1);
const soundName=s=>!s.recordSystemAudio?'Off':s.systemAudioMode==='SelectedApps'?'Apps':s.captureTarget==='Display'?'System':'Game';
const quality=q=>({Low:'Low',Balanced:'Balanced',High:'High'})[q];
function beginPrefs(which){clearTimeout(saveTimer);saveError=false;draft=structuredClone(cfg);autoStart=startup;tab=which||'video';dirty=false;picking=false;send('hardware')}
function change(key,value,redraw=true){
 if(key==='startup')autoStart=value;else draft[key]=value;
 dirty=autoStart!==startup||JSON.stringify(draft)!==JSON.stringify(cfg);
 saveError=false;scheduleSave();
 if(key==='theme'){
  theme(draft);
  for(const button of $$('[data-do^="set:theme:"]')){
   const chosen=button.dataset.do==='set:theme:'+draft.theme;
   if(chosen)button.parentElement.style.setProperty('--at',[...button.parentElement.children].indexOf(button));
   button.classList.toggle('chosen',chosen);button.setAttribute('aria-pressed',chosen)
  }
  redraw=false
 }
 if(redraw){
  if(key==='captureTarget')toolbar();
  if(page==='home')sources();
  else if(key!=='captureTarget'||['audio','games'].includes(tab))paintPrefs()
 }
 else{enableApply();if(page==='home'){diskInfo();update()}}
}
let saveTimer,saveError=false,release={};
function invalidDraft(){
 if(!Number.isInteger(draft.replayDurationSeconds)||draft.replayDurationSeconds<5||draft.replayDurationSeconds>600)return 'Enter a duration of 5–600 seconds.';
 if(!Number.isInteger(draft.micSuppression)||draft.micSuppression<0||draft.micSuppression>100)return 'Enter a suppression level from 0 to 100%.';
 if(!Number.isInteger(draft.reserveGb)||draft.reserveGb<0||draft.reserveGb>1000)return 'Enter a reserve of 0–1,000 GB.';
 if(draft.recordSystemAudio&&draft.systemAudioMode==='SelectedApps'&&!draft.systemAudioApps.length)return 'Select at least one audio app.';
 return ''
}
const liveKeys=['theme','closeToTray','notify','debugLogging'];
function liveChanges(){return liveKeys.some(k=>draft[k]!==cfg[k])}
let queuedCommit=null;
function scheduleSave(){
 clearTimeout(saveTimer);
 if(dirty&&!applying&&!busy&&liveChanges())saveTimer=setTimeout(()=>saveSettings(true),360)
}
function saveSettings(silent=false,start=false){
 clearTimeout(saveTimer);
 if(!draft||exporting||(!dirty&&!start))return;
 if(applying){if(!silent)queuedCommit={start};return}
 if(busy)return;
 if(silent&&!liveChanges())return;
 if(!silent&&invalidDraft())return toast(invalidDraft(),true);
 applying=true;saveError=false;enableApply();
 if(silent)send('appearance',{config:Object.fromEntries(liveKeys.map(k=>[k,draft[k]]))});
 else send('apply',{config:draft,startup:autoStart,start,reset:running})
}
function enableApply(){
 const key=$('.commitKey');if(!key)return;
 key.disabled=!!busy;
 const restart=running&&Object.keys(draft).some(k=>!['micSuppression','saveDestination','reserveGb','hotkeyVk','hotkeyModifiers'].includes(k)&&!liveKeys.includes(k)&&JSON.stringify(draft[k])!==JSON.stringify(cfg[k]));
 const tip=restart?'Save settings and restart the replay buffer · Ctrl+S':'Save settings · Ctrl+S';
 key.dataset.tip=tip;key.setAttribute('aria-label',tip);
 const undo=$('.toolbar [data-do=revert]');undo.hidden=!dirty||(!saveError&&!invalidDraft()&&!Object.keys(draft).some(k=>!liveKeys.includes(k)&&JSON.stringify(draft[k])!==JSON.stringify(cfg[k]))&&startup===autoStart);
 const install=$('[data-do=update]');if(install)install.disabled=!!busy||applying||!release.available||release.pending
}
function updateButtons(){
 return '<span class="trim" role="status">'+esc(release.message||'')+'</span>'+btn('checkUpdate',release.pending?'Please Wait…':'Check Update','','', 'Check GitHub Releases',release.pending?'disabled':'')+
 (release.available?btn('update','Update','','main','Install '+release.version+' and restart. Any buffered replay will be saved first.',applying||busy||release.pending?'disabled':''):'')
}
function paintUpdate(){const el=$('#updates');if(el)el.innerHTML=updateButtons()}
function requestUpdate(){
 if(!release.available||release.pending||busy||applying)return;
 if(dirty)return toast('Save your settings with Ctrl+S or discard the changes first.',true);
 send('update',{version:release.version,capture:running?'save':'off'})
}
function showUpdateProgress(step){
 const dialog=$('dialog');
 if(!step){
  if(dialog.hasAttribute('data-update')){dialog.close();dialog.removeAttribute('data-update');dialog.oncancel=null;dialog.replaceChildren()}
  return
 }
 if(!dialog.hasAttribute('data-update')){
  if(dialog.open)dialog.close();
  dialog.dataset.update='';
  dialog.innerHTML='<h2 id="modalTitle">'+(step.compress?'Compressing Clip':'Updating Retracement')+'</h2><div class="update-meter"><span role="status"></span><progress max="100" aria-label="Progress"></progress></div><footer>'+btn(step.compress?'cancel':'cancelUpdate','Cancel')+'</footer>';
  dialog.oncancel=e=>{e.preventDefault();dialog.querySelector('button').click()};
  dialog.showModal()
 }
 const bar=dialog.querySelector('progress');
 bar.hidden=step.percent<0;
 if(!bar.hidden)bar.value=step.percent;
 dialog.querySelector('[role=status]').textContent=step.label+(bar.hidden?'…':' · '+step.percent+'%');
 dialog.querySelector('button').disabled=!step.cancelable
}
function shortcutNote(){
 return picking?'Press a shortcut. Esc to cancel.':registered?'Works in games while capture is on.':'Shortcut in use. Choose another.'
}
function paintPrefs(){
 if(page==='home'){sources();return}if(page!=='settings')return;
 const y=$('main').scrollTop;hideTip();
 const fields=$$('.prefs input[id]').map(el=>[el.id,el.value]);
 closeChoices();
 $('#view').innerHTML=preferences();
 for(const [id,value] of fields){const field=document.getElementById(id);if(field)field.value=value}
 $('main').scrollTop=y;enableApply();
}
const group=(label,inside)=>'<h2 class="group">'+esc(label)+'</h2><section class="surface">'+inside+'</section>';
const block=html=>'<div class="block">'+html+'</div>';
function sw(name,note,k){return setting(name,note,toggle(k,draft[k],name))}
function preferences(){
 const s=draft,game=s.captureTarget==='SpecificWindows',selected=s.systemAudioMode==='SelectedApps';
 let html='';
 if(tab==='games'){
  html=group('Game Detection',setting('Built-In Catalog','Game Window captures supported games automatically. Your custom rules take priority. Minimizing pauses capture.',game?'<span class="info">Game Window</span>':btn('set:captureTarget:SpecificWindows','Use Game Window')));
  html+=group('Custom Rules',block('<div class="row"><input class="grow" id="gameName" placeholder="Game Name" aria-label="Name" maxlength="80"><input class="grow" id="gameExe" placeholder="game.exe" aria-label="Executable" data-tip="Enter the executable name without a path."><input class="grow" id="gameKey" placeholder="Window Title" aria-label="Optional title" data-tip="Optional text to match in the window title." maxlength="200">'+btn('addGame','Add','')+'</div>')+
  s.specificWindows.map((r,i)=>setting(r.name,r.executable+(r.keyword?' · '+r.keyword:''),ib('delGame:'+i,'bin','Remove rule','bad'))).join(''));
 }
 if(tab==='audio'){
  html=group('Desktop Audio',sw(game?'Game Audio':'System Audio','Mixed with your microphone into one track encoded as AAC.','recordSystemAudio')+
   (s.recordSystemAudio&&hw.perApp?setting('Source',selected?'Only selected apps and their child processes.':game?'Only the game being captured.':'All audio on the default output device.',seg('systemAudioMode',s.systemAudioMode,[['All',game?'Game':'System'],['SelectedApps','Select Apps']])):'')+
   (s.recordSystemAudio&&selected?block('<div class="col"><div class="split"><strong>Selected Apps · '+s.systemAudioApps.length+'</strong>'+btn('apps','Refresh','','bare thin')+'</div><div class="row"><input class="grow" id="audioExe" aria-label="Application name" placeholder="Program.exe">'+btn('addApp','Add','')+'</div><div class="rules">'+appList()+'</div></div>'):''));
  if(s.recordSystemAudio&&selected&&apps===null){apps=[];send('apps')}
  const mics=[['auto','System Default'],...hw.mics.map(m=>[m,m])];if(!mics.some(([k])=>k===s.microphone))mics.push([s.microphone,s.microphone+' (missing)']);
  const voice=s.recordMicrophone?
   setting('Device',hw.mics.length?'Changes take effect on the next capture.':'No devices available. Connect a microphone.',select('microphone',s.microphone,mics,'Microphone'))+
   setting('Noise Suppression','RNNoise filters microphone noise only. 0% is off, 100% is fully filtered. Ctrl+S applies this setting without clearing the buffer.',slide('micSuppression',s,0,100,'Noise suppression in percent','%')):'';
  html+=group('Voice',sw('Microphone','Record your voice only during capture.','recordMicrophone')+voice+
   setting('Available Devices','Microphones found · '+hw.mics.length,btn('hardware','Refresh','')));
 }
 if(tab==='storage'){
  html=group('Local Recordings',setting('Clips Folder','Existing files stay in place.','<div class="bar"><span class="trim" data-tip="'+esc(s.saveDestination)+'">'+esc(s.saveDestination)+'</span>'+ib('browse','folder','Choose folder')+'</div>')+
   setting('Free Space Reserve','Keep this much space free after saving. Range 0 to 1,000 GB.','<div class="bar"><input data-key="reserveGb" type="number" min="0" max="1000" value="'+s.reserveGb+'" aria-label="Reserve"> GB</div>')+
   setting('Current Library','Clips are never deleted automatically.','<div class="bar"><span id="usage">'+usage()+'</span>'+btn('folder','Open','')+'</div>'));
 }
 if(tab==='app'){
  html=group('Controls',setting('Save Replay',shortcutNote(),btn('pick',picking?'Press Keys…':keyNames(s).join(' + '),'',picking?'main':''))+
   setting('Start With Windows','Start Instant Replay in the tray at sign-in using the saved capture source.',toggle('startup',autoStart,'Launch at sign-in'))+sw('Close To Tray','Keep Retracement running when you close the window.','closeToTray')+sw('Desktop Notifications','Show a notification in the top-right corner when Retracement is in the background.','notify'));
  html+=group('Interface',setting('Theme','Follow Windows or choose an appearance.',seg('theme',s.theme,[['dark','Dark'],['light','Light'],['system','System']]))+sw('Diagnostic Log','Local log in the Retracement folder under %LOCALAPPDATA%.','debugLogging'));
  html+=group('Updates',setting('Retracement '+version,'Update installs the new version and restarts Retracement. An active replay is saved first.','<div class="bar" id="updates">'+updateButtons()+'</div>'));
 }
 return '<div class="prefs">'+html+'</div>';
}
function usage(){return size((clips||[]).reduce((a,c)=>a+c.bytes,0))+' used · '+size(free)+' free'}
function appList(){
 const selected=draft.systemAudioApps;
 const names=[...new Set([...selected,...(apps||[]).map(a=>a.executable)])];
 return names.map(name=>'<label class="bar"><input type="checkbox" data-exe="'+esc(name)+'" '+(selected.includes(name)?'checked':'')+'>'+esc(name)+(apps?.some(a=>a.executable===name&&a.isAudioActive)?'<small> · audio session</small>':'')+'</label>').join('')
}
function addRule(){
 const name=$('#gameName').value.trim(),executable=$('#gameExe').value.trim().toLowerCase(),keyword=$('#gameKey').value.trim();
 if(!name||!/^[^\\/:*?"<>|;]+\.exe$/i.test(executable))return toast('Enter a name and a file ending in .exe without a path.',true);
 if(draft.specificWindows.some(r=>r.executable===executable&&r.keyword.toLowerCase()===keyword.toLowerCase()))return toast('Rule already exists.',true);
 $('#gameName').value=$('#gameExe').value=$('#gameKey').value='';
 change('specificWindows',[...draft.specificWindows,{name,executable,keyword}])
}
function addApp(){
 const v=$('#audioExe').value.trim().toLowerCase();
 if(!/^[^\\/:*?"<>|;]+\.exe$/i.test(v))return toast('Enter a name ending in .exe without a path.',true);
 $('#audioExe').value='';
 change('systemAudioApps',[...new Set([...draft.systemAudioApps,v])])
}
function showModifiers(e){
 if(!picking)return;
 const down=[e.ctrlKey?'Ctrl':'',e.altKey?'Alt':'',e.shiftKey?'Shift':'',e.metaKey?'Win':''].filter(Boolean);
 const pick=$('[data-do=pick]');if(pick)pick.textContent=down.length?down.join(' + ')+' +':'Press Keys…'
}
document.addEventListener('keyup',showModifiers);
window.addEventListener('blur',()=>{if(picking){picking=false;paintPrefs()}});
function pickKey(e){
 e.preventDefault();
 if(e.key==='Escape'){picking=false;paintPrefs();return}
 if(['Control','Shift','Alt','Meta'].includes(e.key)){showModifiers(e);return}
 let k=e.keyCode,m=Number(e.altKey)+e.ctrlKey*2+e.shiftKey*4+e.metaKey*8;
 if(!(k>=112&&k<=135||m&&(k>=65&&k<=90||k>=48&&k<=57)))return toast('Use a letter or digit with a modifier, or an F-key.',true);
 picking=false;draft.hotkeyModifiers=m;change('hotkeyVk',k)
}
function animateAudioHeight(before){
 const section=$('.prefs .surface');if(!section)return;
 const height=before??section.getBoundingClientRect().height;
 section.expand?.cancel();
 const end=section.offsetHeight,duration=motionTime('--page');
 if(duration&&height!==end)section.expand=section.animate([{height:height+'px'},{height:end+'px'}],{duration,easing:'cubic-bezier(.27,.1,.2,1)'})
}
function selectAudioMode(value){
 if(draft.systemAudioMode===value)return;
 const section=$('.prefs .surface'),before=section.getBoundingClientRect().height;
 change('systemAudioMode',value,false);
 const buttons=section.querySelectorAll('.segments button');
 for(const b of buttons){
  const active=b.dataset.do==='set:systemAudioMode:'+value;
  if(active)b.parentElement.style.setProperty('--at',[...buttons].indexOf(b));
  b.setAttribute('aria-pressed',active);b.classList.toggle('chosen',active)
 }
 const template=document.createElement('template');template.innerHTML=preferences();
 const updated=template.content.querySelector('.surface');
 buttons[0].closest('.setting').dataset.help=updated.querySelector('.segments').closest('.setting').dataset.help;
 const extra=updated.querySelector('.block'),old=section.querySelector('.block');
 if(old)old.remove();
 if(extra){section.append(extra);const ms=motionTime('--open');if(ms)extra.animate([{opacity:0,translate:'0 -3px'},{opacity:1,translate:'0 0'}],{duration:ms})}
 animateAudioHeight(before)
}
function updateAudio(key,input){
 const surface=input.closest('section'),current=input.closest('.setting');
 const tpl=document.createElement('template');tpl.innerHTML=preferences();
 const updated=tpl.content.querySelector('[data-key="'+key+'"]').closest('section');
 if(!updated)return;
 // Keep the switch alive. Insert/remove the dependent rows as a single unit.
 const before=surface.offsetHeight;
 while(current.nextElementSibling)current.nextElementSibling.remove();
 for(const row of [...updated.children].slice(1))surface.append(row)
 const after=surface.offsetHeight,duration=motionTime('--page');
 if(duration&&before!==after){
  surface.expand?.cancel();
  surface.expand=surface.animate([{height:before+'px'},{height:after+'px'}],{duration,easing:'cubic-bezier(.28,.04,.18,1)'})
 }
}
document.addEventListener('change',e=>{
 const el=e.target,k=el.dataset.key,a=el.dataset.exe;
 if(!draft||!['settings','home'].includes(page))return;
 if(a){
  change('systemAudioApps',el.checked?[...draft.systemAudioApps,a]:draft.systemAudioApps.filter(x=>x!==a),false);
  $('.rules').closest('.col').querySelector('strong').textContent='Selected Apps · '+draft.systemAudioApps.length
 }
 if(k&&el.type!=='number'){
  const hold=el.type==='checkbox';
  change(k,el.type==='checkbox'?el.checked:typeof draft[k]==='number'?Number(el.value):el.value,k==='captureTarget');
  if(hold&&page==='settings'&&['recordMicrophone','recordSystemAudio'].includes(k)){
   updateAudio(k,el)
  }
 }
});
// Keep uncommitted keystrokes outside the draft. The last committed value
// may itself be an unsaved slider edit, so read draft rather than cfg.
function syncRange(el,value){
 const parent=el.closest('.slide');
 if(!parent)return;
 const range=parent.querySelector('input[type=range]');
 if(el!==range)range.value=value;
 if(el===range)parent.querySelector('input[type=number]').value=range.value;
 range.style.setProperty('--fill',100*(range.value-range.min)/(range.max-range.min)+'%')
}
function finishNumber(el,revert=false){
 const key=el.dataset.key;
 if(!key||!draft||!['settings','home'].includes(page))return;
 const value=el.valueAsNumber;
 if(!revert&&Number.isInteger(value)&&el.validity.valid&&value!==draft[key])change(key,value,false);
 el.value=draft[key];syncRange(el,draft[key])
}
document.addEventListener('input',e=>{
 const el=e.target,k=el.dataset.key||el.dataset.slide;
 if(!['settings','home'].includes(page)||!k||!['number','range'].includes(el.type))return;
 const value=el.valueAsNumber;
 if(el.type==='range'){
  // Keep the draft current even when the pointer leaves the track.
  draft[k]=value;
  dirty=autoStart!==startup||JSON.stringify(draft)!==JSON.stringify(cfg);
  saveError=false;
  if(k==='reserveGb')$('#free')?.classList.toggle('bad',free>=0&&free<value*1073741824);
  if(k==='replayDurationSeconds'&&!running&&$('.meter progress'))$('.meter progress').max=value;
  enableApply()
 }
 syncRange(el,el.validity.valid&&Number.isFinite(value)?value:draft[k])
});
document.addEventListener('focusout',e=>{
 const el=e.target;
 if(!el.matches('input[type=number]'))return;
 if(el.dataset.key)finishNumber(el);
 else if(editing&&!Number.isFinite(el.valueAsNumber))rangeUI()
});
document.addEventListener('keydown',e=>{
 const el=e.target;
 if(!el.matches?.('input[type=number]'))return;
 if(e.ctrlKey&&e.code==='KeyS'&&el.dataset.key){finishNumber(el);return}
 if(e.key!=='Enter'&&e.key!=='Escape')return;
 e.preventDefault();e.stopImmediatePropagation();
 if(e.key==='Escape'){
  if(el.dataset.key)finishNumber(el,true);
  else if(editing)rangeUI()
 }
 el.blur()
},true);
