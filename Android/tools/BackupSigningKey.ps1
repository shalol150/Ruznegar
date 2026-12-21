# Run from a private terminal. Choose an offline path and enter your own backup password at the prompts.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\SigningKey.ps1"
$target=[IO.Path]::GetFullPath($Destination)
if ([IO.Path]::GetExtension($target) -ne '.p12'){ throw 'Choose a new file ending in .p12' }
if (Test-Path -LiteralPath $target){throw 'Destination exists. Refusing to overwrite.'}
if ($target.StartsWith((Resolve-Path "$PSScriptRoot\..\..").Path+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Choose private backup storage outside the application workspace.'}
try {
    $env:RUZ_SIGN_PASSWORD=Read-RuznegarSigningPassword
    & $keytool -importkeystore -srckeystore $keyFile -srcstoretype PKCS12 -srcalias $keyAlias -srcstorepass:env RUZ_SIGN_PASSWORD -destkeystore $target -deststoretype PKCS12
    if($LASTEXITCODE -ne 0){throw 'Backup failed'}
}finally{ $env:RUZ_SIGN_PASSWORD=$null }
Write-Output 'Re-enter your backup password to verify the certificate.'
& $keytool -list -keystore $target -storetype PKCS12 -alias $keyAlias
if($LASTEXITCODE -ne 0){throw 'Backup verification failed'}
