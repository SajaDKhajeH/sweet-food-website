$ErrorActionPreference='Continue'
Import-Module WebAdministration
$root='C:\sites'; $pub="$root\shop"
function New-Site2($n,$path,$port){ New-WebAppPool $n | Out-Null; Set-ItemProperty "IIS:\AppPools\$n" managedRuntimeVersion ''; New-Website -Name $n -PhysicalPath $path -ApplicationPool $n -Port $port | Out-Null }
function C($p,$u){ $o = & curl.exe -s -m 60 -w ' [%{http_code}]' "http://localhost:$p$u"; "$p$u -> " + ((($o -join ' ') -replace '\s+',' ')) }
New-Item $root -ItemType Directory | Out-Null
Copy-Item C:\pub $pub -Recurse; New-Item "$pub\logs" -ItemType Directory | Out-Null
New-Site2 'shop.test' $pub 8082; New-Site2 'studio.test' $pub 8083
$acc=@('IIS AppPool\shop.test','IIS AppPool\studio.test')
icacls "$pub\logs" /grant "IIS AppPool\shop.test:(OI)(CI)M" "IIS AppPool\studio.test:(OI)(CI)M" /q
function Pages($t){ "== $t"; C 8082 '/'; C 8082 '/x%2'; C 8082 '/a..%2f%2e'; C 8082 ('/?q=' + ('a'*3000)); C 8082 '/%3Cb'
 Set-Content "$pub\app_offline.htm" 'OFFLINE-CUSTOM'; Start-Sleep 3; C 8082 '/'; Remove-Item "$pub\app_offline.htm"; Start-Sleep 2
 Set-Content "$pub\appsettings.json" '{ "Fail": "1" }'; Restart-WebAppPool 'shop.test'; Start-Sleep 2; C 8082 '/'
 Set-Content "$pub\appsettings.json" '{ }'; Restart-WebAppPool 'shop.test'; Start-Sleep 2; C 8082 '/' ; C 8083 '/' }
Pages 'before'
icacls $pub /save C:\acl.txt /t /c /q
icacls $pub /grant:r "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-544:(OI)(CI)F" "IIS AppPool\shop.test:(OI)(CI)RX" "IIS AppPool\studio.test:(OI)(CI)RX" /q
icacls $pub /inheritance:d /q
foreach($sid in 'S-1-5-32-545','S-1-5-11','S-1-1-0','S-1-5-32-568'){ icacls $pub /remove:g "*$sid" /t /c /q }
'shop.test','studio.test' | % { Restart-WebAppPool $_ }; Start-Sleep 2
Pages 'after, without IUSR'
icacls "$pub\iis" /grant "*S-1-5-17:(OI)(CI)R" /q
Pages 'after, IUSR reads iis folder'
"--- firewall ranges"
New-NetFirewallRule -Name 'r4' -DisplayName r4 -Direction Inbound -Action Block -Protocol TCP -LocalPort 1433 -Profile Any -RemoteAddress '0.0.0.0-5.6.7.7','5.6.7.9-255.255.255.255' | Select Name,PrimaryStatus | ft
(Get-NetFirewallRule -Name r4 | Get-NetFirewallAddressFilter).RemoteAddress
New-NetFirewallRule -Name 'r6' -DisplayName r6 -Direction Inbound -Action Block -Protocol TCP -LocalPort 1433 -Profile Any -RemoteAddress '2000::/3','fe80::/10','fc00::/7' | Select Name,PrimaryStatus | ft
