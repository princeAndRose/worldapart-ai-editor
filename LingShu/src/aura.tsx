import type { CSSProperties } from 'react'
import type { Person } from './data'

export type Aura = {
  accent: string
  moonHalo: string
  mistTint: string
  place: string
  seal: string
}

const PALETTES: Omit<Aura, 'place' | 'seal'>[] = [
  {
    accent: '#B83A2A',
    moonHalo: 'rgba(188, 72, 54, 0.26)',
    mistTint: 'rgba(132, 44, 34, 0.20)',
  },
  {
    accent: '#4D8F81',
    moonHalo: 'rgba(66, 128, 116, 0.25)',
    mistTint: 'rgba(40, 82, 74, 0.20)',
  },
  {
    accent: '#5B84A6',
    moonHalo: 'rgba(80, 126, 166, 0.25)',
    mistTint: 'rgba(44, 70, 96, 0.20)',
  },
  {
    accent: '#B58F50',
    moonHalo: 'rgba(174, 136, 72, 0.25)',
    mistTint: 'rgba(98, 72, 34, 0.20)',
  },
  {
    accent: '#8D6696',
    moonHalo: 'rgba(132, 90, 146, 0.24)',
    mistTint: 'rgba(78, 50, 88, 0.20)',
  },
]

const NAMED: Record<string, { idx: number; place: string; seal: string }> = {
  苏倾盏: { idx: 0, place: '河望镇', seal: '河望' },
  陆浩元: { idx: 1, place: '玄一门', seal: '玄一' },
  李清月: { idx: 2, place: '外山云阶', seal: '接引' },
  谢长风: { idx: 3, place: '临州城', seal: '临州' },
}

export function characterAura(p: Person): Aura {
  const known = NAMED[p.name]
  if (known) return { ...PALETTES[known.idx], place: known.place, seal: known.seal }
  let hash = 0
  const seed = p.id || p.name || '0'
  for (let i = 0; i < seed.length; i++) hash = (hash * 31 + seed.charCodeAt(i)) >>> 0
  const pal = PALETTES[hash % PALETTES.length]
  const cleanTitle = (p.title || '').trim()
  const seal =
    p.npc != null
      ? (p.name || '凡尘').slice(0, 2)
      : cleanTitle.length >= 2
        ? cleanTitle.slice(0, 2)
        : (p.name || '原创').slice(0, 2)
  const place = p.origin || (p.npc != null ? '不问凡尘' : '原创人物')
  return { ...pal, place, seal }
}

export function auraVars(a: Aura): CSSProperties {
  return {
    '--accent': a.accent,
    '--moon-halo': a.moonHalo,
    '--mist-tint': a.mistTint,
  } as CSSProperties
}

export function ScrollFrame() {
  const path = 'M1 21V1h20M5 17V5h12'
  return (
    <>
      <div className="silkGrain" aria-hidden="true" />
      <div className="scrollFrame" aria-hidden="true" />
      <svg className="cornerSvg tl" aria-hidden="true" viewBox="0 0 22 22" fill="none" stroke="currentColor" strokeWidth="1.3">
        <path d={path} />
      </svg>
      <svg className="cornerSvg tr" aria-hidden="true" viewBox="0 0 22 22" fill="none" stroke="currentColor" strokeWidth="1.3">
        <path d={path} />
      </svg>
      <svg className="cornerSvg bl" aria-hidden="true" viewBox="0 0 22 22" fill="none" stroke="currentColor" strokeWidth="1.3">
        <path d={path} />
      </svg>
      <svg className="cornerSvg br" aria-hidden="true" viewBox="0 0 22 22" fill="none" stroke="currentColor" strokeWidth="1.3">
        <path d={path} />
      </svg>
    </>
  )
}

