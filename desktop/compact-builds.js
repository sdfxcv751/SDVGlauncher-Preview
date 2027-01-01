'use strict'
;(() => {
  const small = matchMedia('(max-width: 900px)')
  const root = document.documentElement
  const get = () => ({
    button: document.getElementById('sdvg-builds-toggle'),
    panel: document.getElementById('sdvg-builds-panel'),
    main: document.querySelector('.workspace > main'),
    announcement: document.querySelector('.workspace > .announcement')
  })
  const opened = () => root.hasAttribute('data-builds-panel-open')
  function set(open, restoreFocus = false) {
    const {button, panel, main, announcement} = get()
    if (!button || !panel) return
    open = open && small.matches
    root.toggleAttribute('data-builds-panel-open', open)
    button.setAttribute('aria-expanded', String(open))
    if (main) main.inert = open
    if (announcement) announcement.inert = open
    if (open) panel.focus()
    else if (restoreFocus && small.matches) button.focus()
  }
  document.addEventListener('click', event => {
    if (event.target.closest('#sdvg-builds-toggle')) set(!opened(), true)
    else if (opened() && event.target.closest('.shell > nav button, #sdvg-builds-panel .heading button')) set(false)
  })
  document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && opened() && !document.querySelector('dialog[open], [role="dialog"], .veil')) {
      event.preventDefault()
      set(false, true)
    }
  })
  small.addEventListener('change', () => set(false))
})()
