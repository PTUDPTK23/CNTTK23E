param([ValidateSet('WebApi','BackendWorker')][string]$Service)
$ErrorActionPreference = 'Stop'
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class NativeProofWindow {
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("kernel32.dll")] public static extern IntPtr GetConsoleWindow();
 [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int ht,bool r);
}
'@
[NativeProofWindow]::SetProcessDPIAware() | Out-Null
$Host.UI.RawUI.WindowTitle = "Bai8 - dtc245200682 - dotnet run $Service"
$x = if ($Service -eq 'BackendWorker') { 0 } else { 960 }
[NativeProofWindow]::MoveWindow([NativeProofWindow]::GetConsoleWindow(),$x,0,960,620,$true) | Out-Null
Set-Location "$PSScriptRoot/OpsDemo"
Write-Host "PS $PWD> dotnet run --no-build --project src/$Service" -ForegroundColor Cyan
dotnet run --no-build --project "src/$Service" 2>&1 | Tee-Object "$PSScriptRoot/evidence/native-$Service.log"
