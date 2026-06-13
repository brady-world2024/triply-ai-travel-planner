package com.triply.android.app

import com.google.common.truth.Truth.assertThat
import com.triply.android.app.ui.ShareTokenParser
import org.junit.Test

class ShareTokenParserTest {
    @Test
    fun `extracts the raw token when already provided`() {
        assertThat(ShareTokenParser.extractToken("share-token")).isEqualTo("share-token")
    }

    @Test
    fun `extracts the token from a full share url`() {
        assertThat(ShareTokenParser.extractToken("https://triply.example/share/share-token")).isEqualTo("share-token")
    }
}
