# Windows PowerShell 5.1, voix de bureau locale. Sortie WAV seulement.
param([string]$Destination="obj\MD002\samples")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Speech
$dir=New-Item -ItemType Directory -Force -Path $Destination
$voice=New-Object System.Speech.Synthesis.SpeechSynthesizer
try {
    $speaker=$voice.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -eq 'fr-FR' } | Select-Object -First 1
    if(!$speaker){throw 'Voix de bureau fr-FR requise pour fabriquer les exemples.'}
    $voice.SelectVoice($speaker.VoiceInfo.Name)
    $fmt=New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,16,1)
    $data=Get-Content -Raw -Encoding UTF8 "$PSScriptRoot\phrases.json" | ConvertFrom-Json
    foreach($row in $data.psobject.Properties) {
        $voice.Rate=if($row.Name -eq 'court'){3}else{0}
        $voice.SetOutputToWaveFile((Join-Path $dir ($row.Name+'.wav')),$fmt)
        $prompt=New-Object System.Speech.Synthesis.PromptBuilder
        foreach($part in $row.Value) {
            $prompt.AppendText($part)
            if ($row.Name -eq 'long') { $prompt.AppendBreak([TimeSpan]::FromMilliseconds(950)) }
        }
        $voice.Speak($prompt)
        $voice.SetOutputToNull()
    }
} finally { $voice.Dispose() }
