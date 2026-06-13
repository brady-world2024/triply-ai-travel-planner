package com.triply.android.core.api

import com.triply.android.core.model.AuthResponse
import com.triply.android.core.model.CreateTripRequest
import com.triply.android.core.model.CsrfTokenResponse
import com.triply.android.core.model.LoginRequest
import com.triply.android.core.model.MeResponse
import com.triply.android.core.model.OwnerTripDetailResponse
import com.triply.android.core.model.OwnerTripListItemResponse
import com.triply.android.core.model.PoiImagesQuery
import com.triply.android.core.model.PoiImagesResponse
import com.triply.android.core.model.ProblemDetailsResponse
import com.triply.android.core.model.RegisterRequest
import com.triply.android.core.model.SharedTripDetailResponse
import com.triply.android.core.model.TripCreatedResponse
import com.triply.android.core.session.CookiePersistence
import com.triply.android.core.session.PersistedCookieJar
import com.triply.android.core.session.SessionStore
import java.io.IOException
import java.util.UUID
import java.util.concurrent.TimeUnit
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.serialization.SerializationException
import kotlinx.serialization.builtins.ListSerializer
import kotlinx.serialization.json.Json
import okhttp3.Call
import okhttp3.HttpUrl
import okhttp3.HttpUrl.Companion.toHttpUrl
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody
import okhttp3.RequestBody.Companion.toRequestBody
import okhttp3.Response
import okhttp3.logging.HttpLoggingInterceptor

private const val SKIP_AUTH_REFRESH_HEADER = "x-skip-auth-refresh"
private const val SKIP_CSRF_HEADER = "x-skip-csrf"
private const val CORRELATION_ID_HEADER = "x-correlation-id"
private const val RETRY_MARKER_HEADER = "x-triply-retried"
private const val CSRF_PATH = "/api/Csrf/token"
private val JSON_MEDIA_TYPE = "application/json; charset=utf-8".toMediaType()

data class TriplyClientConfig(
    val baseUrl: String,
    val sendLegacyBearer: Boolean = false,
    val userAgent: String = "TriplyAndroid/1.0",
)

data class UserSession(
    val userId: String,
    val email: String,
)

