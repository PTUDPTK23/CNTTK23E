param([Parameter(Mandatory=$true)][string]$Case)
$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
$Host.UI.RawUI.WindowTitle = "Bai8 - dtc245200682 - $Case"
$env:PYTHONIOENCODING = 'utf-8'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class ProofWindow {
 [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left,Top,Right,Bottom; }
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("kernel32.dll")] public static extern IntPtr GetConsoleWindow();
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int hgt,bool repaint);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
}
'@
[ProofWindow]::SetProcessDPIAware() | Out-Null
$h = [ProofWindow]::GetConsoleWindow()
[ProofWindow]::ShowWindow($h,3) | Out-Null
[ProofWindow]::SetForegroundWindow($h) | Out-Null
if ($Case -in @('B5','PT2a')) {
    [ProofWindow]::ShowWindow($h,1) | Out-Null
    [ProofWindow]::MoveWindow($h,0,640,1920,400,$true) | Out-Null
}
Set-Location $base
Clear-Host
Write-Host "Bai8 | Dam Van Viet | dtc245200682 | $Case | $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" -ForegroundColor Cyan
Write-Host "PS $base> git rev-parse --short HEAD"
git -c safe.directory=D:/ptudpt/bai8 rev-parse --short HEAD
switch ($Case) {
 'O1' {
   Set-Location "$base/OpsDemo"
   Write-Host "PS $PWD> dotnet build -c Release"
   dotnet build -c Release --disable-build-servers
   Write-Host 'PS> Get-Content OpsDemo.slnx, src/Shared/StudentInfo.cs'
   Get-Content OpsDemo.slnx,src/Shared/StudentInfo.cs
 }
 'O4' {
   Write-Host 'PS> Get-Content evidence/config-priority.json | ConvertFrom-Json'
   $measurements = Get-Content "$base/evidence/config-priority.json" -Raw -Encoding UTF8 | ConvertFrom-Json
   $measurements | ForEach-Object {
       [PSCustomObject]@{Environment=$_.environment;Arguments=($_.arguments -join ' ');RunMode=$_.response.runMode;Student=$_.response.student;Machine=$_.response.machine}
   } | Format-Table -AutoSize
   Write-Host 'Actual measurements from three separate dotnet run processes; raw logs: evidence/config-*.log'
 }
 'O5' {
   python "$base/verify.py" ops-health
 }
 'O7' {
   Set-Location "$base/OpsDemo"
   Write-Host 'PS> Get-Content src/WebApi/Dockerfile'
   Get-Content src/WebApi/Dockerfile
   Write-Host 'PS> docker images --filter reference=*dtc245200682*'
   docker images --filter 'reference=*dtc245200682*' --format 'table {{.Repository}}:{{.Tag}}\t{{.ID}}\t{{.Size}}'
 }
 'O11' {
   Write-Host 'PS> Get-Content evidence/shutdown.log | Select-String "compose stop|compose kill|ExitCode|^0$|^137$|Exited|Tam biet|MiB|PASS"'
   Get-Content "$base/evidence/shutdown.log" | Select-String 'compose stop|compose kill|ExitCode|^0$|^137$|Exited|Tam biet|MiB|PASS' | Select-Object -Unique
 }
 'E3' {
   Set-Location "$base/EduSubmitCompose"
   Write-Host 'PS> Get-ChildItem docker'
   Get-ChildItem docker | Select-Object Name,Length | Format-Table
   Write-Host 'PS> docker images --filter reference=edusubmit-dtc245200682/*'
   docker images --filter 'reference=edusubmit-dtc245200682/*' --format 'table {{.Repository}}:{{.Tag}}\t{{.ID}}\t{{.Size}}'
   Write-Host 'PS> Get-Content .env'
   Get-Content .env
 }
 'B2' {
   Set-Location "$base/OpsDemo"
   Write-Host "PS $PWD> docker compose ps"
   docker compose ps --format 'table {{.Name}}\t{{.Status}}\t{{.Ports}}'
   Write-Host 'GET http://localhost:5000/api/config'
   Invoke-RestMethod http://localhost:5000/api/config | ConvertTo-Json
 }
 'B3' {
   Set-Location "$base/OpsDemo"
   Write-Host 'POST http://localhost:5100/admin/fault {"mode":"fail","count":2}'
   Invoke-RestMethod http://localhost:5100/admin/fault -Method Post -ContentType application/json -Body '{"mode":"fail","count":2}' | ConvertTo-Json -Compress
   Write-Host 'GET http://localhost:5000/api/status'
   $httpResponse = Invoke-WebRequest http://localhost:5000/api/status -UseBasicParsing
   Write-Host "HTTP $($httpResponse.StatusCode)"
   $response = $httpResponse.Content | ConvertFrom-Json
   if ($response.student -ne 'dtc245200682' -or $response.elapsedMs -le 1000) { throw 'B3 response does not meet the evidence requirements' }
   $response | ConvertTo-Json -Depth 5 | Set-Content "$base/evidence/B3-response.json" -Encoding UTF8
   $response | ConvertTo-Json -Depth 5
   Write-Host 'PS> docker compose logs --since 15s webapi (retry lines)'
   $retryLines = @(docker compose logs --since 15s webapi | Select-String 'Thu lai')
   if ($retryLines.Count -lt 2) { throw 'B3 requires two visible retry log lines' }
   $retryLines
 }
 'B4' {
   Set-Location "$base/EduSubmitCompose"
   Write-Host "PS $PWD> docker compose ps"
   docker compose ps --format 'table {{.Name}}\t{{.Status}}\t{{.Ports}}'
 }
 'B5' {
   Set-Location "$base/EduSubmitCompose"
   Write-Host "PS $PWD> docker compose run --rm realtime-client"
   $ErrorActionPreference = 'Continue'
   docker compose run --rm realtime-client 2> "$base/evidence/B5-compose.log"
   $ErrorActionPreference = 'Stop'
 }
 'B6' {
   Set-Location "$base/EduSubmitCompose"
   Write-Host 'requests.http - case 5 - Mong doi: 200 Graded + score, studentId dtc245200682'
   $id = Get-Content "$base/evidence/edu-id.json"
   $url = "http://localhost:5300/api/submissions/$id/notifications"
   Write-Host "GET $url"
   $r = Invoke-WebRequest $url -UseBasicParsing
   Write-Host "HTTP $($r.StatusCode)"
   $r.Content | ConvertFrom-Json | ConvertTo-Json
 }
 'PT1a' { python "$base/verify.py" pt1a }
 'PT1b' { python "$base/verify.py" pt1b }
 'PT2a' {
   python "$base/verify.py" pt2a
   if ($LASTEXITCODE -ne 0) { throw 'PT2a failed' }
   Clear-Host
   Write-Host "Bai8 - dtc245200682 - PT2a - $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" -ForegroundColor Cyan
   Write-Host 'PS> Get-Content evidence/pt2a.log | Select-String "compose|Da nop|Qua thoi gian|Ready=3"'
   Get-Content "$base/evidence/pt2a.log" | Select-String 'compose|Da nop|Qua thoi gian|Ready=3'
 }
 'PT2b' { python "$base/verify.py" pt2b }
 'PT3a' { python "$base/verify.py" pt3a }
 'PT3b' { python "$base/verify.py" pt3b }
 'PT4' {
   python "$base/verify.py" pt4
   if ($LASTEXITCODE -ne 0) { throw 'PT4 failed' }
   Clear-Host
   Write-Host "Bai8 | dtc245200682 | PT4 | $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" -ForegroundColor Cyan
   Write-Host 'PS> Get-Content evidence/pt4.log | Select-String "localhost|Exited|BrokerUnreachable|Connection refused|exited|Restored"'
   Get-Content "$base/evidence/pt4.log" | Select-String 'localhost|Exited|BrokerUnreachable|Connection refused|exited|Restored'
 }
 'B7' { python "$base/verify.py" analytics }
 default { throw "Unknown case $Case" }
}
if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw "Case failed ($LASTEXITCODE)" }
Write-Host "[$Case] Live execution completed at $(Get-Date -Format 'HH:mm:ss')" -ForegroundColor Green
Start-Sleep -Milliseconds 1200
$target = Join-Path $base "anh/$Case.png"
New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
# Foreground activation can fail silently on Windows. Never save another app as proof.
[ProofWindow]::SetWindowPos($h,[IntPtr](-1),0,0,0,0,0x0043) | Out-Null
$proofRect = New-Object ProofWindow+Rect
[ProofWindow]::GetWindowRect($h,[ref]$proofRect) | Out-Null
[ProofWindow]::SetCursorPos($proofRect.Left+100,$proofRect.Top+15) | Out-Null
[ProofWindow]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
[ProofWindow]::mouse_event(4,0,0,0,[UIntPtr]::Zero)
Start-Sleep -Milliseconds 350
if ([ProofWindow]::GetForegroundWindow() -ne $h) {
    [ProofWindow]::SetWindowPos($h,[IntPtr](-2),0,0,0,0,0x0013) | Out-Null
    throw "Wrong foreground window; screenshot $Case cancelled"
}
$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bitmap = New-Object System.Drawing.Bitmap $bounds.Width,$bounds.Height
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.CopyFromScreen($bounds.Location,[System.Drawing.Point]::Empty,$bounds.Size)
$bitmap.Save($target,[System.Drawing.Imaging.ImageFormat]::Png)
$graphics.Dispose(); $bitmap.Dispose()
[ProofWindow]::SetWindowPos($h,[IntPtr](-2),0,0,0,0,0x0013) | Out-Null
@{ case=$Case; windowTitle=$Host.UI.RawUI.WindowTitle; foregroundVerified=$true; capturedAt=(Get-Date).ToString('o') } |
    ConvertTo-Json | Set-Content "$base/evidence/capture-$Case.json" -Encoding UTF8
Write-Host "Saved actual desktop screenshot: $target"
Start-Sleep -Seconds 3
