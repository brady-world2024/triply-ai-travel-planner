package com.triply.android.core.repository

import com.google.common.truth.Truth.assertThat
import com.triply.android.core.api.TriplyApiClient
import com.triply.android.core.api.TriplyClientConfig
import com.triply.android.core.model.PoiImagesQuery
import com.triply.android.core.session.InMemoryCookiePersistence
import com.triply.android.core.session.InMemorySessionStore
import com.triply.android.core.util.TripDraft
import kotlinx.coroutines.test.runTest
import okhttp3.mockwebserver.Dispatcher
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.mockwebserver.RecordedRequest
import org.junit.After
import org.junit.Before
import org.junit.Test

class TriplyClientEndToEndTest {
    private lateinit var server: MockWebServer
    private lateinit var authRepository: AuthRepository
    private lateinit var tripRepository: TripRepository

    @Before
    fun setUp() {
        server = MockWebServer()
        server.dispatcher = object : Dispatcher() {
            override fun dispatch(request: RecordedRequest): MockResponse {
                return when {
                    request.path == "/api/Auth/login" -> jsonResponse(
                        """
                        {"message":"Logged in","accessTokenExpiresAt":"2026-06-03T09:00:00Z"}
                        """.trimIndent()
                    )
                        .addHeader("Set-Cookie", "triply_access=access-cookie; Path=/; HttpOnly")
                        .addHeader("Set-Cookie", "triply_refresh=refresh-cookie; Path=/api/Auth; HttpOnly")

                    request.path == "/api/Me" -> jsonResponse("""
                        {"userId":"user-1","email":"traveler@example.com"}
                    """.trimIndent())

                    request.path == "/api/Csrf/token" -> jsonResponse("""
                        {"requestToken":"csrf-1","headerName":"x-csrf-token"}
                    """.trimIndent())

                    request.path == "/api/Advisor" -> jsonResponse("""
                        {
                          "tripId":"5ca7f7b2-2714-483f-bc4d-31bc1b6e2e25",
                          "shareUrl":"http://localhost:3000/share/share-token",
                          "destination":"Wellington",
                          "departDate":"2026-06-20",
                          "returnDate":"2026-06-21",
                          "advice":"Enjoy the harbour.",
                          "itinerary":[{"day":1,"date":"2026-06-20","summary":"Arrival","schedule":[{"time":"09:00","title":"Breakfast","category":"Food","transportMode":"Walk","transfer":"Walk","durationMinutes":45,"place":{"name":"Cafe","placeType":"cafe"},"parking":null,"notes":null}]}]
                        }
                    """.trimIndent())

                    request.path == "/api/Trips?take=20" -> jsonResponse("""
                        [{
                          "id":"5ca7f7b2-2714-483f-bc4d-31bc1b6e2e25",
                          "destination":"Wellington",
                          "departDate":"2026-06-20",
                          "returnDate":"2026-06-21",
                          "createdAt":"2026-06-01T10:00:00Z",
                          "shareUrl":"http://localhost:3000/share/share-token"
                        }]
                    """.trimIndent())

                    request.path == "/api/Trips/5ca7f7b2-2714-483f-bc4d-31bc1b6e2e25" -> jsonResponse("""
                        {
                          "tripId":"5ca7f7b2-2714-483f-bc4d-31bc1b6e2e25",
                          "destination":"Wellington",
                          "departDate":"2026-06-20",
                          "returnDate":"2026-06-21",
                          "createdAt":"2026-06-01T10:00:00Z",
                          "shareUrl":"http://localhost:3000/share/share-token",
                          "advice":"Enjoy the harbour.",
                          "itinerary":[{"day":1,"date":"2026-06-20","summary":"Arrival","schedule":[]}]
                        }
                    """.trimIndent())

                    request.path == "/api/Share/share-token" -> jsonResponse("""
                        {
                          "destination":"Wellington",
                          "departDate":"2026-06-20",
                          "returnDate":"2026-06-21",
                          "advice":"Enjoy the harbour.",
                          "itinerary":[{"day":1,"date":"2026-06-20","summary":"Arrival","schedule":[]}]
                        }
                    """.trimIndent())

                    request.requestUrl?.encodedPath == "/api/poi-images" -> jsonResponse("""
                        {
                          "cacheKey":"cache-1",
                          "destination":"Wellington",
                          "name":"Cafe",
                          "canonicalName":null,
                          "placeType":"cafe",
                          "category":"food",
                          "images":[{"url":"https://example.com/cafe.jpg","source":"stock","pageUrl":"https://example.com","license":null,"author":null,"attributionText":"Example source"}],
                          "cachedAt":"2026-06-01T10:00:00Z",
                          "expiresAt":"2026-06-02T10:00:00Z"
                        }
                    """.trimIndent())

                    else -> MockResponse().setResponseCode(404).setBody("{\"message\":\"Not found\"}")
                }
            }
        }
        server.start()

        val sessionStore = InMemorySessionStore()
        val apiClient = TriplyApiClient(
            config = TriplyClientConfig(server.url("/").toString()),
            sessionStore = sessionStore,
            cookiePersistence = InMemoryCookiePersistence(),
        )
        authRepository = AuthRepository(apiClient, sessionStore)
        tripRepository = TripRepository(apiClient)
    }

    @After
    fun tearDown() {
        server.shutdown()
    }

    @Test
    fun `runs the main authenticated trip flow end to end through the client`() = runTest {
        val session = authRepository.login("traveler@example.com", "Password123!")
        assertThat(session.email).isEqualTo("traveler@example.com")

        val created = tripRepository.createTrip(
            TripDraft(
                destination = "Wellington",
                departDate = "2026-06-20",
                returnDate = "2026-06-21",
            )
        )
        assertThat(created.tripId).isEqualTo("5ca7f7b2-2714-483f-bc4d-31bc1b6e2e25")

        val trips = tripRepository.listTrips()
        assertThat(trips).hasSize(1)

        val detail = tripRepository.getOwnerTrip(created.tripId)
        assertThat(detail.destination).isEqualTo("Wellington")

        val shared = tripRepository.getSharedTrip("share-token")
        assertThat(shared.advice).contains("harbour")

        val poiImages = tripRepository.getPoiImages(
            PoiImagesQuery(
                destination = "Wellington",
                name = "Cafe",
                placeType = "cafe",
                category = "food",
            )
        )
        assertThat(poiImages.images).hasSize(1)
    }

    private fun jsonResponse(body: String): MockResponse {
        return MockResponse()
            .setHeader("Content-Type", "application/json")
            .setBody(body)
    }
}
