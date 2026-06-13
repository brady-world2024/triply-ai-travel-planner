package com.triply.android.app.ui.screens

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AssistChip
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import coil3.compose.AsyncImage
import com.triply.android.app.ui.ShareTokenParser
import com.triply.android.core.api.UserSession
import com.triply.android.core.model.LocalTravel
import com.triply.android.core.model.OwnerTripDetailResponse
import com.triply.android.core.model.OwnerTripListItemResponse
import com.triply.android.core.model.PoiImagesQuery
import com.triply.android.core.model.PoiImagesResponse
import com.triply.android.core.model.Preference
import com.triply.android.core.model.SharedTripDetailResponse
import com.triply.android.core.model.Theme
import com.triply.android.core.model.TripDayPlanResponse
import com.triply.android.core.model.TripScheduleItemResponse
import com.triply.android.core.util.FieldError
import com.triply.android.core.util.TripDraft

@Composable
fun SplashScreen() {
    BoxedLoading(message = "Restoring session…")
}

@Composable
fun LoginScreen(
    isSubmitting: Boolean,
    errorMessage: String?,
    onLogin: (String, String) -> Unit,
    onGoToRegister: () -> Unit,
) {
    var email by rememberSaveable { mutableStateOf("") }
    var password by rememberSaveable { mutableStateOf("") }

    AuthForm(
        title = "Welcome back",
        subtitle = "Sign in to create and manage your trips.",
        errorMessage = errorMessage,
        primaryLabel = if (isSubmitting) "Signing in…" else "Sign in",
        secondaryLabel = "Create account",
        onPrimary = { onLogin(email, password) },
        onSecondary = onGoToRegister,
        primaryEnabled = !isSubmitting,
    ) {
        OutlinedTextField(
            value = email,
            onValueChange = { email = it },
            label = { Text("Email") },
            modifier = Modifier.fillMaxWidth(),
            singleLine = true,
        )
        Spacer(Modifier.height(12.dp))
        OutlinedTextField(
            value = password,
            onValueChange = { password = it },
            label = { Text("Password") },
            modifier = Modifier.fillMaxWidth(),
            singleLine = true,
        )
    }
}

@Composable
fun RegisterScreen(
    isSubmitting: Boolean,
    errorMessage: String?,
    onRegister: (String, String, String) -> Unit,
    onGoToLogin: () -> Unit,
) {
    var email by rememberSaveable { mutableStateOf("") }
    var password by rememberSaveable { mutableStateOf("") }
    var confirmPassword by rememberSaveable { mutableStateOf("") }

    AuthForm(
        title = "Create account",
        subtitle = "Register a Triply account and start generating itineraries.",
        errorMessage = errorMessage,
        primaryLabel = if (isSubmitting) "Creating…" else "Register",
        secondaryLabel = "Back to login",
        onPrimary = { onRegister(email, password, confirmPassword) },
        onSecondary = onGoToLogin,
        primaryEnabled = !isSubmitting,
    ) {
        OutlinedTextField(
            value = email,
            onValueChange = { email = it },
            label = { Text("Email") },
            modifier = Modifier.fillMaxWidth(),
            singleLine = true,
        )
        Spacer(Modifier.height(12.dp))
        OutlinedTextField(
            value = password,
            onValueChange = { password = it },
            label = { Text("Password") },
            modifier = Modifier.fillMaxWidth(),
            singleLine = true,
        )
        Spacer(Modifier.height(12.dp))
        OutlinedTextField(
            value = confirmPassword,
            onValueChange = { confirmPassword = it },
            label = { Text("Confirm password") },
            modifier = Modifier.fillMaxWidth(),
            singleLine = true,
        )
    }
}

