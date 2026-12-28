// Records the running website (http://localhost:5714, demo data) one scene at a time.
// Each clip lasts exactly as long as its narration plus GAP seconds; page loading happens before recording starts.
// node record.mjs --stills   screenshots only, to check each screen
// node record.mjs            record, then join into out/recruitercrm-tour.mp4
import fs from 'node:fs'
import { execFileSync } from 'node:child_process'
import { chromium } from 'playwright-core'

const BASE = 'http://localhost:5714'
const GAP = 0.4
const stills = process.argv.includes('--stills')
const vo = JSON.parse(fs.readFileSync('voiceover.json', 'utf8'))
const sleep = (ms) => new Promise((r) => setTimeout(r, ms))
fs.mkdirSync('out/clips', { recursive: true })

const seconds = (file) => Number(execFileSync('ffprobe', ['-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', file], { encoding: 'utf8' }))

const browser = await chromium.launch({ channel: 'chrome', args: ['--hide-scrollbars', '--force-device-scale-factor=1.3333333'] })
const newPage = async () => {
  const context = await browser.newContext({ viewport: { width: 1440, height: 810 }, deviceScaleFactor: 4 / 3, colorScheme: 'light' })
  return context.newPage()
}
const signIn = async (email) => {
  const page = await newPage()
  await page.goto(`${BASE}/login`)
  await page.getByLabel(/email/i).fill(email)
  await page.getByLabel(/password/i).fill('Demo-password-1') // the demo seed's public password
  await page.getByRole('button', { name: /sign in/i }).click()
  await page.waitForURL((u) => !u.pathname.startsWith('/login'))
  return page
}
const admin = await signIn('morgan.hale@example.com')
const lead = await signIn('dana.whitfield@example.com')
const card = await newPage()

const nav = async (page, name) => {
  await page.getByRole('navigation').getByRole('link', { name }).first().click()
  await page.waitForLoadState('networkidle')
  await page.evaluate(() => window.scrollTo(0, 0))
}
const cardHtml = (big, small) => `<body style="margin:0;height:100vh;display:grid;place-items:center;text-align:center;color:#fff;font-family:Segoe UI,sans-serif;background:linear-gradient(135deg,#0f766e,#0b3f3b)">
<div id="card"><div style="font-size:84px;font-weight:700">${big}</div><div style="font-size:34px;opacity:.9;margin-top:24px">${small}</div></div></body>`

// A drawn cursor and a caption bar, added to the page being filmed.
const overlay = (page, caption) => page.evaluate((text) => {
  document.querySelectorAll('[data-demo]').forEach((e) => e.remove())
  const add = (css, html) => {
    const e = document.createElement('div')
    e.dataset.demo = '1'
    e.style.cssText = `position:fixed;z-index:99999;pointer-events:none;${css}`
    e.innerHTML = html
    document.documentElement.appendChild(e)
    return e
  }
  if (text) add('left:50%;bottom:34px;transform:translateX(-50%);white-space:nowrap;background:rgba(17,24,39,.92);color:#fff;font:600 28px Segoe UI,sans-serif;padding:12px 28px;border-radius:14px', text)
  const c = add('left:0;top:0;transform:translate(1100px,600px);transition:transform .9s ease-in-out',
    '<svg width="28" height="28" viewBox="0 0 24 24"><path d="M4 2l16 11h-7l4 8-3 1-4-8-6 5z" fill="#111" stroke="#fff" stroke-width="1.5"/></svg>')
  c.id = 'demo-cursor'
  const r = add('left:0;top:0;border:3px solid #f59e0b;border-radius:10px;box-shadow:0 0 0 6px rgba(245,158,11,.25);opacity:0;transition:all .6s ease-in-out', '')
  r.id = 'demo-ring'
}, caption)

