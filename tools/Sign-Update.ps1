# Run with PowerShell 7 on the release machine. Only the detached .sig is public.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Installer)
$ErrorActionPreference='Stop'
$file=Get-Item -LiteralPath $Installer
if($file.Name -cnotmatch '^Ruznegar-(Google-)?Setup-\d+\.\d+\.\d+-x64\.exe$'){throw 'Unexpected installer name'}
$path=Join-Path $env:LOCALAPPDATA 'RuznegarSigning\Windows\updates-v1.dpapi'
$key=[Security.Cryptography.ECDsa]::Create()
try {
    $bytes=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($path),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
    try { $key.ImportPkcs8PrivateKey($bytes,[ref]$null) } finally { [Array]::Clear($bytes,0,$bytes.Length) }
    $source=Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\Ruznegar\Core\GitHubUpdates.cs')
    if(!$source.Contains([Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo()))){throw 'Update key mismatch'}
    $message=[Text.Encoding]::UTF8.GetBytes($file.Name+[char]10+(Get-FileHash -LiteralPath $file.FullName).Hash)
    $signature=$key.SignData($message,[Security.Cryptography.HashAlgorithmName]::SHA256)
    if($signature.Length -ne 64 -or !$key.VerifyData($message,$signature,[Security.Cryptography.HashAlgorithmName]::SHA256)){throw 'Signature verification failed'}
    [IO.File]::WriteAllBytes($file.FullName+'.sig',$signature)
} finally { $key.Dispose() }