class TriplyApiClient(
    private val config: TriplyClientConfig,
    private val sessionStore: SessionStore,
    cookiePersistence: CookiePersistence,
    enableHttpLogging: Boolean = false,
) {
    private val json = Json {
        ignoreUnknownKeys = true
        explicitNulls = false
    }
    private val baseUrl: HttpUrl = config.baseUrl.trimEnd('/').toHttpUrl()
    private val cookieJar = PersistedCookieJar(cookiePersistence)

    @Volatile
    private var csrfToken: CsrfTokenResponse? = null

    private val refreshLock = Any()

    @Volatile
    private var refreshInFlight: CompletableDeferred<Boolean>? = null

    private val rawClient: OkHttpClient = newBaseClient(enableHttpLogging).build()
    private val authClient: OkHttpClient = newBaseClient(enableHttpLogging)
        .addInterceptor { chain ->
            var request = chain.request().newBuilder()
                .header(CORRELATION_ID_HEADER, UUID.randomUUID().toString().replace("-", ""))
                .header("User-Agent", config.userAgent)
                .build()

            if (config.sendLegacyBearer) {
                sessionStore.getLegacyAccessToken()?.takeIf { it.isNotBlank() }?.let { token ->
                    request = request.newBuilder().header("Authorization", "Bearer $token").build()
                }
            }

            val shouldAttachCsrf = request.method !in listOf("GET", "HEAD", "OPTIONS") &&
                request.header(SKIP_CSRF_HEADER) != "1"
            if (shouldAttachCsrf) {
                val csrf = runBlocking { getOrLoadCsrfToken(force = false) }
                request = request.newBuilder()
                    .header(csrf.headerName, csrf.requestToken)
                    .removeHeader(SKIP_CSRF_HEADER)
                    .build()
            }

            val response = chain.proceed(request)
            if (
                response.code == 401 &&
                request.header(SKIP_AUTH_REFRESH_HEADER) != "1" &&
                request.header(RETRY_MARKER_HEADER) != "1" &&
                !isAuthEndpoint(request.url.encodedPath) &&
                sessionStore.hasSessionHint()
            ) {
                response.close()
                val refreshed = runBlocking { refreshSessionInternal() }
                if (refreshed) {
                    val replayBuilder = request.newBuilder()
                        .header(RETRY_MARKER_HEADER, "1")
                    if (request.method !in listOf("GET", "HEAD", "OPTIONS") && request.header(SKIP_CSRF_HEADER) != "1") {
                        val refreshedCsrf = runBlocking { getOrLoadCsrfToken(force = false) }
                        replayBuilder.header(refreshedCsrf.headerName, refreshedCsrf.requestToken)
                    }
                    return@addInterceptor chain.proceed(replayBuilder.build())
                }
                sessionStore.clear()
            }
            response
        }
        .build()

    suspend fun register(request: RegisterRequest) {
        executeNoContent(path = "/api/Auth/register", body = json.encodeToString(RegisterRequest.serializer(), request))
    }

    suspend fun login(request: LoginRequest): AuthResponse {
        val auth = executeJson(
            path = "/api/Auth/login",
            method = "POST",
            body = json.encodeToString(LoginRequest.serializer(), request),
            deserializer = { payload -> json.decodeFromString(AuthResponse.serializer(), payload) },
        )
        applyAuthResponse(auth)
        return auth
    }

    suspend fun refresh(): Boolean = refreshSessionInternal()

    suspend fun logout() {
        try {
            executeNoContent(
                path = "/api/Auth/logout",
                method = "POST",
                skipAuthRefresh = true,
            )
        } finally {
            csrfToken = null
            sessionStore.clear()
            cookieJar.clear()
        }
    }

    suspend fun getMe(): UserSession {
        val me = executeJson(
            path = "/api/Me",
            method = "GET",
            deserializer = { payload -> json.decodeFromString(MeResponse.serializer(), payload) },
        )
        sessionStore.setSessionHint(true)
        return UserSession(me.userId, me.email)
    }

    suspend fun createTrip(request: CreateTripRequest): TripCreatedResponse = executeJson(
        path = "/api/Advisor",
        method = "POST",
        body = json.encodeToString(CreateTripRequest.serializer(), request),
        deserializer = { payload -> json.decodeFromString(TripCreatedResponse.serializer(), payload) },
    )

    suspend fun listTrips(take: Int = 20): List<OwnerTripListItemResponse> = executeJson(
        path = "/api/Trips?take=${take.coerceIn(1, 100)}",
        method = "GET",
        deserializer = { payload -> json.decodeFromString(ListSerializer(OwnerTripListItemResponse.serializer()), payload) },
    )

    suspend fun getOwnerTrip(tripId: String): OwnerTripDetailResponse = executeJson(
        path = "/api/Trips/$tripId",
        method = "GET",
        deserializer = { payload -> json.decodeFromString(OwnerTripDetailResponse.serializer(), payload) },
    )

    suspend fun getSharedTrip(token: String): SharedTripDetailResponse = executeJson(
        path = "/api/Share/$token",
        method = "GET",
        deserializer = { payload -> json.decodeFromString(SharedTripDetailResponse.serializer(), payload) },
    )

    suspend fun getPoiImages(query: PoiImagesQuery): PoiImagesResponse {
        val url = baseUrl.newBuilder()
            .addPathSegments("api/poi-images")
            .addQueryParameter("destination", query.destination)
            .addQueryParameter("name", query.name)
            .apply {
                query.canonicalName?.let { addQueryParameter("canonicalName", it) }
                query.placeType?.let { addQueryParameter("placeType", it) }
                query.category?.let { addQueryParameter("category", it) }
            }
            .build()
        return executeJson(
            url = url,
            method = "GET",
            deserializer = { payload -> json.decodeFromString(PoiImagesResponse.serializer(), payload) },
        )
    }

    suspend fun getOrLoadCsrfToken(force: Boolean): CsrfTokenResponse {
        if (!force) {
            csrfToken?.let { return it }
        }
        val csrf = executeJson(
            path = CSRF_PATH,
            method = "GET",
            skipAuthRefresh = true,
            skipCsrf = true,
            useRawClient = true,
            deserializer = { payload -> json.decodeFromString(CsrfTokenResponse.serializer(), payload) },
        )
        csrfToken = csrf
        return csrf
    }

    private suspend fun refreshSessionInternal(): Boolean {
        val (deferred, owner) = synchronized(refreshLock) {
            refreshInFlight?.let { it to false } ?: CompletableDeferred<Boolean>().let {
                refreshInFlight = it
                it to true
            }
        }
        if (!owner) return deferred.await()

        val result = try {
            val refreshed = executeJson(
                path = "/api/Auth/refresh",
                method = "POST",
                skipAuthRefresh = true,
                useRawClient = false,
                deserializer = { payload -> json.decodeFromString(AuthResponse.serializer(), payload) },
            )
            applyAuthResponse(refreshed)
            getOrLoadCsrfToken(force = true)
            true
        } catch (_: Exception) {
            csrfToken = null
            sessionStore.clear()
            false
        }

        deferred.complete(result)
        synchronized(refreshLock) {
            if (refreshInFlight === deferred) {
                refreshInFlight = null
            }
        }
        return result
    }

    private fun applyAuthResponse(response: AuthResponse) {
        val token = response.accessToken ?: response.token
        if (token.isNullOrBlank()) {
            sessionStore.setLegacyAccessToken(null)
        } else {
            sessionStore.setLegacyAccessToken(token)
        }
        sessionStore.setSessionHint(true)
        csrfToken = null
    }

    private suspend fun executeNoContent(
        path: String,
        body: String? = null,
        method: String = "POST",
        skipAuthRefresh: Boolean = false,
        skipCsrf: Boolean = false,
    ) {
        executeJson<Unit>(
            path = path,
            method = method,
            body = body,
            skipAuthRefresh = skipAuthRefresh,
            skipCsrf = skipCsrf,
            deserializer = { Unit },
        )
    }

    private suspend fun <T> executeJson(
        path: String,
        method: String,
        body: String? = null,
        skipAuthRefresh: Boolean = false,
        skipCsrf: Boolean = false,
        useRawClient: Boolean = false,
        deserializer: (String) -> T,
    ): T {
        val resolved = baseUrl.resolve(path.removePrefix("/"))
            ?: throw IllegalArgumentException("Unable to resolve relative path: $path")
        return executeJson(
            url = resolved,
            method = method,
            body = body,
            skipAuthRefresh = skipAuthRefresh,
            skipCsrf = skipCsrf,
            useRawClient = useRawClient,
            deserializer = deserializer,
        )
    }

    private suspend fun <T> executeJson(
        url: HttpUrl,
        method: String,
        body: String? = null,
        skipAuthRefresh: Boolean = false,
        skipCsrf: Boolean = false,
        useRawClient: Boolean = false,
        deserializer: (String) -> T,
    ): T {
        val request = Request.Builder()
            .url(url)
            .method(method, requestBodyFor(method, body))
            .apply {
                if (skipAuthRefresh) header(SKIP_AUTH_REFRESH_HEADER, "1")
                if (skipCsrf) header(SKIP_CSRF_HEADER, "1")
            }
            .build()

        val response = (if (useRawClient) rawClient else authClient).newCall(request).await()
        response.use { handled ->
            val payload = handled.body?.string().orEmpty()
            if (!handled.isSuccessful) {
                throw payload.toApiException(handled)
            }
            return if (payload.isBlank()) {
                deserializer("{}")
            } else {
                try {
                    deserializer(payload)
                } catch (_: SerializationException) {
                    throw ApiException(
                        status = handled.code,
                        message = "Failed to parse server response",
                        traceId = handled.header("x-trace-id"),
                    )
                }
            }
        }
    }

    private fun requestBodyFor(method: String, body: String?): RequestBody? {
        return when (method) {
            "POST", "PUT", "PATCH", "DELETE" -> (body ?: "").toRequestBody(JSON_MEDIA_TYPE)
            else -> null
        }
    }

    private fun String.toApiException(response: Response): ApiException {
        val fallbackMessage = response.message.ifBlank { "Request failed" }
        return try {
            val problem = json.decodeFromString(ProblemDetailsResponse.serializer(), ifBlank { "{}" })
            ApiException(
                status = response.code,
                code = problem.error,
                message = problem.message ?: problem.title ?: fallbackMessage,
                traceId = problem.traceId ?: response.header("x-trace-id"),
                retryAfterSeconds = problem.retryAfterSeconds ?: response.header("retry-after")?.toIntOrNull(),
                validationIssues = extractValidationIssues(problem.errors),
            )
        } catch (_: SerializationException) {
            ApiException(
                status = response.code,
                message = fallbackMessage,
                traceId = response.header("x-trace-id"),
            )
        }
    }

    private fun newBaseClient(enableHttpLogging: Boolean): OkHttpClient.Builder {
        val builder = OkHttpClient.Builder()
            .cookieJar(cookieJar)
            .connectTimeout(20, TimeUnit.SECONDS)
            .readTimeout(60, TimeUnit.SECONDS)
            .writeTimeout(60, TimeUnit.SECONDS)
        if (enableHttpLogging) {
            builder.addInterceptor(HttpLoggingInterceptor().apply {
                level = HttpLoggingInterceptor.Level.BASIC
            })
        }
        return builder
    }

    private fun isAuthEndpoint(path: String): Boolean = path.startsWith("/api/Auth")
}

private suspend fun Call.await(): Response = suspendCancellableCoroutine { continuation ->
    continuation.invokeOnCancellation { cancel() }
    enqueue(object : okhttp3.Callback {
        override fun onFailure(call: Call, e: IOException) {
            if (continuation.isCancelled) return
            continuation.resumeWith(Result.failure(e))
        }

        override fun onResponse(call: Call, response: Response) {
            continuation.resumeWith(Result.success(response))
        }
    })
}
