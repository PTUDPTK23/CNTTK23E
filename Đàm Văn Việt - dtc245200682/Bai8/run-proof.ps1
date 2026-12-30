param([Parameter(Mandatory=$true)][string[]]$Cases)
foreach ($proofCase in $Cases) {
    $proofStart = Get-Date
    $proofArgs = "powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File $PSScriptRoot\capture.ps1 $proofCase"
    $proofProcess = Start-Process -FilePath conhost.exe -ArgumentList $proofArgs -WindowStyle Normal -PassThru
    $proofProcess.WaitForExit()
    if (-not (Test-Path "$PSScriptRoot/anh/$proofCase.png")) { throw "Missing screenshot $proofCase" }
    if ((Get-Item "$PSScriptRoot/anh/$proofCase.png").LastWriteTime -lt $proofStart) { throw "Screenshot was not refreshed: $proofCase" }
}