export function InkStageBg({ shift }: { shift?: { x: number; y: number } }) {
  const style = shift
    ? { transform: `translate3d(${(-shift.x * 11).toFixed(1)}px, ${(-shift.y * 6).toFixed(1)}px, 0)` }
    : undefined
  return (
    <div className="inkStageBg" style={style} aria-hidden="true">
      <svg className="inkStageSvg" viewBox="0 0 1440 900" preserveAspectRatio="xMidYMax slice" fill="none">
        <defs>
          <linearGradient id="ls-mFar" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="#2E2E29" stopOpacity="0.50" />
            <stop offset="100%" stopColor="#0C0D0C" stopOpacity="0" />
          </linearGradient>
          <linearGradient id="ls-mMid" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="#1E201D" stopOpacity="0.78" />
            <stop offset="100%" stopColor="#0C0D0C" stopOpacity="0.1" />
          </linearGradient>
          <linearGradient id="ls-mNear" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="#141513" stopOpacity="0.94" />
            <stop offset="100%" stopColor="#0B0C0B" stopOpacity="1" />
          </linearGradient>
          <linearGradient id="ls-lat" x1="0" y1="0" x2="1" y2="0">
            <stop offset="0%" stopColor="#C8AA70" stopOpacity="0.065" />
            <stop offset="100%" stopColor="#C8AA70" stopOpacity="0" />
          </linearGradient>
        </defs>
        <g stroke="url(#ls-lat)" strokeWidth="0.9">
          <path d="M40 80 H 320 M40 220 H 290 M40 360 H 250 M40 500 H 210 M40 640 H 180" />
          <path d="M110 80 V 640 M210 80 V 500 M310 80 V 260" />
          <path d="M40 150 L 110 80 L 180 150 L 110 220 Z M180 150 L 250 80 L 310 140" />
          <path d="M40 290 L 110 220 L 180 290 L 110 360 Z" />
        </g>
        <path
          d="M-40 610 C 120 520, 260 555, 420 480 C 570 408, 690 458, 860 375 C 1010 302, 1160 356, 1310 298 C 1380 272, 1430 295, 1490 315 L 1490 920 L -40 920 Z"
          fill="url(#ls-mFar)"
        />
        <path
          d="M420 480 C 570 408, 690 458, 860 375 C 1010 302, 1160 356, 1310 298"
          stroke="#C8AA70"
          strokeOpacity="0.14"
          strokeWidth="1"
        />
        <path
          d="M-40 705 C 190 640, 320 665, 510 588 C 680 518, 800 578, 990 500 C 1160 432, 1300 482, 1490 426 L 1490 920 L -40 920 Z"
          fill="url(#ls-mMid)"
        />
        <path
          d="M-40 812 C 250 768, 490 822, 770 762 C 1030 712, 1250 755, 1490 706 L 1490 920 L -40 920 Z"
          fill="url(#ls-mNear)"
        />
        <g opacity="0.34" fill="#181A17" stroke="#262823" strokeWidth="1">
          <path d="M1460 118 C 1380 132, 1320 156, 1256 196 C 1234 210, 1212 222, 1188 228 C 1218 226, 1244 216, 1272 200 C 1322 172, 1388 152, 1460 144 Z" />
          <path d="M1352 154 C 1324 176, 1300 198, 1276 230 C 1296 208, 1324 188, 1364 166 Z" />
          <ellipse cx="1220" cy="212" rx="44" ry="12" transform="rotate(-12 1220 212)" />
          <ellipse cx="1282" cy="176" rx="52" ry="14" transform="rotate(-16 1282 176)" />
          <ellipse cx="1358" cy="144" rx="58" ry="16" transform="rotate(-10 1358 144)" />
          <ellipse cx="1272" cy="236" rx="34" ry="10" transform="rotate(8 1272 236)" />
        </g>
        <g stroke="#C8AA70" strokeOpacity="0.28" strokeWidth="1.15" strokeLinecap="round">
          <path d="M518 226 q4 -4 8 0 q4 -4 8 0" />
          <path d="M542 216 q3 -3 6 0 q3 -3 6 0" />
          <path d="M500 238 q3 -3 6 0 q3 -3 6 0" />
        </g>
      </svg>
      <div className="mistBand" />
    </div>
  )
}

export function MoonGate({ className = '' }: { className?: string }) {
  return (
    <div className={'moonGate ' + className} aria-hidden="true">
      <svg viewBox="0 0 520 520" fill="none">
        <defs>
          <radialGradient id="ls-moonGlow" cx="50%" cy="46%" r="50%">
            <stop offset="0%" stopColor="#F2E7D0" stopOpacity="0.14" />
            <stop offset="56%" stopColor="#C8AA70" stopOpacity="0.05" />
            <stop offset="100%" stopColor="#0C0D0C" stopOpacity="0" />
          </radialGradient>
          <linearGradient id="ls-ringGold" x1="0%" y1="0%" x2="100%" y2="100%">
            <stop offset="0%" stopColor="#DFC48C" stopOpacity="0.58" />
            <stop offset="50%" stopColor="#C8AA70" stopOpacity="0.18" />
            <stop offset="100%" stopColor="#DFC48C" stopOpacity="0.46" />
          </linearGradient>
        </defs>
        <circle cx="260" cy="260" r="222" fill="url(#ls-moonGlow)" />
        <circle cx="260" cy="260" r="236" stroke="url(#ls-ringGold)" strokeWidth="1.15" />
        <circle cx="260" cy="260" r="225" stroke="#C8AA70" strokeOpacity="0.16" strokeWidth="0.8" />
        <g className="moonOrbit">
          <circle
            cx="260"
            cy="260"
            r="249"
            stroke="#C8AA70"
            strokeOpacity="0.18"
            strokeWidth="0.85"
            strokeDasharray="2 10"
          />
          <line x1="260" y1="8" x2="260" y2="23" stroke="#C8AA70" strokeOpacity="0.48" strokeWidth="1.1" />
          <line x1="260" y1="497" x2="260" y2="512" stroke="#C8AA70" strokeOpacity="0.48" strokeWidth="1.1" />
          <line x1="8" y1="260" x2="23" y2="260" stroke="#C8AA70" strokeOpacity="0.48" strokeWidth="1.1" />
          <line x1="497" y1="260" x2="512" y2="260" stroke="#C8AA70" strokeOpacity="0.48" strokeWidth="1.1" />
        </g>
        <path d="M84 388 Q 260 440 436 388" stroke="#C8AA70" strokeOpacity="0.20" strokeWidth="0.9" />
        <path d="M132 414 Q 260 448 388 414" stroke="#C8AA70" strokeOpacity="0.10" strokeWidth="0.8" />
      </svg>
    </div>
  )
}
