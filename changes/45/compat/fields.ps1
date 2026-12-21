Add-Type -Path "$env:LOCALAPPDATA/LethalX/profiles/CelestiX v80/BepInEx/core/Mono.Cecil.dll"
$game=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$env:LC_MANAGED/Assembly-CSharp.dll").MainModule
foreach($t in $game.Types|Where-Object Name -in PlayerControllerB,RoundManager,StartOfRound,HUDManager,TimeOfDay,WalkieTalkie){
$t.Name
$t.Fields|Where-Object { $_.IsPublic -and $_.Name -match 'voice|light|sprintMeter|breath|visor|blood|walkie|normalizedTime|helmet|interior|staticSound'}|ForEach-Object {"$($_.FieldType.Name) $($_.Name)"}
}

