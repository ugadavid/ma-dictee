param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference='Stop'
$root=(Resolve-Path $Folder).Path
foreach($name in 'chat','cursor','fr.mcskys.madictee.chat032.json'){
    if(Test-Path (Join-Path $root $name)){throw "Fichier de destination inattendu"}
}
$assembly=Join-Path $root 'MaDictee.dll'
$spec=([xml](Get-Content "$PSScriptRoot/../app/MaDictee.csproj" -Raw)).Project.PropertyGroup
$number=$spec.Version
$label=$spec.Channel+'-'+$number
foreach($file in 'MaDictee.exe','MaDictee.dll'){
    $info=(Get-Item "$root/$file").VersionInfo
    if($info.FileVersionRaw.ToString() -ne $number -or $info.ProductVersionRaw.ToString() -ne $number -or
       $info.ProductName -ne "Ma Dictée $label"){throw "Métadonnées incohérentes $file $info"}
}
if([Reflection.AssemblyName]::GetAssemblyName($assembly).Version.ToString() -ne $number){throw "Version inattendue"}
$exe=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$root/MaDictee.exe"))
if(!$exe.Contains("<assemblyIdentity version='$number' name='MaDictee.app'/>")){throw 'Manifeste incorrect'}
$page=Get-Content (Join-Path $root 'web/index.html') -Raw
$raw=[IO.File]::ReadAllBytes($assembly)
foreach($data in $page,[Text.Encoding]::UTF8.GetString($raw),[Text.Encoding]::Unicode.GetString($raw),[Text.Encoding]::Unicode.GetString($raw,1,$raw.Length-1)){
    if($data -match 'fr\.mcskys\.madictee\.chat|NativeMessagingHosts|ChatProtocol|ChatHost|ChatLink|VoiceKeyboard|NativeBench|composer_unavailable'){
        throw 'Dépendance de destination inattendue'
    }
}
if(!$page.Contains('md003e.destination')){throw 'Sélecteur de destination absent'}
$stream=[IO.File]::OpenRead($assembly)
try{
    $pe=[System.Reflection.PortableExecutable.PEReader]::new($stream)
    $md=[System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
    $types=foreach($handle in $md.TypeDefinitions){$md.GetString($md.GetTypeDefinition($handle).Name)}
    $refs=foreach($handle in $md.TypeReferences){$md.GetString($md.GetTypeReference($handle).Name)}
    foreach($type in 'Keyboard','TargetWatch','Direct','PlainText','LocalWhisper','ChromeVoice'){
        if($type -notin $types){throw "Type absent $type"}
    }
    foreach($type in 'ChatHost','ChatLink','NativeField','WebTarget','NativeBench','NamedPipeServerStream','NamedPipeClientStream','RegistryKey'){
        if($type -in ($types+$refs)){throw "Type inattendu $type"}
    }
    $methods=foreach($handle in $md.MethodDefinitions){$md.GetString($md.GetMethodDefinition($handle).Name)}
    if('SendInput' -notin $methods -or 'SetClipboardData' -notin $methods -or 'Batches' -in $methods -or 'Relay' -in $methods){throw "Méthode inattendue"}
    "Version $label, collage et deux moteurs présents. Aucun type de liaison de destination."
}finally{
    if($pe){$pe.Dispose()}
    $stream.Dispose()
}
Get-FileHash $assembly | Select-Object -ExpandProperty Hash