@Composable
fun HomeScreen(
    user: UserSession,
    draft: TripDraft,
    draftErrors: List<FieldError>,
    isSubmitting: Boolean,
    errorMessage: String?,
    onUpdateDraft: (TripDraft) -> Unit,
    onCreateTrip: () -> Unit,
    onOpenTrips: () -> Unit,
    onOpenShareLookup: () -> Unit,
    onLogout: () -> Unit,
) {
    val errorLookup = remember(draftErrors) { draftErrors.associateBy { it.field } }
    Scaffold(
        topBar = {
            TopBarWithActions(
                title = "Triply",
                actions = {
                    TextButton(onClick = onOpenTrips) { Text("Trips") }
                    TextButton(onClick = onOpenShareLookup) { Text("Share") }
                    TextButton(onClick = onLogout) { Text("Logout") }
                },
            )
        },
    ) { padding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(padding)
                .padding(16.dp),
        ) {
            Text("Hello ${user.email}", style = MaterialTheme.typography.titleMedium)
            Spacer(Modifier.height(8.dp))
            Text("Create a new itinerary using the same Triply backend flow as the Web app.")
            Spacer(Modifier.height(16.dp))
            LabeledField(
                label = "Destination",
                value = draft.destination,
                error = errorLookup["destination"]?.message,
                onValueChange = { onUpdateDraft(draft.copy(destination = it)) },
            )
            LabeledField(
                label = "Depart date (yyyy-MM-dd)",
                value = draft.departDate,
                error = errorLookup["departDate"]?.message,
                onValueChange = { onUpdateDraft(draft.copy(departDate = it)) },
            )
            LabeledField(
                label = "Return date (yyyy-MM-dd)",
                value = draft.returnDate,
                error = errorLookup["returnDate"]?.message,
                onValueChange = { onUpdateDraft(draft.copy(returnDate = it)) },
            )
            Spacer(Modifier.height(12.dp))
            EnumSelector("Preference", Preference.entries.toList(), draft.preference) {
                onUpdateDraft(draft.copy(preference = it))
            }
            EnumSelector("Theme", Theme.entries.toList(), draft.theme) {
                onUpdateDraft(draft.copy(theme = it))
            }
            EnumSelector("Local travel", LocalTravel.entries.toList(), draft.localTravel) {
                onUpdateDraft(draft.copy(localTravel = it))
            }
            if (!errorMessage.isNullOrBlank()) {
                Spacer(Modifier.height(12.dp))
                Text(errorMessage, color = MaterialTheme.colorScheme.error)
            }
            Spacer(Modifier.height(16.dp))
            Button(
                onClick = onCreateTrip,
                enabled = !isSubmitting,
                modifier = Modifier.fillMaxWidth(),
            ) {
                Text(if (isSubmitting) "Creating itinerary…" else "Create itinerary")
            }
        }
    }
}

@Composable
fun TripsScreen(
    isLoading: Boolean,
    items: List<OwnerTripListItemResponse>,
    errorMessage: String?,
    onRefresh: () -> Unit,
    onOpenTrip: (String) -> Unit,
    onBack: () -> Unit,
) {
    Scaffold(
        topBar = { TopBarWithActions(title = "Your trips", onBack = onBack) },
    ) { padding ->
        if (isLoading) {
            BoxedLoading(padding, "Loading trips…")
            return@Scaffold
        }
        LazyColumn(
            contentPadding = PaddingValues(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
            modifier = Modifier.padding(padding),
        ) {
            item {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    Button(onClick = onRefresh) { Text("Refresh") }
                }
                if (!errorMessage.isNullOrBlank()) {
                    Spacer(Modifier.height(8.dp))
                    Text(errorMessage, color = MaterialTheme.colorScheme.error)
                }
            }
            items(items) { trip ->
                Card(modifier = Modifier.fillMaxWidth().clickable { onOpenTrip(trip.id) }) {
                    Column(Modifier.padding(16.dp)) {
                        Text(trip.destination, fontWeight = FontWeight.Bold)
                        Text("${trip.departDate ?: "?"} → ${trip.returnDate ?: "?"}")
                        Text(trip.createdAt, style = MaterialTheme.typography.bodySmall)
                    }
                }
            }
        }
    }
}

@Composable
fun TripDetailScreen(
    isLoading: Boolean,
    trip: OwnerTripDetailResponse?,
    errorMessage: String?,
    onBack: () -> Unit,
    onOpenSharedTrip: (String) -> Unit,
    onOpenPoiImages: (PoiImagesQuery) -> Unit,
) {
    Scaffold(topBar = { TopBarWithActions(title = "Trip detail", onBack = onBack) }) { padding ->
        when {
            isLoading -> BoxedLoading(padding, "Loading trip…")
            trip != null -> TripContent(
                modifier = Modifier.padding(padding),
                destination = trip.destination,
                departDate = trip.departDate,
                returnDate = trip.returnDate,
                advice = trip.advice,
                itinerary = trip.itinerary,
                shareUrl = trip.shareUrl,
                onOpenSharedTrip = onOpenSharedTrip,
                onOpenPoiImages = onOpenPoiImages,
            )
            else -> EmptyState(padding, errorMessage ?: "Trip not found")
        }
    }
}

