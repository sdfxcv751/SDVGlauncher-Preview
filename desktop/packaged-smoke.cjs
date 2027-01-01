'use strict'
const assert = require('node:assert/strict')
module.exports = async function packagedSmoke(window) {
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
    return [before, after, stored, root.dataset.theme]
  }).toString() + ")()", true)
  assert.deepEqual(values, ['rose','night','night','rose'])
  const contents = window.webContents
  assert.ok(Math.abs(contents.getZoomFactor() - 1) < 0.02)
}
