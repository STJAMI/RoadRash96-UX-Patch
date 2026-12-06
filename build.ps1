# Reproducible single-command builder for Road Rash (1996) UX Enhancement Suite
# Produces: dist\RoadRash96-UX-Setup-v1.0.0.exe + dist\SHA256SUMS.txt
param(
    [string]$Version = '1.0.0'
)

$ErrorActionPreference = 'Stop'
$repo    = Split-Path -Parent $MyInvocation.MyCommand.Path
$vendor  = Join-Path $repo 'vendor'
$tmp     = Join-Path $repo 'build_tmp'
$payload = Join-Path $tmp 'payload'
$dist    = Join-Path $repo 'dist'

Write-Host "=== Road Rash (1996) UX Suite Builder v$Version ===" -ForegroundColor Cyan

# 1. Locate 32-bit GCC and .NET Framework csc.exe
$gcc = $null
foreach ($cand in @($env:GCC_PATH, 'C:\TDM-GCC-64\bin\gcc.exe', 'C:\msys64\mingw32\bin\gcc.exe', (Get-Command gcc -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source))) {
    if ($cand -and (Test-Path $cand)) { $gcc = $cand; break }
}
if (-not $gcc) { throw "32-bit GCC (TDM-GCC or MinGW-w64) not found! Please install TDM-GCC or MSYS2 mingw32." }

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw ".NET Framework 4.x csc.exe not found!" }

$fxDir = Split-Path -Parent $csc
$compDll   = Join-Path $fxDir 'System.IO.Compression.dll'
$compFsDll = Join-Path $fxDir 'System.IO.Compression.FileSystem.dll'

Write-Host "Compiler GCC : $gcc"
Write-Host "Compiler CSC : $csc"

New-Item -ItemType Directory -Force -Path $vendor, $tmp, $dist | Out-Null
if (Test-Path $payload) { Remove-Item -Recurse -Force $payload }
New-Item -ItemType Directory -Force -Path $payload | Out-Null

# 2. Fetch pinned third-party open-source dependencies into vendor/ (cached)
function Ensure-Download([string]$url, [string]$outFile, [string]$label) {
    if (Test-Path $outFile) {
        Write-Host "[cached] $label"
        return
    }
    Write-Host "[fetch]  $label -> $url"
    & curl.exe -fsSL -o $outFile $url
    if ($LASTEXITCODE -ne 0) { throw "Failed to download $label from $url" }
}

$cncZip = Join-Path $vendor 'cnc-ddraw-v7.1.0.0.zip'
$ipxZip = Join-Path $vendor 'ipxwrapper-0.8.0.zip'
$tsfH   = Join-Path $vendor 'tsf.h'
$sf2    = Join-Path $vendor 'GeneralUser_GS_v1.471.sf2'

Ensure-Download 'https://github.com/FunkyFr3sh/cnc-ddraw/releases/download/v7.1.0.0/cnc-ddraw.zip' $cncZip 'cnc-ddraw v7.1.0.0'
Ensure-Download 'https://github.com/solemnwarning/ipxwrapper/releases/download/ipxwrapper-0.8.0/ipxwrapper-0.8.0.zip' $ipxZip 'IPXWrapper v0.8.0'
Ensure-Download 'https://raw.githubusercontent.com/schellingb/TinySoundFont/master/tsf.h' $tsfH 'TinySoundFont tsf.h'
Ensure-Download 'https://raw.githubusercontent.com/ROCKNIX/generaluser-gs/main/GeneralUser%20GS%20v1.471.sf2' $sf2 'GeneralUser GS v1.471.sf2'

# 3. Generate original open-source icon
$icoPath = Join-Path $repo 'assets\app_icon.ico'
& (Join-Path $repo 'assets\gen_icon.ps1') -OutPath $icoPath

# 4. Assemble payload directory
Write-Host "[stage]  Assembling payload..."
$cncTmp = Join-Path $tmp 'cnc'
$ipxTmp = Join-Path $tmp 'ipx'
if (Test-Path $cncTmp) { Remove-Item -Recurse -Force $cncTmp }
if (Test-Path $ipxTmp) { Remove-Item -Recurse -Force $ipxTmp }
Expand-Archive -Path $cncZip -DestinationPath $cncTmp -Force
Expand-Archive -Path $ipxZip -DestinationPath $ipxTmp -Force

# cnc-ddraw runtime + shaders + tuned ddraw.ini
Copy-Item (Join-Path $cncTmp 'ddraw.dll') (Join-Path $payload 'ddraw.dll') -Force
Copy-Item (Join-Path $cncTmp 'cnc-ddraw config.exe') (Join-Path $payload 'cnc-ddraw config.exe') -Force
Copy-Item (Join-Path $cncTmp 'Shaders') (Join-Path $payload 'Shaders') -Recurse -Force
$shPkg = Join-Path $payload 'Shaders\shader-package.zip'
if (Test-Path $shPkg) { Remove-Item $shPkg -Force }
Copy-Item (Join-Path $repo 'config\ddraw.ini') (Join-Path $payload 'ddraw.ini') -Force
Copy-Item (Join-Path $repo 'config\roadrash_ux.ini') (Join-Path $payload 'roadrash_ux.ini') -Force

