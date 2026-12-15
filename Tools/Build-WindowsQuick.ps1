param([string]$Editor = $env:UNITY_EDITOR)
$ErrorActionPreference = 'Stop'
$projectDir = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$versionLine = Get-Content -LiteralPath (Join-Path $projectDir 'ProjectSettings\ProjectVersion.txt') |
    Where-Object { $_ -match '^m_EditorVersion: ' } | Select-Object -First 1
$editorVersion = ($versionLine -replace '^m_EditorVersion: ', '').Trim()
if (-not $Editor) {
    foreach ($editorRoot in @($env:ProgramFiles, 'D:\Program Files', 'C:\Program Files')) {
        $candidate = Join-Path $editorRoot "Unity\Hub\Editor\$editorVersion\Editor\Unity.exe"
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { $Editor = $candidate; break }
    }
}
if (-not $Editor -or -not (Test-Path -LiteralPath $Editor -PathType Leaf)) {
    throw "Unity $editorVersion not found. Pass -Editor with the installed Unity.exe path."
}
$validationDir = Join-Path $projectDir 'Validation'
New-Item -ItemType Directory -Path $validationDir -Force | Out-Null
$openEditor = (Get-Process -Name Unity -ErrorAction SilentlyContinue) -and
    (Test-Path -LiteralPath (Join-Path $projectDir 'Temp\UnityLockfile'))
if (-not $openEditor) {
    & (Join-Path $PSScriptRoot 'build_windows.ps1') -Editor $Editor
    exit
}
$request = Join-Path $validationDir 'windows-build-request.json'
$result = Join-Path $validationDir 'windows-build-result.json'
if (Test-Path -LiteralPath $request) { throw 'A Windows build request is already pending.' }
$requestId = [Guid]::NewGuid().ToString('N')
$refresh = Join-Path $validationDir 'UnityRender\refresh.txt'
'refresh' | Set-Content -LiteralPath $refresh -Encoding UTF8
@{ id = $requestId } | ConvertTo-Json -Compress | Set-Content -LiteralPath $request -Encoding UTF8
Write-Host 'Building with the open Unity Editor. Play mode will stop; the Editor stays open.'
$deadline = [DateTime]::UtcNow.AddMinutes(30)
$complete = $null
while ([DateTime]::UtcNow -lt $deadline) {
    if (Test-Path -LiteralPath $result) {
        try { $reply = Get-Content -LiteralPath $result -Raw | ConvertFrom-Json } catch { $reply = $null }
        if ($reply -and $reply.id -eq $requestId) { $complete = $reply; break }
    }
    if (-not (Get-Process -Name Unity -ErrorAction SilentlyContinue)) { throw 'Unity closed before the build completed.' }
    Start-Sleep -Milliseconds 500
}
if (-not $complete) { throw 'Windows build timed out. Check Unity Console for compilation errors.' }
if (-not $complete.success) { throw "Windows build failed: $($complete.message)" }
$playerDir = Join-Path $projectDir 'Builds\Phase02J-Windows'
foreach ($item in @('void-eternity.exe', 'UnityPlayer.dll', 'void-eternity_Data')) {
    if (-not (Test-Path -LiteralPath (Join-Path $playerDir $item))) { throw "Player files are incomplete: $item" }
}
Write-Host "Build finished: $(Join-Path $playerDir 'void-eternity.exe')"
