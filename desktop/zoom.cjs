'use strict'

const MIN = 0.8
const MAX = 1.4
const STEP = 0.1
const clamp = factor => Number.isFinite(factor)
  ? Math.round(Math.max(MIN, Math.min(MAX, factor)) * 100) / 100
  : 1

function nextZoom(input, previous) {
  if (input.type !== 'keyDown' || !input.control || input.alt || input.meta || input.isComposing || input.isAutoRepeat) return null
  if (input.key === '+' || input.key === '=' || input.code === 'NumpadAdd') return clamp(previous + STEP)
  if (input.key === '-' || input.code === 'NumpadSubtract') return clamp(previous - STEP)
  // NumLock-off Ctrl+Insert must remain available for copying text.
  if (!input.shift && input.key === '0') return 1
  return null
}

function bindZoom(contents, storage, changed = () => {}) {
  let factor
  try { factor = clamp(storage.read()) } catch { factor = 1 }
  const apply = () => { contents.setZoomFactor(factor); changed(factor) }
  const set = next => {
    if (next === factor) return
    factor = next
    apply()
    try { storage.write(factor) } catch { /* zoom still works for this session */ }
  }
  contents.on('did-finish-load', apply)
  contents.on('before-input-event', (event, input) => {
    const next = nextZoom(input, factor)
    if (next === null) return
    event.preventDefault()
    set(next)
  })
  return {
    get: () => factor,
    change: action => {
      if (action === 'in') set(clamp(factor + STEP))
      if (action === 'out') set(clamp(factor - STEP))
      if (action === 'reset') set(1)
    }
  }
}

module.exports = { bindZoom, nextZoom }
