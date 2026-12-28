# Stand-in narration using the built-in Windows voice, for when Google Cloud is not signed in.
# Run from the demo folder. Delete out\audio before switching back to tts.mjs.
Add-Type -AssemblyName System.Speech
New-Item -ItemType Directory -Force out\audio | Out-Null
$vo = Get-Content voiceover.json -Raw | ConvertFrom-Json
$voice = New-Object System.Speech.Synthesis.SpeechSynthesizer
$voice.SelectVoice('Microsoft Zira Desktop')
$voice.Rate = 1
$trim = 'silenceremove=start_periods=1:start_threshold=-45dB'
foreach ($scene in $vo.scenes) {
    $voice.SetOutputToWaveFile("$PWD\out\audio\raw.wav")
    $voice.Speak($scene.line)
    $voice.SetOutputToNull()
    ffmpeg -y -loglevel error -i out\audio\raw.wav -af "$trim,areverse,$trim,areverse" "out\audio\$($scene.id).wav"
}
Remove-Item out\audio\raw.wav
