'use strict'
const assert = require('node:assert/strict')
const api = require('./expedition-logic.js')
for (const n of [0,1,34,0x141ffe3,0xffffffff]) for (const level of [0,1,2]) {
  const x=api.getExpedition(n,level)
  assert.deepEqual(api.openCode(' '+x.code.toLowerCase()+' '),x)
  assert.equal(x.card.goals.length,3)
  assert.match(x.seed,/^-?\d+$/)
  assert.ok(BigInt(x.seed)>=-(2n**63n) && BigInt(x.seed)<2n**63n)
  assert.ok(api.share(x).includes(x.code) && api.share(x).includes(x.seed))
}
assert.equal(api.getExpedition(0,0).code,'SDX1-0-0000000-41')
assert.throws(() => api.openCode('SDX1-0-0000000-42'),/опечатка/)
assert.throws(() => api.openCode('SDX1-2-ZZZZZZZ-00'),/Неверные/)
assert.throws(() => api.openCode('<script>'),/Введи/)
assert.deepEqual(api.daily(86400000,0),api.daily(86400000+86399999,0))
assert.notEqual(api.daily(86400000,0).code,api.daily(172800000,0).code)
assert.equal(api.getExpedition(9,0).seed,api.getExpedition(9,2).seed)
