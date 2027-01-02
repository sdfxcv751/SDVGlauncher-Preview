'use strict'
;(() => {
  const describe = snapshot => snapshot?.canAuthenticate !== true
    ? { label:'О запуске игры', reason:'В этой версии запуск Minecraft не включён: вход Microsoft ещё не настроен. Сборки, паспорта и экспедиции можно открыть без аккаунта.', account:false }
    : snapshot.hasMinecraftAccount !== true
      ? { label:'Войти для запуска', reason:'Войди в аккаунт Microsoft, на котором есть Minecraft Java.', account:true }
      : { label:'Играть', reason:'', account:false }
  if (typeof module !== 'undefined') { module.exports = { describe }; return }
  window.sdvgLaunchReadiness = { describe, open(snapshot, trigger) {
    const state = describe(snapshot)
    if (!state.reason) return false
    const dialog = document.getElementById('sdvg-launch-readiness')
    const account = document.getElementById('sdvg-launch-account')
    document.getElementById('sdvg-launch-reason').textContent = state.reason
    account.hidden = !state.account
    let accountChosen = false
    account.onclick = () => { accountChosen = true; dialog.close() }
    dialog.addEventListener('close', () => {
      account.onclick = null
      trigger.focus()
      if (accountChosen) window.sdvg.send('account')
    }, { once:true })
    dialog.showModal()
    return true
  } }
})()
