param([string]$OutputDirectory = 'build')

$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'src'
$output = Join-Path $PSScriptRoot $OutputDirectory
$windowsDirectory = [Environment]::GetFolderPath('Windows')
$compiler = Join-Path $windowsDirectory 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw '.NET Framework x64 C# compiler was not found. Use Windows x64 with .NET Framework 4.8 or later.'
}

New-Item -ItemType Directory -Path $output -Force | Out-Null
$sourceFiles = @(
    'Native.cs', 'Model.cs', 'Effects.cs', 'WallpaperEngine.cs', 'CapsuleIcons.cs', 'IconLedgerStore.cs', 'DesktopShellCatalog.cs',
    'CapsuleWindow.cs', 'CapsuleManager.cs', 'TaskbarManager.cs', 'IosControls.cs',
    'Safety.cs', 'Notes.cs', 'UpgradeTests.cs', 'Organization.cs', 'LayoutHistory.cs', 'OrganizationUI.cs', 'OrganizationTests.cs',
    'Overlay.cs', 'Editor.cs', 'Program.cs', 'SelfTest.cs', 'DesktopMetrics.cs', 'StartupGuard.cs', 'Ui.cs'
) | ForEach-Object { Join-Path $source $_ }

$exe = Join-Path $output 'DesktopZones.exe'
$compilerArgs = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+',
    '/codepage:65001', '/utf8output',
    '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll',
    '/reference:System.Runtime.Serialization.dll', '/reference:System.Core.dll',
    '/reference:System.IO.Compression.dll', '/reference:System.IO.Compression.FileSystem.dll',
    '/reference:Microsoft.CSharp.dll',
    '/reference:System.Web.Extensions.dll',
    ('/win32manifest:' + (Join-Path $source 'app.manifest')),
    ('/out:' + $exe)
)
& $compiler @compilerArgs @sourceFiles
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE." }
Write-Output $exe
