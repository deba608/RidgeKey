import { useEffect, useRef, useState } from 'react'

const icons = {
  lock: <><rect x="5" y="10" width="14" height="11" rx="2.5" /><path d="M8 10V7a4 4 0 0 1 8 0v3m-4 5v2" /></>,
  help: <><circle cx="12" cy="12" r="9" /><path d="M9.7 9a2.4 2.4 0 0 1 4.7.6c0 1.7-2.4 2-2.4 3.7m0 2.9h.01" /></>,
  close: <path d="m6 6 12 12M18 6 6 18" />,
  check: <path d="m5 12 4 4L19 6" />,
}

function Icon({ name, size = 20 }: { name: keyof typeof icons; size?: number }) {
  return <svg aria-hidden="true" width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.65" strokeLinecap="round" strokeLinejoin="round">{icons[name]}</svg>
}

function Fingerprint() {
  return (
    <svg aria-hidden="true" width="58" height="58" viewBox="0 0 64 64" fill="none" stroke="currentColor" strokeWidth="2.25" strokeLinecap="round">
      <path d="M14 19a23 23 0 0 1 36-.5M9 30c.5-4 2-7 4-9M55 29a23 23 0 0 1 0 8M10 38c2-2 3-4 3-7 0-10 8.4-18 19-18s19 8 19 18c0 9-2 16-5 22M14 45c4-4 5-8 5-14a13 13 0 0 1 26 0c0 9-2 17-7 26M18 51c5-5 7-11 7-20a7 7 0 1 1 14 0c0 11-3 20-9 27M23 56c6-6 9-14 9-25m20 14c-1 4-2 7-4 10" />
    </svg>
  )
}

function Wallpaper() {
  return (
    <div aria-hidden="true" className="pointer-events-none absolute inset-0 overflow-hidden bg-[#101d3e]">
      <svg className="absolute inset-0 size-full" viewBox="0 0 1440 900" preserveAspectRatio="xMidYMid slice" fill="none">
        <defs>
          <radialGradient id="sky" cx="1040" cy="425" r="1120" gradientUnits="userSpaceOnUse"><stop stopColor="#3c72a9" /><stop offset=".52" stopColor="#1b386d" /><stop offset="1" stopColor="#0b122e" /></radialGradient>
          <linearGradient id="blue-fold" x1="80" y1="720" x2="475" y2="150" gradientUnits="userSpaceOnUse"><stop stopColor="#122659" /><stop offset=".38" stopColor="#335fb4" /><stop offset=".68" stopColor="#7ab7ed" /><stop offset=".84" stopColor="#506bc0" /><stop offset="1" stopColor="#242d72" /></linearGradient>
          <linearGradient id="bottom-fold" x1="408" y1="608" x2="812" y2="998" gradientUnits="userSpaceOnUse"><stop stopColor="#263d8a" /><stop offset=".48" stopColor="#16254d" /><stop offset=".8" stopColor="#101835" /><stop offset="1" stopColor="#2c2460" /></linearGradient>
          <linearGradient id="warm-fold" x1="1090" y1="657" x2="1370" y2="224" gradientUnits="userSpaceOnUse"><stop stopColor="#353d83" /><stop offset=".36" stopColor="#ae83b5" /><stop offset=".6" stopColor="#f3a69a" /><stop offset=".79" stopColor="#ffd0aa" /><stop offset="1" stopColor="#c87997" /></linearGradient>
          <linearGradient id="right-fold" x1="1084" y1="604" x2="1465" y2="774" gradientUnits="userSpaceOnUse"><stop stopColor="#5597e3" /><stop offset=".26" stopColor="#294f9c" /><stop offset=".61" stopColor="#283575" /><stop offset="1" stopColor="#171936" /></linearGradient>
          <filter id="wallpaper-softness" x="-15%" y="-15%" width="130%" height="130%"><feGaussianBlur stdDeviation="12" /></filter>
        </defs>
        <path fill="url(#sky)" d="M0 0h1440v900H0z" />
        <g filter="url(#wallpaper-softness)">
          <path fill="url(#blue-fold)" d="M-100 235C132 138 234 194 359 322c141 143 242 223 445 264 191 39 253 161 294 364H-100Z" />
          <path fill="url(#bottom-fold)" d="M-100 515c197-69 310-63 420 13 132 91 195 183 375 188 141 4 285-89 448-61 112 19 241 80 397 193v102H-100Z" />
          <path fill="url(#warm-fold)" d="M1540 113c-102 36-180 95-237 196-90 158-126 232-260 305-77 42-106 111-63 186 76 130 408 35 560-20Z" />
          <path fill="url(#right-fold)" d="M1540 425c-166 31-241 69-322 169-86 105-141 144-276 179-127 33-187 79-202 177h800Z" />
        </g>
      </svg>
      <div className="absolute inset-0 bg-[linear-gradient(180deg,#090f2a48_0%,transparent_47%,#090f2a22_70%,#090f2aa8_100%)]" />
    </div>
  )
}

const timeFormat = new Intl.DateTimeFormat(undefined, { hour: 'numeric', minute: '2-digit' })
const dateFormat = new Intl.DateTimeFormat(undefined, { weekday: 'long', month: 'long', day: 'numeric' })

const copy = {
  ready: { title: 'Unlock with Fingerprint', description: 'Simulate fingerprint scan' },
  scanning: { title: 'Scanning Fingerprint', description: 'Simulating a fingerprint scan…' },
  complete: { title: 'Fingerprint Matched', description: 'Return to lock screen' },
}

