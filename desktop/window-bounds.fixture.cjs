'use strict'
const assert = require('node:assert/strict')
const { initialWindowBounds } = require('./window-bounds.cjs')

assert.deepEqual(initialWindowBounds({ x: 0, y: 0, width: 1920, height: 1040 }),
  { x: 340, y: 125, width: 1240, height: 790, minWidth: 640, minHeight: 396 })
assert.deepEqual(initialWindowBounds({ x: 0, y: 0, width: 1280, height: 680 }),
  { x: 20, y: 0, width: 1240, height: 680, minWidth: 640, minHeight: 396 })
assert.deepEqual(initialWindowBounds({ x: -880, y: 32, width: 880, height: 584 }),
  { x: -880, y: 32, width: 880, height: 584, minWidth: 640, minHeight: 396 })
assert.deepEqual(initialWindowBounds({ x: 80, y: 36, width: 610, height: 362 }),
  { x: 80, y: 36, width: 610, height: 362, minWidth: 610, minHeight: 362 })
console.log('PASS: desktop, 720p, offset and small display work areas')
