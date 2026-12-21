param([switch]$Preview)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    if (Test-Path -LiteralPath 'google-desktop.json') {
        try { $config = Get-Content -LiteralPath 'google-desktop.json' -Raw | ConvertFrom-Json -ErrorAction Stop }
        catch { throw 'Unable to read the Google desktop client JSON.' }
        if ($config.installed.project_id -ne 'ruznegar-cloud') { throw 'Expected the Ruznegar Cloud project.' }
        if (!$config.installed.client_secret -or $config.installed.client_id -notmatch '^[\w.-]+\.apps\.googleusercontent\.com$' -or
            ($config.PSObject.Properties.Name | Where-Object { $_ -ne 'installed' }) -or
            ($config.installed.PSObject.Properties.Name | Where-Object {
                $_ -notin 'client_id','client_secret','project_id','auth_uri','token_uri','auth_provider_x509_cert_url','redirect_uris'
            })) { throw 'Expected an unmodified Google OAuth Desktop app JSON. Never use a service account file.' }
        Write-Host 'Using the project desktop client.'
    } elseif (!$Preview) {
        throw 'Add google-desktop.json in the project directory before building a distribution.'
    } else { Write-Warning 'Developer preview only. Google sign-in is disabled until configured.' }

    dotnet restore Ruznegar -p:GoogleEdition=true
    if ($LASTEXITCODE) {throw 'Restore failed'}
    dotnet publish Ruznegar -c Release --no-restore -m:1 -nr:false -p:GoogleEdition=true -p:PublishSingleFile=true -o .local/cloud-portable
    if ($LASTEXITCODE) {throw 'Publish failed'}
    Copy-Item -LiteralPath .local/cloud-portable/Ruznegar-Google.exe -Destination .\Ruznegar-Google.exe -Force
    & .\tools\Build-Installer.ps1 -GoogleEdition
} finally { Pop-Location }