const point = async (page, locator) => {
  const box = await locator.first().boundingBox({ timeout: 4000 }).catch(() => null)
  if (!box) return console.log("  MISSING " + locator)
  await page.evaluate(([x, y]) => { document.getElementById('demo-cursor').style.transform = `translate(${x}px,${y}px)` },
    [box.x + Math.min(box.width / 2, 120), box.y + box.height / 2])
  await page.evaluate((b) => Object.assign(document.getElementById('demo-ring').style, { opacity: 1, transform: `translate(${b.x - 9}px,${b.y - 9}px)`, width: `${b.width + 12}px`, height: `${b.height + 12}px` }), box)
  await sleep(950)
}
const scroll = (page, y, ms) => page.evaluate(([to, d]) => new Promise((done) => {
  const ring = document.getElementById('demo-ring')
  if (ring) ring.style.opacity = 0
  const from = window.scrollY
  const start = performance.now()
  const step = (now) => {
    const t = Math.min(1, (now - start) / d)
    window.scrollTo(0, from + (to - from) * (t < 0.5 ? 2 * t * t : 1 - (-2 * t + 2) ** 2 / 2))
    if (t < 1) requestAnimationFrame(step)
    else done()
  }
  requestAnimationFrame(step)
}), [y, ms])

const openProspect = async (page, first, last) => {
  await nav(page, 'Prospects')
  await page.getByLabel(/search by name/i).fill(last)
  await page.getByRole('button', { name: 'Search' }).click({ force: true })
  await page.getByRole('link', { name: `${first} ${last}` }).click()
  await page.waitForLoadState('networkidle')
  await sleep(600)
  await page.evaluate(() => window.scrollTo(0, 0))
}

// setup() runs before recording; act() runs while recording.
const scenes = {
  title: { page: card, setup: (p) => p.setContent(cardHtml('Recruiter CRM', 'Outreach to clinicians, only with their consent')) },
  today: { page: lead, setup: (p) => nav(p, 'Today'), act: async (p) => {
    await sleep(1200); await point(p, p.getByText(/Overdue$/)); await sleep(900)
    await point(p, p.getByText(/Due today$/)); await sleep(700)
    await point(p, p.getByRole('heading', { name: 'New replies' })); await sleep(700); await scroll(p, 150, 1400)
  } },
  prospects: { page: admin, setup: (p) => nav(p, 'Prospects'), act: async (p) => {
    await point(p, p.getByLabel(/search by name/i)); await sleep(400)
    await point(p, p.getByLabel('Stage')); await p.getByLabel('Stage').selectOption({ label: 'Engaged' })
    await p.getByRole('button', { name: 'Search' }).click({ force: true })
  } },
  record: { page: admin, setup: (p) => openProspect(p, 'Blair', 'Hensley'), act: async (p) => {
    await sleep(1800); await point(p, p.getByText('Can contact', { exact: true })); await sleep(1700); await point(p, p.getByText('Cannot contact', { exact: true })); await sleep(900); await point(p, p.getByText('Time zone unknown', { exact: true }))
  } },
  history: { page: admin, setup: (p) => openProspect(p, 'Skyler', 'Brandt'), act: async (p) => {
    await sleep(500); await scroll(p, 500, 1500); await sleep(1200); await scroll(p, 1100, 1500)
  } },
  sourcing: { page: admin, setup: (p) => nav(p, 'Sourcing'), act: async (p) => {
    await point(p, p.getByLabel('Specialty')); await p.getByLabel('Specialty').pressSequentially('family medicine', { delay: 70 })
    await point(p, p.getByLabel('States')); await p.getByLabel('States').pressSequentially('GA, FL', { delay: 80 })
    await scroll(p, 260, 1400); await point(p, p.getByLabel(/near zip/i))
  } },
  template: { page: admin, setup: async (p) => { await nav(p, 'Templates'); await p.getByText('Physician intro (email)').click(); await p.waitForLoadState('networkidle') }, act: async (p) => {
    await sleep(1500); await scroll(p, 180, 1500); await sleep(2000); await scroll(p, 320, 1500)
  } },
  sequence: { page: admin, setup: (p) => nav(p, 'Sequences'), act: async (p) => {
    const item = p.getByText('Physician outreach', { exact: false })
    await point(p, item); await item.first().click({ force: true }); await sleep(900); await scroll(p, 220, 1400)
  } },
  outbox: { page: admin, setup: (p) => nav(p, 'Outbox'), act: async (p) => {
    await sleep(800); await point(p, p.getByLabel('Status')); await p.getByLabel('Status').selectOption({ label: 'Blocked' }); await sleep(900)
    const show = p.getByRole('button', { name: 'Show' }); await point(p, show); await show.first().click({ force: true })
  } },
  admin: { page: admin, setup: (p) => nav(p, 'Admin'), act: async (p) => {
    await sleep(600); await point(p, p.getByText('Off: log-only').nth(0)); await sleep(700); await point(p, p.getByText('Off: log-only').nth(1))
  } },
  how: { page: admin, setup: (p) => nav(p, 'How it works'), act: async (p) => {
    await sleep(700); await point(p, p.getByRole('main').getByText('HireHub', { exact: true })); await sleep(900); await scroll(p, 360, 1800)
  } },
  close: { page: card, setup: (p) => p.setContent(cardHtml('Recruiter CRM', 'A proof of concept · .NET · React · PostgreSQL')) },
}

