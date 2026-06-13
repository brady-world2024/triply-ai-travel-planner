package com.triply.android.core.util

import com.triply.android.core.model.CreateTripRequest
import com.triply.android.core.model.LocalTravel
import com.triply.android.core.model.Preference
import com.triply.android.core.model.Theme
import java.time.LocalDate
import java.time.format.DateTimeFormatter
import java.time.format.DateTimeParseException

data class TripDraft(
    val destination: String = "",
    val departDate: String = "",
    val returnDate: String = "",
    val preference: Preference = Preference.CompactTravel,
    val theme: Theme = Theme.LeisureTravel,
    val localTravel: LocalTravel = LocalTravel.SelfDriving,
)

data class FieldError(
    val field: String,
    val message: String,
)

object TripDraftValidator {
    private val dateFormatter = DateTimeFormatter.ISO_LOCAL_DATE

    fun validate(draft: TripDraft, today: LocalDate = LocalDate.now()): List<FieldError> {
        val errors = mutableListOf<FieldError>()

        if (draft.destination.isBlank()) {
            errors += FieldError("destination", "Destination is required")
        }

        val depart = parseDate(draft.departDate)
        val returned = parseDate(draft.returnDate)

        if (draft.departDate.isBlank()) {
            errors += FieldError("departDate", "Depart date is required")
        } else if (depart == null) {
            errors += FieldError("departDate", "Depart date must use yyyy-MM-dd")
        }

        if (draft.returnDate.isBlank()) {
            errors += FieldError("returnDate", "Return date is required")
        } else if (returned == null) {
            errors += FieldError("returnDate", "Return date must use yyyy-MM-dd")
        }

        if (depart != null && depart.isBefore(today)) {
            errors += FieldError("departDate", "Depart date cannot be earlier than today")
        }

        if (returned != null && returned.isBefore(today)) {
            errors += FieldError("returnDate", "Return date cannot be earlier than today")
        }

        if (depart != null && returned != null && returned.isBefore(depart)) {
            errors += FieldError("returnDate", "Return date must be on or after depart date")
        }

        return errors
    }

    fun toRequest(draft: TripDraft): CreateTripRequest {
        val errors = validate(draft)
        require(errors.isEmpty()) { errors.joinToString("; ") { "${it.field}: ${it.message}" } }

        return CreateTripRequest(
            destination = draft.destination.trim(),
            departTime = "${draft.departDate}T00:00:00",
            returnTime = "${draft.returnDate}T00:00:00",
            preference = draft.preference,
            theme = draft.theme,
            localTravel = draft.localTravel,
        )
    }

    private fun parseDate(value: String): LocalDate? {
        if (value.isBlank()) return null
        return try {
            LocalDate.parse(value.trim(), dateFormatter)
        } catch (_: DateTimeParseException) {
            null
        }
    }
}
