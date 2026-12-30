$ErrorActionPreference = 'Stop'
& code --reuse-window --goto "$PSScriptRoot/EduSubmitCompose/requests.http:23:1"
Start-Sleep -Seconds 3
Add-Type @'
using System;
using System.Runtime.InteropServices;
public class RestProofWindow {
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int c);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h,bool altTab);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] public static extern void mouse_event(uint f,uint x,uint y,uint data,UIntPtr extra);
}
'@
$editor=Get-Process Code | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
[RestProofWindow]::ShowWindow($editor.MainWindowHandle,3) | Out-Null
[RestProofWindow]::SetForegroundWindow($editor.MainWindowHandle) | Out-Null
Start-Sleep -Seconds 1
$keys=New-Object -ComObject WScript.Shell
$null=$keys.AppActivate($editor.Id)
[RestProofWindow]::SwitchToThisWindow($editor.MainWindowHandle,$true)
[RestProofWindow]::SetWindowPos($editor.MainWindowHandle,[IntPtr](-1),0,0,1920,1040,0x0040) | Out-Null
[RestProofWindow]::SetCursorPos(900,16) | Out-Null
[RestProofWindow]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
[RestProofWindow]::mouse_event(4,0,0,0,[UIntPtr]::Zero)
Start-Sleep -Seconds 1
[RestProofWindow]::SetWindowPos($editor.MainWindowHandle,[IntPtr](-2),0,0,0,0,0x0013) | Out-Null
if ([RestProofWindow]::GetForegroundWindow() -ne $editor.MainWindowHandle) { throw 'VS Code is not foreground; screenshot cancelled' }
$keys.SendKeys('{F1}')
Start-Sleep -Milliseconds 500
$keys.SendKeys('REST Client: Send Request')
Start-Sleep -Milliseconds 500
$keys.SendKeys('{ENTER}')
Start-Sleep -Seconds 4
& "$PSScriptRoot/screen.ps1" B6
