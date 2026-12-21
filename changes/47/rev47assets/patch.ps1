$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
Add-Type -Path "$env:LOCALAPPDATA/LethalX/profiles/CelestiX v80/BepInEx/core/Mono.Cecil.dll"
$src=(Get-Item "../rev46/adapted/Diversity Remastered.dll").FullName
$mo=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($src).MainModule
$helper=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$PWD/adapted/CelestiX.V80.dll").MainModule
$load=$mo.ImportReference(($helper.GetType("V80").Methods|Where-Object Name -eq OpenDiversity))
$m=($mo.GetType("DiversityRemastered.ContentLoader").Methods|Where-Object Name -eq Load)
$sites=@($m.Body.Instructions|Where-Object {$_.Operand.Name -eq 'LoadFromMemory'})
if($sites.Count -ne 3){throw "Diversity sites"}
foreach($i in $sites){
 $key=$i.Previous.Operand.Name.Substring(4)
 if($key -notin 'diversity','diversity_extra','diversity_scenes' -or $i.Operand.Parameters.Count -ne 1){throw "Diversity shape"}
 $i.Previous.OpCode=[Mono.Cecil.Cil.OpCodes]::Ldstr
 $i.Previous.Operand=$key
 $i.Operand=$load
}
$mo.Write("$PWD/adapted/Diversity Remastered.dll")
$check=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$PWD/adapted/Diversity Remastered.dll").MainModule
$ins=($check.GetType("DiversityRemastered.ContentLoader").Methods|Where-Object Name -eq Load).Body.Instructions
if(@($ins|Where-Object {$_.Operand.Name -eq "OpenDiversity"}).Count -ne 3 -or ($ins.Operand.Name -contains "LoadFromMemory")){throw 'bad output'}
$ins|Where-Object {$_.Operand.Name -eq 'OpenDiversity'}|ForEach-Object ToString
