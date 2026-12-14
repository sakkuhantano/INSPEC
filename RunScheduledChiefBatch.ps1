param(
    [Parameter(Mandatory=$true)][string]$Url,
    [Parameter(Mandatory=$true)][string]$SecretFile,
    [string]$LogDirectory = ''
)

# Store scheduler logs outside the application deployment folder.
# The legacy Logs folder beside this script is retained as a migration source.
$scriptPath = $MyInvocation.MyCommand.Path
if ([string]::IsNullOrWhiteSpace($scriptPath)) {
    if ([string]::IsNullOrWhiteSpace($LogDirectory)) {
        throw 'Unable to determine the scheduler script path. Specify -LogDirectory explicitly.'
    }
    $scriptDirectory = $null
}
else {
    $scriptDirectory = Split-Path -Parent $scriptPath
}

$legacyLogDirectory = $null
if (-not [string]::IsNullOrWhiteSpace($scriptDirectory)) {
    $legacyLogDirectory = Join-Path $scriptDirectory 'Logs'
}

if ([string]::IsNullOrWhiteSpace($LogDirectory)) {
    $LogDirectory = 'D:\Web\ToolsLib\InspecSchedulerLogs'
}

$ErrorActionPreference = 'Stop'
$exitCode = 0
$logFile = $null

function Write-SchedulerLog {
    param([string]$Level, [string]$Message)

    $line = '{0} [{1}] {2}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss.fff'), $Level, $Message
    Write-Output $line
    if ($script:logFile) {
        Add-Content -LiteralPath $script:logFile -Value $line -Encoding UTF8
    }
}

