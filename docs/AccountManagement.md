# Account management and patient identity verification

All routes below require a valid bearer session and a currently Active account. Role checks use the current PostgreSQL role.

## Administration

| Method | Path | Role | Success |
| --- | --- | --- | --- |
| POST | `/api/users/{userId}/suspend` | Administrator | 204 |
| POST | `/api/users/{userId}/deactivate` | Administrator | 204 |
| POST | `/api/users/{userId}/reactivate` | Administrator | 204 |

These operations take a User UUID and an empty body. The doctor and staff directory and detail responses already include `userId`. Use patient lookup for patient accounts.

Suspension accepts PendingVerification, Active, or Deactivated accounts. It changes the account to Suspended and revokes all existing valid sessions in the same transaction. Revoked access and refresh tokens return 401. Logging in again while suspended permits limited own-account access.

Deactivation accepts PendingVerification, Active, or Suspended accounts. It changes the account to Deactivated and revokes all existing valid sessions in the same transaction. The account, profile, identifiers, and verification record are preserved. New logins permit limited own-account access.

Reactivation accepts Suspended or Deactivated accounts. Patients must already have a completed identity verification. Reactivation never restores revoked sessions. A valid session created after suspension or deactivation uses the current permissions on its next request.

## Patient lookup and verification

| Method | Path | Role | Success |
| --- | --- | --- | --- |
| GET | `/api/patients/lookup?nationalIdentificationNumber=01234567` | Receptionist or Administrator | 200 |
| POST | `/api/patients/{patientId}/verify-identity` | Receptionist | 204 |

Lookup matches one exact eight-digit identification number. Keep it as text to preserve leading zeros. The response contains `patientId`, `userId`, `firstName`, `lastName`, `nationalIdentificationNumber`, `accountStatus`, and `identityVerifiedAt`. Account status is numeric (1 PendingVerification, 2 Active, 3 Suspended, 4 Deactivated). The verification timestamp is an ISO 8601 date-time or null.

After checking the patient's document in person, reception submits an empty body to the verification route using the Patient UUID. The API records the timestamp and the receptionist's User UUID. A PendingVerification account becomes Active in the same transaction. Verification of a Suspended or Deactivated patient preserves the blocked account status until an administrator reactivates it.

## Errors

- `400` for an invalid or missing identification number in lookup.
- `401` for missing, invalid, or revoked authentication.
- `403` for an ineligible current role or account status.
- `404` for an unknown record.
- `409` for an invalid account transition or an already-verified patient.

Refresh the relevant detail or rerun the lookup after a successful action or a conflict.
