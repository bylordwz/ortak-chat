# Run in Windows PowerShell after dotnet build app/OrtakChat.csproj -c Release.
$ErrorActionPreference='Stop'
$exe=Resolve-Path "$PSScriptRoot\..\app\bin\Release\net472\OrtakChat.exe"
$parser=[Reflection.Assembly]::LoadFrom($exe.Path).GetType('OrtakChat.RoomMessages',$true)
$pin=$parser.GetMethod('TryPin',[Reflection.BindingFlags]'NonPublic,Static')
$frame=$parser.GetMethod('ParseFrame',[Reflection.BindingFlags]'NonPublic,Static')
function Assert-PinSnapshot([string]$Json,[bool]$Expected,[string]$Id) {
    $inputArgs=[object[]]@($Json,$null)
    $valid=$pin.Invoke($null,$inputArgs)
    if($valid -ne $Expected -or [string]$inputArgs[1].id -ne $Id){throw 'Invalid pin snapshot'}
}
Assert-PinSnapshot '[{"id":54,"display_name":"Ada","content":"Welcome","arti_bir":1}]' $true '54'
Assert-PinSnapshot '[]' $true ''
Assert-PinSnapshot '[{"id":2,"display_name":"Ada","content":"Hidden","recipient_id":2}]' $false ''
Assert-PinSnapshot 'invalid' $false ''
$json='[null,"2","realtime:channelflow:1","broadcast",{"payload":{"olaylar":[{"yuk":{"display_name":"Ada","type":"message","id":54,"reply_to_id":7,"hedef_ad":"Ece","content":"Hi"}},{"yuk":{"display_name":"Ada","id":55,"type":"cheers","gift":"cay","adet":2,"kombo":"test","kombo_toplam":6}},{"yuk":{"display_name":"Ada","content":"Hidden","is_private":true}}]}}]'
$rows=$frame.Invoke($null,@(1,$json,$false)).Rows
if($rows.Count -ne 2 -or $rows[0].text -ne '@Ece Hi' -or $rows[1].giftCount -ne '2' -or $rows[1].comboTotal -ne '6' -or $rows[1].comboId -ne 'test'){throw 'Invalid channel events'}
if($frame.Invoke($null,@(1,$json.Replace('channelflow','dm-thread'),$false)).Rows.Count){throw 'Private topic accepted'}
$deletion='[null,"2","realtime:channelflow:1","broadcast",{"payload":{"event":"message_deleted","payload":{"message_id":"54"}}}]'
$deleted=$frame.Invoke($null,@(1,$deletion,$false)).Rows
if($deleted.Count -ne 1 -or $deleted[0].kind -ne 'delete' -or $deleted[0].id -ne '54'){throw 'Deletion event not recognized'}
foreach($field in @('"role":"admin"','"role":5','"is_admin":true','"is_moderator":true')){
    $admin=$json.Replace('"id":54',('"id":54,'+$field))
    if(!$frame.Invoke($null,@(1,$admin,$false)).Rows[0].mod){throw "Admin marker missing $field"}
}
if($rows[0].mod){throw 'Regular user was marked as admin'}
Write-Output 'OK: Lumni pin, unpin, replies, gifts, private event exclusion.'