try {
    if (-not (Test-Path -LiteralPath $LogDirectory)) {
        New-Item -ItemType Directory -Path $LogDirectory -Force | Out-Null
    }

    # Move legacy daily logs from INSPEC\Logs into the new monthly log root.
    # Existing destination files are never overwritten.
    if (-not [string]::IsNullOrWhiteSpace($legacyLogDirectory) -and
        (Test-Path -LiteralPath $legacyLogDirectory) -and
        ([System.IO.Path]::GetFullPath($legacyLogDirectory).TrimEnd('\') -ne [System.IO.Path]::GetFullPath($LogDirectory).TrimEnd('\'))) {

        $legacyLogs = Get-ChildItem -LiteralPath $legacyLogDirectory -File -Filter 'Scheduler-????????.log' -ErrorAction SilentlyContinue
        foreach ($legacyLog in $legacyLogs) {
            if ($legacyLog.Name -match '^Scheduler-(\d{4})(\d{2})\d{2}\.log$') {
                $legacyMonth = $Matches[1] + $Matches[2]
                $legacyFolder = Join-Path $LogDirectory $legacyMonth
                if (-not (Test-Path -LiteralPath $legacyFolder)) {
                    New-Item -ItemType Directory -Path $legacyFolder -Force | Out-Null
                }
                $legacyDestination = Join-Path $legacyFolder $legacyLog.Name
                if (-not (Test-Path -LiteralPath $legacyDestination)) {
                    Move-Item -LiteralPath $legacyLog.FullName -Destination $legacyDestination
                }
            }
        }
    }

    $monthFolder = Join-Path $LogDirectory (Get-Date -Format 'yyyyMM')
    if (-not (Test-Path -LiteralPath $monthFolder)) {
        New-Item -ItemType Directory -Path $monthFolder -Force | Out-Null
    }
    $logFile = Join-Path $monthFolder ('Scheduler-{0}.log' -f (Get-Date -Format 'yyyyMMdd'))
    Write-SchedulerLog 'INFO' '============================================================'
    Write-SchedulerLog 'INFO' 'INSPEC Scheduled Chief Batch started.'
    Write-SchedulerLog 'INFO' ('Computer: {0}; Windows account: {1}' -f $env:COMPUTERNAME, [Security.Principal.WindowsIdentity]::GetCurrent().Name)
    Write-SchedulerLog 'INFO' ('Endpoint: {0}' -f $Url)
    Write-SchedulerLog 'INFO' ('Secret file: {0}' -f $SecretFile)

    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    if (-not (Test-Path -LiteralPath $SecretFile)) {
        throw "Encrypted scheduler secret file not found: $SecretFile"
    }

    $encryptedSecret = [System.IO.File]::ReadAllText($SecretFile).Trim()
    $secureSecret = ConvertTo-SecureString -String $encryptedSecret
    $secretPtr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureSecret)
    try { $secret = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($secretPtr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($secretPtr) }

    if ([string]::IsNullOrWhiteSpace($secret) -or $secret.Length -lt 32) {
        throw 'Decrypted HMAC secret is invalid.'
    }

    $uri = [Uri]$Url
    if ($uri.Scheme -ne 'https' -or $uri.Query -ne '?task=scheduledChiefBatch') {
        throw 'URL must be HTTPS and end with ?task=scheduledChiefBatch.'
    }

    $epoch = [DateTime]::SpecifyKind([DateTime]'1970-01-01T00:00:00', [DateTimeKind]::Utc)
    $timestampValue = [long][Math]::Floor(([DateTime]::UtcNow - $epoch).TotalSeconds)
    $timestamp = $timestampValue.ToString([Globalization.CultureInfo]::InvariantCulture)
    $nonce = [Guid]::NewGuid().ToString('N')
    $lf = [string][char]10
    $canonical = 'POST' + $lf + $uri.AbsolutePath + '?task=scheduledChiefBatch' + $lf + $timestamp + $lf + $nonce
    $keyBytes = [Text.Encoding]::UTF8.GetBytes($secret)
    $hmac = New-Object System.Security.Cryptography.HMACSHA256
    try {
        $hmac.Key = $keyBytes
        $hash = $hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes($canonical))
        $signature = ([BitConverter]::ToString($hash)).Replace('-', '').ToLowerInvariant()
    }
    finally { $hmac.Dispose() }

    $headers = @{
        'X-INSPEC-Timestamp' = $timestamp
        'X-INSPEC-Nonce' = $nonce
        'X-INSPEC-Signature' = $signature
    }

    Write-SchedulerLog 'INFO' 'Sending authenticated HTTPS POST to INSPEC.'
    $response = Invoke-WebRequest -Uri $Url -Method Post -Headers $headers -Body '{}' -ContentType 'application/json' -UseBasicParsing -TimeoutSec 21600
    Write-SchedulerLog 'INFO' ('HTTP status: {0}' -f [int]$response.StatusCode)

    $responseText = [string]$response.Content
    if (-not [string]::IsNullOrWhiteSpace($responseText)) {
        Write-SchedulerLog 'INFO' ('INSPEC response: {0}' -f $responseText)
    }

    $result = $responseText | ConvertFrom-Json
    if (-not $result.success) {
        throw "INSPEC rejected the scheduled batch: $($result.message)"
    }

    if ($result.result) {
        $summary = $result.result | Format-List | Out-String
        foreach ($line in ($summary -split "`r?`n")) {
            if (-not [string]::IsNullOrWhiteSpace($line)) {
                Write-SchedulerLog 'INFO' $line.Trim()
            }
        }
    }

    if ($result.result.status -eq 'PARTIAL') {
        Write-SchedulerLog 'WARN' 'Scheduler completed with PARTIAL status. Review INSPEC_SchedulerRunLog and INSPEC_SchedulerSectionLog.'
        $exitCode = 1
    }
    else {
        Write-SchedulerLog 'SUCCESS' 'Scheduler completed successfully.'
    }
}
catch {
    $exitCode = 1
    Write-SchedulerLog 'ERROR' $_.Exception.ToString()

    try {
        $webResponse = $_.Exception.Response
        if ($webResponse) {
            Write-SchedulerLog 'ERROR' ('HTTP status: {0}' -f [int]$webResponse.StatusCode)
            $stream = $webResponse.GetResponseStream()
            if ($stream) {
                $reader = New-Object System.IO.StreamReader($stream)
                try {
                    $errorBody = $reader.ReadToEnd()
                    if (-not [string]::IsNullOrWhiteSpace($errorBody)) {
                        Write-SchedulerLog 'ERROR' ('HTTP error response: {0}' -f $errorBody)
                    }
                }
                finally {
                    $reader.Dispose()
                }
            }
        }
    }
    catch {
        Write-SchedulerLog 'WARN' ('Could not read HTTP error response: {0}' -f $_.Exception.Message)
    }
}
finally {
    $secret = $null
    $secureSecret = $null
    $keyBytes = $null
    $signature = $null
    if ($logFile) {
        Write-SchedulerLog 'INFO' ('Execution finished. ExitCode={0}' -f $exitCode)
        Write-SchedulerLog 'INFO' '============================================================'
    }
}

exit $exitCode
) {
                $legacyMonth = $Matches[1] + $Matches[2]
                $legacyFolder = Join-Path $LogDirectory $legacyMonth
                if (-not (Test-Path -LiteralPath $legacyFolder)) {
                    New-Item -ItemType Directory -Path $legacyFolder -Force | Out-Null
                }
                $legacyDestination = Join-Path $legacyFolder $legacyLog.Name
                if (-not (Test-Path -LiteralPath $legacyDestination)) {
                    Move-Item -LiteralPath $legacyLog.FullName -Destination $legacyDestination
                }
            }
        }
    }

    $monthFolder = Join-Path $LogDirectory (Get-Date -Format 'yyyyMM')
    if (-not (Test-Path -LiteralPath $monthFolder)) {
        New-Item -ItemType Directory -Path $monthFolder -Force | Out-Null
    }
    $logFile = Join-Path $monthFolder ('Scheduler-{0}.log' -f (Get-Date -Format 'yyyyMMdd'))
    Write-SchedulerLog 'INFO' '============================================================'
    Write-SchedulerLog 'INFO' 'INSPEC Scheduled Chief Batch started.'
    Write-SchedulerLog 'INFO' ('Computer: {0}; Windows account: {1}' -f $env:COMPUTERNAME, [Security.Principal.WindowsIdentity]::GetCurrent().Name)
    Write-SchedulerLog 'INFO' ('Endpoint: {0}' -f $Url)
    Write-SchedulerLog 'INFO' ('Secret file: {0}' -f $SecretFile)

    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    if (-not (Test-Path -LiteralPath $SecretFile)) {
        throw "Encrypted scheduler secret file not found: $SecretFile"
    }

    $encryptedSecret = [System.IO.File]::ReadAllText($SecretFile).Trim()
    $secureSecret = ConvertTo-SecureString -String $encryptedSecret
    $secretPtr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureSecret)
    try { $secret = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($secretPtr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($secretPtr) }

    if ([string]::IsNullOrWhiteSpace($secret) -or $secret.Length -lt 32) {
        throw 'Decrypted HMAC secret is invalid.'
    }

    $uri = [Uri]$Url
    if ($uri.Scheme -ne 'https' -or $uri.Query -ne '?task=scheduledChiefBatch') {
        throw 'URL must be HTTPS and end with ?task=scheduledChiefBatch.'
    }

    $epoch = [DateTime]::SpecifyKind([DateTime]'1970-01-01T00:00:00', [DateTimeKind]::Utc)
    $timestampValue = [long][Math]::Floor(([DateTime]::UtcNow - $epoch).TotalSeconds)
    $timestamp = $timestampValue.ToString([Globalization.CultureInfo]::InvariantCulture)
    $nonce = [Guid]::NewGuid().ToString('N')
    $lf = [string][char]10
    $canonical = 'POST' + $lf + $uri.AbsolutePath + '?task=scheduledChiefBatch' + $lf + $timestamp + $lf + $nonce
    $keyBytes = [Text.Encoding]::UTF8.GetBytes($secret)
    $hmac = New-Object System.Security.Cryptography.HMACSHA256
    try {
        $hmac.Key = $keyBytes
        $hash = $hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes($canonical))
        $signature = ([BitConverter]::ToString($hash)).Replace('-', '').ToLowerInvariant()
    }
    finally { $hmac.Dispose() }

    $headers = @{
        'X-INSPEC-Timestamp' = $timestamp
        'X-INSPEC-Nonce' = $nonce
        'X-INSPEC-Signature' = $signature
    }

    Write-SchedulerLog 'INFO' 'Sending authenticated HTTPS POST to INSPEC.'
    $response = Invoke-WebRequest -Uri $Url -Method Post -Headers $headers -Body '{}' -ContentType 'application/json' -UseBasicParsing -TimeoutSec 21600
    Write-SchedulerLog 'INFO' ('HTTP status: {0}' -f [int]$response.StatusCode)

    $responseText = [string]$response.Content
    if (-not [string]::IsNullOrWhiteSpace($responseText)) {
        Write-SchedulerLog 'INFO' ('INSPEC response: {0}' -f $responseText)
    }

    $result = $responseText | ConvertFrom-Json
    if (-not $result.success) {
        throw "INSPEC rejected the scheduled batch: $($result.message)"
    }

    if ($result.result) {
        $summary = $result.result | Format-List | Out-String
        foreach ($line in ($summary -split "`r?`n")) {
            if (-not [string]::IsNullOrWhiteSpace($line)) {
                Write-SchedulerLog 'INFO' $line.Trim()
            }
        }
    }

    if ($result.result.status -eq 'PARTIAL') {
        Write-SchedulerLog 'WARN' 'Scheduler completed with PARTIAL status. Review INSPEC_SchedulerRunLog and INSPEC_SchedulerSectionLog.'
        $exitCode = 1
    }
    else {
        Write-SchedulerLog 'SUCCESS' 'Scheduler completed successfully.'
    }
}
catch {
    $exitCode = 1
    Write-SchedulerLog 'ERROR' $_.Exception.ToString()

    try {
        $webResponse = $_.Exception.Response
        if ($webResponse) {
            Write-SchedulerLog 'ERROR' ('HTTP status: {0}' -f [int]$webResponse.StatusCode)
            $stream = $webResponse.GetResponseStream()
            if ($stream) {
                $reader = New-Object System.IO.StreamReader($stream)
                try {
                    $errorBody = $reader.ReadToEnd()
                    if (-not [string]::IsNullOrWhiteSpace($errorBody)) {
                        Write-SchedulerLog 'ERROR' ('HTTP error response: {0}' -f $errorBody)
                    }
                }
                finally {
                    $reader.Dispose()
                }
            }
        }
    }
    catch {
        Write-SchedulerLog 'WARN' ('Could not read HTTP error response: {0}' -f $_.Exception.Message)
    }
}
finally {
    $secret = $null
    $secureSecret = $null
    $keyBytes = $null
    $signature = $null
    if ($logFile) {
        Write-SchedulerLog 'INFO' ('Execution finished. ExitCode={0}' -f $exitCode)
        Write-SchedulerLog 'INFO' '============================================================'
    }
}

exit $exitCode
