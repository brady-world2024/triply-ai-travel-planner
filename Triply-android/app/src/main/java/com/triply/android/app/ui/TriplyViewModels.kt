package com.triply.android.app.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.triply.android.core.api.ApiException
import com.triply.android.core.api.UserSession
import com.triply.android.core.model.OwnerTripDetailResponse
import com.triply.android.core.model.OwnerTripListItemResponse
import com.triply.android.core.model.PoiImagesQuery
import com.triply.android.core.model.PoiImagesResponse
import com.triply.android.core.model.SharedTripDetailResponse
import com.triply.android.core.model.TripCreatedResponse
import com.triply.android.core.repository.AuthRepository
import com.triply.android.core.repository.TripRepository
import com.triply.android.core.util.FieldError
import com.triply.android.core.util.TripDraft
import com.triply.android.core.util.TripDraftValidator
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

data class AuthUiState(
    val isBootstrapping: Boolean = true,
    val isSubmitting: Boolean = false,
    val currentUser: UserSession? = null,
    val errorMessage: String? = null,
    val registrationSucceeded: Boolean = false,
)

class AuthViewModel(
    private val authRepository: AuthRepository,
) : ViewModel() {
    private val _uiState = MutableStateFlow(AuthUiState())
    val uiState: StateFlow<AuthUiState> = _uiState.asStateFlow()

    fun restoreSession() {
        viewModelScope.launch {
            _uiState.update { it.copy(isBootstrapping = true, errorMessage = null) }
            val session = authRepository.restoreSession()
            _uiState.update { it.copy(isBootstrapping = false, currentUser = session) }
        }
    }

    fun login(email: String, password: String) {
        viewModelScope.launch {
            _uiState.update { it.copy(isSubmitting = true, errorMessage = null) }
            runCatching { authRepository.login(email, password) }
                .onSuccess { session ->
                    _uiState.update { it.copy(isSubmitting = false, currentUser = session, errorMessage = null) }
                }
                .onFailure { error ->
                    _uiState.update { it.copy(isSubmitting = false, errorMessage = error.toUserMessage()) }
                }
        }
    }

    fun register(email: String, password: String, confirmPassword: String) {
        viewModelScope.launch {
            _uiState.update { it.copy(isSubmitting = true, errorMessage = null, registrationSucceeded = false) }
            runCatching { authRepository.register(email, password, confirmPassword) }
                .onSuccess {
                    _uiState.update { it.copy(isSubmitting = false, registrationSucceeded = true) }
                }
                .onFailure { error ->
                    _uiState.update { it.copy(isSubmitting = false, errorMessage = error.toUserMessage()) }
                }
        }
    }

    fun consumeRegistrationSuccess() {
        _uiState.update { it.copy(registrationSucceeded = false) }
    }

    fun clearError() {
        _uiState.update { it.copy(errorMessage = null) }
    }

    fun logout() {
        viewModelScope.launch {
            authRepository.logout()
            _uiState.update { AuthUiState(isBootstrapping = false) }
        }
    }
}

data class TripsUiState(
    val draft: TripDraft = TripDraft(),
    val draftErrors: List<FieldError> = emptyList(),
    val isCreatingTrip: Boolean = false,
    val createErrorMessage: String? = null,
    val createdTrip: TripCreatedResponse? = null,
    val tripItems: List<OwnerTripListItemResponse> = emptyList(),
    val isLoadingTrips: Boolean = false,
    val tripsErrorMessage: String? = null,
    val selectedTrip: OwnerTripDetailResponse? = null,
    val isLoadingSelectedTrip: Boolean = false,
    val selectedTripErrorMessage: String? = null,
    val sharedTrip: SharedTripDetailResponse? = null,
    val isLoadingSharedTrip: Boolean = false,
    val sharedTripErrorMessage: String? = null,
    val poiImages: PoiImagesResponse? = null,
    val isLoadingPoiImages: Boolean = false,
    val poiImagesErrorMessage: String? = null,
)

