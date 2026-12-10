param([string]$Editor = $env:UNITY_EDITOR)
$ErrorActionPreference = 'Stop'
$projectDir = Split-Path -Parent $PSScriptRoot
$versionLine = Get-Content -LiteralPath (Join-Path $projectDir 'ProjectSettings\ProjectVersion.txt') |
    Where-Object { $_ -match '^m_EditorVersion: ' } | Select-Object -First 1
$editorVersion = ($versionLine -replace '^m_EditorVersion: ', '').Trim()
if (-not $Editor) {
    $Editor = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$editorVersion\Editor\Unity.exe"
}
if (-not (Test-Path -LiteralPath $Editor -PathType Leaf)) {
    throw "Unity Editor not found: $Editor. Pass -Editor with the installed Unity.exe path."
}
$buildDir = Join-Path $projectDir 'Builds'
New-Item -ItemType Directory -Path $buildDir -Force | Out-Null
$buildLog = Join-Path $buildDir 'phase02j-windows-build.log'
# Quote native arguments for Windows PowerShell 5.1 and wait for the GUI executable.
# Reject embedded quotes rather than interpreting a supplied path as command text.
foreach ($pathValue in @($projectDir, $buildLog)) {
    if ($pathValue.Contains('"')) { throw 'A build path contains an unsupported quote.' }
}
$arguments = '-batchmode -nographics -quit -projectPath "' + $projectDir +
    '" -buildTarget Win64 -executeMethod VisionStarchasers.Editor.ReviewBuild.BuildWindows -logFile "' + $buildLog + '"'
$process = Start-Process -FilePath $Editor -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
if ($process.ExitCode -ne 0) { throw "Unity build failed (exit $($process.ExitCode)). Log: $buildLog" }
if (-not (Test-Path -LiteralPath $buildLog)) { throw 'Unity did not create a build log.' }
$shaderErrors = Select-String -LiteralPath $buildLog -Pattern '^Shader error in [\x27\x22](Vision|VoidEternity)/'
if ($shaderErrors) { throw "Required shader compilation failed. Log: $buildLog" }
$playerDir = Join-Path $buildDir 'Phase02J-Windows'
foreach ($item in @('void-eternity.exe', 'UnityPlayer.dll', 'void-eternity_Data')) {
    if (-not (Test-Path -LiteralPath (Join-Path $playerDir $item))) {
        throw "Player files are incomplete ($item). Log: $buildLog"
    }
}
Write-Host "Build finished: $(Join-Path $playerDir 'void-eternity.exe')"
