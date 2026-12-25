param([string]$Compiler, [switch]$GoogleEdition)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (!$Compiler) {
    $Compiler = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (!$Compiler) { throw 'Install Inno Setup 6 or pass the path to ISCC.exe with -Compiler.' }

Push-Location $root
try {
    # Never package a previous release directory or the user's local data directory.
    $stage = Join-Path $root ('.local\installer\' + [guid]::NewGuid().ToString('N'))
    $payload = Join-Path $stage 'payload'
    dotnet run --project Checks -c Release --no-restore
    if ($LASTEXITCODE) { throw 'Planner checks failed.' }
    $build = @('-p:OutputPath=bin/Installer/')
    $assetsPath = 'Ruznegar\obj\project.assets.json'
    $defines = @()
    $prefix = 'Ruznegar'
    if ($GoogleEdition) {
        $build = @('-p:GoogleEdition=true','-p:OutputPath=bin/CloudInstaller/')
        $assetsPath = 'Ruznegar\obj\Cloud\project.assets.json'
        $defines = @('/DCloudEdition=1')
        $prefix = 'Ruznegar-Google'
    }
    dotnet publish Ruznegar -c Release --no-restore -m:1 -nr:false @build -p:DebugType=None -p:DebugSymbols=false -o $payload
    if ($LASTEXITCODE) { throw 'Publishing Ruznegar failed.' }

    foreach ($name in 'Ruznegar.exe','Ruznegar.dll','Ruznegar.pri','App.xbf','MainWindow.xbf',
        'Assets\Vazirmatn-Bold.ttf','Assets\Vazirmatn-OFL.txt','Assets\Ruznegar.ico','Assets\Ruznegar.png','coreclr.dll','Microsoft.UI.Xaml.dll','e_sqlite3.dll') {
        if (!(Test-Path -LiteralPath (Join-Path $payload $name))) { throw "Missing $name" }
    }
    $unexpected = Get-ChildItem -LiteralPath $payload -Recurse -File | Where-Object {
        ($_.Name -notin 'Vazirmatn-Bold.ttf','Vazirmatn-OFL.txt' -and $_.Extension -notin '.dll','.exe','.html','.ico','.json','.mui','.png','.pri','.winmd','.xbf') -or
        ($_.Extension -eq '.png' -and $_.Name -notin 'WindowsAppRuntime.png','Ruznegar.png','NoiseAsset_256x256_PNG.png')
    }
    if ($unexpected) { throw "Review unexpected publish files before distribution: $($unexpected.FullName)" }

    # Include the dependency notices supplied with the restored packages.
    $assets = Get-Content $assetsPath -Raw | ConvertFrom-Json
    $runtime = Get-Content (Join-Path $payload 'Ruznegar.runtimeconfig.json') -Raw | ConvertFrom-Json
    $packages = @($assets.libraries.PSObject.Properties.Name) +
        @("Microsoft.NETCore.App.Runtime.win-x64/$($runtime.runtimeOptions.includedFrameworks[0].version)")
    foreach ($package in $packages) {
        foreach ($cache in $assets.packageFolders.PSObject.Properties.Name) {
            $folder = Join-Path $cache $package
            if (!(Test-Path -LiteralPath $folder)) { continue }
            $notices = Get-ChildItem -LiteralPath $folder -File | Where-Object {
                $_.Name -match '^(LICENSE|NOTICE|Third-?Party-?Notices)\.(txt|md)$'
            }
            if ($notices) {
                $dest = Join-Path $payload ('Notices\' + $package.Replace('/', '-'))
                New-Item -ItemType Directory -Path $dest -Force | Out-Null
                $notices | Copy-Item -Destination $dest
            }
            break
        }
    }
    & $Compiler /Q @defines "/DPayloadDir=$payload" (Join-Path $PSScriptRoot 'Ruznegar.iss')
    if ($LASTEXITCODE) { throw 'Inno Setup compilation failed.' }
    $version = (Get-Item (Join-Path $payload 'Ruznegar.exe')).VersionInfo.FileVersion -replace '\.\d+$',''
    $setup = Join-Path $root "Installer\$prefix-Setup-$version-x64.exe"
    $updateKey = Join-Path $env:LOCALAPPDATA 'RuznegarSigning\Windows\updates-v1.dpapi'
    if (Test-Path -LiteralPath $updateKey) {
        & (Join-Path $PSScriptRoot 'Sign-Update.ps1') -Installer $setup
    } else {
        Write-Warning 'This local build cannot be distributed through in-app updates without the release signing key.'
    }
    Get-FileHash -LiteralPath $setup -Algorithm SHA256
    Write-Host "Installer: $setup"
    Write-Host "Staging directory: $stage"
}
finally {
    Pop-Location
}
