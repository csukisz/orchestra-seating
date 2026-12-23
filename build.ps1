# Builds dist\OrchestraSeating.exe with the C# compiler that is part of Windows. Nothing to install.
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "The .NET Framework 4 compiler was not found at $csc" }
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$exe = Join-Path $dist 'OrchestraSeating.exe'
& $csc /nologo /target:winexe /optimize+ /warnaserror+ "/out:$exe" `
  "/win32icon:$PSScriptRoot\desktop\app.ico" "/resource:$PSScriptRoot\index.html,index.html" `
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
  "$PSScriptRoot\desktop\Program.cs" "$PSScriptRoot\desktop\AssemblyInfo.cs"
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
Write-Output "Built $exe ($([math]::Round((Get-Item $exe).Length / 1KB)) KB)"
