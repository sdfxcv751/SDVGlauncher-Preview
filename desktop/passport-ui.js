'use strict'
;(() => {
  const api = window.sdvg
  const { cleanPassport, comparePassports, MAX_BYTES } = window.sdvgPassport
  const el = suffix => document.getElementById('sdvg-passport' + suffix)
  const button = el(''), dialog = el('-dialog'), status = el('-status'), result = el('-result')
  const save = el('-save'), open = el('-open'), file = el('-file')
  if (!api?.readPassport || !api?.savePassport) return
  button.hidden = false
  let live, generation = 0
  const line = (parent, tag, text) => {
    const node = document.createElement(tag)
    node.textContent = text
    parent.append(node)
    return node
  }
  const controls = () => {
    save.disabled = open.disabled = !live
  }
  function render(title, reference) {
    const diff = comparePassports(live, reference)
    result.replaceChildren()
    line(result, 'h3', title)
    if (diff.version) line(result, 'p', 'Minecraft: у тебя ' + live.version + ', в паспорте ' + reference.version)
    if (diff.loader) line(result, 'p', 'Загрузчик: у тебя ' + live.loader + ', в паспорте ' + reference.loader)
    for (const [label, names] of [['У тебя отсутствуют', diff.missing], ['Лишние у тебя', diff.extra]]) {
      if (!names.length) continue
      const detail = document.createElement('details')
      detail.open = names.length <= 12
      line(detail, 'summary', label + ': ' + names.length)
      const list = document.createElement('ul')
      for (const name of names) line(list, 'li', name)
      detail.append(list)
      result.append(detail)
    }
    if (!diff.version && !diff.loader && !diff.missing.length && !diff.extra.length)
      line(result, 'p', 'Версия, загрузчик и имена модов совпадают.')
  }
  button.addEventListener('click', async () => {
    const id = ++generation
    live = null
    controls()
    result.replaceChildren()
    status.textContent = 'Читаю выбранную сборку…'
    dialog.showModal()
    try {
      const response = await api.readPassport()
      if (id !== generation) return
      if (response.error) { status.textContent = response.error; return }
      live = cleanPassport(response.build)
      status.textContent = 'Minecraft ' + live.version + ' · ' + live.loader + ' · модов: ' + live.mods.length
      controls()
    } catch { if (id === generation) status.textContent = 'Не удалось открыть паспорт.' }
  })
  dialog.addEventListener('close', () => { generation++; button.focus() })
  save.addEventListener('click', async () => {
    if (!live) return
    const id = generation
    try { if (await api.savePassport(live) && id === generation) status.textContent = 'Паспорт сохранён.' }
    catch { if (id === generation) status.textContent = 'Не удалось сохранить файл.' }
  })
  open.addEventListener('click', () => { if (live) file.click() })
  file.addEventListener('change', async () => {
    const chosen = file.files?.[0]
    file.value = ''
    if (!chosen || !live) return
    const id = generation
    try {
      if (chosen.size > MAX_BYTES) throw Error('file too large')
      const data = JSON.parse(new TextDecoder('utf-8', { fatal:true }).decode(await chosen.arrayBuffer()))
      if (id === generation) render('Сравнение с паспортом друга', data)
    } catch { if (id === generation) { result.replaceChildren(); line(result, 'p', 'Не удалось прочитать паспорт. Выбери JSON, созданный SDVGlauncher.') } }
  })
})()
