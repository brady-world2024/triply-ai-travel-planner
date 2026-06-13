package com.triply.android.app.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import com.triply.android.app.di.AppContainer

object TriplyViewModelFactory {
    fun auth(container: AppContainer): ViewModelProvider.Factory = object : ViewModelProvider.Factory {
        override fun <T : ViewModel> create(modelClass: Class<T>): T {
            return AuthViewModel(container.authRepository) as T
        }
    }

    fun trips(container: AppContainer): ViewModelProvider.Factory = object : ViewModelProvider.Factory {
        override fun <T : ViewModel> create(modelClass: Class<T>): T {
            return TripsViewModel(container.tripRepository) as T
        }
    }
}
