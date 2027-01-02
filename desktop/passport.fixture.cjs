'use strict'
const assert = require('node:assert/strict')
const { cleanPassport, encodePassport, comparePassports } = require('./passport.js')
const sample = {format:'sdvg-build-passport-v1',version:'1.21.1',loader:'Fabric',mods:['One.jar','Only-me.jar']}
const remote = {...sample, version:'1.21.4', loader:'NeoForge', mods:['one.jar','Only-them.jar']}
assert.deepEqual(cleanPassport({...sample, nick:'private', path:'private',token:'private'}), sample)
assert.deepEqual(JSON.parse(encodePassport({...sample, token:'private'})), sample)
assert.deepEqual(comparePassports(sample, remote), {version:true,loader:true,missing:['Only-them.jar'],extra:['Only-me.jar']})
assert.throws(()=>cleanPassport({...remote, mods:['C:\\Users\\private.jar']}))
assert.throws(()=>cleanPassport({...remote, mods:['../secret.jar']}))
assert.throws(()=>cleanPassport({...remote, mods:['disabled.jar.disabled']}))
assert.throws(()=>cleanPassport({...remote, mods:Array(201).fill('test.jar')}))
assert.throws(()=>cleanPassport({...remote, mods:['bad\u202e.jar']}))
console.log('PASS passport validation, privacy and comparison')
