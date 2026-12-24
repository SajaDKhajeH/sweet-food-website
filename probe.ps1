$ErrorActionPreference='Continue'
Import-Module WebAdministration
$root='C:\sites'; $pub="$root\shop"; $cms="$root\cms"
function New-Site2($n,$path,$port){ New-WebAppPool $n | Out-Null; Set-ItemProperty "IIS:\AppPools\$n" managedRuntimeVersion ''; New-Website -Name $n -PhysicalPath $path -ApplicationPool $n -Port $port | Out-Null }
function Get2($u){ try { $r=Invoke-WebRequest $u -UseBasicParsing -TimeoutSec 60; "$u -> $($r.StatusCode) $($r.Content.Trim())" } catch { $x=$_.Exception.Response; if($x){ $s=New-Object IO.StreamReader($x.GetResponseStream()); $t=$s.ReadToEnd().Trim(); "$u -> $([int]$x.StatusCode) " + $t.Substring(0,[Math]::Min(80,$t.Length)) } else { "$u -> $($_.Exception.Message)" } } }
New-Item $root -ItemType Directory | Out-Null
icacls $root | Out-Host
Copy-Item C:\pub $pub -Recurse; Copy-Item C:\pub $cms -Recurse; Copy-Item C:\pub "$root\other" -Recurse
foreach($d in $pub,$cms){ Set-Content "$d\appsettings.Staging.json" '{ "secret": "x" }'; New-Item "$d\logs" -ItemType Directory | Out-Null }
New-Site2 'cms.test' $cms 8081; New-Site2 'shop.test' $pub 8082; New-Site2 'studio.test' $pub 8083; New-Site2 'other.test' "$root\other" 8084
icacls $pub\logs /grant "IIS AppPool\shop.test:(OI)(CI)M" | Out-Null
icacls $cms\logs /grant "IIS AppPool\cms.test:(OI)(CI)M" | Out-Null
icacls "$root\other" /grant "IIS AppPool\other.test:(OI)(CI)M" | Out-Null
"--- before"; 8081..8084 | % { Get2 "http://localhost:$_/" }
Get2 "http://localhost:8084/peek?f=$pub\appsettings.Staging.json"
icacls $pub
"--- save"
icacls $root\shop /save C:\acl-shop.txt /t /c /q
"--- grants first"
icacls $pub /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "IIS AppPool\shop.test:(OI)(CI)RX" "IIS AppPool\studio.test:(OI)(CI)RX" /q
icacls "$pub\logs" /grant "IIS AppPool\shop.test:(OI)(CI)M" "IIS AppPool\studio.test:(OI)(CI)M" /q
8082,8083 | % { Get2 "http://localhost:$_/" }
"--- cut inheritance (keep copies), remove wide groups"
icacls $pub /inheritance:d /q
foreach($sid in 'S-1-5-32-545','S-1-5-11','S-1-1-0','S-1-5-32-568'){ icacls $pub /remove:g "*$sid" /t /c /q }
icacls $pub; icacls "$pub\appsettings.Staging.json"; icacls "$pub\logs"
"--- findsid"
foreach($sid in 'S-1-5-32-545','S-1-5-11','S-1-1-0','S-1-5-32-568'){ icacls $pub /findsid "*$sid" /t /c /q }
"--- control findsid on the untouched folder"
icacls $cms /findsid "*S-1-5-32-545" /t /c /q | Select-Object -First 4
"--- recycle"
'shop.test','studio.test' | % { Restart-WebAppPool $_ }; Start-Sleep 3
8081..8084 | % { Get2 "http://localhost:$_/" }
Get2 "http://localhost:8082/s.txt"
Get2 "http://localhost:8082/bin/x"; Get2 "http://localhost:8083/web.config"
Get2 "http://localhost:8084/peek?f=$pub\appsettings.Staging.json"
Get2 "http://localhost:8084/peek?f=$pub\web.config"
Get2 "http://localhost:8083/peek?f=$pub\appsettings.Staging.json"
"--- new files inherit"; Set-Content "$pub\new.dll" x; icacls "$pub\new.dll"
"--- failed start page"
Set-Content "$pub\appsettings.json" '{ "Fail": "1" }'; Restart-WebAppPool 'shop.test'; Start-Sleep 2; Get2 "http://localhost:8082/"
Set-Content "$pub\appsettings.json" '{ }'; Restart-WebAppPool 'shop.test'; Start-Sleep 2; Get2 "http://localhost:8082/"
"--- app_offline"; Set-Content "$pub\app_offline.htm" 'OFFLINE-CUSTOM'; Start-Sleep 3; Get2 "http://localhost:8082/"; Remove-Item "$pub\app_offline.htm"; Start-Sleep 2; Get2 "http://localhost:8082/"
"--- identities"; foreach($n in 'shop.test','studio.test'){ (Get-ItemProperty "IIS:\AppPools\$n").processModel.identityType }
"--- way back"
icacls $root /restore C:\acl-shop.txt /c /q
icacls $pub; icacls "$pub\appsettings.Staging.json"
Get2 "http://localhost:8084/peek?f=$pub\appsettings.Staging.json"
"--- FIREWALL"
Get-NetFirewallProfile | Select Name,Enabled,DefaultInboundAction,AllowLocalFirewallRules | ft
$l=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Any,1433); $l.Start()
function T($h){ $c=New-Object Net.Sockets.TcpClient; try{ $ok=$c.ConnectAsync($h,1433).Wait(4000); "$h connect=$ok" }catch{ "$h $($_.Exception.InnerException.Message)" }finally{$c.Close()} }
$own=(Get-NetIPAddress -AddressFamily IPv4).IPAddress; $own
New-NetFirewallRule -Name t-allow -DisplayName 'SQL allow' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 1433 | Out-Null
"before block"; $own | % { T $_ }
New-NetFirewallRule -Name 'ORAK-Block-SQL-1433' -DisplayName 'ORAK: SQL Server closed from outside' -Description 'x' -Direction Inbound -Action Block -Protocol TCP -LocalPort 1433 -Profile Any | Select Name,Enabled,PrimaryStatus,Action | ft
Get-NetFirewallRule -PolicyStore ActiveStore -Name 'ORAK-Block-SQL-1433' | Select Name,Enabled,Action,PrimaryStatus | ft
"after block"; $own | % { T $_ }; T $env:COMPUTERNAME
"container/other-namespace test"
"--- rules that let 1433 in"
$sw=[Diagnostics.Stopwatch]::StartNew()
Get-NetFirewallPortFilter -PolicyStore ActiveStore -Protocol TCP | ? { $_.LocalPort -contains '1433' -or $_.LocalPort -eq 'Any' } | Get-NetFirewallRule | ? { $_.Enabled -eq 'True' -and $_.Direction -eq 'Inbound' } | Select Name,DisplayName,Action -First 15 | ft
"took $($sw.Elapsed.TotalSeconds)"
Remove-NetFirewallRule -Name 'ORAK-Block-SQL-1433'; $l.Stop()
"--- vdirs in folder"
Get-WebConfigurationProperty -PSPath 'MACHINE/WEBROOT/APPHOST' -Filter '//virtualDirectory' -Name physicalPath | select Value
& $env:windir\system32\inetsrv\appcmd.exe list vdir