export default function App() {
  const [now, setNow] = useState(() => new Date())
  const [state, setState] = useState<keyof typeof copy>('ready')
  const help = useRef<HTMLDialogElement>(null)

  useEffect(() => {
    const timer = window.setInterval(() => setNow(new Date()), 1000)
    return () => window.clearInterval(timer)
  }, [])

  useEffect(() => {
    if (state !== 'scanning') return
    const timer = window.setTimeout(() => setState('complete'), 1300)
    return () => window.clearTimeout(timer)
  }, [state])

  const time = timeFormat.formatToParts(now)
  const period = time.find(({ type }) => type === 'dayPeriod')?.value
  const clock = time.filter(({ type }) => type !== 'dayPeriod').map(({ value }) => value).join('').trim()
  const text = copy[state]

  return (
    <div className="relative isolate flex min-h-svh flex-col overflow-hidden text-[#f8faff]">
      <Wallpaper />
      <main className="relative flex flex-1 flex-col items-center px-5 pt-[clamp(2rem,8vh,5.5rem)] text-center">
        <div className="text-center">
          <span className="mb-5 inline-flex text-[#eef4ff] drop-shadow-[0_1px_5px_#101b3b]"><Icon name="lock" size={26} /></span>
          <time dateTime={now.toISOString()}>
            <span className="block text-lg font-semibold tracking-[-.025em] text-[#edf3ff] drop-shadow-[0_1px_5px_#101b3b] sm:text-[23px]">{dateFormat.format(now)}</span>
            <span className="relative mt-0.5 inline-block">
              <span className="block text-[clamp(5rem,14vw,10rem)] leading-[.98] font-semibold tracking-[-.085em] text-[#e6efff] tabular-nums drop-shadow-[0_4px_24px_#09163655]">{clock}</span>
              {period && <span className="mt-1 block text-sm font-semibold text-[#eef4ff] sm:absolute sm:bottom-[.75em] sm:left-full sm:ml-4 sm:text-base">{period}</span>}
            </span>
          </time>
        </div>

        <section aria-labelledby="unlock-title" className="mt-auto flex w-full flex-col items-center pt-[clamp(4rem,14vh,9rem)] pb-[clamp(1.5rem,8vh,5rem)]">
          <h1 id="unlock-title" className="sr-only">Fingerprint lock screen</h1>
          <button type="button" aria-label={text.description} aria-disabled={state === 'scanning'} onClick={() => { if (state !== 'scanning') setState(state === 'complete' ? 'ready' : 'scanning') }} className="group flex min-h-11 cursor-pointer flex-col items-center rounded-[28px] px-5 pb-2 focus-visible:outline-white aria-disabled:cursor-wait">
            <span className="relative grid size-[88px] place-items-center rounded-full border border-white/35 bg-[#101b3db3] shadow-[inset_0_1px_2px_#ffffff32,0_10px_32px_#0b153335] backdrop-blur-xl transition-colors group-hover:bg-[#263b67] sm:size-[100px]">
              {state === 'scanning' && <span className="absolute inset-[5px] animate-pulse rounded-full border-2 border-[#e5f0ff]" />}
              {state === 'complete' ? <Icon name="check" size={44} /> : <Fingerprint />}
            </span>
            <span className="mt-4 text-xl font-semibold tracking-[-.025em] [text-shadow:0_1px_8px_#0a1433,0_1px_3px_#0a1433] sm:text-2xl">{text.title}</span>
            <span className="mt-1 text-sm font-medium text-[#f1f5ff] [text-shadow:0_1px_8px_#0a1433,0_1px_3px_#0a1433] sm:text-base">{text.description}</span>
          </button>
          <p role="status" className="sr-only">{state === 'complete' ? 'Simulated fingerprint match. Your laptop’s lock state has not changed.' : state === 'scanning' ? 'Simulating a fingerprint scan.' : ''}</p>
        </section>
      </main>

      <footer className="relative flex min-h-[82px] items-start justify-end px-6 sm:min-h-[95px] sm:px-10">
        <button type="button" aria-label="Fingerprint help" onClick={() => help.current?.showModal()} className="grid size-12 cursor-pointer place-items-center rounded-full border border-white/25 bg-[#111b3fc9] backdrop-blur-xl hover:bg-[#263b67] sm:size-13"><Icon name="help" size={22} /></button>
        <div aria-hidden="true" className="absolute bottom-3 left-1/2 h-[5px] w-[132px] -translate-x-1/2 rounded-full bg-[#f3f6ff] sm:bottom-4 sm:w-[150px]" />
      </footer>

      <dialog ref={help} aria-labelledby="help-title" className="m-auto w-[calc(100%-2.5rem)] max-w-sm rounded-[28px] border border-white/25 bg-[#17243a] p-6 text-[#f8faff] shadow-2xl backdrop:bg-[#090f2a99] backdrop:backdrop-blur-sm">
        <div className="flex items-center justify-between gap-4">
          <h2 id="help-title" className="text-xl font-semibold">Fingerprint help</h2>
          <button type="button" autoFocus aria-label="Close help" onClick={() => help.current?.close()} className="grid size-11 shrink-0 cursor-pointer place-items-center rounded-full bg-[#293b58] hover:bg-[#3a4f70]"><Icon name="close" /></button>
        </div>
        <p className="mt-3 text-[15px] leading-relaxed text-[#e0e9f8]">Select the fingerprint button to preview the unlock flow. This page isn’t connected to a fingerprint reader and can’t lock or unlock your laptop.</p>
      </dialog>
    </div>
  )
}
