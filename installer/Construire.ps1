# PowerShell 7 sur Windows x64, SDK .NET 10 et Inno Setup 7.
param([string]$Iscc="$HOME\AppData\Local\Programs\InnoSetup7\ISCC.exe",
      [string]$Build='obj\MD003f')
$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
try{
    $revision=git rev-parse HEAD
    if($LASTEXITCODE -or $revision -notmatch '^[a-f0-9]{40}$'){throw 'Révision Git absente'}
    $changes=git status --porcelain
    if($LASTEXITCODE -or $changes){throw 'Livraison réservée à un commit propre'}
    $spec=([xml](Get-Content app/MaDictee.csproj -Raw)).Project.PropertyGroup
    $number=$spec.Version
    $version=$spec.Channel+'-'+$number
    $inno=(& $Iscc --version 2>&1 | Out-String).Trim()
    if($inno -notmatch '^7\.\d+\.\d+$'){throw 'Inno Setup 7 requis'}
    foreach($line in Get-Content "$PSScriptRoot/Marmotte/SHA256SUMS.txt"){
        $hash,$file=$line -split '  ',2
        if((Get-FileHash -LiteralPath "$PSScriptRoot/Marmotte/$file").Hash -ne $hash){throw $file}
    }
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
    if(Test-Path "$root/publish"){throw 'Choisir une sortie de publication neuve'}
    $built=[datetime]::UtcNow.ToString('yyyy-MM-dd HH:mm:ss')
    dotnet publish app/MaDictee.csproj -c Release -r win-x64 --self-contained true --artifacts-path "$root/build" -o "$root/publish" "-p:NuGetLockFilePath=$root/win.lock.json" -p:UseSharedCompilation=false "-p:BuiltUtc=$built" "-p:Revision=$revision" "-p:Inno=$inno"
    if($LASTEXITCODE){throw 'Publication x64'}
    ./tests/Verifier-Clavier.ps1 "$root/publish"
    foreach($name in 'coreclr.dll','hostfxr.dll','WebView2Loader.dll','Microsoft.AspNetCore.Hosting.dll','System.Windows.Forms.dll','runtimes\win-x64\whisper.dll'){
        if(!(Test-Path "$root/publish/$name")){throw "Composant manquant $name"}
    }
    & $Iscc "/DBuild=$root" "/DVersion=$version" "/DNumber=$number" "$PSScriptRoot\MaDictee.iss" *> "$root/inno.log"
    if($LASTEXITCODE){Get-Content "$root/inno.log" -Tail 10;throw 'Compilation du Setup'}
    $setup=Get-Item "$root\MaDictee-$version-ZI-Setup.exe"
    $info=$setup.VersionInfo
    if($info.ProductVersion.Trim() -ne $version -or $info.FileVersionRaw.ToString() -ne $number -or
       $info.ProductVersionRaw.ToString() -ne $number){throw "Versions Setup incohérentes $info"}
    $delivery=New-Item -ItemType Directory -Path "$root/remise"
    if(!(Get-Content "$PSScriptRoot/Notice.txt" -Raw).Contains($setup.Name)){throw 'Actualiser la notice'}
    Copy-Item $setup.FullName $delivery
    Copy-Item "$PSScriptRoot/Notice.txt" $delivery
    [ordered]@{
        produit="Ma Dictée";edition="Personnelle";version=$version;windows=$number
        source=$revision;construction="$built UTC";inno=$inno;setup=$setup.Name
        empreintes=@(foreach($item in @($setup.FullName,"$delivery/Notice.txt","$root/publish/MaDictee.exe",
            "$root/publish/MaDictee.dll","$root/publish/web/index.html","$root/publish/web/marmotte.png",
            "$root/models/ggml-base.bin","$root/models/ggml-silero-v5.1.2.bin")+$files.Keys.ForEach({Join-Path $root $_})){
            [ordered]@{fichier=(Split-Path $item -Leaf);sha256=(Get-FileHash $item).Hash}
        })
    } | ConvertTo-Json -Depth 4 | Set-Content "$delivery/Manifeste.json"
    Get-ChildItem $delivery -File | ForEach-Object{"$((Get-FileHash $_).Hash)  $($_.Name)"} |
        Set-Content "$delivery/SHA256.txt"
    Get-FileHash $setup.FullName
}finally{Pop-Location}
