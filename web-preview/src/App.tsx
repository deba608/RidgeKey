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
    <svg aria-hidden="true" width="64" height="64" viewBox="0 0 100 100" fill="none" stroke="currentColor" strokeWidth="3.2" strokeLinecap="round" strokeLinejoin="round">
      <path d="M71.6 84.8C71.2 84.4 70.2 83.3 69.4 82.4C68.6 81.5 67.8 80.4 67 79.5C66.2 78.6 65.6 77.9 64.9 77C64.2 76.1 63.4 75 62.7 74C62 73 61.4 72.1 60.8 71.2C60.2 70.3 59.7 69.4 59.1 68.4C58.5 67.4 57.9 66.1 57.4 65C56.9 63.9 56.5 63.1 56.1 62C55.7 60.9 55.3 59.5 55 58.4C54.7 57.3 54.5 56.4 54.3 55.2C54.1 54.1 53.9 52.7 53.7 51.5C53.6 50.3 53.5 49.3 53.4 48.2C53.3 47.1 53.2 46.1 53.2 44.9C53.2 43.7 53.2 42.3 53.2 41.1C53.2 39.9 53.5 38.7 53 37.8C52.5 36.9 51.1 35.9 50.1 35.8C49.1 35.7 47.8 36.3 47.2 37.1C46.6 37.9 46.5 39.5 46.4 40.6C46.3 41.7 46.4 42.8 46.4 43.9C46.4 45 46.5 46 46.6 47.2C46.7 48.4 46.7 49.8 46.8 51C46.9 52.2 47 53.1 47.2 54.3C47.4 55.4 47.6 56.8 47.8 57.9C48 59 48.5 60.7 48.6 61.2M50.7 67C50.9 67.5 51.6 69 52.1 70C52.6 71 53.3 72.2 53.9 73.3C54.5 74.4 55.2 75.5 55.9 76.5C56.5 77.5 57.2 78.3 57.8 79.2C58.4 80.1 59 80.9 59.7 81.8C60.4 82.7 61.3 83.7 62.1 84.7C62.9 85.7 63.7 86.7 64.5 87.6C65.3 88.5 66.4 89.6 66.8 90M75.3 79.3C74.9 78.9 73.9 77.8 73.1 76.9C72.3 76 71.4 74.9 70.7 74C70 73.1 69.4 72.3 68.7 71.4C68 70.5 67.5 69.7 66.8 68.7C66.1 67.7 65.4 66.5 64.8 65.5C64.2 64.5 63.8 63.7 63.3 62.6C62.8 61.5 62.2 60.2 61.8 59.1C61.4 58 61.2 57 60.9 55.9C60.6 54.8 60.4 53.9 60.2 52.7C60 51.6 59.8 50.2 59.7 49C59.6 47.8 59.5 46.8 59.5 45.7C59.5 44.6 59.4 43.6 59.4 42.4C59.4 41.2 59.4 39.8 59.3 38.6C59.2 37.4 59.2 36.4 58.8 35.4C58.4 34.4 57.9 33.4 57.1 32.5C56.3 31.6 55.2 30.8 54.2 30.3C53.2 29.8 52.1 29.5 51 29.3C49.9 29.1 48.8 29.2 47.7 29.4C46.6 29.6 45.2 30.1 44.2 30.7C43.2 31.3 42.4 31.9 41.7 32.8C41 33.7 40.2 34.9 39.8 36C39.4 37.1 39.2 38.1 39.1 39.2C39 40.3 39 41.3 39 42.5C39 43.7 39.1 45 39.1 46.2C39.1 47.4 39.3 49 39.3 49.5M39.9 55.7C40 56.3 40.3 58.2 40.5 59.4C40.7 60.6 41 61.6 41.3 62.7C41.6 63.8 42 65 42.4 66.2C42.8 67.4 43.2 68.6 43.7 69.7C44.2 70.8 44.7 72 45.2 73.1C45.7 74.2 46.1 75.1 46.7 76.1C47.3 77.1 48.3 78.8 48.6 79.3M37.4 95.1C37.9 94.8 39.3 94.2 40.3 93.6C41.3 93 42.4 92.3 43.5 91.7C44.6 91.1 45.7 90.4 46.7 89.7C47.7 89 48.5 88.5 49.4 87.8C50.3 87.1 51.1 86.5 52 85.8C52.9 85.1 54.4 83.8 54.9 83.4M47.9 98.4C48.4 98 49.8 96.8 50.8 96C51.8 95.2 52.7 94.4 53.6 93.6C54.5 92.8 55.4 91.9 56.3 91C57.2 90.1 58.5 88.8 58.9 88.3M78.3 73C78 72.6 76.9 71.4 76.2 70.5C75.5 69.6 74.6 68.5 73.9 67.5C73.2 66.5 72.6 65.7 72 64.8C71.4 63.9 70.8 63 70.2 62C69.6 61 69 59.8 68.5 58.7C68 57.6 67.7 56.7 67.4 55.6C67.1 54.5 66.7 53.1 66.5 51.9C66.3 50.7 66.1 49.7 66 48.6C65.9 47.5 65.8 46.5 65.8 45.3C65.8 44.1 65.7 42.8 65.7 41.6C65.7 40.4 65.7 39.4 65.6 38.3C65.5 37.2 65.5 36.1 65.3 35C65 33.9 64.6 32.5 64.1 31.5C63.6 30.4 63.1 29.6 62.4 28.7C61.7 27.8 61 27.1 60.1 26.3C59.2 25.6 57.9 24.8 56.9 24.2C55.9 23.6 55 23.3 53.9 23C52.8 22.7 51.4 22.5 50.2 22.4C49 22.3 48 22.4 46.9 22.5C45.8 22.6 44.7 22.8 43.6 23.2C42.5 23.6 41.2 24.1 40.2 24.7C39.2 25.3 38 26.3 37.6 26.6M33.7 31.5C33.5 32 32.7 33.4 32.4 34.5C32.1 35.6 31.8 37 31.7 38.2C31.6 39.4 31.6 40.4 31.6 41.5C31.6 42.6 31.6 43.6 31.6 44.8C31.6 46 31.6 47.4 31.7 48.6C31.8 49.8 31.8 50.8 31.9 51.9C32 53 32.1 54 32.3 55.2C32.4 56.4 32.6 57.8 32.8 58.9C33 60 33.1 61 33.4 62.1C33.6 63.2 34 64.6 34.3 65.7C34.6 66.8 34.9 67.9 35.3 68.9C35.7 70 36.1 70.9 36.5 72C36.9 73.1 37.4 74.4 37.9 75.5C38.4 76.6 39.1 77.9 39.4 78.4M31.4 90.4C31.9 90.2 33.6 89.7 34.6 89.3C35.6 88.9 36.7 88.4 37.6 88C38.5 87.6 39.3 87.3 40.2 86.8C41.1 86.3 42.2 85.7 43.2 85.2C44.2 84.7 45.5 83.9 46 83.6M81 66.2C80.6 65.7 79.4 64.2 78.7 63.2C78 62.2 77.4 61.5 76.8 60.5C76.2 59.5 75.5 58.3 75 57.2C74.5 56.1 74 54.9 73.6 53.7C73.2 52.5 73 51.2 72.8 50.1C72.6 49 72.5 48 72.4 46.8C72.3 45.6 72.2 43.7 72.2 43.1M72.1 36.9C72 36.4 71.8 34.8 71.6 33.6C71.3 32.5 71 31.1 70.6 30C70.2 28.9 69.8 28 69.2 27C68.6 26 67.8 24.9 67 24C66.2 23.1 65.6 22.4 64.7 21.6C63.8 20.8 62.8 20 61.8 19.3C60.8 18.6 60 18.2 58.9 17.7C57.8 17.2 56.5 16.7 55.4 16.3C54.3 16 53.3 15.8 52.2 15.6C51.1 15.4 50.1 15.3 48.9 15.3C47.7 15.3 46.3 15.3 45.1 15.4C43.9 15.5 43 15.8 41.9 16.1C40.8 16.4 39.5 16.9 38.4 17.4C37.3 17.9 36.5 18.4 35.5 19C34.5 19.6 33.4 20.4 32.5 21.2C31.6 22 30.9 22.8 30.2 23.6C29.5 24.5 28.8 25.3 28.2 26.3C27.6 27.3 27 28.5 26.5 29.6C26 30.7 25.6 31.6 25.3 32.7C25 33.8 24.7 35.1 24.5 36.3C24.3 37.4 24.2 38.4 24.2 39.6C24.2 40.8 24.3 42.1 24.3 43.3C24.3 44.5 24.3 45.6 24.3 46.7C24.3 47.8 24.4 48.8 24.5 50C24.6 51.2 24.6 52.5 24.7 53.7C24.8 54.9 24.9 55.8 25.1 57C25.3 58.2 25.5 59.6 25.7 60.7C25.9 61.9 26.1 62.8 26.3 63.9C26.6 65 26.9 66.5 27.2 67.6C27.5 68.7 27.8 69.6 28.2 70.7C28.6 71.8 29.1 73.2 29.5 74.3C29.9 75.4 30.5 76.8 30.7 77.3M26.6 84.9C27.1 84.8 28.7 84.5 29.8 84.2C30.9 83.9 31.9 83.6 33 83.3C34.1 83 35.7 82.4 36.2 82.2M82.9 58C82.6 57.5 81.5 55.8 81 54.8C80.5 53.8 80.1 52.8 79.8 51.7C79.5 50.6 79.3 49.2 79.1 48C78.9 46.8 78.9 45.9 78.8 44.7C78.7 43.5 78.7 42.2 78.7 41C78.7 39.8 78.8 38.9 78.7 37.7C78.7 36.5 78.6 35.1 78.4 33.9C78.2 32.7 78 31.8 77.7 30.7C77.4 29.6 77 28.2 76.5 27.1C76 26 75.5 24.8 74.9 23.8C74.3 22.8 73.8 21.9 73.1 21C72.4 20.1 71.5 19 70.7 18.1C69.9 17.2 69.2 16.6 68.3 15.8C67.4 15.1 66.4 14.2 65.4 13.6C64.4 12.9 63.5 12.4 62.5 11.9C61.5 11.4 60.2 10.8 59.1 10.3C58 9.9 56.7 9.5 55.6 9.2C54.5 8.9 53.5 8.7 52.3 8.5C51.1 8.3 49.8 8.2 48.6 8.2C47.4 8.1 46.5 8.1 45.3 8.2C44.1 8.3 42.8 8.6 41.6 8.8C40.5 9 39.5 9.2 38.4 9.6C37.3 10 36 10.5 34.9 11C33.8 11.5 32.6 12.2 31.6 12.8C30.6 13.4 29.8 14 28.9 14.7C28 15.4 27 16.4 26.2 17.2C25.4 18 24.7 18.8 24 19.7C23.3 20.6 22.4 21.8 21.8 22.8C21.2 23.8 20.7 24.6 20.2 25.7C19.7 26.8 19.2 28 18.8 29.1C18.4 30.2 18.1 31.1 17.9 32.3C17.6 33.4 17.4 35.4 17.3 36M17.1 42.2C17.1 42.8 17.2 44.3 17.2 45.5C17.2 46.7 17.2 48.1 17.3 49.3C17.4 50.5 17.4 51.4 17.5 52.6C17.6 53.8 17.8 55.1 17.9 56.3C18 57.5 18.1 58.5 18.3 59.6C18.5 60.7 18.7 61.8 18.9 62.9C19.1 64 19.4 65.4 19.7 66.5C20 67.6 20.2 68.6 20.5 69.7C20.8 70.8 21.2 72.2 21.6 73.3C22 74.4 22.5 75.9 22.7 76.4M65.3 6.1C64.8 5.8 63.1 5 62 4.5C60.9 4 60 3.8 58.9 3.4C57.8 3 56.4 2.6 55.3 2.4C54.1 2.1 53.2 2 52 1.9C50.8 1.8 49.5 1.6 48.3 1.6C47 1.6 45.7 1.6 44.5 1.7C43.3 1.8 42.4 1.9 41.2 2.1C40.1 2.3 38.2 2.9 37.6 3" />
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
