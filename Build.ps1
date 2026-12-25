# Builds dist\WorkflowStudio.exe with the C# compiler that comes with .NET Framework 4.8.
$ErrorActionPreference = 'Stop'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null

& $csc /nologo /target:winexe /optimize+ /warnaserror+ /codepage:65001 `
    "/out:$dist\WorkflowStudio.exe" `
    "/win32icon:$PSScriptRoot\assets\WorkflowStudio.ico" `
    "/win32manifest:$PSScriptRoot\src\app.manifest" `
    "/resource:$PSScriptRoot\assets\WorkflowStudio.ico,WorkflowStudio.ico" `
    "/resource:$PSScriptRoot\lib\NAudio.Core.dll,NAudio.Core.dll" `
    "/resource:$PSScriptRoot\lib\NAudio.Wasapi.dll,NAudio.Wasapi.dll" `
    "/resource:$PSScriptRoot\lib\NAudio-LICENSE.txt,NAudio-LICENSE.txt" `
    /reference:netstandard.dll /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll `
    "/reference:$PSScriptRoot\lib\NAudio.Core.dll" "/reference:$PSScriptRoot\lib\NAudio.Wasapi.dll" `
    "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE -ne 0) { throw "The compiler reported errors (code $LASTEXITCODE)." }

Copy-Item "$PSScriptRoot\lib\NAudio-LICENSE.txt", "$PSScriptRoot\Manual.txt" $dist
Write-Host "Done: $dist\WorkflowStudio.exe"
