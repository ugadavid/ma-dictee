# Commande explicite exécutée dans le dossier de la version de recette.
param([Parameter(Mandatory)][ValidateSet('Activer','Retirer')][string]$Action)
$ErrorActionPreference='Stop'
$name='fr.mcskys.madictee.chat'
$path="HKCU:\Software\Google\Chrome\NativeMessagingHosts\$name"
$file=Join-Path $PSScriptRoot 'ma-dictee-native.json'
$exe=Join-Path $PSScriptRoot 'MaDictee.exe'
if(Test-Path -LiteralPath $path){
    $item=Get-Item -LiteralPath $path
    if($item.GetValue('') -ne $file -or $item.SubKeyCount -or $item.ValueCount -ne 1){
        throw "Un autre enregistrement existe. Le retirer depuis sa propre version."
    }
    if($Action -eq 'Retirer'){
        Remove-Item -LiteralPath $path
        Write-Output 'Relais désactivé. Retirer également Ma Dictée dans les extensions de Chrome.'
        return
    }
}
if($Action -eq 'Retirer'){Write-Output 'Relais déjà désactivé.';return}
if(!(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Lancer le script à côté de MaDictee.exe.'}
$manifest=@{name=$name;description='Ma Dictee, liaison de bureau';path=$exe;type='stdio'
    allowed_origins=@('chrome-extension://dajnglkcencapdamolnmhafaikakakgb/')} |
    ConvertTo-Json
[IO.File]::WriteAllText($file,$manifest,[Text.UTF8Encoding]::new($false))
if(!(Test-Path -LiteralPath $path)){New-Item -Path $path -Force|Out-Null}
Set-Item -LiteralPath $path -Value $file
Write-Output ("Relais disponible pour cet utilisateur. Dossier à charger dans Chrome : "+(Join-Path $PSScriptRoot 'chat'))
