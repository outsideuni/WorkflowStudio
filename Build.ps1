# Baut dist\WorkflowStudio.exe mit dem C#-Compiler, der bei .NET Framework 4.8 dabei ist.
$ErrorActionPreference = 'Stop'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null

& $csc /nologo /target:winexe /optimize+ /warnaserror+ /codepage:65001 `
    "/out:$dist\WorkflowStudio.exe" `
    "/win32icon:$PSScriptRoot\assets\WorkflowStudio.ico" `
    "/win32manifest:$PSScriptRoot\src\app.manifest" `
    "/resource:$PSScriptRoot\assets\WorkflowStudio.ico,WorkflowStudio.ico" `
    /reference:netstandard.dll /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll `
    "/reference:$PSScriptRoot\lib\NAudio.Core.dll" "/reference:$PSScriptRoot\lib\NAudio.Wasapi.dll" `
    "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE -ne 0) { throw "Der Compiler meldet Fehler (Code $LASTEXITCODE)." }

Copy-Item "$PSScriptRoot\lib\*", "$PSScriptRoot\Anleitung.txt" $dist
Write-Host "Fertig: $dist\WorkflowStudio.exe"
