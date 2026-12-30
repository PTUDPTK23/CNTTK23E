param(
    [ValidateSet("Client", "Server", "Worker", "All")]
    [string] $Project = "All"
)

$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    if ($Project -eq "All") {
        $target = "Test02Starter.slnx"
    }
    else {
        $target = "$Project/$Project.csproj"
    }

    Write-Host "Restoring $target..."
    dotnet restore $target
    if ($LASTEXITCODE -ne 0) {
        throw "Restore failed for $target (exit code $LASTEXITCODE)."
    }

    Write-Host "Building $target..."
    dotnet build $target --no-restore
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed for $target (exit code $LASTEXITCODE)."
    }
}
finally {
    Pop-Location
}
