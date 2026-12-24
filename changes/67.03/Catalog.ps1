$ErrorActionPreference='Stop'
Add-Type -Path "$env:LOCALAPPDATA/LethalX/profiles/CelestiX v80/BepInEx/core/Mono.Cecil.dll"
$src="$PSScriptRoot/../ship52/inspect/Y4NGZShipSystems.dll"
if((Get-FileHash $src).Hash -ne 'D0C2DFF84091549BB948C0F7B587AA4F6A0A9B42CC34A1C2F32B961F953C7AEC'){throw 'ShipSystems version'}

$r=[Mono.Cecil.DefaultAssemblyResolver]::new()
$r.AddSearchDirectory((Split-Path $src))
$r.AddSearchDirectory("A:/SteamLibrary/steamapps/common/Lethal Company/Lethal Company_Data/Managed")
$r.AddSearchDirectory("$env:LOCALAPPDATA/LethalX/profiles/CelestiX v80/BepInEx/core")
$opts=[Mono.Cecil.ReaderParameters]::new()
$opts.AssemblyResolver=$r
$module=[Mono.Cecil.ModuleDefinition]::ReadModule($src,$opts)
$ns="Y4NGZCompany.ShipSystems.Layout"
$id=$module.GetType("$ns.ShipUpgradeId")
$field=[Mono.Cecil.FieldDefinition]::new("MonitorBank",$id.Fields[1].Attributes,$id)
$field.Constant=[int]14
$id.Fields.Add($field)
$body=($module.GetType("$ns.ShipUpgradeCatalog").Methods|Where-Object Name -eq '.cctor').Body
$il=$body.GetILProcessor()
$code=$body.Instructions
if($code[0].Operand -ne 12){throw 'catalog'}
$code[0].Operand=[sbyte]13
# Copy the single-level shelf constructor with independent ID, price and labels.
$template=@($code|Where-Object {$_.Offset -ge 0x225 -and $_.Offset -le 0x253})
$end=($code|Where-Object Offset -eq 0x2c8).Next
$labels=@('МОНИТОРЫ +6','Расширяет панель с 8 до 14 экранов.','Дополнительные экраны для всей команды.','M6','Monitor Bank')
$index=0
foreach($op in $template){
 $copy=$il.Create([Mono.Cecil.Cil.OpCodes]::Nop)
 $copy.OpCode=$op.OpCode
 $copy.Operand=$op.Operand
 switch($op.Offset){
  0x226 {$copy.Operand=[sbyte]12}
  0x228 {$copy.OpCode=[Mono.Cecil.Cil.OpCodes]::Ldc_I4_S;$copy.Operand=[sbyte]14}
  0x242 {$copy.Operand=[int]300}
 }
 if($op.OpCode.Name -eq 'ldstr'){$copy.Operand=$labels[$index++]}
 $il.InsertBefore($end,$copy)
}
if($index -ne 5){throw 'labels'}
$module.Write("$PSScriptRoot/Y4NGZShipSystems.dll")
$test=[Mono.Cecil.ModuleDefinition]::ReadModule("$PSScriptRoot/Y4NGZShipSystems.dll")
$ops=($test.GetType("$ns.ShipUpgradeCatalog").Methods|Where-Object Name -eq '.cctor').Body.Instructions
if(($ops|Where-Object {$_.OpCode.Name -eq 'newobj'}).Count -ne 13 -or $test.GetType("$ns.ShipUpgradeId").Fields[-1].Constant -ne 14){throw 'catalog count'}
$ops|Where-Object {$_.Offset -gt 0x2c8}|Select-Object -First 17|ForEach-Object ToString

