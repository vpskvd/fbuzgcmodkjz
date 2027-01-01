let clips=null,free=-1,stars=[],search='',game='',onlyStar=false,sort='new',limit=48;
const details=new Map(),pending=new Set();

const dateText=t=>new Date(t).toLocaleString('en-US',{day:'numeric',month:'short',hour:'2-digit',minute:'2-digit',year:'numeric'});
const getClip=id=>clips?.find(c=>c.id===id);
const observer=new IntersectionObserver(items=>{
 for(const x of items)if(x.isIntersecting){
  const id=x.target.dataset.clip;
  if(!details.has(id)&&!pending.has(id)){pending.add(id);send('meta',{id})}
  observer.unobserve(x.target);
 }
},{rootMargin:'140px'});
const art='<svg class="art" viewBox="0 0 56 52" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round"><path d="M8 16V9q0-3 3-3h26q3 0 3 3v3" transform="rotate(-9 30 28)"/><rect x="7" y="13" width="44" height="32" rx="6"/><path d="m25 22 11 7-11 7Z" stroke="var(--accent)"/></svg>';
function empty(title,note,cta='',center=false){return '<div class="empty '+(center?'center':'')+'">'+art+'<div><h3>'+esc(title)+'</h3><p>'+esc(note)+'</p></div>'+cta+'</div>'}
const clipDate=t=>new Date(t).toLocaleString('en-US',{day:'numeric',month:'short',hour:'2-digit',minute:'2-digit',hourCycle:'h23'});
function tile(c){
 let meta=details.get(c.id),fav=stars.includes(c.id);
 return '<article class="clip" data-clip="'+c.id+'"><button class="poster" data-do="open:'+c.id+'" aria-label="Open '+esc(c.name)+'">'+
 (meta?.poster?'<img loading="lazy" decoding="async" alt="" src="'+meta.poster+'">':meta?.error?'Preview unavailable':icon('film'))+
 '<span class="play">'+icon('play',true)+'</span>'+(meta?.seconds?'<time>'+time(Math.round(meta.seconds))+'</time>':'')+(fav?'<span class="pin">'+icon('star',true)+'</span>':'')+
 '</button><div class="split"><div class="grow"><strong class="trim" data-tip="'+esc(gameTitle(c.game))+'">'+esc(gameName(c.game))+(c.name.includes('_compressed')?' · Compressed':c.name.includes('_cut')?' · Edit':'')+'</strong><small class="clip-meta" data-tip="'+dateText(c.date)+'"><span>'+clipDate(c.date)+'</span><span>'+size(c.bytes)+'</span></small></div>'+ib('options:'+c.id,'more','Clip actions')+'</div></article>'
}
function listing(){
 return '<div class="split heading"><div><h1>'+(onlyStar?'Favorites':'All Clips')+'</h1><p class="micro" id="summary"></p></div><div class="bar">'+ib('scan','refresh','Refresh library')+btn('folder','Clips Folder','')+'</div></div>'+
 '<div class="strip"><div class="search">'+icon('search')+'<input autocomplete="off" type="search" placeholder="Search" aria-label="Search" id="search" value="'+esc(search)+'"></div>'+choice('','',[],'Category','games')+choice('',sort,[['new','Newest First'],['old','Oldest First'],['size','Largest First']],'Sort by','sort')+'</div><div id="results"></div><div class="foot"></div>'
}
function drawClips(){
 const home=page==='home',result=$('#results');if(!result){diskInfo();return}
 $('#view').classList.toggle('hasClips',!!(home&&clips?.length));
 observer.disconnect();
 if(!clips){result.innerHTML='<p>Scanning clips…</p>';return}
 let list=clips;
 if(!home){
  const groups=[...new Set(clips.map(c=>c.game))].sort();
  if(!groups.includes(game))game='';
  const counts=new Map();
  for(const g of groups)counts.set(gameName(g),1+(counts.get(gameName(g))||0));
  $('#games').innerHTML=options(game,[['','All Categories'],...groups.map(g=>[g,counts.get(gameName(g))>1?gameTitle(g):gameName(g)])]);
  syncChoice($('#games'));syncChoice($('#sort'));
  const q=search.toLowerCase().trim(),compact=titleKey(q);
  list=clips.filter(c=>(!onlyStar||stars.includes(c.id))&&(!game||game===c.game)&&(!q||(gameTerms(c.game)+' '+c.name).toLowerCase().includes(q)||compact&&displayGame(c.game).terms.includes(compact)));
  if(sort==='old')list.reverse();if(sort==='size')list.sort((a,b)=>b.bytes-a.bytes);
  $('#summary').textContent=list.length+' of '+clips.length+' '+(clips.length===1?'clip':'clips')+'   ·   '+size(list.reduce((s,c)=>s+c.bytes,0));
 }
 if(!list.length){
  result.innerHTML=onlyStar&&!game&&!search.trim()?empty('No Favorites Yet','Use the clip menu to add a favorite.',btn('allClips','All Clips',''),true):clips.length?empty('No Matches','Try a different search or filter.',btn('reset','Reset Filters'),true):
  empty('No Clips Yet',home?'Save a replay while playing to see it here.':'Save a replay or open a folder of MP4 clips.',home?btn('folder','Open Folder','','outline'):btn('prefs:storage','Choose Folder','','main'),!home);
 }else{
  result.innerHTML='<div class="tiles '+(home?'recent':'')+'">'+list.slice(0,home?3:limit).map(tile).join('')+'</div>'+(!home&&list.length>limit?btn('more','Show More','','limit'):'');
  $$('[data-clip]').forEach(x=>observer.observe(x))
 }
 if($('.foot'))$('.foot').innerHTML='<span class="trim" data-tip="'+esc(cfg.saveDestination)+'">'+esc(cfg.saveDestination.split(/[\\/]/).filter(Boolean).pop()||cfg.saveDestination)+'</span><span class="grow"></span><span class="'+(free>=0&&free<cfg.reserveGb*1073741824?'warn':'')+'">'+(free<0?'Disk unavailable':'Free '+size(free))+'</span>'
}
function onMeta(data){
 pending.delete(data.id);
 if(data.missing||!getClip(data.id))return;
 details.set(data.id,data);
 if(details.size>64)details.delete(details.keys().next().value);
 const card=$('[data-clip="'+data.id+'"]');if(card&&getClip(data.id)){
   const t=document.createElement('template');t.innerHTML=tile(getClip(data.id));
   card.querySelector('.poster').innerHTML=t.content.querySelector('.poster').innerHTML;
 }
}
function clipOptions(id,x,y){
 const c=getClip(id);if(!c)return;
 popup(btn('open:'+id,'Play','')+btn('edit:'+id,'Edit','')+btn('compress:'+id,'Compress','')+btn('star:'+id,stars.includes(id)?'Remove From Favorites':'Add To Favorites','')+btn('reveal:'+id,'Show In Folder','')+btn('delete:'+id,'Move To Bin…','','bad'),x,y)
}
function deleteClip(id){
 let c=getClip(id);if(!c)return;
 confirmBox('Move To The Recycle Bin?','<p class="break">'+esc(c.name)+'.mp4</p><p>'+size(c.bytes)+' · '+dateText(c.date)+'</p>','Move To Bin',()=>{if(page==='watch')go('library',null,true);send('delete',{id})},true)
}
document.addEventListener('contextmenu',e=>{const el=e.target.closest('[data-clip]');if(el){e.preventDefault();clipOptions(el.dataset.clip,e.clientX,e.clientY)}});
document.addEventListener('input',e=>{if(e.target.id==='search'){search=e.target.value;limit=48;drawClips()}});
document.addEventListener('change',e=>{if(e.target.id==='games'||e.target.id==='sort'){game=$('#games').value;sort=$('#sort').value;limit=48;drawClips()}});
