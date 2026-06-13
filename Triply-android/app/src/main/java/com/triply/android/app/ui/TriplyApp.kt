package com.triply.android.app.ui

import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.navigation.NavType
import androidx.navigation.compose.NavHost
import androidx.navigation.compose.composable
import androidx.navigation.compose.rememberNavController
import androidx.navigation.navArgument
import com.triply.android.app.di.AppContainer
import com.triply.android.app.ui.screens.HomeScreen
import com.triply.android.app.ui.screens.LoginScreen
import com.triply.android.app.ui.screens.PoiImagesScreen
import com.triply.android.app.ui.screens.RegisterScreen
import com.triply.android.app.ui.screens.ShareLookupScreen
import com.triply.android.app.ui.screens.SharedTripScreen
import com.triply.android.app.ui.screens.SplashScreen
import com.triply.android.app.ui.screens.TripDetailScreen
import com.triply.android.app.ui.screens.TripsScreen
import com.triply.android.core.model.PoiImagesQuery

@Composable
fun TriplyApp(container: AppContainer) {
    val authViewModel: AuthViewModel = viewModel(factory = TriplyViewModelFactory.auth(container))
    val tripsViewModel: TripsViewModel = viewModel(factory = TriplyViewModelFactory.trips(container))
    val authState by authViewModel.uiState.collectAsStateWithLifecycle()
    val tripsState by tripsViewModel.uiState.collectAsStateWithLifecycle()
    val navController = rememberNavController()
    var selectedPoiQuery by remember { mutableStateOf<PoiImagesQuery?>(null) }

    LaunchedEffect(Unit) {
        authViewModel.restoreSession()
    }

    LaunchedEffect(authState.currentUser, authState.isBootstrapping) {
        if (!authState.isBootstrapping) {
            if (authState.currentUser != null) {
                navController.navigate("home") {
                    popUpTo(navController.graph.id) { inclusive = true }
                    launchSingleTop = true
                }
            } else {
                navController.navigate("login") {
                    popUpTo(navController.graph.id) { inclusive = true }
                    launchSingleTop = true
                }
            }
        }
    }

    LaunchedEffect(authState.registrationSucceeded) {
        if (authState.registrationSucceeded) {
            authViewModel.consumeRegistrationSuccess()
            navController.navigate("login")
        }
    }

    LaunchedEffect(tripsState.createdTrip?.tripId) {
        tripsState.createdTrip?.tripId?.let { tripId ->
            navController.navigate("trip/$tripId")
            tripsViewModel.consumeCreatedTrip()
        }
    }

    NavHost(navController = navController, startDestination = "splash") {
        composable("splash") { SplashScreen() }
        composable("login") {
            LoginScreen(
                isSubmitting = authState.isSubmitting,
                errorMessage = authState.errorMessage,
                onLogin = authViewModel::login,
                onGoToRegister = { navController.navigate("register") },
            )
        }
        composable("register") {
            RegisterScreen(
                isSubmitting = authState.isSubmitting,
                errorMessage = authState.errorMessage,
                onRegister = authViewModel::register,
                onGoToLogin = { navController.popBackStack() },
            )
        }
        composable("home") {
            val user = authState.currentUser ?: return@composable
            HomeScreen(
                user = user,
                draft = tripsState.draft,
                draftErrors = tripsState.draftErrors,
                isSubmitting = tripsState.isCreatingTrip,
                errorMessage = tripsState.createErrorMessage,
                onUpdateDraft = { updated -> tripsViewModel.updateDraft { updated } },
                onCreateTrip = tripsViewModel::createTrip,
                onOpenTrips = {
                    tripsViewModel.loadTrips()
                    navController.navigate("trips")
                },
                onOpenShareLookup = { navController.navigate("shareLookup") },
                onLogout = authViewModel::logout,
            )
        }
        composable("trips") {
            TripsScreen(
                isLoading = tripsState.isLoadingTrips,
                items = tripsState.tripItems,
                errorMessage = tripsState.tripsErrorMessage,
                onRefresh = tripsViewModel::loadTrips,
                onOpenTrip = { tripId ->
                    tripsViewModel.loadTrip(tripId)
                    navController.navigate("trip/$tripId")
                },
                onBack = { navController.popBackStack() },
            )
        }
        composable(
            route = "trip/{tripId}",
            arguments = listOf(navArgument("tripId") { type = NavType.StringType }),
        ) { entry ->
            val tripId = entry.arguments?.getString("tripId") ?: return@composable
            LaunchedEffect(tripId) {
                tripsViewModel.loadTrip(tripId)
            }
            TripDetailScreen(
                isLoading = tripsState.isLoadingSelectedTrip,
                trip = tripsState.selectedTrip,
                errorMessage = tripsState.selectedTripErrorMessage,
                onBack = { navController.popBackStack() },
                onOpenSharedTrip = { token ->
                    tripsViewModel.loadSharedTrip(token)
                    navController.navigate("shared/$token")
                },
                onOpenPoiImages = { query ->
                    selectedPoiQuery = query
                    tripsViewModel.loadPoiImages(query)
                    navController.navigate("poiImages")
                },
            )
        }
        composable("shareLookup") {
            ShareLookupScreen(
                isLoading = tripsState.isLoadingSharedTrip,
                errorMessage = tripsState.sharedTripErrorMessage,
                onLoadToken = { input ->
                    val token = ShareTokenParser.extractToken(input)
                    if (token.isNullOrBlank()) {
                        tripsViewModel.clearSharedTrip()
                    } else {
                        tripsViewModel.loadSharedTrip(token)
                        navController.navigate("shared/$token")
                    }
                },
                onBack = { navController.popBackStack() },
            )
        }
        composable(
            route = "shared/{token}",
            arguments = listOf(navArgument("token") { type = NavType.StringType }),
        ) { entry ->
            val token = entry.arguments?.getString("token") ?: return@composable
            LaunchedEffect(token) {
                tripsViewModel.loadSharedTrip(token)
            }
            SharedTripScreen(
                isLoading = tripsState.isLoadingSharedTrip,
                trip = tripsState.sharedTrip,
                errorMessage = tripsState.sharedTripErrorMessage,
                onBack = { navController.popBackStack() },
                onOpenPoiImages = { query ->
                    selectedPoiQuery = query
                    tripsViewModel.loadPoiImages(query)
                    navController.navigate("poiImages")
                },
            )
        }
        composable("poiImages") {
            PoiImagesScreen(
                isLoading = tripsState.isLoadingPoiImages,
                title = selectedPoiQuery?.name ?: "POI images",
                response = tripsState.poiImages,
                errorMessage = tripsState.poiImagesErrorMessage,
                onBack = {
                    tripsViewModel.clearPoiImages()
                    navController.popBackStack()
                },
            )
        }
    }
}
