'use strict'
const assert = require('node:assert/strict')
module.exports = async function packagedSmoke(window) {
  require('./window-bounds.fixture.cjs')
  require('./startup-watch.fixture.cjs')
  const area = require('electron').screen.getPrimaryDisplay().workArea
  const actual = window.getBounds()
  const expected = require('./window-bounds.cjs').initialWindowBounds(area)
  assert.equal(actual.width, expected.width)
  assert.equal(actual.height, expected.height)
  assert.ok(actual.x >= area.x && actual.y >= area.y)
  assert.ok(actual.x + actual.width <= area.x + area.width)
  assert.ok(actual.y + actual.height <= area.y + area.height)
  const values = await window.webContents.executeJavaScript("(" + (async () => {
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
    return [before, after, stored, root.dataset.theme, button.textContent, button.getAttribute('aria-label')]
  }).toString() + ")()", true)
  assert.deepEqual(values, ['rose','night','night','rose','100%','Масштаб интерфейса: 100%'])
  const contents = window.webContents
  assert.ok(Math.abs(contents.getZoomFactor() - 1) < 0.02)
}
