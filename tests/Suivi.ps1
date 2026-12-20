# Observateur facultatif du banc. Aucun titre, argument ou chemin dans la sortie.
param([ValidateRange(1,3600)][int]$Seconds=180)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))+'\'
$clock=[Diagnostics.Stopwatch]::StartNew()
$known=@{}
$next=5000
function Write-Observation([string]$Event){
    '{0,8} ms  {1}' -f $clock.ElapsedMilliseconds,$Event
}
while($clock.Elapsed.TotalSeconds -lt $Seconds){
    $now=@{}
    foreach($q in [Diagnostics.Process]::GetProcessesByName('MaDictee')){
        try{
            if(!$known.ContainsKey($q.Id)){
                if(!$q.Path -or !$q.Path.StartsWith($root,[StringComparison]::OrdinalIgnoreCase)){continue}
                Write-Observation "Début $($q.Id)"
            }
            $now[$q.Id]=$true
        } catch [InvalidOperationException] {
            # La copie peut déjà avoir quitté pendant le relevé.
        } finally {$q.Dispose()}
    }
    foreach($n in $known.Keys){if(!$now.ContainsKey($n)){Write-Observation "Fin $n"}}
    $known=$now
    if($clock.ElapsedMilliseconds -gt $next){Write-Observation "Actifs $($now.Count)";$next+=5000}
    Start-Sleep -Milliseconds 12
}
Write-Observation "Fin du suivi, actifs $($known.Count)"
