package com.triply.android.app

import android.app.Application
import com.triply.android.app.di.AppContainer

class TriplyApplication : Application() {
    lateinit var appContainer: AppContainer
        private set

    override fun onCreate() {
        super.onCreate()
        appContainer = AppContainer(this)
    }
}
