# Windows à 96 dpi. Le Shell choisit les images des raccourcis sans purge du cache.
param([Parameter(Mandatory)][string]$Setup,[Parameter(Mandatory)][string]$Image)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing.Common
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class ShellIcon {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    public struct Info {
        public IntPtr h;
        public int index;
        public uint attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=80)] public string type;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    public static extern IntPtr SHGetFileInfo(string file,int attr,out Info info,int size,int flags);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    public static extern uint PrivateExtractIcons(string file,int index,int x,int y,out IntPtr h,out uint id,int count,int flags);
}
"@
$dir="$env:LOCALAPPDATA\Programs\MaDictee-ZI"
$app="$dir\MaDictee.exe"
$entries=[ordered]@{
    'ICO'=(Resolve-Path "$PSScriptRoot/../installer/Marmotte/Windows/MaDictee.ico").Path
    'Application'=$app
    'Bureau'=(Join-Path ([Environment]::GetFolderPath('Desktop')) 'Ma Dictée · ZI.lnk')
    'Démarrer'=(Join-Path ([Environment]::GetFolderPath('Programs')) 'Ma Dictée · ZI.lnk')
    'Assistant'=(Resolve-Path $Setup).Path
    'Désinstallation'="$dir\unins000.exe"
}
$canvas=[Drawing.Bitmap]::new(740,384)
$g=[Drawing.Graphics]::FromImage($canvas)
$font=[Drawing.Font]::new('Segoe UI',11)
$g.Clear([Drawing.Color]::FromArgb(35,33,60))
$g.FillRectangle([Drawing.Brushes]::WhiteSmoke,433,0,307,384)
$hashes=@{}
$line=0
foreach($item in $entries.GetEnumerator()){
    if($item.Value.EndsWith('.lnk')){
        $link=(New-Object -ComObject WScript.Shell).CreateShortcut($item.Value)
        if($link.TargetPath -ne $app -or $link.Arguments -or ($link.IconLocation -split ',')[0] -ne $app){throw $item.Key}
    }
    $g.DrawString($item.Key,$font,[Drawing.Brushes]::White,10,(21+64*$line))
    $x=152
    foreach($size in 48,32,24,20,16){
        $h=[IntPtr]::Zero
        if($size -in 32,16){
            $info=[ShellIcon+Info]::new()
            $flag=256+[int]($size -eq 16)
            [void][ShellIcon]::SHGetFileInfo($item.Value,0,[ref]$info,[Runtime.InteropServices.Marshal]::SizeOf($info),$flag)
            $h=$info.h
        }else{
            $id=0u
            $source=if($item.Value.EndsWith('.lnk')){$link.TargetPath}else{$item.Value}
            [void][ShellIcon]::PrivateExtractIcons($source,0,$size,$size,[ref]$h,[ref]$id,1,0)
        }
        if($h -eq [IntPtr]::Zero){throw "Icône manquante $($item.Key) $size"}
        $picture=[Drawing.Icon]::FromHandle($h).ToBitmap()
        $y=64*$line+(64-$picture.Height)/2
        $g.DrawImageUnscaled($picture,$x,$y)
        $g.DrawImageUnscaled($picture,($x+304),$y)
        $stream=[IO.MemoryStream]::new()
        $picture.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
        $hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream.ToArray()))
        if($line -eq 0){$hashes[$size]=$hash}
        elseif($hashes[$size] -ne $hash){Write-Warning "Rendu différent $($item.Key) $size"}
        $picture.Dispose()
        $stream.Dispose()
        [void][ShellIcon]::DestroyIcon($h)
        $x+=54
    }
    $line++
}
$canvas.Save([IO.Path]::GetFullPath($Image),[Drawing.Imaging.ImageFormat]::Png)
$font.Dispose()
$g.Dispose()
$canvas.Dispose()
