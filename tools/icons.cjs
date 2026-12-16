// Font Awesome Free 6.7.2, Fonticons Inc, CC BY 4.0. Use the upstream metadata file as input.
const fs=require('node:fs'),metadata=JSON.parse(fs.readFileSync(process.argv[2],'utf8'));
const names={record:'crosshairs',grid:'images',settings:'gear',folder:'folder-open',save:'floppy-disk',mic:'microphone',sound:'volume-high',mute:'volume-xmark',monitor:'desktop',game:'gamepad',play:'play',pause:'pause',stop:'stop',film:'clapperboard',right:'arrow-right',back:'arrow-left',chev:'chevron-right',down:'chevron-down',close:'xmark',yes:'check',plus:'plus',star:'star',refresh:'rotate-right',more:'ellipsis',bin:'trash-can',clock:'clock',key:'keyboard',drive:'layer-group',search:'magnifying-glass',expand:'expand',cut:'scissors',warn:'triangle-exclamation',info:'circle-info',crop:'crop-simple',chip:'microchip',exit:'power-off',tray:'window-minimize',user:'circle-user',min:'minus',max:'expand',restore:'compress',video:'video',controls:'sliders',library:'image',undo:'rotate-left',headphones:'headphones',clip:'circle-play',wind:'wind',rain:'droplet',snow:'snowflake',water:'water',bolt:'bolt',mouse:'computer-mouse',world:'earth-europe',person:'user',ext:'puzzle-piece',code:'code',arrowL:'chevron-left',check:'check',copy:'clone',brush:'paintbrush',expand2:'up-right-and-down-left-from-center',cube:'cube',bind:'link',eye:'eye',sync:'arrows-rotate'};
const data={};
for(const [key,name] of Object.entries(names)){
 const {width,height,path}=metadata[name].svg.solid;
 if(!Number.isInteger(width)||!Number.isInteger(height)||!/^[a-zA-Z0-9 ,.\-]+$/.test(path))throw Error(name);
 data[key]=[width,height,path]
}
fs.writeFileSync('src/ui/icons.js','// Font Awesome Free 6.7.2, Fonticons Inc, CC BY 4.0. See licenses/Font-Awesome.txt.\nconst glyphs='+JSON.stringify(data)+';\n')
