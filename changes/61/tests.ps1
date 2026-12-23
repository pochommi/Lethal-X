$csc="../ship52/microsoft.net.compilers.toolset.4.11.0/tasks/netcore/bincore/csc.dll"
$fx="$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319"
dotnet $csc /nologo /nostdlib /r:"$fx/mscorlib.dll" /r:"$fx/System.dll" /r:"$fx/System.Core.dll" /out:Tests.exe Orbit.cs Tests.cs
if($LASTEXITCODE){throw 'build tests'}
./Tests.exe
if($LASTEXITCODE){throw 'test'}

