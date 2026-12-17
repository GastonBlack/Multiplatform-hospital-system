# Test User Directory

All 98 synthetic accounts defined by [TestSeed.cs](../HospitalPlatform.Api/Infrastructure/Persistence/Seeds/TestSeed.cs), including its generated accounts. There are 32 doctors, 33 staff members, and 33 patients. The initial administrator is separate and brings a fresh seeded database to 99 accounts.

Login uses **National ID + password**, not email or a separate username. New test accounts use `TEST_ACCOUNT_PASSWORD` from the local `.env` (or `DatabaseSeed:Test:Password` in host user-secrets). Passwords are intentionally not listed here.

This is a readable seed catalog, not a live database export. Existing accounts retain their passwords, names, roles, and statuses when the seed is repeated, so manually changed records may differ. Employee numbers and database IDs are generated and are not fixed in this catalog.

To populate the test accounts with Docker, set `SEED_TEST_DATA=true` in `.env` and run:

```powershell
docker compose run --rm api-init
```

## Doctors

| Label | Name | National ID / login | Email | Profile | Role | Account status |
| --- | --- | --- | --- | --- | --- | --- |
| TestUser 01 | Alice Doctor | `80000001` | alice.doctor@example.test | Doctor | Doctor | Active |
| TestUser 02 | Brian Doctor | `80000002` | brian.doctor@example.test | Doctor | Doctor | Suspended |
| TestUser 10 | Test Doctor 01 | `80100001` | doctor01@example.test | Doctor | Doctor | Active |
| TestUser 13 | Test Doctor 02 | `80100002` | doctor02@example.test | Doctor | Doctor | Active |
| TestUser 16 | Test Doctor 03 | `80100003` | doctor03@example.test | Doctor | Doctor | Active |
| TestUser 19 | Test Doctor 04 | `80100004` | doctor04@example.test | Doctor | Doctor | Active |
| TestUser 22 | Test Doctor 05 | `80100005` | doctor05@example.test | Doctor | Doctor | Suspended |
| TestUser 25 | Test Doctor 06 | `80100006` | doctor06@example.test | Doctor | Doctor | Active |
| TestUser 28 | Test Doctor 07 | `80100007` | doctor07@example.test | Doctor | Doctor | Active |
| TestUser 31 | Test Doctor 08 | `80100008` | doctor08@example.test | Doctor | Doctor | Active |
| TestUser 34 | Test Doctor 09 | `80100009` | doctor09@example.test | Doctor | Doctor | Active |
| TestUser 37 | Test Doctor 10 | `80100010` | doctor10@example.test | Doctor | Doctor | Suspended |
| TestUser 40 | Test Doctor 11 | `80100011` | doctor11@example.test | Doctor | Doctor | Active |
| TestUser 43 | Test Doctor 12 | `80100012` | doctor12@example.test | Doctor | Doctor | Active |
| TestUser 46 | Test Doctor 13 | `80100013` | doctor13@example.test | Doctor | Doctor | Active |
| TestUser 49 | Test Doctor 14 | `80100014` | doctor14@example.test | Doctor | Doctor | Active |
| TestUser 52 | Test Doctor 15 | `80100015` | doctor15@example.test | Doctor | Doctor | Suspended |
| TestUser 55 | Test Doctor 16 | `80100016` | doctor16@example.test | Doctor | Doctor | Active |
| TestUser 58 | Test Doctor 17 | `80100017` | doctor17@example.test | Doctor | Doctor | Active |
| TestUser 61 | Test Doctor 18 | `80100018` | doctor18@example.test | Doctor | Doctor | Active |
| TestUser 64 | Test Doctor 19 | `80100019` | doctor19@example.test | Doctor | Doctor | Active |
| TestUser 67 | Test Doctor 20 | `80100020` | doctor20@example.test | Doctor | Doctor | Suspended |
| TestUser 70 | Test Doctor 21 | `80100021` | doctor21@example.test | Doctor | Doctor | Active |
| TestUser 73 | Test Doctor 22 | `80100022` | doctor22@example.test | Doctor | Doctor | Active |
| TestUser 76 | Test Doctor 23 | `80100023` | doctor23@example.test | Doctor | Doctor | Active |
| TestUser 79 | Test Doctor 24 | `80100024` | doctor24@example.test | Doctor | Doctor | Active |
| TestUser 82 | Test Doctor 25 | `80100025` | doctor25@example.test | Doctor | Doctor | Suspended |
| TestUser 85 | Test Doctor 26 | `80100026` | doctor26@example.test | Doctor | Doctor | Active |
| TestUser 88 | Test Doctor 27 | `80100027` | doctor27@example.test | Doctor | Doctor | Active |
| TestUser 91 | Test Doctor 28 | `80100028` | doctor28@example.test | Doctor | Doctor | Active |
| TestUser 94 | Test Doctor 29 | `80100029` | doctor29@example.test | Doctor | Doctor | Active |
| TestUser 97 | Test Doctor 30 | `80100030` | doctor30@example.test | Doctor | Doctor | Suspended |

