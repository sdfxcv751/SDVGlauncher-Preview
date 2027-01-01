'use strict'
const assert = require('node:assert/strict')
const { bindZoom, nextZoom } = require('../desktop/zoom.cjs')
const key = (k, extra = {}) => ({ type: 'keyDown', key: k, control: true, ...extra })
assert.equal(nextZoom(key('=', { shift: true }), 1), 1.1)
assert.equal(nextZoom(key('+'), 1.4), 1.4)
assert.equal(nextZoom(key('-'), 0.8), 0.8)
assert.equal(nextZoom(key('0'), 1.4), 1)
assert.equal(nextZoom(key('0', { shift: true }), 1.4), null)
assert.equal(nextZoom(key('+', { control: false }), 1), null)
assert.equal(nextZoom(key('+', { alt: true }), 1), null)
assert.equal(nextZoom(key('+', { isAutoRepeat: true }), 1), null)
assert.equal(nextZoom(key('0', { isComposing: true }), 1.4), null)

function fixture(read) {
  const events = {}, applied = [], saved = []
  bindZoom({ on: (name, fn) => { events[name] = fn }, setZoomFactor: value => applied.push(value) },
    { read, write: value => saved.push(value) })
  const press = input => { let consumed = false; events['before-input-event']({ preventDefault: () => { consumed = true } }, input); return consumed }
  events['did-finish-load']()
  return { events, applied, saved, press }
}
const f = fixture(() => 1.3)
assert.equal(f.press(key('+')), true)
assert.equal(f.press(key('+')), true)
assert.equal(f.press(key('p')), false)
assert.equal(f.press(key('0')), true)
f.events['did-finish-load']()
assert.deepEqual(f.applied, [1.3,1.4,1,1])
assert.deepEqual(f.saved, [1.4,1])
assert.deepEqual(fixture(() => { throw Error('unreadable') }).applied, [1])
assert.deepEqual(fixture(() => 999).applied, [1.4])
console.log('PASS: launch zoom, shortcuts, zoom bounds, save and reset')
