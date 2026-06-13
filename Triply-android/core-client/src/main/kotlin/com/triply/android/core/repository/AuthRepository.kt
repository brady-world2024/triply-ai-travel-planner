package com.triply.android.core.repository

import com.triply.android.core.api.TriplyApiClient
import com.triply.android.core.api.UserSession
import com.triply.android.core.model.LoginRequest
import com.triply.android.core.model.RegisterRequest
import com.triply.android.core.session.SessionStore

class AuthRepository(
    private val apiClient: TriplyApiClient,
    private val sessionStore: SessionStore,
) {
    suspend fun register(email: String, password: String, confirmPassword: String) {
        apiClient.register(RegisterRequest(email.trim(), password, confirmPassword))
    }

    suspend fun login(email: String, password: String): UserSession {
        apiClient.login(LoginRequest(email.trim(), password))
        return apiClient.getMe()
    }

    suspend fun restoreSession(): UserSession? {
        if (!sessionStore.hasSessionHint()) return null
        return runCatching { apiClient.getMe() }.getOrNull()
    }

    suspend fun refresh(): Boolean = apiClient.refresh()

    suspend fun logout() {
        apiClient.logout()
    }
}
