package com.triply.android.core.util

import com.google.common.truth.Truth.assertThat
import com.triply.android.core.model.LocalTravel
import com.triply.android.core.model.Preference
import com.triply.android.core.model.Theme
import java.time.LocalDate
import org.junit.Test

class TripDraftValidatorTest {
    @Test
    fun `returns field errors for blank destination and invalid dates`() {
        val errors = TripDraftValidator.validate(
            TripDraft(
                destination = "",
                departDate = "2026-13-99",
                returnDate = "",
            ),
            today = LocalDate.of(2026, 1, 1),
        )

        assertThat(errors.map { it.field }).containsAtLeast("destination", "departDate", "returnDate")
    }

    @Test
    fun `maps a valid draft into the backend request shape`() {
        val request = TripDraftValidator.toRequest(
            TripDraft(
                destination = "Wellington",
                departDate = "2026-06-20",
                returnDate = "2026-06-21",
                preference = Preference.RelaxedTravel,
                theme = Theme.CultureTravel,
                localTravel = LocalTravel.PublicTransportation,
            )
        )

        assertThat(request.destination).isEqualTo("Wellington")
        assertThat(request.departTime).isEqualTo("2026-06-20T00:00:00")
        assertThat(request.returnTime).isEqualTo("2026-06-21T00:00:00")
        assertThat(request.preference).isEqualTo(Preference.RelaxedTravel)
    }
}
