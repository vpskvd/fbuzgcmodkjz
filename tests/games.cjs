// Run with node tests/games.cjs. No network or user profile is involved.
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const vm=require('node:vm');
const read=f=>fs.readFileSync(path.resolve(__dirname,'..',f),'utf8').replace(/^\uFEFF/,'');
const sandbox={};
vm.runInNewContext(read('src/ui/games.js')+'\nthis.api={gameName,gameTitle,gameTerms,setTitles,gameAliases,titleKey}',sandbox);
const {gameName,gameTitle,gameTerms,setTitles,gameAliases,titleKey}=sandbox.api;
const rows=gameAliases.split('\n'),seen=new Map();
for(const row of rows){
 const [short,...names]=row.split('|');
 for(const name of names){
  assert.equal(gameName(name),short,name);
  assert.equal(gameName(name.toLowerCase()),short);
  assert.ok(gameTerms(name).includes(short));
  const key=titleKey(name);
  if(seen.has(key))assert.equal(seen.get(key),short,key);
  seen.set(key,short);
 }
}
const games=JSON.parse(read('src/assets/games.json'));
const all=[...new Set(games.map(g=>g.Name))];
let shorter=0,long=0,fitted=0;
for(const name of all){
 assert.ok(gameName(name).trim().length>0);
 if(gameName(name).length<name.length)shorter++;
 if(name.length>21){long++;if(gameName(name).length<=21)fitted++}
}
for(const [exe,label] of Object.entries({'csgo.exe':'CS:GO','cs2.exe':'CS2','gta5_enhanced.exe':'GTA V','gta5.exe':'GTA V','wuthering waves.exe':'WUWA','zenlesszonezero.exe':'ZZZ'})){
 const entry=games.find(g=>g.Executable.toLowerCase()===exe);
 assert.ok(entry,exe);
 const folder=entry.Name.toLowerCase().replace(/:/g,'');
 setTitles([{folder,title:entry.Name}]);
 assert.equal(gameName(folder),label);
 assert.equal(gameTitle(folder),entry.Name);
 assert.ok(gameTerms(folder).includes(entry.Name));
}
setTitles([{folder:'my custom',title:'My cuSTom'}]);
assert.equal(gameTitle('my custom'),'My cuSTom');
assert.equal(gameName('desktop'),'Desktop');
assert.equal(gameName('Grand Theft Auto VI'),'GTA VI');
console.log('PASS',rows.length,'display rules,',seen.size,'normalized names,',all.length,'distinct catalog titles,',shorter,'shortened,',fitted,'of',long,'long titles fit 21 characters');

