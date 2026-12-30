param([switch]$SkipCompose)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$passed = 0
function Assert($condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:passed++
    Write-Host "PASS: $message" -ForegroundColor Green
}
function HttpStatus([string]$url, [string]$method = 'Get', [string]$body = '') {
    try {
        $arguments = @{ Uri = $url; Method = $method; UseBasicParsing = $true }
        if ($body) { $arguments.Body = $body; $arguments.ContentType = 'application/json' }
        return (Invoke-WebRequest @arguments).StatusCode
    }
    catch [System.Net.WebException] {
        if ($_.Exception.Response) { return [int]$_.Exception.Response.StatusCode }
        throw
    }
}
if (-not $SkipCompose) {
    docker compose -f "$root\OpsDemo\compose.yaml" up -d --build | Out-Host
    docker compose -f "$root\EventDrivenNotificationSystem\compose.yaml" up -d --build | Out-Host
}
$web = 'http://localhost:5000'
$be = 'http://localhost:5100'
$submission = 'http://localhost:5200'
$notification = 'http://localhost:5300'
Assert ((HttpStatus "$web/health") -eq 200) 'Ops liveness 200'
Assert ((HttpStatus "$web/health/ready") -eq 200) 'Ops readiness 200'
$cfg = Invoke-RestMethod "$web/api/config"
Assert ($cfg.student -eq 'dtc245200016') 'Runtime MSSV'
Assert ($cfg.backendUrl -eq 'http://backendworker:8080') 'Compose DNS configuration'
Invoke-RestMethod "$be/admin/fault" -Method Delete | Out-Null
$key = 'smoke-dtc245200016-' + [guid]::NewGuid().ToString('N')
$a = Invoke-RestMethod "$web/api/jobs" -Method Post -Headers @{'Idempotency-Key'=$key} -Body '{"title":"smoke idempotency"}' -ContentType 'application/json'
$b = Invoke-RestMethod "$web/api/jobs" -Method Post -Headers @{'Idempotency-Key'=$key} -Body '{"title":"smoke idempotency"}' -ContentType 'application/json'
Assert (($a.backend.replay -eq $false) -and ($b.backend.replay -eq $true)) 'Idempotency replay'
Invoke-RestMethod "$be/admin/fault" -Method Post -Body '{"mode":"fail","count":2}' -ContentType 'application/json' | Out-Null
$retry = Invoke-RestMethod "$web/api/status"
Assert (($retry.student -eq 'dtc245200016') -and ($retry.elapsedMs -gt 1000)) 'Retry after two 503 responses'
Invoke-RestMethod "$be/admin/fault" -Method Post -Body '{"mode":"lose-reply","count":1}' -ContentType 'application/json' | Out-Null
$withoutTitle = 'smoke no key ' + [guid]::NewGuid().ToString('N')
$without = Invoke-RestMethod "$web/api/jobs" -Method Post -Body (@{title=$withoutTitle} | ConvertTo-Json -Compress) -ContentType 'application/json'
Invoke-RestMethod "$be/admin/fault" -Method Post -Body '{"mode":"lose-reply","count":1}' -ContentType 'application/json' | Out-Null
$withTitle = 'smoke with key ' + [guid]::NewGuid().ToString('N')
$with = Invoke-RestMethod "$web/api/jobs" -Method Post -Headers @{'Idempotency-Key'=("$key-pt1")} -Body (@{title=$withTitle} | ConvertTo-Json -Compress) -ContentType 'application/json'
$tasks = Invoke-RestMethod "$be/api/tasks"
Assert ((@($tasks.tasks | Where-Object title -eq $withoutTitle)).Count -eq 2) 'PT1 no key creates two tasks'
Assert ((@($tasks.tasks | Where-Object title -eq $withTitle)).Count -eq 1) 'PT1 with key creates one task'
Assert ($with.backend.replay -eq $true) 'PT1 replay response'
Assert ((HttpStatus "$web/api/jobs" 'Post' '{"title":') -eq 400) 'Ops invalid JSON 400'
Assert ((HttpStatus "$web/api/jobs" 'Post' '{"title":"normal create"}') -eq 201) 'Ops normal job 201'
Assert ((HttpStatus "$submission/health") -eq 200) 'Edu Submission health'
Assert ((HttpStatus "$notification/health") -eq 200) 'Edu Notification health'
Assert ((HttpStatus "$notification/") -eq 200) 'Edu Notification root 200'
Assert ((HttpStatus "$submission/api/submissions/99999") -eq 404) 'Edu unknown submission 404'
Assert ((HttpStatus "$submission/api/submissions" 'Post' '{"assignmentId":1,"studentId":') -eq 400) 'Edu invalid JSON 400'
$payload = '{"assignmentId":5,"studentId":"dtc245200016","answerText":"This regression answer is long enough to receive score eight."}'
$accepted = HttpStatus "$submission/api/submissions" 'Post' $payload
Assert ($accepted -eq 202) 'Edu submission 202'
$sub = Invoke-RestMethod "$submission/api/submissions" -Method Post -Body $payload -ContentType 'application/json'
Assert ($sub.status -eq 'Processing') 'Edu submission Processing'
$stored = Invoke-RestMethod "$submission/api/submissions/$($sub.submissionId)"
Assert ($stored.status -eq 'Processing') 'Edu submission GET remains Processing'
$graded = $null
for ($i = 0; $i -lt 15 -and $null -eq $graded; $i++) {
    Start-Sleep 2
    try { $graded = Invoke-RestMethod "$notification/api/submissions/$($sub.submissionId)/notifications" }
    catch { }
}
Assert (($null -ne $graded) -and ($graded.status -eq 'Graded') -and ($graded.studentId -eq 'dtc245200016')) 'Edu result Graded with MSSV'
Write-Host "$passed checks passed." -ForegroundColor Cyan
