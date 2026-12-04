# Administration Directories

## Endpoints and authorization

- `GET /api/doctors`: paginated doctor accounts and profiles.
- `GET /api/staff`: paginated staff accounts and profiles.

Both endpoints require `Authorization: Bearer <accessToken>`, a valid session, the current `Administrator` role, and an `Active` caller account. `JwtSessionEvents` reads current permissions from PostgreSQL on each authenticated request. A Staff profile alone does not grant access. Role/status changes and session revocation apply to subsequent requests; the frontend is not the permission authority.

Missing, invalid, expired, or revoked authentication returns `401`. Authenticated callers without the required role or active status receive `403`. These administrative directories include personal employee information and are not public doctor-search endpoints.

Registration endpoints and authentication contracts are unchanged. In particular, `GET /api/auth/session` retains numeric `profileType` and `accountStatus` values.

## Employee details

- `GET /api/doctors/{doctorId}`: one doctor account and profile.
- `GET /api/staff/{staffId}`: one staff account and profile, including receptionists and administrators.

Both detail endpoints require the same current Administrator role, Active caller account, and valid session as the directories. An active administrator can inspect a target account in any state.

Use the profile UUID (`doctorId` or `staffId`) returned by registration or the directory, not `userId`, employee number, or national identification. Identification remains an exact directory filter; it may be null on legacy accounts and is personal information.

A successful request returns `200` with one object using exactly the corresponding directory item schema below, without a pagination envelope. Data is read from PostgreSQL on every request. No password hashes, credentials, tokens, or session records are exposed.

A well-formed UUID without a matching profile returns `404` using the standard error envelope (`error: "not_found"`). This includes a user UUID or an ID belonging to the other profile type. A malformed UUID returns `400` with `ValidationProblemDetails`. Authentication and authorization failures remain `401` and `403`.

```http
GET /api/doctors/bc714ca2-714d-41fb-aa0d-69ca05afed10
GET /api/staff/d7232528-0291-4340-939f-d53419f7a857
```

## Editing employee details

- `PUT /api/doctors/{doctorId}` updates a doctor's editable details.
- `PUT /api/staff/{staffId}` updates a staff member's editable details.

Both require an active administrator and a valid session. An active administrator can edit a target account in any state. Use the profile UUID from the directory or registration.

Send all editable fields: `firstName`, `lastName`, `email`, and `nationalIdentificationNumber`. For doctors also send `medicalLicenseNumber`. The names and email follow the registration rules. The API normalizes the email and trims the medical license.

National identification accepts exactly eight ASCII digits, including leading zeros. Send `null` only for an account that already lacks identification. Updating an existing identification changes the number used at the next login. The API rejects fields outside this contract, including password, employee number, role, profile type, and account status.

Success returns `204 No Content`. Call the detail GET to read the updated record. Invalid fields or UUID syntax return `400`; missing authentication returns `401`; insufficient permissions return `403`; and an unknown profile UUID returns `404`. A duplicate email, identification number, or medical license returns `409` with the standard error envelope. Conflicts leave all fields unchanged.

## Query parameters

| Parameter | Endpoints | Behavior |
| --- | --- | --- |
| `page` | Both | Integer, default `1`, minimum `1`, maximum `2147483647`. |
| `pageSize` | Both | Integer, default `25`, range `1`–`100`. |
| `name` | Both | Case-insensitive substring of first name, last name, or `firstName + " " + lastName`. |
| `email` | Both | Case-insensitive substring; partial addresses are accepted. |
| `nationalIdentificationNumber` | Both | Exact match of eight ASCII digits, passed as text and preserving leading zeros. |
| `employeeNumber` | Both | Case-insensitive substring. |
| `medicalLicenseNumber` | Doctors | Case-insensitive substring. |
| `staffRole` | Staff | Case-sensitive text: `Receptionist` or `Administrator`. |
| `accountStatus` | Both | Case-sensitive text: `PendingVerification`, `Active`, `Suspended`, or `Deactivated`. |

Filters combine with AND and are applied before counting and pagination. Omitted, empty, and whitespace-only filters are ignored. Nonempty text-search filters and enum filters have surrounding whitespace removed. Nonempty identification filters are never trimmed or repaired: spaces, punctuation, non-ASCII digits, and incorrect lengths return `400`.

Search text is literal: `%`, `_`, and backslashes do not act as SQL wildcard syntax. URL-encode query values, including `%` as `%25`, and `+` as `%2B`.

Invalid supplied pagination values, including empty, fractional, nonnumeric, out-of-range, and overflowing values, return `400`; values are not clamped. Unsupported enum names and numeric enum values also return `400`. Validation uses field-specific `ValidationProblemDetails.errors`, following existing API conventions. Unexpected failures retain the application's safe error handling.

Without `accountStatus`, matching records in every account state are included. Legacy employee accounts with a null identification remain visible unless an identification filter is applied.

## Response schemas

Both endpoints return `200` with the same envelope:

```json
{
  "items": [],
  "page": 1,
  "pageSize": 25,
  "totalCount": 0,
  "totalPages": 0
}
```

`totalCount` is the number of matching records across all pages. `totalPages` is `ceil(totalCount / pageSize)`, or `0` for no matches. A page beyond the available results returns an empty `items` array with the requested page/pageSize and accurate counts. Results are ordered by last name, first name, then the unique doctor/staff ID. Text ordering follows PostgreSQL's database collation. Ordering is deterministic for unchanged data; separate page requests do not share a database snapshot.

Doctor items contain exactly these fields:

```json
{
  "userId": "c6631629-8cd9-477b-9194-4afce93b30c8",
  "doctorId": "bc714ca2-714d-41fb-aa0d-69ca05afed10",
  "firstName": "Ana",
  "lastName": "Perez",
  "email": "ana@example.com",
  "nationalIdentificationNumber": "01234567",
  "employeeNumber": "EMP-000001",
  "medicalLicenseNumber": "MED-12345",
  "accountStatus": "Active"
}
```

Staff items contain exactly these fields:

```json
{
  "userId": "dc21b148-1408-4fe9-a69f-b7b403f621ca",
  "staffId": "d7232528-0291-4340-939f-d53419f7a857",
  "firstName": "Ana",
  "lastName": "Perez",
  "email": "ana@example.com",
  "nationalIdentificationNumber": "01234567",
  "employeeNumber": "EMP-000002",
  "staffRole": "Receptionist",
  "accountStatus": "Active"
}
```

IDs are UUID strings, identification is a string or `null`, and role/status values are strings. Passwords, password hashes, tokens, session IDs, and unrelated internal fields are not returned.

## Example requests

Send a valid administrator bearer token with each request:

```http
GET /api/doctors?page=1&pageSize=25
GET /api/doctors?page=2&pageSize=25
GET /api/doctors?name=Ana%20Perez&email=example.com&accountStatus=Active&medicalLicenseNumber=MED
GET /api/doctors?nationalIdentificationNumber=01234567

GET /api/staff?page=1&pageSize=25
GET /api/staff?page=2&pageSize=25
GET /api/staff?name=Ana&staffRole=Receptionist&accountStatus=Active&employeeNumber=EMP
```

The development OpenAPI document and Swagger UI expose the query parameters, response item/envelope schemas, and bearer authentication requirements. See [local development](Development.md#swagger-ui) for access.
