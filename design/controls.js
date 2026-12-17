'use strict';
// A single backdrop-free listbox for the entire studio. Its source is always
// the underlying value control, including for dynamically discovered devices.
function motionTime(token){
 return parseFloat(getComputedStyle(document.documentElement).getPropertyValue(token))||0
}
function showPanel(p){
 const start=p.inert?getComputedStyle(p).opacity:0;
 p.motion?.cancel();p.hidden=false;p.inert=false;
 const duration=motionTime('--open');
 if(!duration)return;
 if(p.id==='tip')p.motion=p.animate([{opacity:start},{opacity:1}],{duration:180,easing:'cubic-bezier(.333,.667,.667,1)'});
 else p.motion=p.animate([{opacity:0,translate:'0 4px'},{opacity:1,translate:'0 0'}],{duration,easing:'cubic-bezier(.2,.6,.2,1)'})
}
function hidePanel(p){
 if(p.hidden||p.inert)return;
 const start=getComputedStyle(p).opacity;
 p.motion?.cancel();p.inert=true;
 const finish=()=>{p.hidden=true;p.classList.remove('finder');p.replaceChildren();p.inert=false};
 const duration=motionTime('--close');
 if(!duration)return finish();
 const a=p.motion=p.animate([{opacity:start},{opacity:0}],{duration:p.id==='tip'?125:duration,easing:'ease-out'});
 a.onfinish=()=>{if(p.motion===a)finish()}
}
function choice(key,value,items,label,id=''){
 const current=items.find(([k])=>String(k)===String(value))||items[0];
 return '<span class="choice"><select hidden tabindex="-1" '+(id?'id="'+id+'"':'data-key="'+key+'"')+' aria-label="'+esc(label)+'">'+options(value,items)+'</select>'+
 '<button type="button" class="field" aria-haspopup="listbox" aria-controls="choices" aria-expanded="false" aria-label="'+esc(label+(current?' · '+current[1]:''))+'" '+(!current?'disabled':'')+'><span class="trim">'+esc(current?.[1]||'')+'</span>'+icon('down')+'</button></span>'
}
function syncChoice(source){
 const button=source.nextElementSibling;
 const label=source.selectedOptions[0]?.textContent||'';
 button.disabled=source.disabled||!source.options.length;
 if(button.firstElementChild.textContent!==label)button.firstElementChild.textContent=label;
 button.setAttribute('aria-label',source.getAttribute('aria-label')+' · '+label);
 if(button.firstElementChild.scrollWidth>button.firstElementChild.clientWidth)button.dataset.tip=label;
 else delete button.dataset.tip
}
let activeChoice=null;
const choices=$('#choices');
function closeChoices(focus=false){
 if(!activeChoice)return;
 const {field}=activeChoice;activeChoice=null;
 field.setAttribute('aria-expanded','false');
 field.removeAttribute('aria-activedescendant');
 if(focus&&field.isConnected)field.focus({preventScroll:true});
 hidePanel(choices)
}
function highlight(i){
 const a=activeChoice;
 if(!a)return;
 const row=choices.children[i];if(!row)return;
 choices.querySelector('.pointed')?.classList.remove('pointed');
 row.classList.add('pointed');a.cursor=i;a.field.setAttribute('aria-activedescendant',row.id);
 const top=row.offsetTop,bottom=top+row.offsetHeight;
 if(top<choices.scrollTop+6)choices.scrollTop=top-6;
 else if(bottom>choices.scrollTop+choices.clientHeight-6)choices.scrollTop=bottom-choices.clientHeight+6
}
function openChoice(field,keyboard=false){
 if(activeChoice?.field===field)return closeChoices(true);
 closeChoices();dismiss();
 const source=field.previousElementSibling;
 if(!source.options.length||source.disabled)return;
 const pos=field.getBoundingClientRect();
 activeChoice={source,field,cursor:source.selectedIndex};
 field.setAttribute('aria-expanded','true');
 choices.setAttribute('aria-label',source.getAttribute('aria-label'));
 choices.innerHTML=Array.from(source.options,(o,i)=>'<div id="option-'+i+'" role="option" aria-selected="'+o.selected+'" aria-disabled="'+o.disabled+'" data-index="'+i+'"><span>'+esc(o.textContent)+'</span></div>').join('');
 choices.style.setProperty('--anchor',Math.ceil(pos.width)+'px');
 choices.dataset.menu=source.id;choices.hidden=false;
 const h=choices.offsetHeight,w=choices.offsetWidth;
 const x=Math.min(innerWidth-w-8,Math.max(8,Math.round(pos.left+(pos.width-w)/2)));
 const centered=pos.top+(pos.height-h)/2;
 const top=source.id==='rate'&&pos.top>h+14?pos.top-h-6:centered;
 const y=Math.min(innerHeight-h-8,Math.max(8,Math.round(top)));
 choices.style.left=x+'px';choices.style.top=y+'px';
 const selected=choices.children[source.selectedIndex];
 choices.scrollTop=selected?selected.offsetTop+selected.offsetHeight/2-h/2:0;
 if(keyboard)highlight(source.selectedIndex);
 showPanel(choices)
}
function pickOption(index){
 if(!activeChoice)return;
 const {source}=activeChoice;
 if(!source.isConnected||!source.options[index]||source.options[index].disabled)return;
 closeChoices(true);
 if(index===source.selectedIndex)return;
 source.selectedIndex=index;syncChoice(source);
 source.dispatchEvent(new Event('change',{bubbles:true}))
}
choices.addEventListener('pointermove',()=>choices.querySelector('.pointed')?.classList.remove('pointed'));
choices.addEventListener('click',e=>{
 const item=e.target.closest('[role=option]');
 if(item)pickOption(Number(item.dataset.index))
});
document.addEventListener('click',e=>{
 const field=e.target.closest?.('.field');
 if(field)openChoice(field,e.detail===0)
});
document.addEventListener('pointerdown',e=>{
 if(activeChoice&&!choices.contains(e.target)&&!activeChoice.field.contains(e.target))closeChoices()
},true);
document.addEventListener('scroll',e=>{if(activeChoice&&e.target!==choices)closeChoices()},true);
// The Windows snipping overlay takes focus. Keep the list until an explicit
// action inside the studio, so the overlay can capture its open state.
window.addEventListener('resize',()=>{closeChoices();dismiss()});
window.addEventListener('blur',dismiss);
document.addEventListener('keydown',e=>{
 const field=e.target.closest?.('.field');
 if(!activeChoice){
  if(field&&['ArrowDown','ArrowUp'].includes(e.key)){
   e.preventDefault();e.stopImmediatePropagation();openChoice(field,true)
  }
  return
 }
 if(e.metaKey||e.key==='Meta')return;
 const a=activeChoice,n=a.source.options.length;
 const next={ArrowDown:Math.min(n-1,a.cursor+1),ArrowUp:Math.max(0,a.cursor-1),Home:0,End:n-1};
 if(e.key in next)highlight(next[e.key]);
 else if(e.key==='Escape')closeChoices(true);
 else if(e.key==='Enter'||e.key===' ')pickOption(a.cursor);
 else if(e.ctrlKey&&!e.metaKey){closeChoices();return}
 else return;
 e.preventDefault();e.stopImmediatePropagation()
},true);
// Route transitions capture only the visible main viewport. Keep the rail and header live, and
// never start a navigation transition when a profile is acknowledged.
let transition;
function route(action,clipsOnly=false){
 closeChoices();
 // Ask before taking the old view snapshot, so the modal never gets composited twice.
 if(editing){
  if(exporting)return toast('Finish or cancel the export first.',true);
  return confirmBox('Close Editor?','Your selection and crop will be lost.','Continue',()=>{
   editing=false;action()
  })
 }
 if(!document.startViewTransition||!motionTime('--page'))return action();
 transition?.skipTransition();
 document.documentElement.classList.toggle('clips-only',clipsOnly);
 const current=transition=document.startViewTransition(action);
 current.ready.catch(()=>{}); // interrupted by a newer route
 current.finished.finally(()=>{if(current===transition){transition=null;document.documentElement.classList.remove("clips-only")}})
}

