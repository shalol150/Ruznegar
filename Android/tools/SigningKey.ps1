# Keep the private signing files outside the app checkout and outside shared release artifacts.
[CmdletBinding()]
param([switch]$Initialize)
$ErrorActionPreference='Stop'
$signingDir=Join-Path $env:LOCALAPPDATA 'RuznegarSigning\Android'
$keyFile=Join-Path $signingDir 'ruznegar-release.p12'
$passFile=Join-Path $signingDir 'password.dpapi'
$keyAlias='ruznegar-release'
$keytool=Join-Path $env:JAVA_HOME 'bin\keytool.exe'
if (!(Test-Path -LiteralPath $keytool)){ throw 'Set JAVA_HOME to JDK 17 first.' }
$protection=[System.Security.Cryptography.DataProtectionScope]::CurrentUser
if ($Initialize) {
    if ((Test-Path -LiteralPath $keyFile) -or (Test-Path -LiteralPath $passFile)) { throw 'Signing materials already exist. Refusing to overwrite.' }
    New-Item -ItemType Directory -Path $signingDir -Force | Out-Null
    $bytes=New-Object byte[] 36
    $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
    try {$rng.GetBytes($bytes)} finally {$rng.Dispose()}
    $secret=[Convert]::ToBase64String($bytes)
    $encrypted=[Security.Cryptography.ProtectedData]::Protect([Text.Encoding]::UTF8.GetBytes($secret),$null,$protection)
    $stream=[IO.File]::Open($passFile,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
    try {$stream.Write($encrypted,0,$encrypted.Length)} finally {$stream.Dispose()}
    try {
        $env:RUZ_SIGN_PASSWORD=$secret
        & $keytool -genkeypair -keystore $keyFile -alias $keyAlias -storetype PKCS12 -keyalg RSA -keysize 3072 -sigalg SHA256withRSA -validity 12000 -dname 'CN=Ruznegar Android, O=Ruznegar' -storepass:env RUZ_SIGN_PASSWORD -keypass:env RUZ_SIGN_PASSWORD -noprompt
        if($LASTEXITCODE -ne 0){throw 'Key initialization failed.'}
    } finally { $env:RUZ_SIGN_PASSWORD=$null; $secret=$null; $bytes=$null }
}
if (!(Test-Path -LiteralPath $keyFile) -or !(Test-Path -LiteralPath $passFile)) { throw 'Signing material missing. Restore the original from your private backup.' }
function Read-RuznegarSigningPassword {
    $protected=[IO.File]::ReadAllBytes($passFile)
    return [Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect($protected,$null,$protection))
}
if($Initialize) {
    try {
        $env:RUZ_SIGN_PASSWORD=Read-RuznegarSigningPassword
        & $keytool -list -v -keystore $keyFile -alias $keyAlias -storepass:env RUZ_SIGN_PASSWORD | Select-String 'SHA1:|SHA256:'
        if ($LASTEXITCODE -ne 0){ throw 'Key check failed' }
    } finally { $env:RUZ_SIGN_PASSWORD=$null }
}
