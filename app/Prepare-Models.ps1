# Préparation explicite et indépendante du lancement de Ma Dictée (PowerShell 7).
param(
    [Parameter(Mandatory)][string]$Destination,
    [switch]$Compare
)
$ErrorActionPreference='Stop'
$root=(New-Item -ItemType Directory -Force -Path $Destination).FullName
function Save-CheckedModel([string]$Source,[string]$Name,[string]$Sha256) {
    $file=Join-Path $root $Name
    if ((Test-Path -LiteralPath $file) -and (Get-FileHash -LiteralPath $file).Hash -eq $Sha256) {
        Write-Output "$Name vérifié"
        return
    }
    $temp="$file.$([guid]::NewGuid()).part"
    curl.exe --fail --location --silent --show-error --proto '=https' --proto-redir '=https' --output $temp "$Source/$Name"
    if ($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath $temp).Hash -ne $Sha256) {
        throw "Téléchargement ou empreinte incorrecte pour $Name"
    }
    Move-Item -LiteralPath $temp -Destination $file -Force
    Write-Output "$Name vérifié"
}
$whisper='https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1'
$silero='https://huggingface.co/ggml-org/whisper-vad/resolve/9ffd54a1e1ee413ddf265af9913beaf518d1639b'
Save-CheckedModel $whisper ggml-base.bin 60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe
Save-CheckedModel $silero ggml-silero-v5.1.2.bin 29940d98d42b91fbd05ce489f3ecf7c72f0a42f027e4875919a28fb4c04ea2cf
if($Compare) {
    Save-CheckedModel $whisper ggml-small-q5_1.bin ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb
}
