[CmdletBinding()]
param([switch]$CaptureDesktop)
$ErrorActionPreference = 'Continue'
$root = $PSScriptRoot
$evidence = Join-Path $root 'anh'
New-Item -ItemType Directory -Force $evidence | Out-Null
function Log-Step([string]$name,[scriptblock]$action) {
  $file=Join-Path $evidence ($name+'.txt')
  "[$(Get-Date -Format o)] $name" | Set-Content $file
  & $action *>&1 | Tee-Object -FilePath $file -Append
}
Log-Step 'buoc1-rabbitmq-ready' { try { if (Get-Command docker -ErrorAction Stop) { docker ps; Test-NetConnection localhost -Port 5672 } else { 'Docker CLI unavailable; checking port'; Test-NetConnection localhost -Port 5672 } } catch { $_ } }
Log-Step 'buoc2-build' { dotnet build (Join-Path $root 'TaskQueueDemo.slnx'); dotnet build (Join-Path $root 'AsyncQueueSubmissionSystem.slnx') }
Log-Step 'taskqueue-sender-worker' { 'Start TaskProcessor in another terminal, then run MessageSender; verify Ready/Unacked in http://localhost:15672. Run tam-thoi and hong to observe nack policies.' }
Log-Step 'edusubmit-202-ready' { 'Start Grading.Worker and Submission.Api in separate terminals; execute requests.http and inspect accepted response and queue.' }
Log-Step 'edusubmit-worker-cham' { 'Observe grading output and ACK in RabbitMQ Management.' }
Log-Step 'edusubmit-3-worker-bt2' { 'Set WORKER_NAME=W1, W2, W3 in three terminals; submit ten jobs and record actual worker counts in README.' }
Log-Step 'edusubmit-giao-lai-bt3' { 'Stop a manual-ack worker during processing and observe redelivery by another worker.' }
if($CaptureDesktop){
  Add-Type -AssemblyName System.Drawing
  Add-Type -AssemblyName System.Windows.Forms
  $names=@('buoc1-rabbitmq-ready','buoc2-build','taskqueue-sender-worker','edusubmit-202-ready','edusubmit-worker-cham','edusubmit-3-worker-bt2','edusubmit-giao-lai-bt3')
  foreach($n in $names){Read-Host ("Stage desktop for " + $n + ", then press Enter to capture") | Out-Null;$bounds=[System.Windows.Forms.Screen]::PrimaryScreen.Bounds;$bmp=[System.Drawing.Bitmap]::new($bounds.Width,$bounds.Height);$g=[System.Drawing.Graphics]::FromImage($bmp);$g.CopyFromScreen($bounds.Location,[System.Drawing.Point]::Empty,$bounds.Size);$bmp.Save((Join-Path $evidence ($n+'.png')),[System.Drawing.Imaging.ImageFormat]::Png);$g.Dispose();$bmp.Dispose()}
}