// Dwell is bound to the row rather than individual glyphs. No native tooltip
// is left underneath an open list, dialog, or in-progress navigation.
const tip=$('#tip');
let tipAnchor,tipTimer,detached=false;
function closeDetached(){
 if(detached){detached=false;send('hideHint')}
}
function hideTip(){
 clearTimeout(tipTimer);tipAnchor=null;closeDetached();hidePanel(tip)
}
function describe(anchor){
 if(!anchor.isConnected||activeChoice||!$('#pop').hidden||$('dialog').open)return;
 const rect=anchor.getBoundingClientRect();
 const row=anchor.dataset.help,description=row||anchor.dataset.tip;
 if(!description||anchor.classList.contains('trim')&&anchor.scrollWidth<=anchor.clientWidth&&anchor.textContent===description)return;
 const title=row?anchor.firstElementChild.textContent:'',card=overlayBitmap(title,description);
 if(row&&(rect.left>innerWidth/2||anchor.classList.contains('setting'))){
  detached=true;
  send('rowHint',{title,y:rect.top+rect.height/2,...overlayData(card)});
  return
 }
 tip.replaceChildren(card);tip.hidden=false;
 const w=tip.offsetWidth,h=tip.offsetHeight;
 let left=rect.left+(rect.width-w)/2,top=rect.bottom-2;
 if(row){
  // Measure from the panel edge. Canvas shadows occupy 10px on both sides.
  const panel=anchor.closest('.surface')?.getBoundingClientRect()||rect;
  left=panel.right+5+w<=innerWidth?panel.right+5:panel.left-w-5;
  top=rect.top+(rect.height-h)/2
 }else if(top+h>innerHeight-8)top=rect.top-h+2;
 tip.style.left=Math.round(Math.max(8,Math.min(innerWidth-w-8,left)))+'px';
 tip.style.top=Math.round(Math.max(8,Math.min(innerHeight-h-8,top)))+'px';
 showPanel(tip)
}
document.addEventListener('pointerover',e=>{
 const anchor=e.target.closest?.('[data-help]')||e.target.closest?.('[data-tip]');
 if(anchor===tipAnchor||e.buttons)return;
 hideTip();
 if(!anchor)return;
 tipAnchor=anchor;
 tipTimer=setTimeout(()=>describe(anchor),350)
});
for(const event of ['pointerdown','keydown','scroll','blur','resize'])window.addEventListener(event,hideTip,true);
document.addEventListener('pointerleave',hideTip);
