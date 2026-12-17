'use strict';
const $=q=>document.querySelector(q), $$=q=>[...document.querySelectorAll(q)];
const esc=v=>String(v??'').replace(/[<>&"']/g,t=>({'<':'&lt;','>':'&gt;','&':'&amp;','"':'&quot;',"'":'&#39;'}[t]));
// Optical 16 px masters. Straight edges land on whole pixels at 100%.
const transport={
 play:'<path fill="currentColor" stroke="none" d="M4 3.25q0-1.42 1.3-.72l8.1 4.7q1.25.77 0 1.54l-8.1 4.7q-1.3.7-1.3-.72Z"/>',
 pause:'<g fill="currentColor" stroke="none"><rect x="3" y="2" width="4" height="12" rx="1"/><rect x="9" y="2" width="4" height="12" rx="1"/></g>',
 sound:'<path stroke="none" fill="currentColor" d="M1 6q0-1 1-1h2l3-2.5q1-.7 1 .55v9.9q0 1.25-1 .55L4 11H2q-1 0-1-1Z"/><path d="M10.5 5.5a4 4 0 0 1 0 5M12.8 3.1a7.1 7.1 0 0 1 0 9.8"/>',
 mute:'<path stroke="none" fill="currentColor" d="M1 6q0-1 1-1h2l3-2.5q1-.7 1 .55v9.9q0 1.25-1 .55L4 11H2q-1 0-1-1Z"/><path d="m10.5 6 4 4m0-4-4 4"/>',
 expand:'<path d="M2 6V2h4m4 0h4v4m0 4v4h-4m-4 0H2v-4"/>',
 restore:'<path d="M2 6h4V2m4 0v4h4m0 4h-4v4m-4 0v-4H2"/>',
 undo:'<path d="M2 2.5v4h4M2.3 6.2A5.75 5.75 0 1 1 3.2 11"/>',
 folder:'<path d="M1.5 12V3.5h5l1.5 2h5v2M1.5 13l2-5.5h11l-2 5.5Z"/>',
 star:'<path d="m8 1.5 2.1 4.2 4.6.7-3.35 3.25.8 4.6L8 12.1l-4.15 2.15.8-4.6L1.3 6.4l4.6-.7Z"/>',
 bin:'<path d="M2 4h12M6 4V2h4v2M3.5 4l.7 10h7.6l.7-10M6.5 7v4m3-4v4"/>'
};
function icon(k,filled=false){
 if(Object.hasOwn(transport,k))return '<svg class="glyph transport" aria-hidden="true" viewBox="0 0 16 16" stroke="currentColor" fill="none" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">'+transport[k]+'</svg>';
 if(!k)return '';
 if(k==='refresh')return '<svg class="glyph" aria-hidden="true" viewBox="0 0 16 16" stroke="currentColor" fill="none" stroke-width="1.7" stroke-linejoin="round" stroke-linecap="round"><path d="M13.5 6A5.85 5.85 0 1 0 13 11M13.5 2.5V6H10"/></svg>';
 if(k==='save')return '<svg class="glyph save-icon" aria-hidden="true" viewBox="0 0 12 12" fill="currentColor"><path fill-rule="evenodd" d="M1.5 0H9l3 3v7.5Q12 12 10.5 12h-9Q0 12 0 10.5v-9Q0 0 1.5 0ZM2 1.5v3h6v-3ZM6 7a1.65 1.65 0 1 0 0 3.3A1.65 1.65 0 1 0 6 7Z"/></svg>';
 const [w,h,path]=glyphs[k]||glyphs.info;
 return '<svg aria-hidden="true" viewBox="0 0 '+w+' '+h+'" class="glyph" fill="currentColor"><path d="'+path+'"/></svg>'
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
function confirmBox(title,body,ok,action,danger=false){
 let d=$('dialog');if(d.open)return;
 transition?.skipTransition();hideTip();
 d.innerHTML='<h2 id="modalTitle">'+esc(title)+'</h2><div>'+body+'</div><footer>'+btn('dismiss','Cancel','','bare','','autofocus')+btn('accept',ok,'',danger?'danger':'main')+'</footer>';answer=action;d.showModal();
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
