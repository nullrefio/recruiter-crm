// Voices each line in voiceover.json with a Gemini voice on Google Cloud Text-to-Speech.
// Needs a gcloud sign-in and TTS_PROJECT set to a project with the Text-to-Speech API turned on.
import fs from 'node:fs'
import { execFileSync, execSync } from 'node:child_process'

const vo = JSON.parse(fs.readFileSync('voiceover.json', 'utf8'))
const project = process.env.TTS_PROJECT
if (!project) throw new Error('Set TTS_PROJECT')
const token = execSync('gcloud auth print-access-token', { encoding: 'utf8' }).trim()
fs.mkdirSync('out/audio', { recursive: true })

// Cut the silence at both ends so pauses between scenes are controlled by the video, not the voice.
const trim = 'silenceremove=start_periods=1:start_threshold=-45dB'
for (const s of vo.scenes) {
  const file = `out/audio/${s.id}.wav`
  if (fs.existsSync(file)) continue
  const r = await fetch('https://texttospeech.googleapis.com/v1/text:synthesize', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}`, 'X-Goog-User-Project': project },
    body: JSON.stringify({
      input: { text: s.line, prompt: vo.stylePrompt },
      voice: { languageCode: 'en-US', name: vo.voice, modelName: vo.model },
      audioConfig: { audioEncoding: 'LINEAR16', sampleRateHertz: 24000 },
    }),
  })
  if (!r.ok) throw new Error(`${s.id}: ${r.status} ${(await r.text()).slice(0, 300)}`)
  fs.writeFileSync('out/audio/raw.wav', Buffer.from((await r.json()).audioContent, 'base64'))
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-i', 'out/audio/raw.wav', '-af', `${trim},areverse,${trim},areverse`, file])
  console.log(s.id)
}
fs.rmSync('out/audio/raw.wav', { force: true })
