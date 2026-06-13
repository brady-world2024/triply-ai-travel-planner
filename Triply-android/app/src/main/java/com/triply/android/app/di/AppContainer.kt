package com.triply.android.app.di

import android.content.Context
import com.triply.android.app.BuildConfig
import com.triply.android.core.api.TriplyApiClient
import com.triply.android.core.api.TriplyClientConfig
import com.triply.android.core.repository.AuthRepository
import com.triply.android.core.repository.TripRepository

class AppContainer(context: Context) {
    private val prefs = context.getSharedPreferences("triply_android", Context.MODE_PRIVATE)

    val sessionStore = SharedPreferencesSessionStore(prefs)
    private val cookiePersistence = SharedPreferencesCookiePersistence(prefs)

    val apiClient = TriplyApiClient(
        config = TriplyClientConfig(
            baseUrl = BuildConfig.TRIPLY_API_BASE,
            sendLegacyBearer = false,
        ),
        sessionStore = sessionStore,
        cookiePersistence = cookiePersistence,
        enableHttpLogging = true,
    )

    val authRepository = AuthRepository(apiClient, sessionStore)
    val tripRepository = TripRepository(apiClient)
}
