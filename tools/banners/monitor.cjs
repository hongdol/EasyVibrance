// Share the same seeded sequence as the sky to keep the original mountain ridges.
module.exports = function monitor({ random, round, many, grad, vertical, spark }) {
  const ridge = (y, rough, peaks, c) => {
    let a = peaks.map((x) => x + y)
    for (let i = 0; i < 5; i++) {
      let b = [a[0]]
      for (let j = 1; j < a.length; j++) b.push((a[j - 1] + a[j]) / 2 + rough * (random() - 0.5), a[j])
      a = b
      rough *= 0.57
    }
    return (
      '<path d="M' +
      a.map((y, j) => round((j / (a.length - 1)) * 160) + ',' + round(y)).join(' L') +
      ' V95 H0Z" fill="' +
      c +
      '"/>'
    )
  }
  const screen = `
<rect width="160" height="94" fill="url(#dusk)"/>
<ellipse cx="99" cy="58" rx="89" ry="56" fill="url(#bloom)"/>
<ellipse cx="155" cy="33" rx="62" ry="50" fill="url(#blue)"/>
<path d="M-10 0H154C97 3 91 32 54 32S12 29 -10 49Z" fill="url(#veil)" opacity=".9"/>
<path d="M-4 51 Q20 25 59 25 T136 -14 L115 -22Q75 22 39 16T-4 51Z" fill="url(#silk)" opacity=".7" filter="url(#monitorBlur)"/>
${many(65, (i) => `<circle cx="${round(random() * 162)}" cy="${round(random() * 39)}" r="${round(0.1 + random() * 0.5)}" opacity="${round(random() * 0.9)}" fill="#fff"/>`)}
${spark(30, 18, 0.42, '#fff')}${spark(120, 13, 0.3, '#dbeeff')}
<circle cx="98" cy="56" r="18" fill="url(#sun)"/>
${ridge(53, 3, [1, -2, -9, 1, 0, 1, 3, 0, -1, 1, -8, -4, -12, -7, -10], '#9466d8')}
${ridge(59, 4, [-15, -8, -12, -7, -4, 1, -2, 2, 0, 2, -3, -5, -6, -15, -22], 'url(#mid)')}
<path d="M0 61H160V96H0Z" fill="url(#water)"/>
${many(66, (i) => `<path d="M${round(98 + (random() - 0.52) * (9 + i * 0.75))} ${round(61 + random() * 31)} h${round(1 + random() * 10)}" stroke="#ffe6c4" stroke-width=".65" opacity="${round(random() * 0.6)}"/>`)}
${ridge(
  71,
  3,
  [
    -40, -36, -29, -22, -24, -16, -12, -5, -4, -3, 0, 1, 3, 2, 4, 2, 0, 1, 1, -5, -4, -10, -12, -14,
    -20, -24, -23, -32,
  ],
  'url(#close)',
)
  .replace('V95 H0Z', 'V92 H0Z')
  .replace(/ L5[6-9].+? L11[0-9]/, ' L62 72 L80 77 L0 89 V98 H160 V80 L113 72 L101 70 L115')}
<path d="M0 49L15 55 27 65 40 69 56 76 67 80 24 87 0 94ZM160 51L138 60 129 71 110 77 94 80 160 96Z" fill="#161657"/>
<path d="M0 63L17 70 23 76 47 81 61 87 79 94H0ZM160 62L147 72 132 81 109 89 90 94H160Z" fill="#0b1033"/>`
  const defs = `
${grad('dusk', ['#15147a', '#563dd8', '#b563ff', '#f0a3c8', '#512ab3'], vertical)}
${grad('veil', ['#151d77', '#5634bb', '#6edbff'], 'x1="0" x2="1" y1=".4" y2=".2"')}
${grad('silk', ['#4931cc', '#bf80ff', '#824dff', '#48efff'])}
${grad('mid', ['#3827ae', '#9757ec', '#f788c3', '#6952db', '#29318d'])}
${grad('close', ['#211681', '#4924b6', '#7551d1', '#1c2e92'])}
${grad('sun', ['#fffef6', '#fff39e', '#ffa48d'], vertical)}
${grad('water', ['#745fe9', '#ffa8c0', '#6242bc', '#26287e'], vertical)}
${grad('bezel', ['#d5ceff', '#968add', '#e4e2ff', '#847eda', '#3c3f7f'])}
${grad('base', ['#474eae', '#a1a7ed', '#494da7', '#242866'])}
${grad('leg', ['#202048', '#6266b6', '#c5c1ff'], vertical)}
<radialGradient id="bloom"><stop stop-color="#fff7b2"/><stop offset=".22" stop-color="#ffb18f"/><stop offset=".5" stop-color="#ff6eaa" stop-opacity=".81"/><stop offset="1" stop-color="#7132ed" stop-opacity="0"/></radialGradient>
<radialGradient id="blue"><stop stop-color="#45f4ff"/><stop offset="1" stop-color="#4f6dff" stop-opacity="0"/></radialGradient>
<filter id="monitorBlur"><feGaussianBlur stdDeviation="2.8"/></filter><clipPath id="display"><rect width="160" height="94" rx="4"/></clipPath>`
  const art = `
<g transform="translate(491 85) scale(.91)">
<ellipse cx="0" cy="63" rx="84" ry="10" fill="#0a0e25" opacity=".72" filter="url(#monitorBlur)"/>
<path d="M-29 62L-13 57 19 56 32 62V64Q31 65 29 65H-28Z" fill="#7978c2"/>
<path d="M-30 62L-14 57 17 56 32 62V63L-30 64Z" fill="url(#base)" stroke="#bdbff9" stroke-width=".45"/>
<path d="M-9 36H10L12 58L19 61H-18L-11 58Z" fill="url(#leg)"/>
<g transform="matrix(1 -.039 .009 1 -80 -54)">
<rect x="-4.8" y="-4" width="171" height="105" rx="8.3" fill="#363a6a"/>
<rect x="-5" y="-5" width="170" height="104" rx="8" stroke="url(#bezel)" stroke-width="1.7" fill="#0b0d24"/>
<g clip-path="url(#display)">${screen}</g>
<rect x="76" y="96" width="9" height=".8" rx=".4" fill="#9189e0"/><circle cx="154" cy="96" r=".74" fill="#64ffda"/>
</g></g>`
  return { defs, art }
}
