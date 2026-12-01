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

    Write-Host ""
    Write-Host "Done: $PSScriptRoot\dist\LayoutGuard.exe" -ForegroundColor Green
}
finally {
    Pop-Location
}
