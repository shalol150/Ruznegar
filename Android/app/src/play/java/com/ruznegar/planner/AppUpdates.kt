package com.ruznegar.planner

import android.content.Intent
import android.net.Uri
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.ui.unit.sp

@Composable fun AppUpdates(app:MainActivity) {
    val lang=app.lang
    Glass {
        Text(lang.version+BuildConfig.VERSION_NAME.digits(lang),color=subtle,fontSize=13.sp)
        OutlinedButton(onClick={
            app.startActivity(Intent(Intent.ACTION_VIEW,Uri.parse("https://play.google.com/store/apps/details?id="+app.packageName)))
        }){Text(lang.pick("Check Google Play for updates","بررسی به‌روزرسانی در گوگل پلی"))}
    }
}
