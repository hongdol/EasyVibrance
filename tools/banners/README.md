# HDR and update artwork

The desktop app embeds `assets/banners/display.jpg`, `prism.jpg` and `ridge.png`.
`ridge.svg` is the source of the monitor and shortcut practice illustration.
Windows decodes the matching asset on demand. Neither SVG parsing nor Node.js is
part of the Windows build or the installed app.

## Rebuild

Use Linux x64, Node.js 24 and npm from this directory. The lockfile pins sharp
and its native binaries. The reference render used Node 24.22.3 and sharp 0.35.5.

```sh
npm ci --ignore-scripts
npm run build
npm run check
```

- Edit the shared sky, ribbons, tile and arrow in `art.cjs`. The tile embeds
  the 256 px PNG frame from `assets/EasyVibrance.ico`. Rebuild after icon changes.
- Edit the HDR scene in `monitor.cjs`. The fixed seed keeps the stars, mountain
  ridges and reflections repeatable.
- The standalone SVGs in `assets/banners/source` are generated from these files.
  To encode a hand-edited SVG on its own, run `node render.cjs`. Port lasting
  changes back to the generator before running the full build.
- The [original 1.5.0 artwork](https://github.com/hongdol/EasyVibrance/tree/125854e0085c7c113a740c6d28a923d3be5ed0f0/assets/banners/source)
  and its generators are preserved in the first artwork commit.

The 640 × 170 SVG viewport is rendered at 2× to preserve the 1280 × 340 source
resolution. Baseline JPEG with 4:4:4 chroma avoids subsampling colored edges.
The check verifies reproducibility, format, dimensions, a 48 KiB budget per
image, and RGB PSNR against the uncompressed render. The minimum is 43 dB
overall and 40 dB for the illustration at x ≥ 760. Compare using the same
platform and renderer. Also inspect dark gradients, ribbons, text contrast and
the close button in the four Windows previews.

## Windows measurements

With the v1.5.0 tag available locally, run from the repository root in Windows
PowerShell 5.1. The baseline folder is created under the system temporary path.

```powershell
$dir = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
New-Item -ItemType Directory $dir
git archive --format=zip -o "$dir/old.zip" v1.5.0 assets/banners
Expand-Archive "$dir/old.zip" "$dir/old"
./tools/banners/Measure.ps1 -Baseline "$dir/old/assets/banners"
```

The probe alternates two in-memory inputs, warming up five pairs, then
reporting the median and p95 of 51 decodes including pixel materialization.
It measures WPF image decoding and copying only. Modal layout and actual
game frame times require separate tests.
