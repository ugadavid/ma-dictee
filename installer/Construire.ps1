# PowerShell 7 sur Windows x64, SDK .NET 10 et Inno Setup 7.
param([string]$Iscc="$HOME\AppData\Local\Programs\InnoSetup7\ISCC.exe",
      [string]$Build='obj\MD003e')
$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
try{
    $version=([xml](Get-Content app/MaDictee.csproj -Raw)).Project.PropertyGroup.Version
    $root=(New-Item -ItemType Directory -Force -Path $Build).FullName
    $files=@{
        'vc_redist.x64.exe'='https://aka.ms/vs/17/release/vc_redist.x64.exe'
        'MicrosoftEdgeWebview2Setup.exe'='https://go.microsoft.com/fwlink/p/?LinkId=2124703'
    }
    foreach($name in $files.Keys){
        $path=Join-Path $root $name
        if(!(Test-Path -LiteralPath $path)){
            curl.exe -fsSL --max-time 180 $files[$name] -o $path
            if($LASTEXITCODE){throw "Téléchargement de $name"}
        }
        $sig=Get-AuthenticodeSignature -FilePath $path
        if($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation,'){
            throw "Signature à vérifier pour $name"
        }
    }
    ./app/Prepare-Models.ps1 -Destination "$root/models"
    dotnet publish app/MaDictee.csproj -c Release -r win-x64 --self-contained true --artifacts-path "$root/build" -o "$root/publish" "-p:NuGetLockFilePath=$root/win.lock.json" -p:UseSharedCompilation=false
    if($LASTEXITCODE){throw 'Publication x64'}
    ./tests/Verifier-Clavier.ps1 "$root/publish"
    foreach($name in 'coreclr.dll','hostfxr.dll','WebView2Loader.dll','Microsoft.AspNetCore.Hosting.dll','System.Windows.Forms.dll','runtimes\win-x64\whisper.dll'){
        if(!(Test-Path "$root/publish/$name")){throw "Composant manquant $name"}
    }
    & $Iscc "/DBuild=$root" "/DVersion=$version" "$PSScriptRoot\MaDictee.iss" *> "$root/inno.log"
    if($LASTEXITCODE){Get-Content "$root/inno.log" -Tail 10;throw 'Compilation du Setup'}
    Get-FileHash "$root\MaDictee-$version-ZI-Setup.exe"
}finally{Pop-Location}
