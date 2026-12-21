. "$PSScriptRoot/fields.ps1"|Out-Null
$types=@{};foreach($t in $game.GetTypes()){$types[$t.FullName]=$t}
foreach($dll in Get-ChildItem "$PSScriptRoot/adapted/*.dll"){
 $mo=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll.FullName).MainModule
 $issues=foreach($m in $mo.GetMemberReferences()){
 if($m.DeclaringType.Scope.Name -ne 'Assembly-CSharp'){continue}
 $t=$types[$m.DeclaringType.FullName]
 if(!$t){$m.DeclaringType.FullName;continue}
 if($m -is [Mono.Cecil.MethodReference]){if($m.FullName -notin $t.Methods.FullName){$m.FullName}}
 elseif($m.FullName -notin $t.Fields.FullName){$m.FullName}
 }
 $dll.Name; $issues|Sort-Object -Unique|Select-Object -First 6
}


