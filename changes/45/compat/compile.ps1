$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$l="$env:LOCALAPPDATA/LethalX"
$p="$l/profiles/CelestiX v80/BepInEx"
$m="$env:LC_MANAGED"
$refs=@("$p/core/Mono.Cecil.dll","$p/core/0Harmony.dll","$p/core/BepInEx.dll")+(Get-ChildItem "$m/*.dll"|Where-Object {$_.Name -match '^(mscorlib|System|System.Core|netstandard|UnityEngine.*|Unity.Netcode.Runtime|Assembly-CSharp|Unity.Collections|Unity.Mathematics|Unity.InputSystem)\.dll$'}).FullName
$csc=$env:CSC_DLL
[void][IO.Directory]::CreateDirectory("$PWD/adapted")
$refs+=@("$m/Unity.TextMeshPro.dll","$m/UnityEngine.UI.dll","$m/Assembly-CSharp-firstpass.dll")
dotnet $csc /deterministic+ /nologo /target:library /optimize+ /nostdlib ($refs|ForEach-Object {"/r:$_"}) /out:adapted/CelestiX.V80.dll V80.cs

