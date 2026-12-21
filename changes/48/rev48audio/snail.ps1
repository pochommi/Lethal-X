$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
. ./il.ps1
$call=$m.Body.Instructions|Where-Object {$_.Operand.Name -eq 'op_Implicit'}
if($call.Offset -ne 518 -or $call.Next.Operand.Name -ne 'playerHolding'){throw 'unexpected RPC'}
$store=$call.Next
$il=$m.Body.GetILProcessor()
$op=[Mono.Cecil.Cil.OpCodes]
$valid=$cr.ImportReference(($d.GetType('Dawn.Utils.PlayerControllerReference').Methods|Where-Object Name -eq get_IsValid))
$pop=$il.Create($op::Pop)
foreach($i in @($il.Create($op::Dup),$il.Create($op::Brfalse_S,$pop),$il.Create($op::Dup),$il.Create($op::Callvirt,$valid),$il.Create($op::Brtrue_S,$call),$pop,$il.Create($op::Ldnull),$il.Create($op::Br_S,$store))){$il.InsertBefore($call,$i)}
$cr.AssemblyResolver.AddSearchDirectory((Split-Path $game.FileName))
$cr.AssemblyResolver.AddSearchDirectory((Split-Path $d.FileName))
$cr.AssemblyResolver.AddSearchDirectory("$env:LOCALAPPDATA/LethalX/profiles/CelestiX v80/BepInEx/core")
$cr.Write("$PWD/CodeRebirth.dll")
$check=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$PWD/CodeRebirth.dll").MainModule
(($check.GetTypes()|Where-Object Name -eq SnailCatAI).Methods|Where-Object Name -eq SyncNewSnailCatClientRpc).Body.Instructions|Where-Object {$_.Offset -ge 518 -and $_.Offset -lt 545}|ForEach-Object ToString
