$ErrorActionPreference = "Stop"

Push-Location $PSScriptRoot
try {
    dotnet publish `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o "$PSScriptRoot\dist"

    $iscc = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1

    if ($iscc) {
        $parts = (Get-Item "$PSScriptRoot\dist\LayoutGuard.exe").VersionInfo.FileVersion.Split('.')
        $version = ($parts[0..2] -join '.')
        & $iscc "/DMyAppVersion=$version" "$PSScriptRoot\installer\LayoutGuard.iss"
        if ($LASTEXITCODE -ne 0) { throw "Installer build failed." }
        Write-Host "Done: $PSScriptRoot\dist\LayoutGuard-Setup.exe" -ForegroundColor Green
    }

    Write-Host ""
    Write-Host "Done: $PSScriptRoot\dist\LayoutGuard.exe" -ForegroundColor Green
}
finally {
    Pop-Location
}
