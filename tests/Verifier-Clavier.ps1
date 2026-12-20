param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference='Stop'
$root=(Resolve-Path $Folder).Path
foreach($name in 'chat','cursor','fr.mcskys.madictee.chat032.json'){
    if(Test-Path (Join-Path $root $name)){throw "Fichier de destination inattendu"}
}
$assembly=Join-Path $root 'MaDictee.dll'
if([Reflection.AssemblyName]::GetAssemblyName($assembly).Version.ToString() -ne '0.3.3.0'){throw "Version inattendue"}
$stream=[IO.File]::OpenRead($assembly)
try{
    $pe=[System.Reflection.PortableExecutable.PEReader]::new($stream)
    $md=[System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
    $types=foreach($handle in $md.TypeDefinitions){$md.GetString($md.GetTypeDefinition($handle).Name)}
    $refs=foreach($handle in $md.TypeReferences){$md.GetString($md.GetTypeReference($handle).Name)}
    foreach($type in 'Keyboard','TargetWatch','Direct','LocalWhisper','ChromeVoice'){
        if($type -notin $types){throw "Type absent $type"}
    }
    foreach($type in 'ChatHost','ChatLink','NativeField','WebTarget','NativeBench','NamedPipeServerStream','NamedPipeClientStream','RegistryKey'){
        if($type -in ($types+$refs)){throw "Type inattendu $type"}
    }
    $methods=foreach($handle in $md.MethodDefinitions){$md.GetString($md.GetMethodDefinition($handle).Name)}
    if('SendInput' -notin $methods -or 'Relay' -in $methods){throw "Méthode inattendue"}
    'Version 0.3.3, clavier et deux moteurs présents. Aucun type de liaison de destination.'
}finally{
    if($pe){$pe.Dispose()}
    $stream.Dispose()
}
Get-FileHash $assembly | Select-Object -ExpandProperty Hash
