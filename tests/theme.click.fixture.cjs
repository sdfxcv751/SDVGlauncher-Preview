const assert = require('node:assert/strict')
const vm = require('node:vm')
const fs = require('node:fs')
const code = fs.readFileSync(process.argv[2], 'utf8')
function run(saved) {
  const values = new Map(saved == null ? [] : [['sdvg.launcher.pearl-theme',saved]])
  const captures = []
  let dock, watch, loaded, cleanup
  const root = { dataset:{} }
  function button() { return { args:{}, handlers:{}, setAttribute(k,v) {this.args[k]=v}, addEventListener(k,f) {this.handlers[k]=f} } }
  const light=button(), motion=button(), zoom=button()
  const host={querySelector(q){assert.equal(q,'.pearl-theme-dock'); return dock}}
  const doc={documentElement:root,getElementById(id){return {'sdvg-theme':light,'sdvg-motion':motion,'sdvg-zoom':zoom,root:host}[id]},addEventListener(k,f){assert.equal(k,'DOMContentLoaded'); loaded=f}}
  const win={sdvg:{send:(...a)=>captures.push(a)},addEventListener(k,f){if(k==='pagehide')cleanup=f}}
  vm.runInNewContext(code,{document:doc,window:win,matchMedia:()=>({matches:false,addEventListener(){}}),localStorage:{getItem:k=>values.get(k),setItem:(k,v)=>values.set(k,v)},MutationObserver:class {constructor(fn){watch=fn}observe(){}disconnect(){watch=undefined}}})
  loaded()
  assert.equal(root.dataset.theme,saved==='night'?'night':'rose')
  dock={children:[],append(el){this.children.push(el);el.parentNode=this}}
  watch(); watch()
  assert.deepEqual(dock.children,[light,motion,zoom])
  light.handlers.click()
  const switched=saved==='night'?'rose':'night'
  assert.equal(root.dataset.theme,switched)
  assert.equal(values.get('sdvg.launcher.pearl-theme'),switched)
  assert.equal(light.args['aria-pressed'],String(switched==='night'))
  assert.deepEqual(captures.at(-1),['ui.theme',switched])
  const another={children:[],append(el){this.children.push(el);el.parentNode=this}}
  dock=another;watch()
  assert.deepEqual(another.children,[light,motion,zoom]); cleanup();assert.equal(watch,undefined)
}
run();run('night')
console.log('PASS: mounts real buttons into header, no duplication, switches both ways, persists choice, updates native theme, remounts safely')