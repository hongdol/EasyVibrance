let seed=8841
const random=()=> (seed=seed*16807%2147483647)/2147483647
const round=v=> +v.toFixed(2)
const many=(n,paint)=>Array.from({length:n},(_,i)=>paint(i)).join('')
const grad=(id,colors,params='')=>'<linearGradient id="'+id+'" '+params+'>'+colors.map((color,i)=>'<stop offset="'+i/(colors.length-1)+'" stop-color="'+color+'"/>').join('')+'</linearGradient>'
const vertical='x1="0" x2="0" y1="0" y2="1"'
const sky= many(134,i=>'<circle cx="'+round(222+random()*320)+'" cy="'+round(random()*126)+'" r="'+round(.18+random()*.64)+'" fill="#cccfff" opacity="'+round(random()*.6)+'"/>')
const spark=(x,y,s,c)=>`<path transform="translate(${x} ${y}) scale(${s})" d="M0 -7C0 -1 1 0 6 0C1 0 0 1 0 7C0 1 -1 0 -6 0C-1 0 0 -1 0 -7" fill="${c}"/>`
const trails= many(28,i=>`<path d="M132 ${143-i*.45} C220 ${144-i*.2} 254 ${42+i*2.8} 344 ${93+i*.85} S464 ${145-i*1.6} 570 ${12+i*2.2}" stroke="url(#trail)" stroke-width=".65" opacity="${round(.29-.007*i)}" fill="none"/>`)
const ridge=(y,rough,peaks,c)=>{
 let a=peaks.map(x=>x+y)
 for(let i=0;i<5;i++) {
 let b=[a[0]]
 for(let j=1;j<a.length;j++)b.push((a[j-1]+a[j])/2+rough*(random()-.5),a[j])
 a=b;rough*=.57
 }
 return '<path d="M'+a.map((y,j)=>round(j/(a.length-1)*160)+','+round(y)).join(' L')+' V95 H0Z" fill="'+c+'"/>'
}
let screen=`
<rect width="160" height="94" fill="url(#dusk)"/>
<ellipse cx="99" cy="58" rx="89" ry="56" fill="url(#bloom)"/>
<ellipse cx="155" cy="33" rx="62" ry="50" fill="url(#blue)"/>
<path d="M-10 0H154C97 3 91 32 54 32S12 29 -10 49Z" fill="url(#veil)" opacity=".9"/>
<path d="M-4 51 Q20 25 59 25 T136 -14 L115 -22Q75 22 39 16T-4 51Z" fill="url(#silk)" opacity=".7" filter="url(#blur)"/>
${many(65,i=>`<circle cx="${round(random()*162)}" cy="${round(random()*39)}" r="${round(.1+random()*.5)}" opacity="${round(random()*.9)}" fill="#fff"/>`)}
${spark(30,18,.42,'#fff')}${spark(120,13,.3,'#dbeeff')}
<circle cx="98" cy="56" r="18" fill="url(#sun)"/>
${ridge(53,3,[1,-2,-9,1,0,1,3,0,-1,1,-8,-4,-12,-7,-10],'#9466d8')}
${ridge(59,4,[-15,-8,-12,-7,-4,1,-2,2,0,2,-3,-5,-6,-15,-22],'url(#mid)')}
<path d="M0 61H160V96H0Z" fill="url(#water)"/>
${many(66,i=>`<path d="M${round(98+(random()-.52)*(9+i*.75))} ${round(61+random()*31)} h${round(1+random()*10)}" stroke="#ffe6c4" stroke-width=".65" opacity="${round(random()*.6)}"/>`)}
${ridge(71,3,[-40,-36,-29,-22,-24,-16,-12,-5,-4,-3,0,1,3,2,4,2,0,1,1,-5,-4,-10,-12,-14,-20,-24,-23,-32],'url(#close)').replace('V95 H0Z','V92 H0Z').replace(/ L5[6-9].+? L11[0-9]/,' L62 72 L80 77 L0 89 V98 H160 V80 L113 72 L101 70 L115')}
<path d="M0 49L15 55 27 65 40 69 56 76 67 80 24 87 0 94ZM160 51L138 60 129 71 110 77 94 80 160 96Z" fill="#161657"/>
<path d="M0 63L17 70 23 76 47 81 61 87 79 94H0ZM160 62L147 72 132 81 109 89 90 94H160Z" fill="#0b1033"/>`
let svg=`<svg width="550" height="169" viewBox="0 0 550 169" xmlns="http://www.w3.org/2000/svg"><defs>
${grad("dusk",['#15147a','#563dd8','#b563ff','#f0a3c8','#512ab3'],vertical)}
${grad("veil",['#151d77','#5634bb','#6edbff'],'x1="0" x2="1" y1=".4" y2=".2"')}
${grad("silk",['#4931cc','#bf80ff','#824dff','#48efff'])}
${grad("mid",['#3827ae','#9757ec','#f788c3','#6952db','#29318d'])}
${grad("close",['#211681','#4924b6','#7551d1','#1c2e92'])}
${grad("sun",['#fffef6','#fff39e','#ffa48d'],vertical)}
${grad("water",['#745fe9','#ffa8c0','#6242bc','#26287e'],vertical)}
${grad("bezel",['#d5ceff','#968add','#e4e2ff','#847eda','#3c3f7f'])}
${grad("base",['#474eae','#a1a7ed','#494da7','#242866'])}
${grad("leg",['#202048','#6266b6','#c5c1ff'],vertical)}
${grad("shade",['#171d2b','#1a2132','#242554','#162d49'])}
<linearGradient id="trail"><stop stop-color="#9866ff" stop-opacity="0"/><stop offset=".32" stop-color="#9566ff"/><stop offset=".64" stop-color="#675aff"/><stop offset="1" stop-color="#27e6fa"/></linearGradient>
<radialGradient id="bloom"><stop stop-color="#fff7b2"/><stop offset=".22" stop-color="#ffb18f"/><stop offset=".5" stop-color="#ff6eaa" stop-opacity=".81"/><stop offset="1" stop-color="#7132ed" stop-opacity="0"/></radialGradient>
<radialGradient id="blue"><stop stop-color="#45f4ff"/><stop offset="1" stop-color="#4f6dff" stop-opacity="0"/></radialGradient>
<radialGradient id="halo"><stop stop-color="#7458f2" stop-opacity=".53"/><stop offset="1" stop-color="#6c51ed" stop-opacity="0"/></radialGradient>
<linearGradient id="fade" x1="0" x2="0" y1=".38" y2="1"><stop stop-color="#181d2b" stop-opacity="0"/><stop offset="1" stop-color="#181d2b"/></linearGradient>
<filter id="blur"><feGaussianBlur stdDeviation="2.8"/></filter><clipPath id="display"><rect width="160" height="94" rx="4"/></clipPath>
</defs>
<rect width="550" height="169" fill="url(#shade)"/><rect width="550" height="169" fill="url(#fade)"/>
<ellipse cx="400" cy="85" rx="140" ry="89" fill="url(#halo)"/>
${sky}${trails}
${spark(306,70,.77,'#aa8aff')}${spark(471,21,.7,'#82efff')}${spark(488,102,1.1,'#b4e7ff')}
<g transform="translate(407 85) scale(.87)">
<ellipse cx="0" cy="63" rx="84" ry="10" fill="#0a0e25" opacity=".72" filter="url(#blur)"/>
<path d="M-29 62L-13 57 19 56 32 62V64Q31 65 29 65H-28Z" fill="#7978c2"/>
<path d="M-30 62L-14 57 17 56 32 62V63L-30 64Z" fill="url(#base)" stroke="#bdbff9" stroke-width=".45"/>
<path d="M-9 36H10L12 58L19 61H-18L-11 58Z" fill="url(#leg)"/>
<g transform="matrix(1 -.039 .009 1 -80 -54)">
<rect x="-4.8" y="-4" width="171" height="105" rx="8.3" fill="#363a6a"/>
<rect x="-5" y="-5" width="170" height="104" rx="8" stroke="url(#bezel)" stroke-width="1.7" fill="#0b0d24"/>
<g clip-path="url(#display)">${screen}</g>
<rect x="76" y="96" width="9" height=".8" rx=".4" fill="#9189e0"/><circle cx="154" cy="96" r=".74" fill="#64ffda"/>
</g></g></svg>`
module.exports = svg