## Staff

| Label | Name | National ID / login | Email | Profile | Role | Account status |
| --- | --- | --- | --- | --- | --- | --- |
| TestUser 03 | Carol Receptionist | `80000003` | carol.receptionist@example.test | Staff | Receptionist | Active |
| TestUser 04 | David Receptionist | `80000004` | david.receptionist@example.test | Staff | Receptionist | Deactivated |
| TestUser 05 | Emma Administrator | `80000005` | emma.administrator@example.test | Staff | Administrator | Active |
| TestUser 09 | Test Staff 01 | `80200001` | staff01@example.test | Staff | Receptionist | Active |
| TestUser 12 | Test Staff 02 | `80200002` | staff02@example.test | Staff | Receptionist | Active |
| TestUser 15 | Test Staff 03 | `80200003` | staff03@example.test | Staff | Receptionist | Active |
| TestUser 18 | Test Staff 04 | `80200004` | staff04@example.test | Staff | Receptionist | Active |
| TestUser 21 | Test Staff 05 | `80200005` | staff05@example.test | Staff | Receptionist | Deactivated |
| TestUser 24 | Test Staff 06 | `80200006` | staff06@example.test | Staff | Receptionist | Active |
| TestUser 27 | Test Staff 07 | `80200007` | staff07@example.test | Staff | Receptionist | Active |
| TestUser 30 | Test Staff 08 | `80200008` | staff08@example.test | Staff | Receptionist | Active |
| TestUser 33 | Test Staff 09 | `80200009` | staff09@example.test | Staff | Receptionist | Active |
| TestUser 36 | Test Staff 10 | `80200010` | staff10@example.test | Staff | Administrator | Active |
| TestUser 39 | Test Staff 11 | `80200011` | staff11@example.test | Staff | Receptionist | Active |
| TestUser 42 | Test Staff 12 | `80200012` | staff12@example.test | Staff | Receptionist | Active |
| TestUser 45 | Test Staff 13 | `80200013` | staff13@example.test | Staff | Receptionist | Active |
| TestUser 48 | Test Staff 14 | `80200014` | staff14@example.test | Staff | Receptionist | Active |
| TestUser 51 | Test Staff 15 | `80200015` | staff15@example.test | Staff | Receptionist | Deactivated |
| TestUser 54 | Test Staff 16 | `80200016` | staff16@example.test | Staff | Receptionist | Active |
| TestUser 57 | Test Staff 17 | `80200017` | staff17@example.test | Staff | Receptionist | Active |
| TestUser 60 | Test Staff 18 | `80200018` | staff18@example.test | Staff | Receptionist | Active |
| TestUser 63 | Test Staff 19 | `80200019` | staff19@example.test | Staff | Receptionist | Active |
| TestUser 66 | Test Staff 20 | `80200020` | staff20@example.test | Staff | Administrator | Active |
| TestUser 69 | Test Staff 21 | `80200021` | staff21@example.test | Staff | Receptionist | Active |
| TestUser 72 | Test Staff 22 | `80200022` | staff22@example.test | Staff | Receptionist | Active |
| TestUser 75 | Test Staff 23 | `80200023` | staff23@example.test | Staff | Receptionist | Active |
| TestUser 78 | Test Staff 24 | `80200024` | staff24@example.test | Staff | Receptionist | Active |
| TestUser 81 | Test Staff 25 | `80200025` | staff25@example.test | Staff | Receptionist | Deactivated |
| TestUser 84 | Test Staff 26 | `80200026` | staff26@example.test | Staff | Receptionist | Active |
| TestUser 87 | Test Staff 27 | `80200027` | staff27@example.test | Staff | Receptionist | Active |
| TestUser 90 | Test Staff 28 | `80200028` | staff28@example.test | Staff | Receptionist | Active |
| TestUser 93 | Test Staff 29 | `80200029` | staff29@example.test | Staff | Receptionist | Active |
| TestUser 96 | Test Staff 30 | `80200030` | staff30@example.test | Staff | Administrator | Active |

## Patients

