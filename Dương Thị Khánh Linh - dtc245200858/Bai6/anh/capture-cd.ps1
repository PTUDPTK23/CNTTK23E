[CmdletBinding()]
param(
  [Parameter(Mandatory=$true)]
  [ValidateSet('CD1','CD2')]
  [string]$Name
)
$ErrorActionPreference = 'Stop'
$evidence = $PSScriptRoot
Set-Location (Split-Path $evidence -Parent)
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
if ($Name -eq 'CD1') {
  Write-Host 'Sap xep de thay terminal Submission.Api, Grading.Worker va cac worker can minh chung.' -ForegroundColor Cyan
} else {
  Write-Host 'Mo http://localhost:15672/#/queues, dang nhap guest/guest va hien Ready/Unacked.' -ForegroundColor Cyan
}
Read-Host 'Chuyen den desktop can chup (co the dung Win+Shift+S), sau do nhan Enter de luu screenshot' | Out-Null
$bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bitmap = [System.Drawing.Bitmap]::new($bounds.Width, $bounds.Height)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
try {
  $graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
  $path = Join-Path $evidence ($Name + '.png')
  $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
  Write-Host "Da luu $path" -ForegroundColor Green
} finally {
  $graphics.Dispose()
  $bitmap.Dispose()
}
