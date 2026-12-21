. ../rev46/fields.ps1|Out-Null
$cr=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Get-Item ../rev46/adapted/CodeRebirth.dll).FullName).MainModule
$d=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Get-ChildItem "$env:LOCALAPPDATA/LethalX/profiles/CelestiX v80/BepInEx/plugins/TeamXiaolan-DawnLib" -Recurse -Filter com.github.teamxiaolan.dawnlib.dll)[0].FullName).MainModule
$snail=$cr.GetTypes()|Where-Object Name -eq SnailCatAI
$m=$snail.Methods|Where-Object Name -eq SyncNewSnailCatClientRpc
