package com.ruznegar.planner

import android.content.Intent
import android.content.pm.PackageInfo
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.sp
import androidx.core.content.FileProvider
import androidx.core.content.pm.PackageInfoCompat
import java.io.File
import kotlinx.coroutines.*

class UpdateProvider: FileProvider()

@Suppress("DEPRECATION")
internal fun MainActivity.verifyApk(file:File,release:ApkRelease){
    val flags=if(Build.VERSION.SDK_INT>=28)PackageManager.GET_SIGNING_CERTIFICATES else PackageManager.GET_SIGNATURES
    fun signers(info:PackageInfo)=if(Build.VERSION.SDK_INT>=28)info.signingInfo?.apkContentsSigners?.toSet() else info.signatures?.toSet()
    val installed=packageManager.getPackageInfo(packageName,flags)
    val next=requireNotNull(packageManager.getPackageArchiveInfo(file.absolutePath,flags))
    require(next.packageName==packageName && next.versionName==release.version &&
        PackageInfoCompat.getLongVersionCode(next)>PackageInfoCompat.getLongVersionCode(installed))
    require(!signers(installed).isNullOrEmpty() && signers(installed)==signers(next))
}

@Composable fun AppUpdates(app:MainActivity) {
    val lang=app.lang
    val scope=rememberCoroutineScope()
    var busy by remember{mutableStateOf(false)}
    var latest by remember{mutableStateOf<ApkRelease?>(null)}
    var message by remember{mutableStateOf("")}
    var progress by remember{mutableIntStateOf(-1)}
    var ready by remember{mutableStateOf<File?>(null)}
    val checkText=lang.pick("Check for updates","بررسی به‌روزرسانی")
    Glass {
        Headline(lang.pick("App updates","به‌روزرسانی برنامه"))
        Text(lang.version+BuildConfig.VERSION_NAME.digits(lang),color=subtle,fontSize=13.sp)
        if(message.isNotEmpty())Text(message,fontSize=14.sp,color=ink)
        if(busy && progress>=0)LinearProgressIndicator(progress={progress/100f},modifier=Modifier.fillMaxWidth())
        val update=latest
        Button(enabled=!busy,onClick={
            busy=true
            scope.launch {
                try {
                    if(update==null){
                        message=lang.pick("Checking GitHub…","در حال بررسی گیت‌هاب…")
                        latest=checkApk()
                        message=latest?.let{
                            val size="%.1f MB".format(it.size/1e6)
                            lang.pick("Version ${it.version} · $size is available.","نسخهٔ ${it.version.digits(lang)} آماده است · $size")
                        } ?: lang.pick("You’re up to date.","برنامه به‌روز است.")
                    }else if(!app.packageManager.canRequestPackageInstalls()){
                        message=lang.pick("Allow installs from Ruznegar in Android settings, then return and tap Update.",
                            "در تنظیمات اندروید، نصب از روزنگار را مجاز کن و بعد برگرد و به‌روزرسانی را بزن.")
                        app.startActivity(Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,Uri.parse("package:${app.packageName}")))
                    }else{
                        message=lang.pick("Downloading and verifying…","در حال دانلود و بررسی فایل…")
                        val file=ready?.takeIf{it.isFile} ?: downloadApk(app.cacheDir,update){progress=it}
                        withContext(Dispatchers.IO){app.verifyApk(file,update)}
                        ready=file
                        val uri=FileProvider.getUriForFile(app,app.packageName+".updates",file)
                        app.startActivity(Intent(Intent.ACTION_VIEW).setDataAndType(uri,"application/vnd.android.package-archive")
                            .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION))
                        message=lang.pick("Confirm Update in Android to finish.","برای تکمیل، به‌روزرسانی را در اندروید تأیید کن.")
                    }
                }catch(e:CancellationException){throw e}
                catch(e:Exception){
                    message=when(e){
                        is IllegalArgumentException -> lang.pick("This file could not be verified. The update was stopped.","فایل تأیید نشد. به‌روزرسانی متوقف شد.")
                        is android.content.ActivityNotFoundException -> lang.pick("Open Android settings to check installation permissions.","مجوز نصب را در تنظیمات اندروید بررسی کن.")
                        else -> lang.pick("Could not update. Check your connection and try again.","به‌روزرسانی انجام نشد. اتصال اینترنت را بررسی و دوباره تلاش کن.")
                    }
                    ready=null
                    latest=null
                }finally{busy=false;progress=-1}
            }
        }){
            Text(when{
                busy && progress>=0 -> "${progress.digits(lang)}%"
                busy -> lang.pick("Please wait…","کمی صبر کن…")
                ready!=null -> lang.pick("Install update","نصب به‌روزرسانی")
                update!=null -> lang.pick("Update to ${update.version}","به‌روزرسانی به ${update.version.digits(lang)}")
                else -> checkText
            })
        }
    }
}
