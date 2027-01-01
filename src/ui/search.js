'use strict';
// A result points to a setting, never an action that can change it.
let found=[];
const fold=s=>s.toLowerCase().normalize('NFKD').replace(/\p{M}/gu,'').replace(/[^\p{L}\p{N}]+/gu,' ').trim();
function catalog(){
 const game=draft.captureTarget==='SpecificWindows';
 const rows=[];
 function section(name,route,ico,aliases,items){
  rows.push({name,route,ico,aliases,group:''});
  for(const [label,target,synonyms] of items){
   const selector=target.startsWith('.')||target.startsWith('#')||target.startsWith('[')?target:'[data-key="'+target+'"]';
   rows.push({name:label,route,ico,selector,group:name,aliases:synonyms+' '+name})
  }
 }
 section('Replay','home','record','capture settings',[
  ['Video Source','captureTarget','display monitor screen game window capture target'],
  ['Instant Replay','#arm','record recording enable buffer start stop'],
  ...(game?[['Client Area Only','captureClientArea','title bar frame'],['Related Windows','captureSecondaryWindows','secondary']]:
  [['Display','captureMonitorIndex','monitor screen resolution'],['Capture Method','captureMethod','dxgi wgc windows graphics']]),
  ['Mouse Cursor','captureCursor','pointer hide'],['Duration','replayDurationSeconds','time length seconds buffer'],
  ['Quality','qualityPreset','bitrate mbps low balanced high video compression'],
  ['Frame Rate','frameRate','fps frames per second framerate 30 60 120 video'],
  ['Encoder','encoderChoice','cpu gpu hardware software acceleration h264 codec video'],
  ['Buffered','#clock','buffer time length'],['Memory','#memory','ram buffer usage'],['Dropped Frames','#drops','performance statistics']
 ]);
 section('Games','section:games','game','game detection application rules settings',[
  ['Built-In Catalog','.prefs .setting','supported games automatic detection'],
  ['Custom Rules','#gameName','add game exe executable title window match']
 ]);
 section('Audio','section:audio','headphones','volume settings sound voice input',[
  [game?'Game Audio':'System Audio','recordSystemAudio','desktop sound output loopback'],
  ['Audio Source',draft.recordSystemAudio&&hw.perApp?'[data-do^="set:systemAudioMode:"]':'recordSystemAudio','select apps program process'],
  ['Microphone','recordMicrophone','mic input voice record'],
  ['Microphone Device',draft.recordMicrophone?'microphone':'recordMicrophone','mic default voice input'],
  ['Noise Suppression',draft.recordMicrophone?'micSuppression':'recordMicrophone','noise reduction denoise rnnoise mic voice filter шумоподавление'],
  ['Available Devices','[data-do=hardware]','refresh microphone']
 ]);
 section('Application','section:app','controls','settings general preferences',[
  ['Save Replay','[data-do=pick]','key hotkey shortcut ctrl shift clip save'],
  ['Start With Windows','startup','launch login boot startup'],['Close To Tray','closeToTray','background minimize'],
  ['Desktop Notifications','notify','notification toast alert'],
  ['Theme','[data-do^="set:theme:"]','light dark color appearance system interface style'],
  ['Diagnostic Log','debugLogging','debug logs'],
  ['Check Update','[data-do=checkUpdate]','updates version latest github release install']
 ]);
 section('Storage','section:storage','drive','disk recordings space settings',[
  ['Clips Folder','[data-do=browse]','location directory change path destination save files'],
  ['Free Space Reserve','reserveGb','limit gb disk minimum'],
  ['Current Library','[data-do=folder]','open folder used size']
 ]);
 section('Library','library','library','media videos',[]);
 section('All Clips','allClips','film','media recordings history play edit crop trim',[]);
 section('Favorites','favorites','star','starred saved favorites library',[]);
 return rows
}
// A single inserted, deleted, swapped or substituted character in a long word.
function near(a,b){
 if(a.length<4||Math.abs(a.length-b.length)>1)return false;
 let i=0;while(i<a.length&&a[i]===b[i])i++;
 if(a.length===b.length)return a.slice(i+1)===b.slice(i+1)||a[i]===b[i+1]&&a[i+1]===b[i]&&a.slice(i+2)===b.slice(i+2);
 return a.length>b.length?a.slice(i+1)===b.slice(i):a.slice(i)===b.slice(i+1)
}
function ranked(q){
 const words=q.split(' ');
 const matches=catalog().map(row=>{
  const label=fold(row.name),all=label+' '+fold(row.aliases),tokens=all.split(' ');
  let score=label===q?100:label.startsWith(q)?60:label.includes(q)?36:0;
  for(const part of words){
   if(tokens.includes(part))score+=20;
   else if(tokens.some(t=>t.startsWith(part)))score+=10;
   else if(part.length>=2&&all.includes(part))score+=5;
   else if(tokens.some(t=>near(part,t)))score++;
   else return null
  }
  return {...row,score}
 }).filter(Boolean).sort((a,b)=>b.score-a.score);
 let hits=0;
 for(const c of clips||[]){
  const label=gameName(c.game)+' · '+c.name,t=fold(label+' '+gameTerms(c.game));
  if(!words.every(w=>t.includes(w)))continue;
  matches.push({name:label,group:'Library',route:'open:'+c.id,ico:'film'});
  if(++hits===20)break
 }
 return matches
}
function finder(){
 closeChoices();hideTip();
 popup('<input type="search" id="find" placeholder="Search" aria-label="Search" maxlength="96" autocomplete="off">'+ib('closeFind','close','Close search')+'<div id="matches" role="listbox"></div>',0,0,'finder');
 const input=$('#find'),list=$('#matches');
 let cursor=0;
 function point(i){
  if(!found.length)return;
  list.children[cursor]?.classList.remove('pointed');
  cursor=(i+found.length)%found.length;
  const hit=list.children[cursor];hit.classList.add('pointed');hit.scrollIntoView({block:'nearest'});
  input.setAttribute('aria-activedescendant',hit.id)
 }
 input.oninput=()=>{
  const q=fold(input.value);found=q?ranked(q):[];cursor=0;
  list.innerHTML=found.map((r,i)=>'<button role="option" id="hit'+i+'" data-do="jump:'+i+'">'+icon(r.ico)+'<span class="trim">'+esc(r.name)+'</span><small>'+esc(r.group)+'</small></button>').join('')||(q?'<p>No matches</p>':'');
  if(found.length)point(0)
 };
 input.onkeydown=e=>{
  if(e.key==='ArrowDown'||e.key==='ArrowUp'){e.preventDefault();point(cursor+(e.key==='ArrowDown'?1:-1))}
  if(e.key==='Enter'){e.preventDefault();list.children[cursor]?.click()}
 };
 input.oninput();input.focus()
}
function jumpResult(i){
 const hit=found[i];if(!hit)return;
 if(!hit.selector){const action=document.createElement('button');action.dataset.do=hit.route;return run(action)} 
 const tab=hit.route.split(':')[1];
 const open=()=>{
  go(tab?'settings':'home',tab);
  const el=$(hit.selector);if(!el)return;
  const row=el.closest('.control,.setting,.block,.choice')||el;
  row.scrollIntoView({block:'nearest'});
  const ms=motionTime('--page');
  if(ms)row.animate([{backgroundColor:'var(--highlight)'},{backgroundColor:'transparent'}],{duration:900,delay:ms,easing:'ease-in'})
 };
 if(exporting)return toast('Finish or cancel the export first.',true);
 if(editing)return confirmBox('Close Editor?','Your selection and crop will be lost.','Continue',()=>{editing=false;route(open)});
 route(open)
}
