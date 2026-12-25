$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Only run on a disposable GitHub runner' }
$root = Split-Path $PSScriptRoot
$settings = Join-Path $env:LOCALAPPDATA DuoLink
if (Test-Path $settings) { throw 'Requires a clean app data directory' }
$cache = Join-Path $settings updates
New-Item $cache -ItemType Directory -Force | Out-Null
$helper = Join-Path $cache DuoLink.next.exe
$file = Join-Path $settings desktop.json
$old = Join-Path $root baseline/dist/Suppinis-Auto-Accept-Tool.exe
$app = Join-Path $env:RUNNER_TEMP 'Suppinis Upgrade Check.exe'
if ((Get-FileHash $old).Hash -ne 'ee867c3d49dee8ccaff214fcd6e8d5751e50430fcebef84e3dbb285d235d0ba1') {throw 'Unexpected baseline'}
$profile = '{"Language":"DE","Role":"utility","Picks":["Yuumi","",""],"Bans":["Leona","",""],"Hover":true,"Ban":true,"Pick":true,"Accept":true,"Swap":3,"Policy":2,"AcceptFriends":true,"Delay":[0,50,100,150,200]}'
Set-Content $file $profile -Encoding utf8NoBOM
$expected = (Get-FileHash $file).Hash
function Wait-AppWindow([string]$version) {
    for ($i=0; $i -lt 100; $i++) {
        $p = Get-Process -Name 'Suppinis Upgrade Check' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $app -and $_.MainWindowTitle -like "*$version*" } | Select-Object -First 1
        if ($p) {return $p}
        Start-Sleep -Milliseconds 200
    }
    throw "No app window for $version"
}
function Stop-AppWindow($process) {
    if (!$process.CloseMainWindow() -or !$process.WaitForExit(15000)) {throw 'Window did not close'}
}
foreach ($rollback in @($false,$true)) {
    Copy-Item $old $app -Force
    $initial = Start-Process $app -PassThru
    $oldProcess = Wait-AppWindow '1.14.0'
    Start-Sleep -Seconds 1
    $payload = if ($rollback) { "$root/build/FailedStart.exe" } else { "$root/build/Suppinis-Auto-Accept-Tool.exe" }
    Copy-Item $payload $helper -Force
    $ready = [Threading.EventWaitHandle]::new($false,[Threading.EventResetMode]::AutoReset,"DuoLinkReady$($initial.Id)")
    try {
        $installer = Start-Process $helper -ArgumentList '--replace',$initial.Id -PassThru
        if (!$ready.WaitOne(12000)) {throw 'No helper acknowledgement'}
        Stop-AppWindow $oldProcess
        if (!$installer.WaitForExit(30000) -or $installer.ExitCode -ne 0) {throw 'Updater failed'}
    } finally { $ready.Dispose() }
    $target = if ($rollback) { $old } else { $payload }
    $version = [Reflection.AssemblyName]::GetAssemblyName($target).Version.ToString(3)
    $restored = Wait-AppWindow $version
    if ((Get-FileHash $app).Hash -ne (Get-FileHash $target).Hash) {throw 'Wrong executable'}
    if ((Get-FileHash "$cache/DuoLink.previous").Hash -ne (Get-FileHash $old).Hash) {throw 'Wrong backup'}
    if ((Get-FileHash $file).Hash -ne $expected -or (Get-FileHash "$file.before-update").Hash -ne $expected) {throw 'Profile mismatch'}
    if ($rollback -and !(Test-Path "$env:RUNNER_TEMP/SimulatedFailure.flag")) { throw "Failure simulator did not run" }
    Stop-AppWindow $restored
    Write-Output "Verified Windows replacement rollback=$rollback version=$version settings=preserved"
}
