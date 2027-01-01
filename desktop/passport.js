'use strict'
;(() => {
const FORMAT = 'sdvg-build-passport-v1'
const MAX_BYTES = 256 * 1024
const token = /^[A-Za-z0-9][A-Za-z0-9 ._+()-]{0,63}$/
const jar = /^[^\\/:*?"<>|\p{Cc}\p{Cf}]{1,180}\.jar$/iu
function cleanPassport(data) {
  if (!data || data.format !== FORMAT || typeof data.version !== 'string' ||
      !token.test(data.version) || typeof data.loader !== 'string' || !token.test(data.loader) ||
      !Array.isArray(data.mods) || data.mods.length > 200 ||
      !data.mods.every(name => typeof name === 'string' && jar.test(name))) throw Error('Некорректный паспорт сборки.')
  return { format: FORMAT, version: data.version, loader: data.loader, mods: [...new Set(data.mods)].sort() }
}
function comparePassports(current, reference) {
  const a = cleanPassport(current), b = cleanPassport(reference)
  const key = name => name.normalize('NFC').toLowerCase()
  const local = new Set(a.mods.map(key)), remote = new Set(b.mods.map(key))
  return { version: a.version !== b.version, loader: key(a.loader) !== key(b.loader),
    missing: b.mods.filter(name => !local.has(key(name))), extra: a.mods.filter(name => !remote.has(key(name))) }
}
const encodePassport = data => JSON.stringify(cleanPassport(data), null, 2) + String.fromCharCode(10)
const api = { cleanPassport, encodePassport, comparePassports, MAX_BYTES }
if (typeof module !== 'undefined') module.exports = api
else window.sdvgPassport = api
})()
