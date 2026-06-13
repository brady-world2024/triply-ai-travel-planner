package com.triply.android.core.model

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
enum class Preference {
    CompactTravel,
    RelaxedTravel,
    HybridTravel,
}

@Serializable
enum class Theme {
    LeisureTravel,
    CultureTravel,
    NatureTravel,
    AdventureTravel,
    BusinessTravel,
    ShoppingTravel,
}

@Serializable
enum class LocalTravel {
    SelfDriving,
    PublicTransportation,
    Taxi,
}

@Serializable
enum class EventCategory {
    Food,
    Landmark,
    Transport,
    Hotel,
    Nature,
    Shopping,
    Activity,
    Rest,
    Other,
}

@Serializable
enum class TransportMode {
    None,
    Walk,
    Bus,
    Taxi,
    Train,
    Car,
    Ferry,
    CableCar,
    Flight,
}

@Serializable
data class RegisterRequest(
    val email: String,
    val password: String,
    val confirmPassword: String,
)

@Serializable
data class LoginRequest(
    val email: String,
    val password: String,
)

@Serializable
data class ValidationIssue(
    val field: String,
    val code: String,
    val description: String,
)

@Serializable
data class AuthResponse(
    val message: String,
    val accessToken: String? = null,
    val token: String? = null,
    val tokenType: String? = null,
    val accessTokenExpiresAt: String? = null,
)

@Serializable
data class MeResponse(
    val userId: String,
    val email: String,
)

@Serializable
data class CsrfTokenResponse(
    val requestToken: String,
    val headerName: String,
)

@Serializable
data class CreateTripRequest(
    val destination: String,
    val departTime: String,
    val returnTime: String,
    val preference: Preference,
    val theme: Theme,
    val localTravel: LocalTravel,
)

@Serializable
data class TripCreatedResponse(
    val tripId: String,
    val shareUrl: String,
    val destination: String,
    val departDate: String? = null,
    val returnDate: String? = null,
    val advice: String,
    val itinerary: List<TripDayPlanResponse>,
)

@Serializable
data class OwnerTripDetailResponse(
    val tripId: String,
    val destination: String,
    val departDate: String? = null,
    val returnDate: String? = null,
    val createdAt: String,
    val shareUrl: String? = null,
    val advice: String,
    val itinerary: List<TripDayPlanResponse>,
)

@Serializable
data class SharedTripDetailResponse(
    val destination: String,
    val departDate: String? = null,
    val returnDate: String? = null,
    val advice: String,
    val itinerary: List<TripDayPlanResponse>,
)

@Serializable
data class OwnerTripListItemResponse(
    val id: String,
    val destination: String,
    val departDate: String? = null,
    val returnDate: String? = null,
    val createdAt: String,
    val shareUrl: String? = null,
)

@Serializable
data class TripDayPlanResponse(
    val day: Int,
    val date: String,
    val summary: String? = null,
    val schedule: List<TripScheduleItemResponse>,
)

@Serializable
data class TripScheduleItemResponse(
    val time: String,
    val title: String,
    val category: EventCategory,
    val transportMode: TransportMode,
    val transfer: String,
    val durationMinutes: Int,
    val place: TripPlaceResponse,
    val parking: String? = null,
    val notes: String? = null,
)

@Serializable
data class TripPlaceResponse(
    val name: String,
    val canonicalName: String? = null,
    val placeType: String? = null,
    val area: String? = null,
    val address: String? = null,
    val lat: Double? = null,
    val lng: Double? = null,
    val mapQuery: String? = null,
)

@Serializable
data class PoiImagesQuery(
    val destination: String,
    val name: String,
    val canonicalName: String? = null,
    val placeType: String? = null,
    val category: String? = null,
)

@Serializable
data class PoiImage(
    val url: String,
    val source: String,
    val pageUrl: String? = null,
    val license: String? = null,
    val author: String? = null,
    val attributionText: String? = null,
)

@Serializable
data class PoiImagesResponse(
    val cacheKey: String,
    val destination: String,
    val name: String,
    val canonicalName: String? = null,
    val placeType: String? = null,
    val category: String? = null,
    val images: List<PoiImage>,
    val cachedAt: String,
    val expiresAt: String,
)

@Serializable
data class ProblemDetailsResponse(
    val type: String? = null,
    val title: String? = null,
    val status: Int? = null,
    val traceId: String? = null,
    val error: String? = null,
    val message: String? = null,
    val retryAfterSeconds: Int? = null,
    val errors: kotlinx.serialization.json.JsonElement? = null,
)
