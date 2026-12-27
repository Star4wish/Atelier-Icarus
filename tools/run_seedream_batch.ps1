# ASCII-only resumable Seedream manifest runner. Never writes the API key to disk or logs.
param(
    [string]$ManifestPath = (Join-Path (Split-Path -Parent $PSScriptRoot) 'assets\seedream-manifest.json'),
    [string]$RawDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'assets\seedream-raw\named'),
    [string]$ResultDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'assets\seedream-results'),
    [string]$DownloadDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'assets\seedream-downloads'),
    [string]$SkillDir = (Join-Path $env:USERPROFILE '.agents\skills\byted-ark-seedream-skill'),
    [int]$MaxNew = 0,
    [string[]]$OnlyKeys = @()
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $RawDir,$ResultDir,$DownloadDir | Out-Null
$key = [Environment]::GetEnvironmentVariable('ARK_API_KEY','User')
if (-not $key) { $key = [Environment]::GetEnvironmentVariable('ARK_API_KEY','Machine') }
if (-not $key) { throw 'No user/machine ARK_API_KEY available to batch process.' }
$env:ARK_API_KEY = $key
$env:ARK_SEEDREAM_SAVE_PATH = $DownloadDir
$manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$generator = Join-Path $SkillDir 'scripts\generate.js'
$model = $manifest.model_id
$logPath = Join-Path (Split-Path -Parent $RawDir) 'seedream-batch.log'
$progressPath = Join-Path (Split-Path -Parent $RawDir) 'seedream-batch-status.json'
$started = Get-Date
$processedNew = 0
$okCount = 0
$failCount = 0
$skipped = 0
$failures = @()
$stoppedReason = ''
function Write-BatchLog([string]$line) {
    $stamp = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
    Add-Content -LiteralPath $logPath -Value ("[" + $stamp + "] " + $line) -Encoding UTF8
}
function Save-Status([string]$state) {
    $status = [ordered]@{
        state = $state
        started_local = $started.ToString('o')
        updated_local = (Get-Date).ToString('o')
        model = $model
        total_manifest = @($manifest.items).Count
        processed_new_this_run = $processedNew
        success_this_run = $okCount
        recovered_named = $skipped
        failed_this_run = $failCount
        stopped_reason = $stoppedReason
        failures = @($failures)
        named_available = @(Get-ChildItem -LiteralPath $RawDir -Filter *.png -File -ErrorAction SilentlyContinue).Count
    }
    $tmp = $progressPath + '.tmp'
    $status | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $tmp -Encoding UTF8
    Move-Item -LiteralPath $tmp -Destination $progressPath -Force
}
Write-BatchLog ("START model=" + $model + " total=" + @($manifest.items).Count + " maxNew=" + $MaxNew + " only=" + ($OnlyKeys -join ','))
Save-Status 'running'
try {
    foreach ($item in $manifest.items) {
        $itemKey = [string]$item.key
        if (@($OnlyKeys).Count -gt 0 -and -not ($OnlyKeys -contains $itemKey)) { continue }
        $named = Join-Path $RawDir ($itemKey + '.png')
        $resultPath = Join-Path $ResultDir ($itemKey + '.json')
        if (Test-Path -LiteralPath $named) {
            $skipped++
            if (-not (Test-Path -LiteralPath $resultPath)) {
                [ordered]@{ key = $itemKey; category = $item.category; title_zh = $item.title_zh; title_en = $item.title_en; success = $true; recovered_existing = $true; source_file = $named; model = $model } |
                    ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $resultPath -Encoding UTF8
            }
            continue
        }
        if ($MaxNew -gt 0 -and $processedNew -ge $MaxNew) { $stoppedReason = 'max_new_reached'; break }
        $processedNew++
        $sw = [Diagnostics.Stopwatch]::StartNew()
        $errFile = Join-Path $env:TEMP ('seedream-batch-' + [guid]::NewGuid().ToString('N') + '.err')
        $rawStdout = ''
        $prevEap = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            $rawStdout = & node $generator --offline-models --model $model --prompt ([string]$item.prompt) --size ([string]$manifest.size) --output_format ([string]$manifest.output_format) --watermark false --optimize false 2> $errFile
            $code = $LASTEXITCODE
        } catch {
            $code = -1
            if (-not (Test-Path -LiteralPath $errFile)) { [IO.File]::WriteAllText($errFile, ($_ | Out-String), (New-Object Text.UTF8Encoding($false))) }
        } finally {
            $ErrorActionPreference = $prevEap
        }
        $sw.Stop()
        $errText = ''
        if (Test-Path -LiteralPath $errFile) {
            $errText = Get-Content -LiteralPath $errFile -Raw -Encoding UTF8
            Remove-Item -LiteralPath $errFile -Force -ErrorAction SilentlyContinue
        }
        $safeErr = [string]($errText -replace 'https?://[^\s\)]+','[signed-url-redacted]' -replace 'ark-[A-Za-z0-9._-]+','[key-redacted]')
        $outText = ($rawStdout -join "`n")
        $json = $null
        try { $json = $outText | ConvertFrom-Json } catch { $json = $null }
        $isOk = $code -eq 0 -and $json -and $json.success -eq $true -and $json.delivery_status -eq 'complete' -and @($json.images).Count -ge 1 -and $json.images[0].local_path -and (Test-Path -LiteralPath $json.images[0].local_path)
        if ($isOk) {
            $srcPath = [string]$json.images[0].local_path
            Copy-Item -LiteralPath $srcPath -Destination $named -Force
            $okCount++
            $record = [ordered]@{
                key = $itemKey; category = $item.category; title_zh = $item.title_zh; title_en = $item.title_en
                success = $true; delivery_status = [string]$json.delivery_status
                model = [string]$json.metadata.model; registry_source = [string]$json.metadata.registry.source
                prompt = [string]$item.prompt
                source_file = $srcPath; named_file = $named; elapsed_ms = $sw.ElapsedMilliseconds
                generated_at_local = (Get-Date).ToString('o')
            }
            $record | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $resultPath -Encoding UTF8
            Write-BatchLog ("OK " + $itemKey + " ms=" + $sw.ElapsedMilliseconds + " bytes=" + (Get-Item -LiteralPath $named).Length)
        } else {
            $failCount++
            $errInfo = $safeErr.Trim()
            if ($json -and $json.error) { $errInfo = [string]($json.error | ConvertTo-Json -Compress -Depth 5) }
            if (-not $errInfo) { $errInfo = $safeErr.Trim() }
            if ($errInfo.Length -gt 1500) { $errInfo = $errInfo.Substring(0,1500) }
            $isQuota = $errInfo -imatch 'quota|rate.?limit|too many requests|exceed|limit reached|insufficient quota|\b429\b|quota.*5|limit.*hour|hour.*limit'
            $isFatalAuth = $errInfo -imatch 'unauthori[sz]ed|invalid.*api.?key|authentication failed|\b401\b|\b403\b|permission denied'
            $rec = [ordered]@{
                key = $itemKey; category = $item.category; title_zh = $item.title_zh; title_en = $item.title_en
                success = $false; model = $model; prompt = [string]$item.prompt; exit_code = $code; elapsed_ms = $sw.ElapsedMilliseconds
                error = $errInfo; quota_suspected = [bool]$isQuota; auth_suspected = [bool]$isFatalAuth
                failed_at_local = (Get-Date).ToString('o')
            }
            $rec | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $resultPath -Encoding UTF8
            $failures += @{ key = $itemKey; error = $errInfo }
            Write-BatchLog ("FAIL " + $itemKey + " code=" + $code + " ms=" + $sw.ElapsedMilliseconds + " quota=" + $isQuota + " err=" + ($errInfo -replace '\s+',' '))
            if ($isQuota) { $stoppedReason = 'quota_or_limit_detected'; break }
            if ($isFatalAuth) { $stoppedReason = 'auth_or_permission_error'; break }
        }
        Save-Status 'running'
    }
    if (-not $stoppedReason) { $stoppedReason = 'manifest_exhausted_or_filtered' }
    Save-Status 'completed'
    Write-BatchLog ("DONE state=completed reason=" + $stoppedReason + " ok=" + $okCount + " failed=" + $failCount + " recovered=" + $skipped)
} catch {
    $stoppedReason = 'unexpected_runner_error: ' + $_.Exception.Message
    Save-Status 'crashed'
    Write-BatchLog ("CRASH " + $_.Exception.Message)
    throw
} finally {
    $env:ARK_API_KEY = $null
}
