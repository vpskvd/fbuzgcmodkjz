'use strict';
// Capture before local handlers and before WebView moves focus.
// Do not intercept OS window management.
function blockMenuNavigation(e){
 const alt = e.key==='Alt'||(e.altKey);
 if(e.key==='Tab'||alt){
  e.stopImmediatePropagation();
  if(!e.altKey||!['F4','Tab'].includes(e.key))e.preventDefault();
 }
}
for(const type of ['keydown','keyup'])window.addEventListener(type,blockMenuNavigation,true);

