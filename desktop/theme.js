/* SDVG launcher appearance. The choice stays in this app's local renderer profile. */
(() => {
  'use strict'
  const key = 'sdvg.launcher.pearl-theme'
  const motionKey = 'sdvg.launcher.reduceMotion'
  const systemMotion = matchMedia('(prefers-reduced-motion: reduce)')
  const root = document.documentElement
  let initial, reduceMotion = false
  try { initial = localStorage.getItem(key) } catch { /* storage unavailable */ }
  try { reduceMotion = localStorage.getItem(motionKey) === '1' } catch { /* storage unavailable */ }
  const reduced = () => reduceMotion || systemMotion.matches
  root.dataset.motion = reduced() ? 'reduce' : 'full'
  let theme = initial === 'night' ? 'night' : 'rose'
  // Run before the stylesheet to paint the saved theme on the very first frame.
  root.dataset.theme = theme

  const unobserve = window.sdvg?.observeWindowMode?.(mode => { root.dataset.windowMode = mode })
  if (unobserve) window.addEventListener('pagehide', unobserve, {once:true})

  document.addEventListener('DOMContentLoaded', () => {
    const button = document.getElementById('sdvg-theme')
    if (!button) return
    const motionControl = document.getElementById('sdvg-motion')
    const zoomControl = document.getElementById('sdvg-zoom')
    const passport = document.getElementById('sdvg-passport')
    const host = document.getElementById('root')
    const moveControls = () => {
      const dock = host?.querySelector('.pearl-theme-dock')
      if (dock && button.parentNode !== dock) {
        dock.append(button)
        if (motionControl) dock.append(motionControl)
        if (zoomControl) dock.append(zoomControl)
        if (passport) dock.append(passport)
      }
    }
    moveControls()
    if (host) {
      const dockObserver = new MutationObserver(moveControls)
      dockObserver.observe(host,{childList:true,subtree:true})
      window.addEventListener('pagehide',() => dockObserver.disconnect(),{once:true})
    }
    const draw = () => {
      const dark = theme === 'night'
      root.dataset.theme = theme
      button.title = dark ? 'Включить светлую тему' : 'Включить тёмную тему'
      button.setAttribute('aria-pressed', String(dark))
      window.sdvg?.send('ui.theme', theme)
    }
    button.addEventListener('click', () => {
      theme = theme === 'night' ? 'rose' : 'night'
      try { localStorage.setItem(key, theme) } catch { /* temporary selection still works */ }
      draw()
    })
    draw()
    const motion = document.getElementById('sdvg-motion')
    if (!motion) return
    function drawMotion() {
      root.dataset.motion = reduced() ? 'reduce' : 'full'
      motion.setAttribute('aria-pressed', String(reduced()))
      motion.disabled = systemMotion.matches
      motion.title = systemMotion.matches ? 'Меньше анимации: включено в Windows'
        : reduceMotion ? 'Вернуть анимацию' : 'Уменьшить анимацию'
    }
    motion.addEventListener('click', () => {
      if (systemMotion.matches) return
      reduceMotion = !reduceMotion
      try { localStorage.setItem(motionKey, reduceMotion ? '1' : '0') } catch { /* still works temporarily */ }
      drawMotion()
    })
    systemMotion.addEventListener('change', drawMotion)
    drawMotion()
  }, {once:true})
})()