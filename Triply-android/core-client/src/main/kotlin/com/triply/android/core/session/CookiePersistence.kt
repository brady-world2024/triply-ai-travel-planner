package com.triply.android.core.session

import kotlinx.serialization.Serializable
import okhttp3.Cookie
import okhttp3.CookieJar
import okhttp3.HttpUrl

interface CookiePersistence {
    fun load(): Map<String, StoredCookie>
    fun save(cookies: Map<String, StoredCookie>)
}

class InMemoryCookiePersistence : CookiePersistence {
    private var cookies: Map<String, StoredCookie> = emptyMap()

    override fun load(): Map<String, StoredCookie> = cookies

    override fun save(cookies: Map<String, StoredCookie>) {
        this.cookies = cookies
    }
}

@Serializable
data class StoredCookie(
    val name: String,
    val value: String,
    val expiresAt: Long,
    val domain: String,
    val path: String,
    val secure: Boolean,
    val httpOnly: Boolean,
    val hostOnly: Boolean,
    val persistent: Boolean,
) {
    fun toCookie(): Cookie {
        val builder = Cookie.Builder()
            .name(name)
            .value(value)
            .path(path)
            .expiresAt(expiresAt)

        if (hostOnly) builder.hostOnlyDomain(domain) else builder.domain(domain)
        if (secure) builder.secure()
        if (httpOnly) builder.httpOnly()
        return builder.build()
    }

    companion object {
        fun fromCookie(cookie: Cookie): StoredCookie = StoredCookie(
            name = cookie.name,
            value = cookie.value,
            expiresAt = cookie.expiresAt,
            domain = cookie.domain,
            path = cookie.path,
            secure = cookie.secure,
            httpOnly = cookie.httpOnly,
            hostOnly = cookie.hostOnly,
            persistent = cookie.persistent,
        )
    }
}

class PersistedCookieJar(
    private val persistence: CookiePersistence,
) : CookieJar {
    private val lock = Any()
    private val cache = persistence.load().toMutableMap()

    override fun saveFromResponse(url: HttpUrl, cookies: List<Cookie>) {
        synchronized(lock) {
            cookies.forEach { cookie ->
                val key = keyOf(cookie)
                if (cookie.expiresAt < System.currentTimeMillis()) {
                    cache.remove(key)
                } else {
                    cache[key] = StoredCookie.fromCookie(cookie)
                }
            }
            persistLocked()
        }
    }

    override fun loadForRequest(url: HttpUrl): List<Cookie> {
        synchronized(lock) {
            evictExpiredLocked()
            return cache.values
                .map { it.toCookie() }
                .filter { it.matches(url) }
        }
    }

    fun clear() {
        synchronized(lock) {
            cache.clear()
            persistLocked()
        }
    }

    private fun evictExpiredLocked() {
        val now = System.currentTimeMillis()
        val expiredKeys = cache
            .filterValues { it.expiresAt < now }
            .keys
            .toList()
        if (expiredKeys.isNotEmpty()) {
            expiredKeys.forEach(cache::remove)
            persistLocked()
        }
    }

    private fun persistLocked() {
        persistence.save(cache.toMap())
    }

    private fun keyOf(cookie: Cookie): String = listOf(
        cookie.name,
        cookie.domain,
        cookie.path,
        cookie.secure,
        cookie.hostOnly,
    ).joinToString("|")
}