| Label | Name | National ID / login | Email | Profile | Role | Account status |
| --- | --- | --- | --- | --- | --- | --- |
| TestUser 06 | Frank Patient | `80000006` | frank.patient@example.test | Patient | Patient | Active |
| TestUser 07 | Grace Patient | `80000007` | grace.patient@example.test | Patient | Patient | PendingVerification |
| TestUser 08 | Henry Patient | `80000008` | henry.patient@example.test | Patient | Patient | Suspended |
| TestUser 11 | Test Patient 01 | `80300001` | patient01@example.test | Patient | Patient | Active |
| TestUser 14 | Test Patient 02 | `80300002` | patient02@example.test | Patient | Patient | Active |
| TestUser 17 | Test Patient 03 | `80300003` | patient03@example.test | Patient | Patient | PendingVerification |
| TestUser 20 | Test Patient 04 | `80300004` | patient04@example.test | Patient | Patient | Active |
| TestUser 23 | Test Patient 05 | `80300005` | patient05@example.test | Patient | Patient | Suspended |
| TestUser 26 | Test Patient 06 | `80300006` | patient06@example.test | Patient | Patient | PendingVerification |
| TestUser 29 | Test Patient 07 | `80300007` | patient07@example.test | Patient | Patient | Active |
| TestUser 32 | Test Patient 08 | `80300008` | patient08@example.test | Patient | Patient | Active |
| TestUser 35 | Test Patient 09 | `80300009` | patient09@example.test | Patient | Patient | PendingVerification |
| TestUser 38 | Test Patient 10 | `80300010` | patient10@example.test | Patient | Patient | Suspended |
| TestUser 41 | Test Patient 11 | `80300011` | patient11@example.test | Patient | Patient | Active |
| TestUser 44 | Test Patient 12 | `80300012` | patient12@example.test | Patient | Patient | PendingVerification |
| TestUser 47 | Test Patient 13 | `80300013` | patient13@example.test | Patient | Patient | Active |
| TestUser 50 | Test Patient 14 | `80300014` | patient14@example.test | Patient | Patient | Active |
| TestUser 53 | Test Patient 15 | `80300015` | patient15@example.test | Patient | Patient | PendingVerification |
| TestUser 56 | Test Patient 16 | `80300016` | patient16@example.test | Patient | Patient | Active |
| TestUser 59 | Test Patient 17 | `80300017` | patient17@example.test | Patient | Patient | Active |
| TestUser 62 | Test Patient 18 | `80300018` | patient18@example.test | Patient | Patient | PendingVerification |
| TestUser 65 | Test Patient 19 | `80300019` | patient19@example.test | Patient | Patient | Active |
| TestUser 68 | Test Patient 20 | `80300020` | patient20@example.test | Patient | Patient | Suspended |
| TestUser 71 | Test Patient 21 | `80300021` | patient21@example.test | Patient | Patient | PendingVerification |
| TestUser 74 | Test Patient 22 | `80300022` | patient22@example.test | Patient | Patient | Active |
| TestUser 77 | Test Patient 23 | `80300023` | patient23@example.test | Patient | Patient | Active |
| TestUser 80 | Test Patient 24 | `80300024` | patient24@example.test | Patient | Patient | PendingVerification |
| TestUser 83 | Test Patient 25 | `80300025` | patient25@example.test | Patient | Patient | Suspended |
| TestUser 86 | Test Patient 26 | `80300026` | patient26@example.test | Patient | Patient | Active |
| TestUser 89 | Test Patient 27 | `80300027` | patient27@example.test | Patient | Patient | PendingVerification |
| TestUser 92 | Test Patient 28 | `80300028` | patient28@example.test | Patient | Patient | Active |
| TestUser 95 | Test Patient 29 | `80300029` | patient29@example.test | Patient | Patient | Active |
| TestUser 98 | Test Patient 30 | `80300030` | patient30@example.test | Patient | Patient | PendingVerification |

## Initial administrator

| Name | National ID / login | Email | Profile | Role | Initial status |
| --- | --- | --- | --- | --- | --- |
| Default Administrator | `ADMIN_IDENTIFICATION_NUMBER` from `.env` | administrator0101@gmail.com | Staff | Administrator | Active |

The initial administrator uses `ADMIN_PASSWORD`, not `TEST_ACCOUNT_PASSWORD`. Its actual identification and password come from local configuration and are not published here. This account is created only when no Administrator profile exists; the seed does not reset an existing administrator.

## Seeded medical specialties

| Specialty | Doctors |
| --- | --- |
| Cardiology | Alice Doctor (`80000001`), Test Doctor 01 (`80100001`) |
| General Medicine | Test Doctor 01 (`80100001`) |
| Dermatology | Test Doctor 02 (`80100002`) |
| Endocrinology | Test Doctor 03 (`80100003`) |
| Gastroenterology | Test Doctor 04 (`80100004`) |
| Neurology | Test Doctor 06 (`80100006`) |
| Ophthalmology | Test Doctor 07 (`80100007`) |
| Pediatrics | Test Doctor 08 (`80100008`) |

Eligible seed doctors are available automatically on weekdays from 09:00 to 18:00 in America/Montevideo, up to six months ahead. Frank Patient (`80000006`) is active and already verified.