@Composable
fun ShareLookupScreen(
    isLoading: Boolean,
    errorMessage: String?,
    onLoadToken: (String) -> Unit,
    onBack: () -> Unit,
) {
    var input by rememberSaveable { mutableStateOf("") }
    Scaffold(topBar = { TopBarWithActions(title = "Shared trip", onBack = onBack) }) { padding ->
        Column(
            modifier = Modifier
                .padding(padding)
                .padding(16.dp)
                .fillMaxSize(),
        ) {
            Text("Paste a share token or the full share URL.")
            Spacer(Modifier.height(12.dp))
            OutlinedTextField(
                value = input,
                onValueChange = { input = it },
                label = { Text("Share token or URL") },
                modifier = Modifier.fillMaxWidth(),
            )
            if (!errorMessage.isNullOrBlank()) {
                Spacer(Modifier.height(8.dp))
                Text(errorMessage, color = MaterialTheme.colorScheme.error)
            }
            Spacer(Modifier.height(16.dp))
            Button(onClick = { onLoadToken(input) }, enabled = !isLoading) {
                Text(if (isLoading) "Loading…" else "Open shared trip")
            }
        }
    }
}

@Composable
fun SharedTripScreen(
    isLoading: Boolean,
    trip: SharedTripDetailResponse?,
    errorMessage: String?,
    onBack: () -> Unit,
    onOpenPoiImages: (PoiImagesQuery) -> Unit,
) {
    Scaffold(topBar = { TopBarWithActions(title = "Shared itinerary", onBack = onBack) }) { padding ->
        when {
            isLoading -> BoxedLoading(padding, "Loading shared trip…")
            trip != null -> TripContent(
                modifier = Modifier.padding(padding),
                destination = trip.destination,
                departDate = trip.departDate,
                returnDate = trip.returnDate,
                advice = trip.advice,
                itinerary = trip.itinerary,
                shareUrl = null,
                onOpenSharedTrip = {},
                onOpenPoiImages = onOpenPoiImages,
            )
            else -> EmptyState(padding, errorMessage ?: "Shared trip not found")
        }
    }
}

