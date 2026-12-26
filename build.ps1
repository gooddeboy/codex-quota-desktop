$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { throw 'Missing .NET Framework 4.x C# compiler.' }
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force dist | Out-Null
    & $compiler /nologo /target:winexe /optimize+ /r:System.Web.Extensions.dll /out:dist\CodexDesktop.exe DesktopBoard.cs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    $hash = (Get-FileHash dist\CodexDesktop.exe -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  CodexDesktop.exe" | Set-Content dist\SHA256SUMS.txt -Encoding ASCII
    Write-Output $hash
} finally {
    Pop-Location
}
