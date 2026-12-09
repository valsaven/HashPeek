param(
    [string] $Thumbprint,
    [string] $SignTool = 'signtool.exe'
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

# Fail fast when the assembly version and the installer version fields drift apart.
$asmInfo = Get-Content (Join-Path $root 'HashPeek\Properties\AssemblyInfo.cs') -Raw
$nsiText = Get-Content (Join-Path $root 'HashPeek.nsi') -Raw
$assemblyVersion = [regex]::Match($asmInfo, 'AssemblyVersion\("([^"]+)"\)').Groups[1].Value
$fileVersion = [regex]::Match($asmInfo, 'AssemblyFileVersion\("([^"]+)"\)').Groups[1].Value
$nsiAppVersion = [regex]::Match($nsiText, '!define APPVERSION "([^"]+)"').Groups[1].Value
if ($assemblyVersion -ne $fileVersion -or $assemblyVersion -ne $nsiAppVersion) {
    throw "Version mismatch: AssemblyVersion=$assemblyVersion, AssemblyFileVersion=$fileVersion, nsi APPVERSION=$nsiAppVersion"
}

# Installer name uses the 3-part tag-style version, e.g. HashPeek-Setup-x64-1.0.1.exe.
$installerVersion = $assemblyVersion -replace '\.0$', ''

# Signing identity lives in an untracked local file, not in the repository.
$local = Join-Path $root 'build.local.ps1'
if (-not $Thumbprint -and (Test-Path $local)) { . $local }
if (-not $Thumbprint) { throw 'No signing thumbprint. Pass -Thumbprint or create build.local.ps1 (see README).' }
$dll = Join-Path $root 'HashPeek\bin\Release\net48\HashPeek.dll'
$setup = Join-Path $root "HashPeek-Setup-x64-$installerVersion.exe"
$signArgs = @('sign', '/sha1', $Thumbprint, '/fd', 'sha256', '/tr', 'http://timestamp.digicert.com', '/td', 'sha256')

dotnet build (Join-Path $root 'HashPeek.sln') -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

# Sign before packaging so NSIS embeds the already-signed DLL.
& $SignTool @signArgs $dll
if ($LASTEXITCODE -ne 0) { throw 'DLL signing failed' }

& makensis "/DAPPVERSION=$assemblyVersion" "/DINSTALLERVERSION=$installerVersion" (Join-Path $root 'HashPeek.nsi')
if ($LASTEXITCODE -ne 0) { throw 'Installer build failed' }

& $SignTool @signArgs $setup
if ($LASTEXITCODE -ne 0) { throw 'Installer signing failed' }

& $SignTool verify /pa $dll
if ($LASTEXITCODE -ne 0) { throw 'DLL signature verification failed' }
& $SignTool verify /pa $setup
if ($LASTEXITCODE -ne 0) { throw 'Installer signature verification failed' }