@Composable
fun PoiImagesScreen(
    isLoading: Boolean,
    title: String,
    response: PoiImagesResponse?,
    errorMessage: String?,
    onBack: () -> Unit,
) {
    Scaffold(topBar = { TopBarWithActions(title = title, onBack = onBack) }) { padding ->
        when {
            isLoading -> BoxedLoading(padding, "Loading POI images…")
            response != null -> LazyColumn(
                modifier = Modifier.padding(padding),
                contentPadding = PaddingValues(16.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp),
            ) {
                items(response.images) { image ->
                    Card(Modifier.fillMaxWidth()) {
                        Column(Modifier.padding(16.dp)) {
                            AsyncImage(
                                model = image.url,
                                contentDescription = image.source,
                                modifier = Modifier
                                    .fillMaxWidth()
                                    .height(220.dp),
                            )
                            Spacer(Modifier.height(8.dp))
                            Text(image.source, fontWeight = FontWeight.Bold)
                            image.attributionText?.let { Text(it, style = MaterialTheme.typography.bodySmall) }
                            image.pageUrl?.let { Text(it, style = MaterialTheme.typography.bodySmall) }
                        }
                    }
                }
            }
            else -> EmptyState(padding, errorMessage ?: "No images available")
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun TopBarWithActions(
    title: String,
    onBack: (() -> Unit)? = null,
    actions: @Composable (() -> Unit)? = null,
) {
    TopAppBar(
        title = { Text(title) },
        navigationIcon = {
            if (onBack != null) {
                TextButton(onClick = onBack) { Text("Back") }
            }
        },
        actions = { actions?.invoke() },
    )
}

@Composable
private fun AuthForm(
    title: String,
    subtitle: String,
    errorMessage: String?,
    primaryLabel: String,
    secondaryLabel: String,
    primaryEnabled: Boolean,
    onPrimary: () -> Unit,
    onSecondary: () -> Unit,
    fields: @Composable ColumnScope.() -> Unit,
) {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(24.dp),
        verticalArrangement = Arrangement.Center,
    ) {
        Text(title, style = MaterialTheme.typography.headlineMedium)
        Spacer(Modifier.height(8.dp))
        Text(subtitle)
        Spacer(Modifier.height(20.dp))
        fields()
        if (!errorMessage.isNullOrBlank()) {
            Spacer(Modifier.height(12.dp))
            Text(errorMessage, color = MaterialTheme.colorScheme.error)
        }
        Spacer(Modifier.height(16.dp))
        Button(onClick = onPrimary, enabled = primaryEnabled, modifier = Modifier.fillMaxWidth()) {
            Text(primaryLabel)
        }
        TextButton(onClick = onSecondary, modifier = Modifier.align(Alignment.CenterHorizontally)) {
            Text(secondaryLabel)
        }
    }
}

@Composable
private fun LabeledField(
    label: String,
    value: String,
    error: String?,
    onValueChange: (String) -> Unit,
) {
    OutlinedTextField(
        value = value,
        onValueChange = onValueChange,
        label = { Text(label) },
        modifier = Modifier.fillMaxWidth(),
        isError = error != null,
        singleLine = true,
    )
    if (error != null) {
        Text(error, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall)
    }
    Spacer(Modifier.height(12.dp))
}

@Composable
private fun <T> EnumSelector(
    label: String,
    values: List<T>,
    selected: T,
    onSelected: (T) -> Unit,
) {
    Text(label, fontWeight = FontWeight.Bold)
    Spacer(Modifier.height(8.dp))
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        values.forEach { value ->
            AssistChip(
                onClick = { onSelected(value) },
                label = { Text(value.toString()) },
            )
        }
    }
    Spacer(Modifier.height(12.dp))
}

@Composable
private fun TripContent(
    modifier: Modifier,
    destination: String,
    departDate: String?,
    returnDate: String?,
    advice: String,
    itinerary: List<TripDayPlanResponse>,
    shareUrl: String?,
    onOpenSharedTrip: (String) -> Unit,
    onOpenPoiImages: (PoiImagesQuery) -> Unit,
) {
    Column(
        modifier = modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
    ) {
        Text(destination, style = MaterialTheme.typography.headlineSmall)
        Spacer(Modifier.height(4.dp))
        Text("${departDate ?: "?"} → ${returnDate ?: "?"}")
        Spacer(Modifier.height(12.dp))
        Text(advice)
        shareUrl?.let {
            Spacer(Modifier.height(12.dp))
            Text(it, style = MaterialTheme.typography.bodySmall)
            ShareTokenParser.extractToken(it)?.let { token ->
                TextButton(onClick = { onOpenSharedTrip(token) }) {
                    Text("Open public share view")
                }
            }
        }
        Spacer(Modifier.height(16.dp))
        itinerary.forEach { day ->
            Card(Modifier.fillMaxWidth()) {
                Column(Modifier.padding(16.dp)) {
                    Text("Day ${day.day}: ${day.date}", fontWeight = FontWeight.Bold)
                    day.summary?.takeIf { it.isNotBlank() }?.let {
                        Spacer(Modifier.height(4.dp))
                        Text(it)
                    }
                    Spacer(Modifier.height(8.dp))
                    day.schedule.forEach { item ->
                        ScheduleItemCard(item, destination, onOpenPoiImages)
                        Spacer(Modifier.height(8.dp))
                    }
                }
            }
            Spacer(Modifier.height(12.dp))
        }
    }
}

@Composable
private fun ScheduleItemCard(
    item: TripScheduleItemResponse,
    destination: String,
    onOpenPoiImages: (PoiImagesQuery) -> Unit,
) {
    Column {
        Text("${item.time} · ${item.title}", fontWeight = FontWeight.Medium)
        Text("${item.category} · ${item.transportMode} · ${item.durationMinutes} min")
        item.place.area?.let { Text(it, style = MaterialTheme.typography.bodySmall) }
        if (item.place.name.isNotBlank()) {
            OutlinedButton(
                onClick = {
                    onOpenPoiImages(
                        PoiImagesQuery(
                            destination = destination,
                            name = item.place.name,
                            canonicalName = item.place.canonicalName,
                            placeType = item.place.placeType,
                            category = item.category.name.lowercase(),
                        )
                    )
                }
            ) {
                Text("View POI images")
            }
        }
    }
}

@Composable
private fun BoxedLoading(padding: PaddingValues = PaddingValues(0.dp), message: String) {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(padding),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.Center,
    ) {
        CircularProgressIndicator()
        Spacer(Modifier.height(12.dp))
        Text(message)
    }
}

@Composable
private fun EmptyState(padding: PaddingValues, message: String) {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(padding)
            .padding(24.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.Center,
    ) {
        Text(message)
    }
}
