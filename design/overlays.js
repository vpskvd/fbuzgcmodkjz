'use strict';
// A single WebView text rasterizer for help inside and beyond the viewport.
// The extra 10 CSS pixels are transparent space for the shadow.
function overlayBitmap(title,copy,notice=false,error=false){
 const scale=Math.min(5,devicePixelRatio),canvas=document.createElement('canvas'),g=canvas.getContext('2d');
 const css=getComputedStyle(document.documentElement),color=k=>css.getPropertyValue('--'+k).trim();
 const font=weight=>weight+' 13px '+getComputedStyle(document.body).fontFamily;
 const px=n=>Math.round(n*scale)/scale;
 const lines=(value,weight,width)=>{
  g.font=font(weight);const rows=[];
  for(const para of value.split('\n')){
   let line='';
   for(const chunk of para.split(/(\s+)/)){
    let part=chunk;
    if(g.measureText(line+part).width>width&&line){rows.push(line.trimEnd());line='';part=part.trimStart()}
    for(const c of part){
     if(g.measureText(line+c).width>width&&line){rows.push(line);line=''}
     line+=c
    }
   }
   if(line)rows.push(line.trimEnd())
  }
  return rows
 };
 g.font=font(400);
 const width=notice?310:title?250:Math.min(266,Math.ceil(g.measureText(copy).width)+24);
 const x=notice?66:11,inner=width-x-11,head=lines(title,600,inner),body=lines(copy,400,inner);
 const lineHeight=17,spacing=head.length?3:0,ink=(head.length+body.length)*lineHeight+spacing;
 const height=Math.max(notice?66:0,ink+(title?18:14));
 canvas.width=Math.round((width+20)*scale);canvas.height=Math.round((height+20)*scale);
 canvas.style.width=canvas.width/scale+'px';canvas.style.height=canvas.height/scale+'px';
 g.scale(scale,scale);g.translate(10,10);
 g.shadowColor='#03040c60';g.shadowBlur=8*scale;g.shadowOffsetY=scale;
 // The detached window receives premultiplied pixels. Apply transparency
 // to the panel only, keeping text and glyphs sharp on bright desktops.
 const solid=matchMedia('(prefers-reduced-transparency: reduce), (forced-colors: active)').matches;
 g.beginPath();g.roundRect(0,0,width,height,notice?14:10);
 g.globalAlpha=solid ? 1 : notice ? .78 : .9;
 g.fillStyle=color('surface');g.fill();
 g.globalAlpha=1;g.shadowColor='transparent';
 // Desktop art is added by RowHint from the same packaged mark.png.
 let baseline=(height-ink)/2+13+(notice?1:0);
 for(const [list,weight,key] of [[head,600,'text'],[body,400,title?'sub':'text']]){
  g.fillStyle=color(notice&&error&&weight===600?'bad':key);g.font=font(weight);
  for(const line of list){g.fillText(line,px(x),px(baseline));baseline+=lineHeight}
  baseline+=spacing
 }
 return canvas
}
function overlayData(canvas){
 return {png:canvas.toDataURL(),scale:Math.min(5,devicePixelRatio),still:!motionTime('--open')}
}
function desktopNotice(d){
 const glass=!matchMedia('(prefers-reduced-transparency: reduce), (forced-colors: active)').matches;
 send('desktopNotice',{...overlayData(overlayBitmap(noticeTitle(d.error,d.saved),d.text,true,d.error)),glass})
}
async function prepareTray({labels,dpi,revision}){
 const scale=dpi/96,cell=Math.ceil(24*scale);
 const font='400 '+(13*scale)+'px '+getComputedStyle(document.body).fontFamily;
 await document.fonts.load(font);
 const canvas=document.createElement('canvas');
 canvas.width=Math.ceil(154*scale);canvas.height=cell*labels.length*2;
 const g=canvas.getContext('2d'),css=getComputedStyle(document.documentElement);
 g.font=font;g.textRendering='geometricPrecision';g.letterSpacing=(.1*scale)+'px';
 const baseline=Math.round((cell+g.measureText('R').actualBoundingBoxAscent)/2);
 let row=0;
 for(const color of ['--text','--quiet']){
  g.fillStyle=css.getPropertyValue(color).trim();
  for(const name of labels)g.fillText(name,0,baseline+cell*row++)
 }
 send('trayType',{dpi,revision,png:canvas.toDataURL()})
}
