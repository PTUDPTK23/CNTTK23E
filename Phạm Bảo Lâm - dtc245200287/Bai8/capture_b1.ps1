$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dotnet = (Get-Command dotnet).Source
$backendDll = Join-Path $root 'OpsDemo\src\BackendWorker\bin\Debug\net10.0\BackendWorker.dll'
$webDll = Join-Path $root 'OpsDemo\src\WebApi\bin\Debug\net10.0\WebApi.dll'
$backendOut = Join-Path $root 'anh\B1-backend.log'
$backendErr = Join-Path $root 'anh\B1-backend.err'
$webOut = Join-Path $root 'anh\B1-webapi.log'
$webErr = Join-Path $root 'anh\B1-webapi.err'
$previousBackendUrl = [Environment]::GetEnvironmentVariable('BackendUrl', 'Process')
$backend = $null
$web = $null
try {
    $backend = Start-Process -FilePath $dotnet -ArgumentList @('"' + $backendDll + '"', '--urls=http://127.0.0.1:5101') -WorkingDirectory (Split-Path $backendDll -Parent) -PassThru -WindowStyle Hidden -RedirectStandardOutput $backendOut -RedirectStandardError $backendErr
    $env:BackendUrl = 'http://127.0.0.1:5101'
    $web = Start-Process -FilePath $dotnet -ArgumentList @('"' + $webDll + '"', '--urls=http://127.0.0.1:5002') -WorkingDirectory (Split-Path $webDll -Parent) -PassThru -WindowStyle Hidden -RedirectStandardOutput $webOut -RedirectStandardError $webErr
    $result = $null
    for ($i = 0; $i -lt 30; $i++) {
        try { $result = Invoke-RestMethod 'http://127.0.0.1:5002/api/status'; break }
        catch { Start-Sleep -Milliseconds 500 }
    }
    if ($null -eq $result) { throw 'WebApi did not answer /api/status' }
    $evidence = @(
        '> BackendWorker process',
        "PID=$($backend.Id), URL=http://127.0.0.1:5101",
        (Get-Content -LiteralPath $backendOut | Where-Object { $_ -match 'dtc245200287|Now listening|Request finished' }),
        '> WebApi process',
        "PID=$($web.Id), URL=http://127.0.0.1:5002",
        (Get-Content -LiteralPath $webOut | Where-Object { $_ -match 'dtc245200287|Now listening|Request finished' }),
        '> GET http://127.0.0.1:5002/api/status',
        ($result | ConvertTo-Json -Depth 10)
    )
    $evidence | Set-Content -LiteralPath (Join-Path $root 'anh\B1.txt') -Encoding utf8
    python (Join-Path $root 'capture_text_file.py') (Join-Path $root 'anh\B1.txt') (Join-Path $root 'anh\B1.png') 900
}
finally {
    if ($web) { Stop-Process -Id $web.Id -ErrorAction SilentlyContinue }
    if ($backend) { Stop-Process -Id $backend.Id -ErrorAction SilentlyContinue }
    [Environment]::SetEnvironmentVariable('BackendUrl', $previousBackendUrl, 'Process')
}
