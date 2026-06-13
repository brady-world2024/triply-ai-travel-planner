package com.triply.android.core.session

interface SessionStore {
    fun hasSessionHint(): Boolean
    fun setSessionHint(value: Boolean)
    fun getLegacyAccessToken(): String?
    fun setLegacyAccessToken(value: String?)
    fun clear()
}

class InMemorySessionStore : SessionStore {
    private var sessionHint: Boolean = false
    private var legacyAccessToken: String? = null

    override fun hasSessionHint(): Boolean = sessionHint

    override fun setSessionHint(value: Boolean) {
        sessionHint = value
    }

    override fun getLegacyAccessToken(): String? = legacyAccessToken

    override fun setLegacyAccessToken(value: String?) {
        legacyAccessToken = value
    }

    override fun clear() {
        sessionHint = false
        legacyAccessToken = null
    }
}
