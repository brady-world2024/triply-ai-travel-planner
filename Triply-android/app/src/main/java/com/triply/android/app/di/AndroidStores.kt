package com.triply.android.app.di

import android.content.SharedPreferences
import com.triply.android.core.session.CookiePersistence
import com.triply.android.core.session.SessionStore
import com.triply.android.core.session.StoredCookie
import kotlinx.serialization.builtins.MapSerializer
import kotlinx.serialization.builtins.serializer
import kotlinx.serialization.json.Json

private const val SESSION_HINT_KEY = "session_hint"
private const val LEGACY_TOKEN_KEY = "legacy_token"
private const val COOKIE_CACHE_KEY = "cookie_cache"

class SharedPreferencesSessionStore(
    private val preferences: SharedPreferences,
) : SessionStore {
    override fun hasSessionHint(): Boolean = preferences.getBoolean(SESSION_HINT_KEY, false)

    override fun setSessionHint(value: Boolean) {
        preferences.edit().putBoolean(SESSION_HINT_KEY, value).apply()
    }

    override fun getLegacyAccessToken(): String? = preferences.getString(LEGACY_TOKEN_KEY, null)

    override fun setLegacyAccessToken(value: String?) {
        preferences.edit().putString(LEGACY_TOKEN_KEY, value).apply()
    }

    override fun clear() {
        preferences.edit()
            .remove(SESSION_HINT_KEY)
            .remove(LEGACY_TOKEN_KEY)
            .apply()
    }
}

class SharedPreferencesCookiePersistence(
    private val preferences: SharedPreferences,
    private val json: Json = Json { ignoreUnknownKeys = true; explicitNulls = false },
) : CookiePersistence {
    private val serializer = MapSerializer(String.serializer(), StoredCookie.serializer())

    override fun load(): Map<String, StoredCookie> {
        val raw = preferences.getString(COOKIE_CACHE_KEY, null) ?: return emptyMap()
        return runCatching { json.decodeFromString(serializer, raw) }.getOrDefault(emptyMap())
    }

    override fun save(cookies: Map<String, StoredCookie>) {
        val raw = json.encodeToString(serializer, cookies)
        preferences.edit().putString(COOKIE_CACHE_KEY, raw).apply()
    }
}
