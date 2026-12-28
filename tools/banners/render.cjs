const fs = require('node:fs')
const path = require('node:path')
const assert = require('node:assert/strict')
const sharp = require('sharp')
const root = path.resolve(__dirname, '../../assets/banners')
const check = process.argv.includes('--check')

// WIC can downsample baseline JPEG during decoding. Keep full chroma
// resolution for the fine violet, blue and cyan edges on dark backgrounds.
const options = {
  quality: 92,
  chromaSubsampling: '4:4:4',
  progressive: false,
  trellisQuantisation: true,
  overshootDeringing: true,
}

async function render(name) {
  const file = path.join(root, name + '.jpg')
  const source = path.join(root, 'source', name + '.svg')
  const { data, info } = await sharp(source, { density: 144 })
    .removeAlpha()
    .raw()
    .toBuffer({ resolveWithObject: true })
  const raw = { width: 1280, height: 340, channels: 3 }
  for (const key of Object.keys(raw)) assert.equal(info[key], raw[key])
  const encoded = await sharp(data, { raw }).jpeg(options).toBuffer()
  if (check)
    assert.ok(
      encoded.equals(fs.readFileSync(file)),
      'Stale ' + name + ' JPEG or different renderer. See tools/banners/README.md.',
    )
  const meta = await sharp(encoded).metadata()
  assert.equal(meta.chromaSubsampling, '4:4:4')
  assert.ok(!meta.isProgressive)
  const pixels = await sharp(encoded).raw().toBuffer()
  // Check the illustration separately so the quiet text area can't hide damage.
  function psnr(firstColumn) {
    let sum = 0
    for (let y = 0; y < raw.height; y++) {
      const start = y * raw.width * 3
      for (let x = firstColumn * 3; x < raw.width * 3; x++)
        sum += (data[start + x] - pixels[start + x]) ** 2
    }
    return 10 * Math.log10((255 ** 2 * (raw.width - firstColumn) * raw.height * 3) / sum)
  }
  const full = psnr(0),
    art = psnr(760)
  console.log(
    name,
    encoded.length,
    'bytes, PSNR (full / illustration)',
    full.toFixed(2),
    art.toFixed(2),
    'dB',
  )
  assert.ok(encoded.length <= 48 * 1024 && full >= 43 && art >= 40, 'Check size and rendering quality')
  if (!check) fs.writeFileSync(file, encoded)
}

async function main() {
  for (const name of ['display', 'prism']) await render(name)
}
main().catch((e) => {
  console.error(e)
  process.exitCode = 1
})
