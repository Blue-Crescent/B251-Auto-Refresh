$ErrorActionPreference = "Stop"
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { throw "Install the 64-bit .NET Framework 4.x compiler." }
$exe = Join-Path $PSScriptRoot 'B251.exe'
$source = Join-Path $PSScriptRoot 'B251.cs'
$wpf = Join-Path (Split-Path $compiler) 'WPF'
& $compiler "/r:$wpf\UIAutomationClient.dll" "/r:$wpf\UIAutomationTypes.dll" "/r:$wpf\WindowsBase.dll" /nologo /target:winexe "/out:$exe" $source
if ($LASTEXITCODE -ne 0) { throw "Build failed. Close B251.exe before rebuilding." }
$test = Start-Process -FilePath $exe -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
if ($test.ExitCode -ne 0) { throw "Self-test failed." }
Write-Host "Self-test passed. Run $exe"
