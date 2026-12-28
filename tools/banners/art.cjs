// Run with Node only when refreshing artwork. The application needs no SVG engine.
const fs = require('node:fs')
const source = require('node:path').resolve(__dirname, '../../assets/banners/source')
const assert = require('node:assert/strict')

// Use the same face as the Windows icon, including its original fold, glint and palette.
function appIcon() {
  const ico = fs.readFileSync(__dirname + '/../../assets/EasyVibrance.ico')
  assert.equal(ico.readUInt16LE(2), 1)
  for (let i = 0; i < ico.readUInt16LE(4); i++) {
    const at = 6 + i * 16
    if (ico[at] || ico[at + 1]) continue
    const offset = ico.readUInt32LE(at + 12)
    const size = ico.readUInt32LE(at + 8)
    const png = ico.subarray(offset, offset + size)
    assert.equal(png.length, size)
    assert.equal(png.readUInt32BE(0), 0x89504e47)
    assert.equal(png.readUInt32BE(16), 256)
    assert.equal(png.readUInt32BE(20), 256)
    return png.toString('base64')
  }
  throw new Error('No 256 px PNG in the Windows icon')
}
let seed = 8841
const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647
const round = (v) => +v.toFixed(2)
const many = (n, paint) => Array.from({ length: n }, (_, i) => paint(i)).join('')
const grad = (id, colors, params = '') =>
  '<linearGradient id="' +
  id +
  '" ' +
  params +
  '>' +
  colors
    .map((color, i) => '<stop offset="' + i / (colors.length - 1) + '" stop-color="' + color + '"/>')
    .join('') +
  '</linearGradient>'
const vertical = 'x1="0" x2="0" y1="0" y2="1"'
const sky = many(
  134,
  (i) =>
    '<circle cx="' +
    round(222 + random() * 320) +
    '" cy="' +
    round(random() * 126) +
    '" r="' +
    round(0.18 + random() * 0.64) +
    '" fill="#cccfff" opacity="' +
    round(random() * 0.6) +
    '"/>',
)
const spark = (x, y, s, c) =>
  `<path transform="translate(${x} ${y}) scale(${s})" d="M0 -7C0 -1 1 0 6 0C1 0 0 1 0 7C0 1 -1 0 -6 0C-1 0 0 -1 0 -7" fill="${c}"/>`
const updateDefs =
  grad('rim', ['#9885ff', '#6953ef', '#3f7bdf', '#80fff4']) +
  grad('edge', ['#f5beff', '#a688ff', '#5563ed', '#30c5f7']) +
  grad('glass', ['#6447bd', '#282254', '#0b1845', '#155ca1'], 'x1="0" y1="0" x2=".82" y2="1"') +
  grad('bevel', ['#8b4fff', '#271666', '#31289a', '#0a53af', '#2abcdf']) +
  grad('flare', ['#ad53ff', '#ff77c7', '#8d6dff', '#46fff9'])
const defs =
  grad('bg', ['#171d2b', '#1d203b', '#252356', '#10314a']) +
  '<radialGradient id="halo"><stop stop-color="#6844ff" stop-opacity=".9"/><stop offset="1" stop-color="#592ee9" stop-opacity="0"/></radialGradient><linearGradient id="fade" x1="0" y1=".43" x2="0" y2="1"><stop stop-color="#171d2b" stop-opacity="0"/><stop offset="1" stop-color="#171d2b"/></linearGradient><filter id="blur"><feGaussianBlur stdDeviation="4"/></filter>'
const strands = many(
  34,
  (i) =>
    '<path d="M196 ' +
    (163 - i * 0.3) +
    'C305 158 320 ' +
    (38 + i * 2.3) +
    ' 409 ' +
    (100 + i * 0.96) +
    ' S552 ' +
    (98 + i * 0.9) +
    ' 656 ' +
    (6 + i * 1.5) +
    '" fill="none" stroke="url(#strand)" stroke-width=".7" opacity="' +
    (0.41 - 0.011 * i) +
    '"/>',
)
const base =
  '<rect width="640" height="170" fill="url(#bg)"/><rect width="640" height="170" fill="url(#fade)"/><ellipse cx="494" cy="74" rx="151" ry="92" opacity=".52" fill="url(#halo)"/>' +
  sky +
  strands +
  spark(403, 49, 0.87, '#66e7ff') +
  spark(578, 96, 1.1, '#e2d6ff') +
  spark(360, 91, 0.6, '#baa5ff') +
  spark(557, 30, 0.63, '#92ecff')
let tile = '<rect x="-54" y="-54" width="108" height="108" rx="24"'
const frame =
  tile +
  ' fill="url(#glass)" stroke="url(#edge)" stroke-width="1.6"/><rect x="-51" y="-51" width="102" height="102" rx="22" fill="#080e33" stroke="#6155c0" stroke-width=".6"/>'
const cube =
  '<g transform="translate(486 78) matrix(.93 -.14 .14 .94 0 0)">' +
  many(
    8,
    (i) => tile + ' fill="url(#bevel)" transform="translate(' + (8 - i) + ',' + (8 - i) + ')"/>',
  ) +
  frame +
  `<image x="-52" y="-52" width="104" height="104" xlink:href="data:image/png;base64,${appIcon()}"/></g>`
const path = 'M386 114C390 153 582 103 592 53'
const ring =
  '<path d="' +
  path +
  '" stroke="url(#flare)" stroke-width="5" filter="url(#blur)" fill="none"/><path d="' +
  path +
  '" stroke="url(#flare)" stroke-width="1.6" fill="none"/><path d="M394 124Q442 138 526 99" fill="none" stroke="#ffe5ff" stroke-width=".8"/>' +
  spark(432, 124, 0.93, '#ffdbff') +
  spark(569, 79, 1.1, '#ecffff')
const badge =
  '<g transform="translate(536 115)"><circle r="23" fill="#03072e" opacity=".64" filter="url(#blur)"/><circle r="21" fill="url(#rim)" stroke="#9daeff"/><circle r="19" fill="#4836bd"/><circle r="18" fill="url(#glass)"/><path d="M0 10V-9M-8 -1L0 -9 8 -1" stroke="#fff" stroke-linecap="round" stroke-linejoin="round" stroke-width="3.4" fill="none"/></g>'
function make(name, art, extraDefs) {
  const file = source + '/' + name + '.svg'
  const markup =
    `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 640 170" width="640" height="170">
 <defs><linearGradient id="strand"><stop stop-color="#9347fe" stop-opacity="0"/><stop offset=".29" stop-color="#9566ff" stop-opacity=".12"/><stop offset=".57" stop-color="#7d66df"/><stop offset="1" stop-color="#66dfff"/></linearGradient>${defs}${extraDefs}</defs>
 <g id="backdrop">${base}</g>
 <g id="illustration">${art}</g>
</svg>
`.replaceAll('><', '>\n<')
  if (process.argv.includes('--check'))
    assert.ok(fs.readFileSync(file, 'utf8') === markup, 'Stale ' + file)
  else fs.writeFileSync(file, markup)
}
const display = require('./monitor.cjs')({ random, round, many, grad, vertical, spark })
make('display', display.art, display.defs)
make(
  'prism',
  '<ellipse cx="489" cy="143" rx="79" ry="6" fill="#0c0e23" filter="url(#blur)"/>' +
    cube +
    ring +
    badge,
  updateDefs,
)
