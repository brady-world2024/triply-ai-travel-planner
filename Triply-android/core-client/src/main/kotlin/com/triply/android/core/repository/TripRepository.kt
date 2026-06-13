package com.triply.android.core.repository

import com.triply.android.core.api.TriplyApiClient
import com.triply.android.core.model.OwnerTripDetailResponse
import com.triply.android.core.model.OwnerTripListItemResponse
import com.triply.android.core.model.PoiImagesQuery
import com.triply.android.core.model.PoiImagesResponse
import com.triply.android.core.model.SharedTripDetailResponse
import com.triply.android.core.model.TripCreatedResponse
import com.triply.android.core.util.TripDraft
import com.triply.android.core.util.TripDraftValidator

class TripRepository(
    private val apiClient: TriplyApiClient,
) {
    suspend fun createTrip(draft: TripDraft): TripCreatedResponse {
        val request = TripDraftValidator.toRequest(draft)
        return apiClient.createTrip(request)
    }

    suspend fun listTrips(take: Int = 20): List<OwnerTripListItemResponse> = apiClient.listTrips(take)

    suspend fun getOwnerTrip(tripId: String): OwnerTripDetailResponse = apiClient.getOwnerTrip(tripId)

    suspend fun getSharedTrip(token: String): SharedTripDetailResponse = apiClient.getSharedTrip(token)

    suspend fun getPoiImages(query: PoiImagesQuery): PoiImagesResponse = apiClient.getPoiImages(query)
}
