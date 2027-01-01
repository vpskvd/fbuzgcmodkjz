'use strict';
// One notification queue for the studio. Align the right edge, stack from the top.
function notifyUser(text,{title='Retracement',error=false,lifetime=error?3600:2000}={}){
 let root=document.querySelector('#toast');
 if(!root){root=document.createElement('div');root.id='toast';root.role='status';document.body.append(root)}
 if(root.hidden){root.replaceChildren();root.hidden=false}
 const note=document.createElement('div');note.className='toast-item'+(error?' is-error':'');
 const glyph=document.createElement('img');glyph.className='toast-art';glyph.src='mark.png';glyph.alt='';glyph.draggable=false;
 const body=document.createElement('div');body.className='toast-content';
 const heading=document.createElement('strong');heading.textContent=title;
 const caption=document.createElement('span');caption.textContent=text;body.append(heading,caption);
 note.append(glyph,body);
 const motion=()=>!matchMedia('(prefers-reduced-motion: reduce)').matches;
 const duration=()=>motion()?125:0;
 const curve='cubic-bezier(0.33333333,1,0.66666667,1)';
 let timer,closed=false;
 function remove(){
  if(closed)return;closed=true;clearTimeout(timer);
  note.classList.add('gone');
  setTimeout(()=>{
   if(!note.isConnected)return;
   const frames=[...root.children].map(c=>[c,c.getBoundingClientRect().top]);note.remove();
   if(motion())for(const [el,y] of frames)if(el.isConnected){
    const shift=y-el.getBoundingClientRect().top;
    if(shift)el.animate([{translate:'0 '+shift+'px'},{translate:'0 0'}],{duration:duration(),easing:curve})
   }
   if(!root.childElementCount)root.hidden=true
  },duration())
 }

 const close=document.createElement('button');close.dataset.tip='Dismiss';close.setAttribute('aria-label','Dismiss');close.className='toast-close';close.innerHTML=icon('close');close.onclick=remove;note.append(close);
 const existing=[...root.children];
 if(existing.length>=4)existing[0].remove();
 root.append(note);
 note.getBoundingClientRect();note.classList.add('visible');
 let remaining=lifetime,since=performance.now();
 timer=setTimeout(remove,remaining);
 note.onpointerenter=()=>{
  if(!timer||closed)return;
  clearTimeout(timer);timer=null;
  remaining=Math.max(0,remaining-(performance.now()-since))
 };
 note.onpointerleave=()=>{
  if(closed||timer)return;
  since=performance.now();timer=setTimeout(remove,remaining)
 };
 return remove
}