# IPXWrapper runtime + config tool
$ipxSub = Join-Path $ipxTmp 'ipxwrapper-0.8.0'
foreach ($d in @('ipxwrapper.dll', 'wsock32.dll', 'mswsock.dll', 'dpwsockx.dll')) {
    Copy-Item (Join-Path $ipxSub $d) (Join-Path $payload $d) -Force
}
New-Item -ItemType Directory -Force -Path (Join-Path $payload 'UX\tools'), (Join-Path $payload 'UX\licenses'), (Join-Path $payload 'AUDIO\SOUNDFONTS') | Out-Null
Copy-Item (Join-Path $ipxSub 'ipxconfig.exe') (Join-Path $payload 'UX\tools\ipxconfig.exe') -Force

# GeneralUser GS SoundFont + licenses
Copy-Item $sf2 (Join-Path $payload 'AUDIO\SOUNDFONTS\GeneralUser_GS.sf2') -Force
Copy-Item (Join-Path $repo 'THIRD_PARTY_LICENSES\GeneralUser_GS_LICENSE.txt') (Join-Path $payload 'AUDIO\SOUNDFONTS\GeneralUser_GS_LICENSE.txt') -Force
Copy-Item (Join-Path $repo 'LICENSE') (Join-Path $payload 'UX\licenses\RoadRash96-UX_LICENSE.txt') -Force
Copy-Item (Join-Path $repo 'THIRD_PARTY_LICENSES\*') (Join-Path $payload 'UX\licenses\') -Force

# 5. Compile 32-bit AWEMAN32.DLL (RoadRashUX hook loader)
Write-Host "[build]  Compiling 32-bit AWEMAN32.DLL..."
& $gcc -m32 -O2 -Wall -Wextra -Wno-unused-parameter -shared -static-libgcc `
    "-I$vendor" `
    (Join-Path $repo 'src\aweman32\roadrash_ux.c') `
    (Join-Path $repo 'src\aweman32\aweman32.def') `
    -o (Join-Path $payload 'AWEMAN32.DLL') `
    -lwinmm -lkernel32 -luser32 -ladvapi32 -lm
if ($LASTEXITCODE -ne 0) { throw "Failed to compile AWEMAN32.DLL" }

# 6. Compile 64-bit RoadRash Launcher.exe
Write-Host "[build]  Compiling RoadRash Launcher.exe..."
& $csc /nologo /platform:x64 /target:winexe /optimize+ "/win32icon:$icoPath" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    "/out:$(Join-Path $payload 'RoadRash Launcher.exe')" `
    (Join-Path $repo 'src\launcher\RoadRashLauncher.cs')
if ($LASTEXITCODE -ne 0) { throw "Failed to compile RoadRash Launcher.exe" }

# 7. Compile 64-bit standalone Uninstall RoadRash UX.exe
Write-Host "[build]  Compiling Uninstall RoadRash UX.exe..."
& $csc /nologo /platform:x64 /target:winexe /optimize+ "/win32icon:$icoPath" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    "/out:$(Join-Path $payload 'UX\Uninstall RoadRash UX.exe')" `
    (Join-Path $repo 'src\installer\RoadRashUninstaller.cs')
if ($LASTEXITCODE -ne 0) { throw "Failed to compile Uninstall RoadRash UX.exe" }

# 8. Compress payload -> build_tmp\RoadRashPayload.zip
Write-Host "[pack]   Compressing payload archive..."
$payloadZip = Join-Path $tmp 'RoadRashPayload.zip'
if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($payload, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Write-Host ("         Payload ZIP: {0:N2} MB" -f ((Get-Item $payloadZip).Length / 1MB))

# 9. Compile standalone single-file Setup .exe with embedded payload
$outSetup = Join-Path $dist "RoadRash96-UX-Setup-v$Version.exe"
Write-Host "[build]  Compiling single-file installer: $outSetup..."
& $csc /nologo /platform:x64 /target:winexe /optimize+ "/win32icon:$icoPath" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    "/r:$compDll" "/r:$compFsDll" `
    "/resource:$payloadZip,RoadRashPayload.zip" `
    "/out:$outSetup" `
    (Join-Path $repo 'src\installer\RoadRashInstaller.cs')
if ($LASTEXITCODE -ne 0) { throw "Failed to compile Setup executable" }

# 10. Generate SHA256SUMS.txt
$hash = (Get-FileHash $outSetup -Algorithm SHA256).Hash.ToLowerInvariant()
$sumFile = Join-Path $dist 'SHA256SUMS.txt'
"$hash  RoadRash96-UX-Setup-v$Version.exe" | Set-Content -Path $sumFile -Encoding ASCII

$szMB = (Get-Item $outSetup).Length / 1MB
Write-Host ""
Write-Host "=== BUILD SUCCEEDED ===" -ForegroundColor Green
Write-Host ("Installer : {0} ({1:N2} MB)" -f $outSetup, $szMB)
Write-Host ("SHA-256   : {0}" -f $hash)
Write-Host ("Checksums : {0}" -f $sumFile)
