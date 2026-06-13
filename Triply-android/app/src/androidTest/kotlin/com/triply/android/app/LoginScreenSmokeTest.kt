package com.triply.android.app

import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import com.triply.android.app.ui.screens.LoginScreen
import org.junit.Rule
import org.junit.Test

class LoginScreenSmokeTest {
    @get:Rule
    val composeRule = createComposeRule()

    @Test
    fun shows_login_fields_and_actions() {
        composeRule.setContent {
            LoginScreen(
                isSubmitting = false,
                errorMessage = null,
                onLogin = { _, _ -> },
                onGoToRegister = {},
            )
        }

        composeRule.onNodeWithText("Welcome back").assertIsDisplayed()
        composeRule.onNodeWithText("Email").assertIsDisplayed()
        composeRule.onNodeWithText("Password").assertIsDisplayed()
        composeRule.onNodeWithText("Sign in").assertIsDisplayed()
    }
}
