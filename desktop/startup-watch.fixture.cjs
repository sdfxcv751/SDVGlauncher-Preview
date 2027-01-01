'use strict'
const assert = require('node:assert/strict')
const { watchStartup } = require('./startup-watch.cjs')
let fire, callbacks = 0, cancels = 0
const clocks = {
  schedule(callback, ms) { assert.equal(ms,30000); fire = callback; return 7 },
  cancel(handle) { assert.equal(handle,7); cancels++ }
}
let stop = watchStartup(() => callbacks++, clocks)
fire(); fire(); stop()
assert.equal(callbacks,1)
assert.equal(cancels,0)
stop = watchStartup(() => callbacks++, clocks)
stop(); stop(); fire()
assert.equal(callbacks,1)
assert.equal(cancels,1)