const record = async (scene, id, length) => {
  const page = scene.page
  const cdp = await page.context().newCDPSession(page)
  const frames = []
  cdp.on('Page.screencastFrame', ({ data, metadata, sessionId }) => {
    cdp.send('Page.screencastFrameAck', { sessionId }).catch(() => {})
    frames.push({ t: metadata.timestamp, data })
  })
  await page.evaluate((secs) => {
    const target = document.getElementById('root') ?? document.getElementById('card')
    target.animate([{ transform: 'scale(1)' }, { transform: 'scale(1.035)' }], { duration: secs * 1000, fill: 'forwards' })
    target.style.transformOrigin = '50% 30%'
  }, length)
  const start = Date.now()
  await cdp.send('Page.startScreencast', { format: 'jpeg', quality: 92, maxWidth: 1920, maxHeight: 1080 })
  if (scene.act) await scene.act(page)
  const used = (Date.now() - start) / 1000
  if (used < length) await sleep((length - used) * 1000)
  else console.log(`  ${id}: actions ran ${(used - length).toFixed(1)} s past the narration and are cut off`)
  await cdp.send('Page.stopScreencast')
  await cdp.detach()
  const dir = `out/clips/${id}`
  fs.rmSync(dir, { recursive: true, force: true })
  fs.mkdirSync(dir)
  const list = frames.map((f, i) => {
    fs.writeFileSync(`${dir}/${i}.jpg`, Buffer.from(f.data, 'base64'))
    const next = frames[i + 1]?.t ?? frames[0].t + length
    return `file '${i}.jpg'\nduration ${Math.max(0.001, next - f.t).toFixed(4)}`
  })
  list.push(`file '${frames.length - 1}.jpg'`)
  fs.writeFileSync(`${dir}/list.txt`, `${list.join('\n')}\n`)
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', `${dir}/list.txt`, '-i', `out/audio/${id}.wav`,
    '-vf', 'scale=1920:1080:flags=lanczos,fps=30,format=yuv420p', '-af', 'apad', '-t', length.toFixed(3),
    '-c:v', 'libx264', '-crf', '29', '-c:a', 'aac', '-ar', '48000', '-ac', '2', '-b:a', '128k', `out/clips/${id}.mp4`])
  fs.rmSync(dir, { recursive: true, force: true })
}

const starts = []
let at = 0
for (const { id, caption } of vo.scenes) {
  const scene = scenes[id]
  await scene.setup(scene.page)
  await sleep(500)
  await overlay(scene.page, caption)
  if (stills) {
    if (scene.act) await scene.act(scene.page)
    await sleep(500)
    await scene.page.screenshot({ path: `out/still-${id}.png` })
    console.log(id)
    continue
  }
  const length = Math.ceil((seconds(`out/audio/${id}.wav`) + GAP) * 30) / 30
  await record(scene, id, length)
  starts.push({ id, at: Number(at.toFixed(2)), length: Number(length.toFixed(2)) })
  at += length
  console.log(id, length.toFixed(1))
}
await browser.close()

if (!stills) {
  fs.writeFileSync('out/clips/all.txt', vo.scenes.map((s) => `file '${s.id}.mp4'`).join('\n'))
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-f', 'concat', '-safe', '0', '-i', 'out/clips/all.txt', '-c', 'copy', '-movflags', '+faststart', 'out/recruitercrm-tour.mp4'])
  fs.writeFileSync('out/timeline.json', JSON.stringify(starts, null, 1))
}