class TripsViewModel(
    private val tripRepository: TripRepository,
) : ViewModel() {
    private val _uiState = MutableStateFlow(TripsUiState())
    val uiState: StateFlow<TripsUiState> = _uiState.asStateFlow()

    fun updateDraft(transform: (TripDraft) -> TripDraft) {
        _uiState.update { state ->
            state.copy(draft = transform(state.draft), draftErrors = emptyList(), createErrorMessage = null)
        }
    }

    fun createTrip() {
        viewModelScope.launch {
            val current = _uiState.value.draft
            val errors = TripDraftValidator.validate(current)
            if (errors.isNotEmpty()) {
                _uiState.update { it.copy(draftErrors = errors) }
                return@launch
            }

            _uiState.update { it.copy(isCreatingTrip = true, createErrorMessage = null, createdTrip = null) }
            runCatching { tripRepository.createTrip(current) }
                .onSuccess { created ->
                    _uiState.update {
                        it.copy(
                            isCreatingTrip = false,
                            createdTrip = created,
                            selectedTrip = null,
                            createErrorMessage = null,
                        )
                    }
                    loadTrips()
                    loadTrip(created.tripId)
                }
                .onFailure { error ->
                    _uiState.update {
                        it.copy(
                            isCreatingTrip = false,
                            createErrorMessage = error.toUserMessage(),
                        )
                    }
                }
        }
    }

    fun consumeCreatedTrip() {
        _uiState.update { it.copy(createdTrip = null) }
    }

    fun loadTrips() {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoadingTrips = true, tripsErrorMessage = null) }
            runCatching { tripRepository.listTrips() }
                .onSuccess { trips ->
                    _uiState.update { it.copy(isLoadingTrips = false, tripItems = trips) }
                }
                .onFailure { error ->
                    _uiState.update { it.copy(isLoadingTrips = false, tripsErrorMessage = error.toUserMessage()) }
                }
        }
    }

    fun loadTrip(tripId: String) {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoadingSelectedTrip = true, selectedTripErrorMessage = null) }
            runCatching { tripRepository.getOwnerTrip(tripId) }
                .onSuccess { trip ->
                    _uiState.update { it.copy(isLoadingSelectedTrip = false, selectedTrip = trip) }
                }
                .onFailure { error ->
                    _uiState.update { it.copy(isLoadingSelectedTrip = false, selectedTripErrorMessage = error.toUserMessage()) }
                }
        }
    }

    fun loadSharedTrip(token: String) {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoadingSharedTrip = true, sharedTripErrorMessage = null, sharedTrip = null) }
            runCatching { tripRepository.getSharedTrip(token) }
                .onSuccess { trip ->
                    _uiState.update { it.copy(isLoadingSharedTrip = false, sharedTrip = trip) }
                }
                .onFailure { error ->
                    _uiState.update { it.copy(isLoadingSharedTrip = false, sharedTripErrorMessage = error.toUserMessage()) }
                }
        }
    }

    fun clearSharedTrip() {
        _uiState.update { it.copy(sharedTrip = null, sharedTripErrorMessage = null) }
    }

    fun loadPoiImages(query: PoiImagesQuery) {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoadingPoiImages = true, poiImagesErrorMessage = null, poiImages = null) }
            runCatching { tripRepository.getPoiImages(query) }
                .onSuccess { response ->
                    _uiState.update { it.copy(isLoadingPoiImages = false, poiImages = response) }
                }
                .onFailure { error ->
                    _uiState.update { it.copy(isLoadingPoiImages = false, poiImagesErrorMessage = error.toUserMessage()) }
                }
        }
    }

    fun clearPoiImages() {
        _uiState.update { it.copy(poiImages = null, poiImagesErrorMessage = null) }
    }

    fun clearCreateError() {
        _uiState.update { it.copy(createErrorMessage = null) }
    }
}

private fun Throwable.toUserMessage(): String {
    val api = this as? ApiException
    if (api != null) {
        val validation = api.validationIssues.joinToString("\n") { "${it.field}: ${it.description}" }.trim()
        if (validation.isNotBlank()) return validation
        return api.message
    }
    return message ?: "Something went wrong."
}
