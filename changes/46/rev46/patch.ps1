$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
. ./fields.ps1|Out-Null
$helper=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Get-Item adapted/CelestiX.V80.dll).FullName).MainModule
$methods=@{};foreach($method in $helper.GetType('V80').Methods){$methods[$method.Name]=$method}
$dun=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path (Split-Path $game.FileName) 'DunGen.dll')).MainModule
foreach($file in Get-Item 'Int*/Diversity Remastered.dll','Epic*/*.dll','Slap*/*.dll','The*/*.dll','Xu*/CodeRebirth.dll'){
 $mo=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($file.FullName).MainModule
 $mo.AssemblyResolver.AddSearchDirectory((Split-Path $game.FileName));$mo.AssemblyResolver.AddSearchDirectory("$env:LOCALAPPDATA/LethalX/profiles/CelestiX v80/BepInEx/core");$mo.AssemblyResolver.AddSearchDirectory($file.DirectoryName);$count=0
 foreach($ref in $mo.GetTypeReferences()|Where-Object {$_.Namespace -eq 'DunGen' -and $_.Scope.Name -eq 'Assembly-CSharp'}){
  $ref.Scope=$mo.ImportReference($dun.GetType($ref.FullName)).Scope
 }
 foreach($t in $mo.GetTypes()){foreach($m in $t.Methods){
 if(!$m.HasBody){continue}
 foreach($i in $m.Body.Instructions){
 if($i.OpCode.Code -notin 'Call','Callvirt','Newobj'){continue}
 $o=$i.Operand;$name=$null
 if($o.DeclaringType.FullName -eq 'GameNetcodeStuff.PlayerControllerB'){
  if($o.Name -eq 'KillPlayer' -and $o.Parameters.Count -in 4,5){$name='Kill'+$o.Parameters.Count}
  if($o.Name -eq 'HasLineOfSightToPosition' -and $o.Parameters.Count -eq 4){$name='Sight'}
  if($o.Name -eq 'DropAllHeldItemsServerRpc'){$name='Drop'}
 }
 if($o.DeclaringType.Name -eq 'SpawnableEnemyWithRarity' -and $o.Name -eq '.ctor' -and !$o.Parameters.Count){$name='Spawn'}
 if($m.Name -eq 'SetupVariables' -and $o.Name -eq 'FindGameObjectsWithTag' -and $i.Previous.Operand -eq 'AINode'){$name='Nodes'}
 if($m.Name -eq 'PreHit' -and $o.FullName -match 'FindObjectsByType<CentipedeAI>'){$name='Fleas'}
 if($t.Name -eq 'TurretAIPatch' -and $m.Name -eq 'FiringFunction' -and $o.DeclaringType.FullName -eq 'UnityEngine.Component'){
 if($o.FullName -match 'GetComponent<EnemyAI>'){$name='Enemy'}
 if($o.FullName -match 'GetComponent<EnemyAICollisionDetect>'){$name='Collision'}
 }
 if($t.Name -eq 'StoatProjectile' -and $o.Name -eq 'ToList' -and $i.Previous.Operand.Name -eq 'Take' -and $i.Previous.Previous.Previous.Operand.Name -eq 'collidersHit'){
  $i.Previous.OpCode=[Mono.Cecil.Cil.OpCodes]::Nop;$i.Previous.Operand=$null;$name='Take'
 }
 if($file.Name -like 'Diversity*' -and $m.Name -eq 'Update' -and $o.Name -eq 'ToList' -and $i.Next.Operand.Name -eq 'GetEnumerator'){$name='Copy'}
 if(!$name){continue}
 $target=$mo.ImportReference($methods[$name])
 if($name -eq 'Copy'){$target=[Mono.Cecil.GenericInstanceMethod]::new($target);$target.GenericArguments.Add($o.GenericArguments[0])}
 $i.OpCode=[Mono.Cecil.Cil.OpCodes]::Call;$i.Operand=$target;$count++
 }}}
 if(!$count){throw $file.Name}
 if($file.Name -eq "Diversity Remastered.dll"){
  $resource=$mo.GetType("DiversityRemastered.Properties.Resources")
  foreach($getter in $resource.Methods|Where-Object Name -like 'get_diversity*'){
   $il=$getter.Body.GetILProcessor();$getter.Body.Instructions.Clear()
   $il.Emit([Mono.Cecil.Cil.OpCodes]::Ldstr,$getter.Name.Substring(4))
   $il.Emit([Mono.Cecil.Cil.OpCodes]::Call,$mo.ImportReference($methods["Bundle"]))
   $il.Emit([Mono.Cecil.Cil.OpCodes]::Ret)
  }
  $intro=($mo.GetType("DiversityRemastered.Patches.MenuManagerPatch").Methods|Where-Object Name -eq Awake).Body.Instructions|Where-Object Offset -eq 47
  $ship=(($mo.GetTypes()|Where-Object Name -eq Configuration).Methods|Where-Object Name -eq Load).Body.Instructions|Where-Object {$_.Operand -eq "Ship Cutscene"}
  if($intro.OpCode.Code -ne "Ldloc_0" -or $ship.Next.OpCode.Code -ne "Ldc_I4_1"){throw "Diversity version"}
  $intro.OpCode=[Mono.Cecil.Cil.OpCodes]::Ldc_I4_1
  $ship.Next.OpCode=[Mono.Cecil.Cil.OpCodes]::Ldc_I4_0
  $mo.Resources.Clear()
 }
 $mo.Write("$PWD/adapted/$($file.Name)")
 "$($file.Name) $count"
}





