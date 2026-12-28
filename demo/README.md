# Tour video

A narrated tour recorded from the running website on demo data. Output: `out/recruitercrm-tour.mp4` (git-ignored).

1. Start the API and the website on a **throwaway** demo database (see `../documentation/tech-docs/running-locally.md`).
   Set `RecurringJobs__Enabled=false` so background sending does not add messages while filming, and
   `Messaging__PostalAddress` to any made-up address. Load the demo data fresh: dates are relative to now.
2. `npm install`
3. Narration, one of:
   - Google voice (as in HireHub): `gcloud auth login`, set `TTS_PROJECT`, then `node tts.mjs`
   - Windows stand-in voice: `powershell -ExecutionPolicy Bypass -File tts-windows.ps1`

   Both write `out/audio`. `tts.mjs` keeps files that already exist, so delete `out/audio` to change voice or lines.
4. `node record.mjs --stills` to check every screen, then `node record.mjs`.

Lines and captions are in `voiceover.json`; screen actions are in `record.mjs`. Each scene lasts as long as its
line plus 0.4 seconds. Pages load before recording starts.

After a change, check for pauses (no output from either means none):

```bash
ffmpeg -i out/recruitercrm-tour.mp4 -af silencedetect=noise=-40dB:d=1.0 -f null - 2>&1 | grep silence_start
ffmpeg -i out/recruitercrm-tour.mp4 -vf freezedetect=n=-60dB:d=1.5 -map 0:v -f null - 2>&1 | grep freeze_start
```

A click on something inside the zooming page needs `{ force: true }`, or it waits until the zoom ends.
