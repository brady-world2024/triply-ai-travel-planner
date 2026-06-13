package com.triply.android.app

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import com.triply.android.app.ui.TriplyApp
import com.triply.android.app.ui.theme.TriplyTheme

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val app = application as TriplyApplication
        setContent {
            TriplyTheme {
                TriplyApp(app.appContainer)
            }
        }
    }
}
