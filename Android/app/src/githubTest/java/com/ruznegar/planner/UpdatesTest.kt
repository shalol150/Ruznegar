package com.ruznegar.planner

import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test

class UpdatesTest {
    private fun release(v:String):JSONObject {
        val name="Ruznegar-$v.apk"
        val asset=JSONObject().put("name",name).put("size",20).put("state","uploaded")
            .put("digest","sha256:"+"a".repeat(64))
            .put("browser_download_url","https://github.com/shalol150/Ruznegar/releases/download/v3/$name")
        return JSONObject().put("tag_name","v3").put("published_at","2026").put("assets",JSONArray().put(asset))
    }
    @Test fun independentAndroidVersion() {
        val data=JSONArray().put(release("9.1.0").put("draft",true))
            .put(release("9.0.0").put("prerelease",true))
            .put(release("1.9.0")).put(release("1.10.0"))
        assertEquals("1.10.0",newestApk(data)!!.version)
        assertTrue(newer("1.10.0","1.9.0"))
        assertFalse(newer("1.2.0","1.2.0"))
        assertFalse(newer("1.1.0","1.2.0"))
    }
    @Test fun rejectUntrustedOrIncompleteAssets() {
        val r=release("1.3.0")
        val asset=r.getJSONArray("assets").getJSONObject(0)
        asset.put("browser_download_url","https://example.com/Ruznegar-1.3.0.apk")
        assertTrue(runCatching{newestApk(JSONArray().put(r))}.isFailure)
        asset.put("state","starter")
        assertNull(newestApk(JSONArray().put(r)))
        assertNull(newestApk(JSONArray().put(release("debug"))))
    }
}
