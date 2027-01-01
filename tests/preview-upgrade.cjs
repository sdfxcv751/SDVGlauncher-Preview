'use strict'
const assert = require('node:assert/strict')
const port = process.argv[2]
const mode = process.argv[3]
const pause = ms => new Promise(resolve => setTimeout(resolve, ms))
async function main() {
  let page
  for (let i=0; i<80 && !page; i++) {
    try {
      page = (await (await fetch('http://127.0.0.1:' + port + '/json/list')).json())
        .find(t => t.type === 'page' && t.url.endsWith('/index.html'))
    } catch {}
    if (!page) await pause(250)
  }
  assert.ok(page, 'Launcher renderer missing')
  if (mode === 'verify') assert.match(page.url, /\/runtime\/resources\/app\/index\.html$/i)
  const socket = new WebSocket(page.webSocketDebuggerUrl)
  await new Promise((ok,fail) => {
    socket.addEventListener('open', ok, {once:true})
    socket.addEventListener('error', fail, {once:true})
  })
  let seq = 0
  const rpc = (method,params) => new Promise((resolve,reject) => {
    const id = ++seq
    const handle = event => {
      const x = JSON.parse(event.data)
      if (x.id !== id) return
      clearTimeout(timer)
      socket.removeEventListener('message',handle)
      if (x.error) reject(Error(x.error.message))
      else resolve(x.result)
    }
    const timer = setTimeout(() => {
      socket.removeEventListener('message',handle)
      reject(Error('Timed out: ' + method))
    },20000)
    socket.addEventListener('message',handle)
    socket.send(JSON.stringify({id,method,params}))
  })
  try {
    const expression = '(' + (async verify => {
      const until = async check => {
        for (let i=0; i<60; i++) {
          const v = check()
          if (v) return v
          await new Promise(r=>setTimeout(r,200))
        }
        throw Error('Expected launcher control or state not found')
      }
      const root = await until(() => document.documentElement)
      const theme = await until(() => document.getElementById('sdvg-theme'))
      const zoom = await until(() => document.querySelector('#sdvg-zoom:enabled'))
      if (!verify) {
        if (root.dataset.theme !== 'rose' || zoom.textContent !== '100%') throw Error('Old install was not fresh')
        theme.click()
        zoom.click()
        document.getElementById('sdvg-zoom-in').click()
        await until(() => zoom.textContent === '110%')
        document.getElementById('sdvg-zoom-close').click()
      } else {
        await until(() => zoom.textContent === '110%' && root.dataset.theme === 'night')
        const brand = await until(() => document.querySelector('.mark img'))
        const profile = await until(() => document.querySelector('.sdvg-account-portrait'))
        await Promise.all([brand.decode(), profile.decode()])
        if (brand.currentSrc !== profile.currentSrc || !profile.currentSrc.endsWith('/logo.png')) throw Error('Upgrade reverted the portrait')
      }
      if (localStorage.getItem('sdvg.launcher.pearl-theme') !== 'night') throw Error('Night theme was not persisted')
      setTimeout(() => window.sdvg.send('close'), 250)
      return [zoom.textContent, root.dataset.theme]
    }).toString() + ')(' + String(mode==='verify') + ')'
    const result = await rpc('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true})
    if (result.exceptionDetails) throw Error(result.exceptionDetails.exception?.description??result.exceptionDetails.text)
    assert.deepEqual(result.result.value,['110%','night'])
    console.log('PASS',mode,result.result.value)
  } finally { socket.close() }
}
main().catch(error=>{console.error(error);process.exitCode=1})
