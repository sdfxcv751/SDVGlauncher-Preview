'use strict'
;(() => {
  const api = window.sdvg
  if (!api?.getZoom || !api?.observeZoom) return
  const get = id => document.getElementById('sdvg-zoom' + id)
  const trigger = get('')
  const dialog = get('-dialog')
  const output = get('-value')
  const less = get('-out')
  const more = get('-in')
  let gotUpdate = false
  const draw = factor => {
    if (!Number.isFinite(factor) || factor < 0.8 || factor > 1.4) return
    const text = Math.round(factor * 100) + '%'
    trigger.textContent = text
    trigger.setAttribute('aria-label', 'Масштаб интерфейса: ' + text)
    output.textContent = text
    // Keep focus on controls when keyboard or mouse reaches a limit.
    less.setAttribute('aria-disabled', String(factor <= 0.8))
    more.setAttribute('aria-disabled', String(factor >= 1.4))
    trigger.disabled = false
  }
  const off = api.observeZoom(factor => { gotUpdate = true; draw(factor) })
  api.getZoom().then(factor => { if (!gotUpdate) draw(factor) }).catch(() => {})
  window.addEventListener('pagehide', off, { once: true })
  trigger.addEventListener('click', () => dialog.showModal())
  dialog.addEventListener('close', () => trigger.focus())
  for (const [button, action] of [[less, 'out'], [more, 'in'], [get('-reset'), 'reset']]) {
    button.addEventListener('click', () => {
      if (button.getAttribute('aria-disabled') !== 'true') api.send('ui.zoom', action)
    })
  }
})()
