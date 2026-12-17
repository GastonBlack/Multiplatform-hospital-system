# Medical specialty catalog

| Method | Route | Access | Success |
| --- | --- | --- | --- |
| GET | `/api/medical-specialties` | Public | 200 with active specialties |
| GET | `/api/medical-specialties/all` | Active Administrator | 200 with all specialties |
| POST | `/api/medical-specialties` | Active Administrator | 201 with the created specialty |
| PUT | `/api/medical-specialties/{id}` | Active Administrator | 204 |

Each specialty response has `id`, `name`, and `isActive`. Both list routes sort by name and ID. POST and PUT require `name` and `isActive`. The API trims the name and rejects blank names with 400. PUT returns 404 when the specialty does not exist. Set `isActive` to false to remove a specialty from the public catalog while preserving its ID.

## Doctor assignments

| Method | Route | Access | Success |
| --- | --- | --- | --- |
| GET | `/api/doctors/{doctorId}/specialties` | Active Administrator | 200 with assigned specialties |
| PUT | `/api/doctors/{doctorId}/specialties/{specialtyId}` | Active Administrator | 204 |
| DELETE | `/api/doctors/{doctorId}/specialties/{specialtyId}` | Active Administrator | 204 |

Use the doctor profile ID and specialty ID. Both writes take an empty body and can be repeated. A missing doctor or specialty returns 404. The assignment list includes inactive specialties so administrators can see and remove them. Booking eligibility will require an active specialty. Removal returns 409 while the doctor has a future Scheduled appointment for the specialty.
