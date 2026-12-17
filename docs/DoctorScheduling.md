# Doctor availability and daily appointments

All routes require a valid session for an Active Doctor. The API resolves the doctor from the session.

| Method | Path | Success |
| --- | --- | --- |
| GET | `/api/doctors/me/availability?date=2026-12-21` | 200 with availability periods |
| POST | `/api/doctors/me/availability` | 201 with the created period |
| PUT | `/api/doctors/me/availability/{id}` | 204 |
| DELETE | `/api/doctors/me/availability/{id}` | 204 |
| GET | `/api/doctors/me/appointments?date=2026-12-21` | 200 with the day's appointments |

Both lists use a required `YYYY-MM-DD` hospital date in America/Montevideo and sort chronologically. The availability list returns saved overrides. The agenda also includes free slots from the default schedule. Availability responses contain `id`, `startTime`, and `endTime`.

Send `startTime` and `endTime` on POST and PUT as ISO 8601 timestamps with explicit offsets, such as `2026-12-21T09:00:00-03:00` and `2026-12-21T11:00:00-03:00`. Responses use UTC. Periods must fit within 09:00–18:00 on one hospital weekday. Creation requires a future end. Updates and deletion require a future period, and an updated period must also start in the future.

- `400` for missing or invalid dates, timestamps, or time ranges.
- `401` for an invalid or missing session and `403` for an ineligible account.
- `404` for an unknown availability period or a period owned by another doctor.
- `409` for overlap, a period that has already started, or a change that would invalidate a Scheduled appointment.

Appointment responses contain `id`, `patientId`, `patientFirstName`, `patientLastName`, `medicalSpecialtyId`, `medicalSpecialtyName`, `startTime`, `endTime`, and `status` (`Scheduled`, `Cancelled`, or `Completed`). The list includes only appointments assigned to the signed-in doctor and exposes only the associated patient's ID and name. The doctor dashboard can open a row to show these fields.

## Daily agenda

`GET /api/doctors/me/agenda?date=2026-12-21` returns 200 with `date`, `freeSlots`, and `appointments` for the signed-in Active Doctor. The date is required and follows America/Montevideo. The appointment array uses the same fields as the appointment list and includes cancelled and completed appointments for display.

Each free slot contains `startTime` and `endTime` in UTC. A free slot starts in the future, begins on the hospital-local half-hour grid, fits completely within the default hours or a saved period if that day has overrides, and has no overlap with a Scheduled appointment. Cancelled appointments remain visible in the agenda and do not block slots. The slots are calculated per request and have no persisted ID. The agenda is a read snapshot. [Patient booking](PatientBooking.md) rechecks eligibility and availability within its transaction.
