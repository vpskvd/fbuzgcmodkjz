'use strict';
// Capture before local handlers and before WebView moves focus.
// Do not intercept OS window management.
function blockMenuNavigation(e){
 if(e.altKey&&(e.key==='F4'||e.key==='Tab')){
  e.stopImmediatePropagation();
  return
 }
 if(e.key==='Tab'){
  e.preventDefault();
  e.stopImmediatePropagation()
 }
 // Keep both Alt transitions visible to the shortcut picker.
 if(e.key==='Alt')e.preventDefault()
}
for(const type of ['keydown','keyup'])window.addEventListener(type,blockMenuNavigation,true);

