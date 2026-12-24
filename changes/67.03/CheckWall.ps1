$ErrorActionPreference='Stop'
$dll=[Reflection.Assembly]::LoadFile("$PSScriptRoot/Y4NGZShipSystems.dll")
$flags=[Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
function Get-LayoutType($name){$dll.GetType("Y4NGZCompany.ShipSystems.Layout.$name",$true)}
$catalog=(Get-LayoutType ShipUpgradeCatalog).GetField('_definitions',$flags).GetValue($null)
$entry=$catalog[-1]
function Get-EntryValue($key){$entry.GetType().GetProperty($key,$flags).GetValue($entry)}
$id=Get-EntryValue Id
if("$id" -ne 'MonitorBank' -or (Get-EntryValue DefaultPrice) -ne 300 -or (Get-EntryValue MaxLevel) -ne 1){throw 'catalog'}
$ledger=Get-LayoutType RefitLedger
$obj=[Activator]::CreateInstance($ledger,$true)
$level=$ledger.GetMethod('LevelOf',$flags)
if($level.Invoke($obj,@($id)) -ne 0){throw 'new ship'}
[void]$ledger.GetMethod('SetLevel',$flags).Invoke($obj,@($id,1))
if($level.Invoke($obj,@($id)) -ne 1){throw 'purchase'}
$state=Get-LayoutType RefitStateMessage
$layout=[Enum]::Parse((Get-LayoutType ShipLayoutType),'Vanilla')
$offers=[Array]::CreateInstance((Get-LayoutType RefitOffer),1)
$offers.SetValue((Get-LayoutType RefitOffer).GetConstructors($flags)[0].Invoke(@($id,300)),0)
$levels=$ledger.GetProperty('Levels',$flags).GetValue($obj)
$msg=$state.GetConstructors($flags)[0].Invoke(@($levels,$offers,$layout,$layout,$false,$false))
$wire=$state.GetMethod('ToWire',$flags).Invoke($msg,$null)
$parameters=@($wire,$null)
if(!$state.GetMethod('TryFromWire',$flags).Invoke($null,$parameters)){throw 'read'}
if(Compare-Object $wire ($state.GetMethod('ToWire',$flags).Invoke($parameters[1],$null))){throw 'wire'}
"OK: $id, 0 -> 1, 300 credits, network round trip $wire"
