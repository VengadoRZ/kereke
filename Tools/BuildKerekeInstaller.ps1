$ErrorActionPreference = "Stop"

$projectRoot = "C:\Users\Reinys\kereke"
$buildsDir   = Join-Path $projectRoot "Builds"
$distDir     = Join-Path $projectRoot "Dist"
$toolsDir    = Join-Path $projectRoot "Tools"
$stageDir    = Join-Path $projectRoot "Temp\InstallerStage"
$payloadZip  = Join-Path $projectRoot "Temp\KerekePayload.zip"
$installerCs = Join-Path $toolsDir "KerekeInstaller.cs"
$outExe      = Join-Path $distDir "Kereke_Instalador.exe"
$customIco   = Join-Path $projectRoot "Assets\Icons\KerekeApp.ico"
$customLogo  = Join-Path $projectRoot "Assets\Icons\KerekeLogo.png"
$iconPath    = Join-Path $projectRoot "Temp\KerekeApp.ico"

New-Item -ItemType Directory -Path $distDir -Force | Out-Null
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

Write-Output "[1/4] Preparando archivos desde Builds/ (excluyendo BackUpThisFolder)..."
$items = Get-ChildItem -Path $buildsDir -Exclude "Kereke_BackUpThisFolder_ButDontShipItWithYourGame","*_DoNotShip"
foreach ($item in $items) {
    $dest = Join-Path $stageDir $item.Name
    if ($item.PSIsContainer) {
        Copy-Item -Path $item.FullName -Destination $dest -Recurse -Force
    } else {
        Copy-Item -Path $item.FullName -Destination $dest -Force
    }
}

Write-Output "[2/4] Preparando icono de Kereke..."
Add-Type -AssemblyName System.Drawing
if (Test-Path $customIco) {
    Copy-Item -Path $customIco -Destination $iconPath -Force
} else {
    $exePath = Join-Path $buildsDir "Kereke.exe"
    if (Test-Path $exePath) {
        $ico = [System.Drawing.Icon]::ExtractAssociatedIcon($exePath)
        if ($ico) {
            $fs = [System.IO.File]::Create($iconPath)
            $ico.Save($fs)
            $fs.Close()
            $ico.Dispose()
        }
    }
}

Write-Output "[3/4] Comprimiendo KerekePayload.zip..."
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
$zipMB = [Math]::Round((Get-Item $payloadZip).Length / 1MB, 2)
Write-Output "Payload comprimido: $zipMB MB"

Write-Output "[4/4] Compilando $outExe con csc.exe..."
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$cscArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/out:$outExe",
    "/resource:$payloadZip,KerekePayload.zip",
    "/reference:System.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll",
    "/reference:System.IO.Compression.dll",
    "/reference:System.IO.Compression.FileSystem.dll"
)
if (Test-Path $customLogo) {
    $cscArgs += "/resource:$customLogo,KerekeLogo.png"
}
if (Test-Path $iconPath) {
    $cscArgs += "/win32icon:$iconPath"
}
$cscArgs += $installerCs

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe fallo con codigo $LASTEXITCODE"
}

Remove-Item $stageDir -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $payloadZip -Force -ErrorAction SilentlyContinue

$exeInfo = Get-Item $outExe
$exeMB = [Math]::Round($exeInfo.Length / 1MB, 2)
Write-Output "OK! Instalador generado: $($exeInfo.FullName) ($exeMB MB)"
