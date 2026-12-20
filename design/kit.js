'use strict';
const $=q=>document.querySelector(q), $$=q=>[...document.querySelectorAll(q)];
const esc=v=>String(v??'').replace(/[<>&"']/g,t=>({'<':'&lt;','>':'&gt;','&':'&amp;','"':'&quot;',"'":'&#39;'}[t]));
// Use the bundled CC BY 4.0 Font Awesome Free solid paths at native aspect.
const transport=new Set(['play','pause','sound','mute','expand','restore','undo','folder','star','bin']);
function icon(k){
 if(!k)return '';
 const [w,h,path]=glyphs[k]||glyphs.info;
 const type=transport.has(k)?' transport':k==='save'?' save-icon':'';
 return '<svg aria-hidden="true" viewBox="0 0 '+w+' '+h+'" class="glyph'+type+'" fill="currentColor"><path d="'+path+'"/></svg>'
}
function btn(act,label,ico='',style='',title='',attrs=''){
 return '<button data-do="'+esc(act)+'" class="'+style+'" '+(title?'data-tip="'+esc(title)+'" aria-label="'+esc(title)+'"':'')+' '+attrs+'>'+icon(ico)+(style==='more'?'<span class="label">'+esc(label)+'</span>':esc(label))+'</button>';
}
const ib=(act,k,title,cls='')=>btn(act,'',k,'square bare '+cls,title);
const seg=(key,v,items)=>'<div class="segments" style="--tabs:'+items.length+';--at:'+Math.max(0,items.findIndex(([id])=>id===v))+'">'+items.map(([id,text])=>btn('set:'+key+':'+id,text,'',id===v?'chosen':'','','aria-pressed="'+(v===id)+'"')).join('')+'</div>';
const options=(value,items)=>items.map(([id,label])=>'<option value="'+esc(id)+'" '+(value===id?'selected':'')+'>'+esc(label)+'</option>').join('');
const select=(key,v,items,label)=>choice(key,v,items,label);
const toggle=(key,val,label)=>'<input class="switch" type="checkbox" role="switch" aria-label="'+esc(label)+'" data-key="'+key+'" '+(val?'checked':'')+'>';
const setting=(label,note,control)=>'<div class="setting"'+(note?' data-help="'+esc(note)+'"':'')+'><div><strong>'+esc(label)+'</strong></div>'+control+'</div>';
const pad=v=>String(v).padStart(2,'0');
function time(s,prec=false){s=Math.max(0,Number(s)||0);if(prec)s=Math.round(s*100)/100;return (s>=3600?Math.floor(s/3600)+':':'')+pad(Math.floor(s/60)%60)+':'+pad(Math.floor(s)%60)+(prec?'.'+pad(Math.round(s*100)%100):'')}
function size(b){if(b<0)return '—';const n=b>=1073741824?3:b>=1048576?2:1;return (b/1024**n).toLocaleString('en-US',{maximumFractionDigits:1})+' '+['','KB','MB','GB'][n]}
const send=(op,data={})=>chrome.webview.postMessage({op,...data});
let answer,toastTimer;
function closeConfirmation(accept){
 const d=$('dialog');
 if(!d.open||d.hasAttribute('data-update')||d.classList.contains('closing'))return;
 const callback=accept?answer:null;answer=null;
 const finish=()=>{
  if(!d.open||d.hasAttribute('data-update'))return;
  d.close();d.oncancel=null;d.classList.remove('closing');callback?.()
 };
 if(!motionTime('--close'))return finish();
 d.classList.add('closing');
 const exit=d.getAnimations().find(a=>a.animationName==='modal-out');
 if(exit)exit.finished.then(finish,finish);else finish()
}
function confirmBox(title,body,ok,action,danger=false){
 let d=$('dialog');if(d.open)return;
 transition?.skipTransition();hideTip();
 d.innerHTML='<h2 id="modalTitle">'+esc(title)+'</h2><div>'+body+'</div><footer>'+btn('dismiss','Cancel','','bare','','autofocus')+btn('accept',ok,'',danger?'danger':'main')+'</footer>';answer=action;
 d.classList.remove('closing');
 d.oncancel=e=>{e.preventDefault();closeConfirmation(false)};
 d.showModal();
}
function noticeTitle(error,saved){return error?'Retracement · Attention':saved?'Library':'Retracement'}
function toast(text,error=false,saved=false){
 return notifyUser(text,{title:noticeTitle(error,saved),error})
}
function popup(html,x,y,style=''){
 const p=$('#pop');
 closeChoices();
 p.className='pop '+style;p.innerHTML=html;p.hidden=false;
 const left=Math.max(8,Math.min(innerWidth-p.offsetWidth-8,x));
 const top=Math.max(8,Math.min(innerHeight-p.offsetHeight-8,y));
 p.style.left=left+'px';p.style.top=top+'px';
 showPanel(p);
 if(style!=='finder')p.querySelector('button:not(:disabled)')?.focus({preventScroll:true});
}
function dismiss(){hidePanel($('#pop'))}
document.addEventListener('pointerdown',e=>{if(!e.target.closest('#pop'))dismiss()});
document.addEventListener('scroll',e=>{if(!$('#pop').contains(e.target))dismiss()},true);
window.addEventListener('resize',dismiss);
