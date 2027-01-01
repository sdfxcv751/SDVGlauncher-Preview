'use strict'
function watchStartup(onTimeout, { delay = 30000, schedule = setTimeout, cancel = clearTimeout } = {}) {
  let pending = true
  const timer = schedule(() => {
    if (!pending) return
    pending = false
    onTimeout()
  }, delay)
  return () => {
    if (!pending) return
    pending = false
    cancel(timer)
  }
}
module.exports = { watchStartup }
