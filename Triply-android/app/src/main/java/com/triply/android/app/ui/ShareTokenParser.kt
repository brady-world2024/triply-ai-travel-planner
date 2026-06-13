package com.triply.android.app.ui

object ShareTokenParser {
    fun extractToken(input: String): String? {
        val normalized = input.trim()
        if (normalized.isBlank()) return null
        if (!normalized.contains("/")) return normalized
        val cleaned = normalized.trimEnd('/')
        return cleaned.substringAfterLast('/', missingDelimiterValue = "").takeIf { it.isNotBlank() }
    }
}
