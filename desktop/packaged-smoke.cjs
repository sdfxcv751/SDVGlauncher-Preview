'use strict'
const assert = require('node:assert/strict')
module.exports = async function packagedSmoke(window) {
  require('./window-bounds.fixture.cjs')
  require('./startup-watch.fixture.cjs')
  require('./passport.fixture.cjs')
  const describe = require('./launch-readiness.js').describe
  assert.equal(describe({}).account, false)
  assert.equal(describe({ canAuthenticate:true }).account, true)
  assert.equal(describe({ canAuthenticate:true, hasMinecraftAccount:true }).reason, '')
  const area = require('electron').screen.getPrimaryDisplay().workArea
  const actual = window.getBounds()
  const expected = require('./window-bounds.cjs').initialWindowBounds(area)
  assert.equal(actual.width, expected.width)
  assert.equal(actual.height, expected.height)
  assert.ok(actual.x >= area.x && actual.y >= area.y)
  assert.ok(actual.x + actual.width <= area.x + area.width)
  assert.ok(actual.y + actual.height <= area.y + area.height)
  let rendererExit
  const captureExit = (_, details) => { rendererExit = details }
  window.webContents.once('render-process-gone', captureExit)
  const phase = async (label, run) => {
    try { return await run() }
    catch (error) { throw Error(label + ': ' + error.message + (rendererExit ? ' · ' + JSON.stringify(rendererExit) : '')) }
  }
  const values = await phase('Launcher smoke', () => window.webContents.executeJavaScript("(" + (async () => {
    const until = async check => {
      for (let i=0; i<120; i++) {
        const value = check()
        if (value) return value
        await new Promise(resolve => setTimeout(resolve, 200))
      }
      throw Error('Timed out waiting for the real launcher UI or backend')
    }
    let snapshot
    const off = window.sdvg.subscribe(value => { snapshot = value })
    await until(() => snapshot && typeof snapshot === 'object' && Object.keys(snapshot).length > 2)
    off()
    const toggle = await until(() => document.querySelector('.pearl-theme-dock #sdvg-theme'))
    const root = document.documentElement
    const before = root.dataset.theme
    toggle.click()
    const after = root.dataset.theme
    const stored = localStorage.getItem('sdvg.launcher.pearl-theme')
    toggle.click()
    const button = await until(() => document.querySelector('.pearl-theme-dock #sdvg-zoom:enabled'))
    const dialog = document.getElementById('sdvg-zoom-dialog')
    const value = document.getElementById('sdvg-zoom-value')
    button.click()
    if (!dialog.open) throw Error('Scale dialog did not open')
    document.getElementById('sdvg-zoom-in').click()
    await until(() => value.textContent === '110%')
    document.getElementById('sdvg-zoom-out').click()
    await until(() => value.textContent === '100%')
    document.getElementById('sdvg-zoom-out').click()
    await until(() => value.textContent === '90%')
    document.getElementById('sdvg-zoom-reset').click()
    await until(() => value.textContent === '100%')
    document.getElementById('sdvg-zoom-close').click()
    await until(() => !dialog.open && document.activeElement === button)
    const passport = await until(() => document.querySelector('.pearl-theme-dock #sdvg-passport:not([hidden])'))
    passport.click()
    const passportDialog = document.getElementById('sdvg-passport-dialog')
    if (!passportDialog.open) throw Error('Passport dialog did not open')
    const out = document.getElementById('sdvg-passport-result')
    await until(() => !document.getElementById('sdvg-passport-open').disabled)
    const current = await window.sdvg.readPassport()
    if (JSON.stringify(current) !== JSON.stringify({build:{format:'sdvg-build-passport-v1',version:'1.21.1',loader:'Fabric',mods:['active.jar']}}))
      throw Error('Wrong selected profile or files in passport')
    const drop = new DataTransfer()
    drop.items.add(new File([JSON.stringify({...current.build, version:'1.21.4', mods:['friend-only.jar']})], 'friend.json', {type:'application/json'}))
    const input = document.getElementById('sdvg-passport-file')
    input.files = drop.files
    input.dispatchEvent(new Event('change', {bubbles:true}))
    await until(() => out.textContent.includes('friend-only.jar') && out.textContent.includes('active.jar') && out.textContent.includes('1.21.4'))
    document.getElementById('sdvg-passport-close').click()
    await until(() => !passportDialog.open && document.activeElement === passport)
    const launch = await until(() => Array.from(document.querySelectorAll('.launch')).find(b => b.textContent.includes('О запуске игры')))
    launch.click()
    const readiness = document.getElementById('sdvg-launch-readiness')
    if (!readiness.open || !document.getElementById('sdvg-launch-reason').textContent.includes('вход Microsoft')
        || !document.getElementById('sdvg-launch-account').hidden) throw Error('Preview launch status is not honest or visible')
    readiness.querySelector('form button').click()
    await until(() => !readiness.open && document.activeElement === launch)
    return [before, after, stored, root.dataset.theme, button.textContent, button.getAttribute('aria-label')]
  }).toString() + ")()", true))
  assert.deepEqual(values, ['rose','night','night','rose','100%','Масштаб интерфейса: 100%'])
  const contents = window.webContents
  assert.ok(Math.abs(contents.getZoomFactor() - 1) < 0.02)
  const original = window.getBounds()
  window.setSize(Math.min(original.width, 800), Math.min(original.height, 620))
  try {
    const compact = await phase("Compact layout", () => contents.executeJavaScript("(" + (async () => {
      const pause = () => new Promise(resolve => setTimeout(resolve, 40))
      for (let i=0; i<35 && !matchMedia('(max-width: 900px)').matches; i++) await pause()
      const brand = document.querySelector('.mark img')
      const account = document.querySelector('.sdvg-account-portrait')
      const button = document.getElementById('sdvg-builds-toggle')
      const panel = document.getElementById('sdvg-builds-panel')
      const main = document.querySelector('.workspace > main')
      await Promise.all([brand.decode(), account.decode()])
      if (brand.currentSrc !== account.currentSrc || !brand.currentSrc.endsWith('/logo.png')) throw Error('Mixed launcher portraits')
      if (!button.getClientRects().length || panel.getClientRects().length) throw Error('Incorrect narrow starting layout')
      button.click()
      if (button.getAttribute('aria-expanded') !== 'true' || !panel.getClientRects().length || !main.inert || document.activeElement !== panel)
        throw Error('Narrow build list did not open')
      document.dispatchEvent(new KeyboardEvent('keydown', { key:'Escape', bubbles:true, cancelable:true }))
      if (button.getAttribute('aria-expanded') !== 'false' || panel.getClientRects().length || main.inert || document.activeElement !== button)
        throw Error('Narrow build list did not close or restore focus')
      return true
    }).toString() + ")()", true))
    assert.equal(compact,true)
    await phase('Expeditions', () => require('./expedition-smoke.cjs')(contents))
  } finally { window.setBounds(original) }
}
