# Patient appointment booking

| Method | Route | Access | Success |
| --- | --- | --- | --- |
| GET | `/api/appointments/doctors?medicalSpecialtyId={id}` | Public | 200 with eligible doctors |
| GET | `/api/appointments/slots?doctorId={id}&medicalSpecialtyId={id}&date=2026-12-21` | Public | 200 with available slots |
| POST | `/api/appointments` | Active, identity-verified Patient | 201 with the booked appointment |
| GET | `/api/appointments/me` | Active Patient | 200 with the caller's appointments. Optional `date=YYYY-MM-DD` filters by hospital day. |

Start with the active specialties in [the medical specialty catalog](MedicalSpecialties.md). The doctor list gives `doctorId`, `firstName`, and `lastName`. Slot results contain `startTime` and `endTime` in UTC. An ineligible doctor and specialty combination returns an empty slot list. Dates are hospital-local dates in America/Montevideo.

Send `doctorId`, `medicalSpecialtyId`, and the chosen `startTime` to book. The API resolves the patient from the session and determines the 30-minute end time. The confirmed appointment has `id`, `doctorId`, `doctorFirstName`, `doctorLastName`, `medicalSpecialtyId`, `medicalSpecialtyName`, `startTime`, `endTime`, `status` and `cancellationReason`. The initial status is `Scheduled`.

A slot list reflects availability at the time it was read. The API checks the current account status, verification, doctor and specialty eligibility, availability, and conflicting appointments inside the booking transaction. On 409, reload the slots. Invalid times or missing fields return 400. Missing authentication returns 401, ineligible accounts return 403, and an unknown doctor or specialty returns 404.

## Patient appointment history

`GET /api/appointments/me` returns all past and future appointments for the signed-in Active Patient, with every status and the same appointment fields as booking. Results are ordered by `startTime`, then `id`, both ascending. Pass `date=YYYY-MM-DD` to limit results to that calendar day in America/Montevideo. An invalid date returns 400. A request with no matching appointments returns an empty array.

## Multi-doctor availability

Both routes are public. Provide `medicalSpecialtyId` and the required date or month. Omit `doctorId` to include all active doctors assigned to the active specialty.

| Method | Route | Success |
| --- | --- | --- |
| GET | `/api/appointments/availability-calendar?medicalSpecialtyId={id}&month=2026-12` | 200 with `{ month, availableDates }` |
| GET | `/api/appointments/available-slots?medicalSpecialtyId={id}&date=2026-12-21` | 200 with `[{ doctorId, firstName, lastName, slots: [{ startTime, endTime, status }] }]` |

The calendar returns unique `YYYY-MM-DD` dates in ascending order. Each date must have at least one future bookable slot. The daily response includes doctors with at least one future slot in their effective schedule, even when every slot is booked. Each doctor's slots are sorted by start time. A slot has UTC `startTime` and `endTime` in the same format as the single-doctor slots endpoint, plus `status` with the value `Available` or `Booked`. Scheduled appointments for the doctor block overlapping slots across all specialties. Cancelled appointments leave the slot available. Slots expose only times and status. The single-doctor `/slots` endpoint continues to list free slots only. Dates and months use America/Montevideo. The booking window ends on the same hospital-local date six months from today, inclusive. Eligible doctors are available Monday through Friday from 09:00 to 18:00 by default. Explicit periods replace the default on the dates they cover.

Invalid or missing required parameters return 400. Unknown or inactive specialties, unknown or ineligible doctors, and ranges without availability return 200 with an empty result. Booking rechecks the selected slot inside its transaction and returns 409 if another request has booked it.
