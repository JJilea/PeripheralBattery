$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$rt=Join-Path $env:WINDIR 'System32\WinMetadata'
$refs=@('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Xaml.dll','System.Runtime.dll','System.Runtime.InteropServices.WindowsRuntime.dll','System.Runtime.WindowsRuntime.dll','System.ObjectModel.dll','System.Threading.Tasks.dll','System.Runtime.Extensions.dll','System.Collections.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') | ForEach-Object { "/r:$framework\$_" }
$refs+=@('Foundation','Devices','Storage','System') | ForEach-Object {"/r:$rt\Windows.$_.winmd"}
if (!(Test-Path -LiteralPath 'Panel.ico')) {
 & "$framework\csc.exe" /nologo /target:exe /platform:x64 /utf8output /out:IconGen.exe /r:System.Drawing.dll Icon.cs
 if($LASTEXITCODE -ne 0){throw 'Icon compilation failed'}
 & '.\IconGen.exe'
}
$src=Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Where-Object { $_.Name -in 'Devices.cs','Hid.cs','Radio.cs','Runtime.cs','Window.cs','Wireless.cs','Quick.cs','Journal.cs','History.cs','Quiet.cs','Forecast.cs','Health.cs','Checks.cs' } | ForEach-Object { $_.FullName }
$args2=@('/target:winexe','/win32icon:Panel.ico','/win32manifest:app.manifest','/out:BatteryPanel.exe')
& "$framework\csc.exe" /nologo /utf8output /optimize+ /platform:x64 /codepage:65001 @refs @args2 @src
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }