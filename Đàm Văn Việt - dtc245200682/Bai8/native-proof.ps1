$ErrorActionPreference = 'Stop'
$base = $PSScriptRoot
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class NativeCapture {
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("kernel32.dll")] public static extern IntPtr GetConsoleWindow();
 [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int ht,bool r);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
}
'@
[NativeCapture]::SetProcessDPIAware() | Out-Null
$Host.UI.RawUI.WindowTitle = 'Bai8 - dtc245200682 - B1 - native HTTP result'
$nativeProcesses = @()
try {
 foreach ($serviceName in @('BackendWorker','WebApi')) {
   $nativeProcesses += Start-Process conhost.exe -ArgumentList "powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File $base\native-service.ps1 $serviceName" -WindowStyle Normal -PassThru
 }
 $ready = $false
 for ($n=0; $n -lt 30; $n++) {
   try { $null=Invoke-RestMethod http://localhost:5000/health/ready; $ready=$true; break } catch { Start-Sleep -Seconds 1 }
 }
 if (-not $ready) { throw 'Native services did not become ready' }
 $h = [NativeCapture]::GetConsoleWindow()
 [NativeCapture]::MoveWindow($h,0,620,1920,420,$true) | Out-Null
 [NativeCapture]::SetForegroundWindow($h) | Out-Null
 Clear-Host
 Write-Host "Bai8 | Dam Van Viet | dtc245200682 | B1 | $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" -ForegroundColor Cyan
 Write-Host 'GET http://localhost:5000/api/status'
 $r=Invoke-WebRequest http://localhost:5000/api/status -UseBasicParsing
 Write-Host "HTTP $($r.StatusCode)"
 $r.Content | Set-Content "$base/evidence/native-status.json" -Encoding UTF8
 $r.Content | ConvertFrom-Json | ConvertTo-Json -Depth 5
 Start-Sleep -Seconds 1
 $bounds=[System.Windows.Forms.Screen]::PrimaryScreen.Bounds
 $bitmap=New-Object System.Drawing.Bitmap $bounds.Width,$bounds.Height
 $g=[System.Drawing.Graphics]::FromImage($bitmap)
 $g.CopyFromScreen($bounds.Location,[System.Drawing.Point]::Empty,$bounds.Size)
 $bitmap.Save("$base/anh/B1.png",[System.Drawing.Imaging.ImageFormat]::Png)
 $g.Dispose();$bitmap.Dispose()
 Start-Sleep -Seconds 2
} finally {
 foreach ($p in $nativeProcesses) {
   taskkill /PID $p.Id /T /F 2>$null | Out-Null
 }
}
