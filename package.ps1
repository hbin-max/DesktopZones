$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1') | Out-Null

$build = Join-Path $PSScriptRoot 'build'
$compiler = Join-Path ([Environment]::GetFolderPath('Windows')) 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = Join-Path $PSScriptRoot 'installer\Setup.cs'
$manifest = Join-Path $PSScriptRoot 'src\app.manifest'
$license = Join-Path $PSScriptRoot 'LICENSE'
$app = Join-Path $build 'DesktopZones.exe'
$setup = Join-Path $build 'DesktopZones-Setup.exe'
$zip = Join-Path $build 'DesktopZones-Windows-x64.zip'
$arguments = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001',
    '/reference:System.Windows.Forms.dll', '/reference:Microsoft.CSharp.dll',
    ('/win32manifest:' + $manifest), ('/resource:' + $app + ',DesktopZones.exe'),
    ('/resource:' + $license + ',LICENSE.txt'), ('/out:' + $setup), $source
)
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw "Setup build failed with exit code $LASTEXITCODE." }

Compress-Archive -LiteralPath $setup -DestinationPath $zip -Force
Write-Output $zip
