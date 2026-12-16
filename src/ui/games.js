'use strict';
// Display labels only. The path, category key and favorite ID stay intact.
// Short label | canonical name | additional spellings from folders / stores
const gameAliases=`CS2|Counter-Strike 2|Counter Strike II
CS:GO|Counter-Strike: Global Offensive|Counter Strike GO
CS:S|Counter-Strike: Source
CS 1.6|Counter-Strike 1.6|Counter-Strike
CS:CZ|Counter-Strike: Condition Zero
Dota 2|Dota 2|Defense of the Ancients 2
LoL|League of Legends
TFT|Teamfight Tactics
LoR|Legends of Runeterra
WoW|World of Warcraft
WoW Classic|World of Warcraft Classic
HOTS|Heroes of the Storm
OW2|Overwatch 2
VALORANT|VALORANT
R6S|Rainbow Six Siege|Tom Clancy's Rainbow Six Siege|Rainbow Six Siege X|Tom Clancy's Rainbow Six Siege X|R6 Siege
R6 Extraction|Rainbow Six Extraction|Tom Clancy's Rainbow Six Extraction
EFT|Escape from Tarkov
EFT Arena|Escape from Tarkov: Arena
PUBG|PUBG: BATTLEGROUNDS|PlayerUnknown's Battlegrounds
Apex Legends|Apex Legends|Apex Legends DX12
TF2|Team Fortress 2
Titanfall|Titanfall
Titanfall 2|Titanfall 2
L4D|Left 4 Dead
L4D2|Left 4 Dead 2
B4B|Back 4 Blood
DBD|Dead by Daylight
Hunt 1896|Hunt: Showdown 1896
ABI|Arena Breakout: Infinite
GZW|Gray Zone Warfare
HLL|Hell Let Loose
DRG|Deep Rock Galactic
RoN|Ready or Not
RoR2|Risk of Rain 2
HD2|HELLDIVERS 2
BO3|Call of Duty: Black Ops III|Call of Duty Black Ops 3
BO4|Call of Duty: Black Ops 4
BO6|Call of Duty: Black Ops 6
BO7|Call of Duty: Black Ops 7
BOCW|Call of Duty: Black Ops Cold War
CoD|Call of Duty
CoD HQ|Call of Duty HQ
Warzone|Call of Duty: Warzone|Call of Duty Warzone 2.0
MWII|Call of Duty: Modern Warfare II|Call of Duty Modern Warfare 2 2022
MWIII|Call of Duty: Modern Warfare III|Call of Duty Modern Warfare 3 2023
CoD: MW|Call of Duty: Modern Warfare
BF 2042|Battlefield 2042
BFV|Battlefield V
BF1|Battlefield 1
BF3|Battlefield 3
BF4|Battlefield 4
BF6|Battlefield 6
Halo MCC|Halo: The Master Chief Collection
HL2|Half-Life 2
HL: Alyx|Half-Life: Alyx
GTA V|Grand Theft Auto V|Grand Theft Auto 5|GTA 5
GTA V|Grand Theft Auto V Legacy|GTA V Legacy
GTA V|Grand Theft Auto V Enhanced|GTA V Enhanced
GTA VI|Grand Theft Auto VI|Grand Theft Auto 6|GTA 6
GTA IV|Grand Theft Auto IV|Grand Theft Auto 4
GTA III|Grand Theft Auto III
GTA Online|Grand Theft Auto Online
GTA: SA|Grand Theft Auto: San Andreas
GTA: VC|Grand Theft Auto: Vice City
RDR|Red Dead Redemption
RDR2|Red Dead Redemption 2
RDO|Red Dead Online
ZZZ|Zenless Zone Zero
WUWA|Wuthering Waves
HSR|Honkai: Star Rail
HI3|Honkai Impact 3rd
Genshin Impact|Genshin Impact
ToF|Tower of Fantasy
PGR|Punishing: Gray Raven
NIKKE|GODDESS OF VICTORY: NIKKE
FFXIV|Final Fantasy XIV|Final Fantasy XIV Online|Final Fantasy XIV A Realm Reborn
FFXV|Final Fantasy XV Windows Edition|Final Fantasy XV
FFXVI|Final Fantasy XVI
FFVII Rebirth|Final Fantasy VII Rebirth
FFVII Remake|Final Fantasy VII Remake Intergrade
GW2|Guild Wars 2
ESO|The Elder Scrolls Online
Skyrim|The Elder Scrolls V: Skyrim
Skyrim SE|The Elder Scrolls V: Skyrim Special Edition
Skyrim VR|The Elder Scrolls V: Skyrim VR
Oblivion|The Elder Scrolls IV: Oblivion
Oblivion Remastered|The Elder Scrolls IV: Oblivion Remastered
Morrowind|The Elder Scrolls III: Morrowind
FNV|Fallout: New Vegas
PoE|Path of Exile
PoE 2|Path of Exile 2
Pillars II|Pillars of Eternity II: Deadfire
BDO|Black Desert Online
OSRS|Old School RuneScape
SWTOR|Star Wars: The Old Republic
SWBF II|Star Wars Battlefront II
SW Jedi: Survivor|Star Wars Jedi: Survivor
Jedi: Fallen Order|Star Wars Jedi: Fallen Order
BG3|Baldur's Gate 3
DOS2|Divinity: Original Sin 2
DA: Inquisition|Dragon Age: Inquisition
ME Legendary|Mass Effect Legendary Edition
NMS|No Man's Sky
MHW|Monster Hunter: World
MH Rise|Monster Hunter Rise
MH Wilds|Monster Hunter Wilds
KCD|Kingdom Come: Deliverance
KCD2|Kingdom Come: Deliverance II|Kingdom Come Deliverance 2
The Witcher 3|The Witcher 3: Wild Hunt
Cyberpunk 2077|Cyberpunk 2077
DS Remastered|Dark Souls: Remastered
DS2|Dark Souls II
DS2: SOTFS|Dark Souls II: Scholar of the First Sin
DS3|Dark Souls III
Sekiro|Sekiro: Shadows Die Twice
Elden Ring|Elden Ring
Nightreign|Elden Ring Nightreign
AC VI|Armored Core VI: Fires of Rubicon
GoW|God of War
GoW Ragnarök|God of War Ragnarök
TLOU Part I|The Last of Us Part I
TLOU Part II|The Last of Us Part II Remastered
HZD|Horizon Zero Dawn|Horizon Zero Dawn Complete Edition
HFW|Horizon Forbidden West|Horizon Forbidden West Complete Edition
Ghost of Tsushima|Ghost of Tsushima Director's Cut
Spider-Man|Marvel's Spider-Man Remastered
Spider-Man 2|Marvel's Spider-Man 2
Miles Morales|Marvel's Spider-Man: Miles Morales
RE2|Resident Evil 2
RE3|Resident Evil 3
RE4|Resident Evil 4
RE7|Resident Evil 7 Biohazard
RE Village|Resident Evil Village
DMC5|Devil May Cry 5
MGSV: TPP|Metal Gear Solid V: The Phantom Pain
MGSV: GZ|Metal Gear Solid V: Ground Zeroes
Death Stranding DC|Death Stranding Director's Cut
AC Odyssey|Assassin's Creed Odyssey
AC Origins|Assassin's Creed Origins
AC Valhalla|Assassin's Creed Valhalla
AC Shadows|Assassin's Creed Shadows
AC Mirage|Assassin's Creed Mirage
AC IV: Black Flag|Assassin's Creed IV Black Flag
AC Unity|Assassin's Creed Unity
GR Wildlands|Tom Clancy's Ghost Recon Wildlands
GR Breakpoint|Tom Clancy's Ghost Recon Breakpoint
The Division|Tom Clancy's The Division
The Division 2|Tom Clancy's The Division 2
FH4|Forza Horizon 4
FH5|Forza Horizon 5
FH6|Forza Horizon 6
NFS Heat|Need for Speed Heat
NFS Unbound|Need for Speed Unbound
NFS MW|Need for Speed Most Wanted
NFS Payback|Need for Speed Payback
NFS Carbon|Need for Speed Carbon
ACC|Assetto Corsa Competizione
BeamNG.drive|BeamNG.drive
ETS2|Euro Truck Simulator 2
ATS|American Truck Simulator
MSFS|Microsoft Flight Simulator
MSFS 2024|Microsoft Flight Simulator 2024
WoT|World of Tanks
WoT Blitz|World of Tanks Blitz
WoWS|World of Warships
War Thunder|War Thunder
SC2|StarCraft II|StarCraft 2
WC3|Warcraft III: Reforged
AoE II: DE|Age of Empires II: Definitive Edition
AoE III: DE|Age of Empires III: Definitive Edition
AoE IV|Age of Empires IV
Civ V|Sid Meier's Civilization V
Civ VI|Sid Meier's Civilization VI
Civ VII|Sid Meier's Civilization VII
CK3|Crusader Kings III
HOI4|Hearts of Iron IV
EU4|Europa Universalis IV
EU5|Europa Universalis V
TW: WH3|Total War: WARHAMMER III
Space Marine 2|Warhammer 40,000: Space Marine 2
Darktide|Warhammer 40,000: Darktide
Vermintide 2|Warhammer: Vermintide 2
C:S II|Cities: Skylines II
BTD6|Bloons TD 6
MC Java|Minecraft: Java Edition
MC Bedrock|Minecraft: Bedrock Edition|Minecraft for Windows
ARK: SE|ARK: Survival Evolved
ARK: SA|ARK: Survival Ascended
SoT|Sea of Thieves
7 Days to Die|7 Days to Die
Sons of the Forest|Sons of the Forest
DST|Don't Starve Together
TBoI: Rebirth|The Binding of Isaac: Rebirth
Silksong|Hollow Knight: Silksong
Ori: WotW|Ori and the Will of the Wisps
P5R|Persona 5 Royal
P3R|Persona 3 Reload
SF6|Street Fighter 6
MK1|Mortal Kombat 1
MK11|Mortal Kombat 11
GG Strive|Guilty Gear -Strive-
DBFZ|Dragon Ball FighterZ
FC 24|EA SPORTS FC 24
FC 25|EA SPORTS FC 25
FC 26|EA SPORTS FC 26
Rocket League|Rocket League`;
const titleKey=value=>value.normalize('NFKD').toLowerCase().replace(/[^\p{L}\p{N}]+/gu,'');
const aliases=new Map(),catalogNames=new Map(),displayCache=new Map();
for(const entry of gameAliases.split('\n')){
 const [short,title,...extra]=entry.split('|');
 for(const name of [title,...extra])aliases.set(titleKey(name),{short,title})
}
function setTitles(rows=[]){
 displayCache.clear();catalogNames.clear();
 for(const {folder,title} of rows)if(title)catalogNames.set(folder,title)
}
// Use a compact label for long unlisted titles. Preserve series and sequel
// numbers when possible, and leave the full spelling in search and help.
function fitTitle(full){
 if(full.length<=21)return full;
 const name=full.replace(/[™®]/g,'').replace(/^(?:The )(?=\S+ )/i,'')
  .replace(/(?:[: -]+)(?:deluxe|collector's|ultimate|standard|special|gold|premium|complete|legendary|game of the year) edition$/i,'');
 if(name.length<=21&&name)return name;
 const initials=phrase=>{
  const words=phrase.match(/[\p{L}\d]+/gu)||[];
  return words.map(w=>/^(?:\d+[A-Za-z]?|[IVX]{1,5}|VR|HD|3D|II|[A-Z]{2,4})$/.test(w)?w:
   /^(?:and|the|of|to|in|a|for)$/i.test(w)?w[0].toLowerCase():[...w][0].toUpperCase()).join('')
 };
 const parts=name.split(/:\s+|\s+[-–—]\s+/u),base=parts.shift();
 if(parts.length&&base){
  const sub=parts.join(' '),series=initials(base),suffix=initials(sub);
  const variants=[base+': '+suffix,series+': '+sub,series+': '+suffix];
  for(const label of variants)if(series&&suffix&&label.length<=21&&label.length>=5)return label
 }
 const words=name.split(/\s+/);
 if(words.length>=3){
  const code=initials(name);
  if(code.length>=3&&code.length<=14&&code.length<name.length)return code
 }
 return name||full
}
function displayGame(folder){
 if(displayCache.has(folder))return displayCache.get(folder);
 const canonical=catalogNames.get(folder);
 const raw=canonical||folder||'Desktop',alias=aliases.get(titleKey(raw));
 const title=canonical||alias?.title||(raw===raw.toLowerCase()?raw.replace(/(^|[\s-])\p{L}/gu,s=>s.toUpperCase()):raw);
 let short=alias?.short||title;
 if(!alias&&title.length>20){
  for(const [prefix,key] of [['Call of Duty','CoD'],['Grand Theft Auto','GTA'],['Need for Speed','NFS'],["Assassin's Creed",'AC'],['Final Fantasy','FF'],["Sid Meier's Civilization",'Civ'],['Warhammer 40,000','WH40K'],['Age of Empires','AoE'],['Euro Truck Simulator','ETS'],['Resident Evil','RE'],['The Elder Scrolls','TES'],['World of Warcraft','WoW'],['Microsoft Flight Simulator','MSFS']]){
   if(title.toLowerCase().startsWith(prefix.toLowerCase()+' ')||title.toLowerCase().startsWith(prefix.toLowerCase()+':')){
    short=key+' '+title.slice(prefix.length).replace(/^[: ]+/,'');break
   }
  }
 }
 if(!alias)short=fitTitle(short);
 const view={title,short,terms:[title,short,folder,titleKey(short),titleKey(title)].join(' ')};
 displayCache.set(folder,view);return view
}
const gameName=folder=>displayGame(folder).short;
const gameTitle=folder=>displayGame(folder).title;
const gameTerms=folder=>displayGame(folder).terms;
