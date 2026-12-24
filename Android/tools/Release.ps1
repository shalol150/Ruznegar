[CmdletBinding()]
param([switch]$Offline)
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try{
    $sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{$env:ANDROID_SDK_ROOT}
    $bt=Join-Path $sdk 'build-tools\36.0.0'
    $gradleArgs=@('--console=plain','--quiet')
    if($Offline){ $gradleArgs+='--offline' }
    & .\gradlew.bat @gradleArgs bundleRelease
    if ($LASTEXITCODE -ne 0){throw 'Play bundle build failed.'}
    & .\gradlew.bat @gradleArgs '-PgithubApk=true' testDebugUnitTest lintRelease assembleRelease
    if ($LASTEXITCODE -ne 0){throw 'GitHub APK build failed.'}
    $unsigned='app\build\outputs\apk\release\app-release-unsigned.apk'
    $bundle='app\build\outputs\bundle\release\app-release.aab'
    $metadata=Get-Content 'app\build\outputs\apk\release\output-metadata.json' -Raw | ConvertFrom-Json
    if($metadata.applicationId -ne 'com.ruznegar.planner'){throw 'Unexpected app ID'}
    $version=$metadata.elements[0].versionName
    $dir=Join-Path (Split-Path -Parent $PWD.Path) "Android-Release\$version"
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    $apk=Join-Path $dir "Ruznegar-$version.apk"
    $aab=Join-Path $dir "Ruznegar-$version-play.aab"
    . "$PSScriptRoot\SigningKey.ps1"
    $signer=Join-Path $bt 'apksigner.bat'
    $jarSigner=Join-Path $env:JAVA_HOME 'bin\jarsigner.exe'
    try{
        $env:RUZ_SIGN_PASSWORD=Read-RuznegarSigningPassword
        & $signer sign --ks $keyFile --ks-key-alias $keyAlias --ks-pass env:RUZ_SIGN_PASSWORD --key-pass env:RUZ_SIGN_PASSWORD --v4-signing-enabled false --out $apk $unsigned
        if($LASTEXITCODE -ne 0){throw 'APK signing failed'}
        & $jarSigner -keystore $keyFile -storetype PKCS12 -storepass:env RUZ_SIGN_PASSWORD -sigalg SHA256withRSA -digestalg SHA-256 -signedjar $aab $bundle $keyAlias
        if($LASTEXITCODE -ne 0){throw 'Bundle signing failed'}
        & $keytool -exportcert -rfc -alias $keyAlias -keystore $keyFile -storepass:env RUZ_SIGN_PASSWORD -file (Join-Path $dir 'upload_certificate.pem')
        if($LASTEXITCODE -ne 0){throw 'Certificate export failed'}
    }finally{ $env:RUZ_SIGN_PASSWORD=$null }
    $info=& $signer verify --verbose --print-certs $apk
    if($LASTEXITCODE -ne 0){throw 'APK validation failed'}
    $info | Select-String 'Verified using v[23] scheme|SHA-1 digest|SHA-256 digest'
    $jarCheck=& $jarSigner '-J-Duser.language=en' -verify $aab
    if($LASTEXITCODE -ne 0 -or !($jarCheck -match 'jar verified')){throw 'Bundle validation failed'}
    $certInfo=& $keytool '-J-Duser.language=en' -printcert -jarfile $aab
    if($LASTEXITCODE -ne 0){throw 'Missing bundle certificate'}
    $sha1=($certInfo | Select-String 'SHA1:' | Select-Object -First 1).Line.Trim().Substring(5).Trim()
    if ($sha1 -ne 'FE:09:05:C1:18:7E:73:B9:28:DC:A6:35:89:55:8E:65:D5:A5:F1:FE' -or !($info -match $sha1.Replace(':',''))){throw 'Unexpected signing certificate'}
    Write-Output "Bundle verified. SHA1 $sha1"
    & "$bt\zipalign.exe" -c -P 16 4 $apk
    if ($LASTEXITCODE -ne 0){throw 'APK alignment failed'}
    & .\gradlew.bat --offline --quiet :app:validateSignedBundle
    if ($LASTEXITCODE -ne 0){throw 'Bundletool validation failed'}
    Get-FileHash -Path $apk,$aab -Algorithm SHA256 | ForEach-Object {
        "$($_.Hash)  $([IO.Path]::GetFileName($_.Path))"
    } | Set-Content -LiteralPath (Join-Path $dir 'SHA256.txt') -Encoding ASCII
    Write-Output $dir
}finally{Pop-Location}
