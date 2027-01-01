(() => {
  'use strict'
  const api = window.sdvgExpeditionV1
  const elem = id => document.getElementById(id)
  const button = elem('sdvg-expedition-open')
  const dialog = elem('sdvg-expedition')
  const host = elem('root')
  if (!api || !button || !dialog || !host?.querySelector) return
  const status = elem('sdx-status'), fallback = elem('sdx-fallback'), goals = elem('sdx-goals')
  const level = elem('sdx-level'), input = elem('sdx-input')
  const key = 'sdvg.launcher.expedition-progress.v1'
  let history = new Map()
  try {
    const read = JSON.parse(localStorage.getItem(key) || '[]')
    if (Array.isArray(read)) for (const row of read.slice(-32)) {
      if (!Array.isArray(row) || !Number.isInteger(row[1]) || row[1] < 0 || row[1] > 7) continue
      try { history.set(api.openCode(row[0]).code,row[1]) } catch { /* ignore invalid records */ }
    }
  } catch { /* allow a fresh session */ }
  let current = null, mode = 'daily'
  function mark(mask) {
    const n = Number(Boolean(mask & 1)) + Number(Boolean(mask & 2)) + Number(Boolean(mask & 4))
    elem('sdx-progress').textContent = n === 3 ? '3 / 3 · Завершено' : n+' / 3'
  }
  function draw(x, nextMode) {
    current = x
    mode = nextMode
    level.value = String(x.level)
    elem('sdx-ticket').dataset.tone = x.card.color
    elem('sdx-symbol').textContent = x.card.mark
    elem('sdx-mode').textContent = ({ daily:'МАРШРУТ ДНЯ', random:'СЛУЧАЙНЫЙ МАРШРУТ', code:'МАРШРУТ ПО КОДУ' })[mode] + ' · ' + x.tier.name
    elem('sdx-name').textContent = x.card.name
    elem('sdx-scene').textContent = x.card.scene
    elem('sdx-seed').textContent = x.seed
    elem('sdx-rule').textContent = x.tier.rule
    elem('sdx-bonus').textContent = x.card.bonus
    elem('sdx-duo').textContent = x.card.duo
    elem('sdx-code').textContent = x.code
    input.removeAttribute('aria-invalid')
    fallback.hidden = true
    status.textContent = ''
    goals.replaceChildren()
    const saved = history.get(x.code) || 0
    x.card.goals.forEach((goal, i) => {
      const row = document.createElement('li')
      const label = document.createElement('label')
      const box = document.createElement('input')
      const desc = document.createElement('span')
      box.type = 'checkbox'
      box.checked = Boolean(saved & (1 << i))
      desc.textContent = goal
      box.addEventListener('change', () => {
        if (current.code !== x.code) return
        const previous = history.get(x.code) || 0
        const mask = box.checked ? previous | (1 << i) : previous & ~(1 << i)
        history.delete(x.code)
        history.set(x.code,mask)
        while (history.size > 32) history.delete(history.keys().next().value)
        try { localStorage.setItem(key,JSON.stringify([...history])) }
        catch { status.textContent = 'Прогресс отмечен, но не сохранится после закрытия лаунчера.' }
        mark(mask)
      })
      label.append(box,desc)
      row.append(label)
      goals.append(row)
    })
    mark(saved)
  }
  function today() { draw(api.daily(Date.now(),Number(level.value)),'daily') }
  let active = null
  button.addEventListener('click', () => {
    if (dialog.open) return
    if (!current) today()
    active = document.activeElement
    dialog.showModal()
    dialog.querySelector('.sdx-close')?.focus()
  })
  dialog.addEventListener('close', () => {
    if (active?.isConnected && active !== document.body) active.focus()
    else if (button.isConnected) button.focus()
  })
  elem('sdx-daily').addEventListener('click',today)
  elem('sdx-roll').addEventListener('click',() => {
    let n = Math.floor(Math.random() * 0x100000000)
    if (current?.serial === n) n = (n + 1) >>> 0
    draw(api.getExpedition(n,Number(level.value)),'random')
  })
  level.addEventListener('change',() => {
    if (mode === 'daily' || !current) today()
    else draw(api.getExpedition(current.serial,Number(level.value)),mode)
  })
  elem('sdx-open-code').addEventListener('submit', event => {
    event.preventDefault()
    try {
      draw(api.openCode(input.value),'code')
      input.value = current.code
      status.textContent = 'Маршрут открыт.'
    } catch (error) {
      input.setAttribute('aria-invalid','true')
      input.focus()
      status.textContent = error.message
    }
  })
  input.addEventListener('input', () => { input.removeAttribute('aria-invalid'); status.textContent = '' })
  async function copy(value,label) {
    fallback.hidden = true
    try {
      await navigator.clipboard.writeText(value)
      status.textContent = label + ' скопирован.'
    } catch {
      fallback.value = value
      fallback.hidden = false
      fallback.focus()
      fallback.select()
      status.textContent = 'Автокопирование недоступно. Нажми Ctrl+C, чтобы скопировать выделенный текст.'
    }
  }
  elem('sdx-copy-seed').addEventListener('click',() => copy(current.seed,'Сид'))
  elem('sdx-copy-code').addEventListener('click',() => copy(current.code,'Код'))
  elem('sdx-share-card').addEventListener('click',() => copy(api.share(current),'Текст'))
  const mount = () => {
    const navigation = host.querySelector('.shell > nav')
    if (navigation && button.parentElement !== navigation) {
      const anchor = [...navigation.children].find(x => x.getAttribute('aria-current') !== null)
      if (anchor?.nextSibling) navigation.insertBefore(button,anchor.nextSibling)
      else navigation.prepend(button)
      button.hidden = false
    }
  }
  mount()
  const observer = new MutationObserver(mount)
  observer.observe(host,{ childList:true, subtree:true })
  window.addEventListener('pagehide',() => observer.disconnect(),{once:true})
})()
