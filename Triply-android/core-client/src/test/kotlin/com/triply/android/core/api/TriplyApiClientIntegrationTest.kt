package com.triply.android.core.api

import com.google.common.truth.Truth.assertThat
import com.triply.android.core.model.CreateTripRequest
import com.triply.android.core.model.LocalTravel
import com.triply.android.core.model.LoginRequest
import com.triply.android.core.model.Preference
import com.triply.android.core.model.Theme
import com.triply.android.core.session.InMemoryCookiePersistence
import com.triply.android.core.session.InMemorySessionStore
import kotlinx.coroutines.test.runTest
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import org.junit.After
import org.junit.Before
import org.junit.Test

class TriplyApiClientIntegrationTest {
    private lateinit var server: MockWebServer
    private lateinit var sessionStore: InMemorySessionStore
    private lateinit var client: TriplyApiClient

    @Before
    fun setUp() {
        server = MockWebServer()
        server.start()
        sessionStore = InMemorySessionStore()
        client = TriplyApiClient(
            config = TriplyClientConfig(server.url("/").toString()),
            sessionStore = sessionStore,
            cookiePersistence = InMemoryCookiePersistence(),
        )
    }

    @After
    fun tearDown() {
        server.shutdown()
    }

    @Test
    fun `login stores a session hint and attaches cookies on me request`() = runTest {
        server.enqueue(csrfResponse("csrf-login"))
        enqueueLogin()
        server.enqueue(jsonResponse("""
            {"userId":"user-1","email":"traveler@example.com"}
        """.trimIndent()))

        client.login(LoginRequest("traveler@example.com", "Password123!"))
        val me = client.getMe()

        assertThat(sessionStore.hasSessionHint()).isTrue()
        assertThat(me.email).isEqualTo("traveler@example.com")

        val csrfRequest = server.takeRequest()
        val loginRequest = server.takeRequest()
        val meRequest = server.takeRequest()
        assertThat(csrfRequest.path).isEqualTo("/api/Csrf/token")
        assertThat(loginRequest.path).isEqualTo("/api/Auth/login")
        assertThat(loginRequest.getHeader("x-csrf-token")).isEqualTo("csrf-login")
        assertThat(meRequest.path).isEqualTo("/api/Me")
        assertThat(meRequest.getHeader("Cookie")).contains("triply_access=access-cookie")
    }

    @Test
    fun `creates a trip by loading csrf and replaying after refresh`() = runTest {
        sessionStore.setSessionHint(true)

        server.enqueue(csrfResponse("csrf-1"))
        server.enqueue(MockResponse().setResponseCode(401).setBody("{\"message\":\"Unauthorized\"}"))
        server.enqueue(
            jsonResponse("""
                {"message":"Refreshed","accessTokenExpiresAt":"2026-06-03T10:00:00Z"}
            """.trimIndent())
                .addHeader("Set-Cookie", "triply_access=refreshed-cookie; Path=/; HttpOnly")
        )
        server.enqueue(csrfResponse("csrf-2"))
        server.enqueue(jsonResponse("""
            {
              "tripId":"5ca7f7b2-2714-483f-bc4d-31bc1b6e2e25",
              "shareUrl":"http://localhost:3000/share/share-token",
              "destination":"Wellington",
              "departDate":"2026-06-20",
              "returnDate":"2026-06-21",
              "advice":"Enjoy the harbour.",
              "itinerary":[{"day":1,"date":"2026-06-20","summary":"Arrival","schedule":[]}]
            }
        """.trimIndent()))

        val created = client.createTrip(
            CreateTripRequest(
                destination = "Wellington",
                departTime = "2026-06-20T00:00:00",
                returnTime = "2026-06-21T00:00:00",
                preference = Preference.CompactTravel,
                theme = Theme.LeisureTravel,
                localTravel = LocalTravel.SelfDriving,
            )
        )

        assertThat(created.destination).isEqualTo("Wellington")

        val csrfRequest = server.takeRequest()
        val firstAdvisor = server.takeRequest()
        val refreshRequest = server.takeRequest()
        val refreshedCsrfRequest = server.takeRequest()
        val replayedAdvisor = server.takeRequest()

        assertThat(csrfRequest.path).isEqualTo("/api/Csrf/token")
        assertThat(firstAdvisor.getHeader("x-csrf-token")).isEqualTo("csrf-1")
        assertThat(refreshRequest.path).isEqualTo("/api/Auth/refresh")
        assertThat(refreshRequest.getHeader("x-csrf-token")).isEqualTo("csrf-1")
        assertThat(refreshedCsrfRequest.path).isEqualTo("/api/Csrf/token")
        assertThat(replayedAdvisor.getHeader("x-csrf-token")).isEqualTo("csrf-2")
        assertThat(replayedAdvisor.getHeader("x-triply-retried")).isEqualTo("1")
        assertThat(replayedAdvisor.getHeader("Cookie")).contains("triply_access=refreshed-cookie")
    }

    private fun enqueueLogin() {
        server.enqueue(
            jsonResponse("""
                {"message":"Logged in","accessTokenExpiresAt":"2026-06-03T09:00:00Z"}
            """.trimIndent())
                .addHeader("Set-Cookie", "triply_access=access-cookie; Path=/; HttpOnly")
                .addHeader("Set-Cookie", "triply_refresh=refresh-cookie; Path=/api/Auth; HttpOnly")
        )
    }

    private fun csrfResponse(token: String): MockResponse = jsonResponse(
        """
            {"requestToken":"$token","headerName":"x-csrf-token"}
        """.trimIndent()
    )

    private fun jsonResponse(body: String): MockResponse {
        return MockResponse()
            .setHeader("Content-Type", "application/json")
            .setBody(body)
    }
}
