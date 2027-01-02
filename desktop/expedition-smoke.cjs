'use strict'
const assert = require('node:assert/strict')
module.exports = async function expeditionSmoke(contents) {
  require('./expedition-fixture.cjs')
  const result = await contents.executeJavaScript('(' + (async () => {
    const e = id => document.getElementById(id)
    const wait = () => new Promise(resolve => setTimeout(resolve,60))
    for (let i=0;i<70 && e('sdvg-expedition-open')?.hidden;i++) await wait()
    const button=e('sdvg-expedition-open'), dialog=e('sdvg-expedition')
    if(!button?.parentElement?.matches('.shell > nav')) throw Error('Expedition not mounted')
    button.focus()
    button.click()
    if(!dialog.open || dialog.scrollWidth>dialog.clientWidth+1) throw Error('Modal or responsive layout')
    const start=e('sdx-code').textContent, seed=e('sdx-seed').textContent, title=e('sdx-name').textContent
    const boxes=() => [...e('sdx-goals').querySelectorAll('input')]
    if(boxes().length!==3 || !e('sdx-duo').textContent) throw Error('Missing goals or duo role')
    boxes()[0].click()
    if(e('sdx-progress').textContent!=='1 / 3') throw Error('Goal checkbox did not update')
    e('sdx-roll').click()
    if(e('sdx-code').textContent===start) throw Error('Reroll did not change code')
    const input=e('sdx-input')
    input.value=start.toLowerCase()
    e('sdx-open-code').requestSubmit()
    if(e('sdx-seed').textContent!==seed || e('sdx-name').textContent!==title || !boxes()[0].checked) throw Error('Code did not restore challenge and local progress')
    input.value='SDX1-0-0000000-42'
    e('sdx-open-code').requestSubmit()
    if(input.getAttribute('aria-invalid')!=='true' || e('sdx-code').textContent!==start) throw Error('Bad code changed the expedition')
    e('sdx-level').value='2'
    e('sdx-level').dispatchEvent(new Event('change'))
    if(e('sdx-seed').textContent!==seed || !e('sdx-code').textContent.startsWith('SDX1-2-')) throw Error('Difficulty did not preserve seed')
    dialog.querySelector('.sdx-close').click()
    for(let i=0;i<20 && (dialog.open || document.activeElement!==button);i++) await wait()
    if(dialog.open || document.activeElement!==button) throw Error('Focus not restored when closed')
    return true
  }).toString() + ')()',true)
  assert.equal(result,true)
}
