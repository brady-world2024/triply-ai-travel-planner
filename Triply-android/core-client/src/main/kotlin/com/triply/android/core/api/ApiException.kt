package com.triply.android.core.api

import com.triply.android.core.model.ValidationIssue
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.contentOrNull
import kotlinx.serialization.json.jsonPrimitive

class ApiException(
    val status: Int,
    val code: String? = null,
    override val message: String,
    val traceId: String? = null,
    val retryAfterSeconds: Int? = null,
    val validationIssues: List<ValidationIssue> = emptyList(),
) : RuntimeException(message)

internal fun extractValidationIssues(errors: JsonElement?): List<ValidationIssue> {
    return when (errors) {
        is JsonArray -> errors.mapNotNull(::issueFromArrayEntry)
        is JsonObject -> errors.flatMap { (field, value) ->
            when (value) {
                is JsonArray -> value.mapNotNull { item ->
                    val message = (item as? JsonPrimitive)?.contentOrNull ?: return@mapNotNull null
                    ValidationIssue(field, "ValidationError", message)
                }
                else -> emptyList()
            }
        }
        else -> emptyList()
    }
}

private fun issueFromArrayEntry(element: JsonElement): ValidationIssue? {
    val obj = element as? JsonObject ?: return null
    val field = obj["field"]?.jsonPrimitive?.contentOrNull ?: return null
    val code = obj["code"]?.jsonPrimitive?.contentOrNull ?: "ValidationError"
    val description = obj["description"]?.jsonPrimitive?.contentOrNull ?: return null
    return ValidationIssue(field, code, description)
}
