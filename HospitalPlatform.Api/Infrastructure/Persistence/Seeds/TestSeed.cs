using HospitalPlatform.Api.Features.Doctors.Models;
using HospitalPlatform.Api.Features.MedicalSpecialties.Models;
using System.Globalization;
using HospitalPlatform.Api.Features.Patients.Models;
using HospitalPlatform.Api.Features.Staff.Models;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Features.Users.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StaffProfile = HospitalPlatform.Api.Features.Staff.Models.Staff;

namespace HospitalPlatform.Api.Infrastructure.Persistence.Seeds;

public static class TestSeed
{
    // Called within DatabaseSeed's transaction and Staff table lock.
    public static async Task SeedAsync(HospitalDbContext db, IPasswordHasher<User> passwordHasher, string? password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        if (password.Length is < 6 or > 12)
            throw new ArgumentException("Test account password must be between 6 and 12 characters.", nameof(password));

        var accounts = new[]
        {
            (Identification: "80000001", FirstName: "Alice", LastName: "Doctor", Email: "alice.doctor@example.test", Profile: ProfileType.Doctor, Status: AccountStatus.Active, Role: (StaffRole?)null),
            (Identification: "80000002", FirstName: "Brian", LastName: "Doctor", Email: "brian.doctor@example.test", Profile: ProfileType.Doctor, Status: AccountStatus.Suspended, Role: (StaffRole?)null),
            (Identification: "80000003", FirstName: "Carol", LastName: "Receptionist", Email: "carol.receptionist@example.test", Profile: ProfileType.Staff, Status: AccountStatus.Active, Role: (StaffRole?)StaffRole.Receptionist),
            (Identification: "80000004", FirstName: "David", LastName: "Receptionist", Email: "david.receptionist@example.test", Profile: ProfileType.Staff, Status: AccountStatus.Deactivated, Role: (StaffRole?)StaffRole.Receptionist),
            (Identification: "80000005", FirstName: "Emma", LastName: "Administrator", Email: "emma.administrator@example.test", Profile: ProfileType.Staff, Status: AccountStatus.Active, Role: (StaffRole?)StaffRole.Administrator),
            (Identification: "80000006", FirstName: "Frank", LastName: "Patient", Email: "frank.patient@example.test", Profile: ProfileType.Patient, Status: AccountStatus.Active, Role: (StaffRole?)null),
            (Identification: "80000007", FirstName: "Grace", LastName: "Patient", Email: "grace.patient@example.test", Profile: ProfileType.Patient, Status: AccountStatus.PendingVerification, Role: (StaffRole?)null),
            (Identification: "80000008", FirstName: "Henry", LastName: "Patient", Email: "henry.patient@example.test", Profile: ProfileType.Patient, Status: AccountStatus.Suspended, Role: (StaffRole?)null)
        }.ToList();
        for (var index = 1; index <= 30; index++)
        {
            var staffRole = index % 10 == 0 ? StaffRole.Administrator : StaffRole.Receptionist;
            var staffStatus = staffRole == StaffRole.Administrator || index % 5 != 0 ? AccountStatus.Active : AccountStatus.Deactivated;
            accounts.Add(((80200000 + index).ToString(CultureInfo.InvariantCulture), "Test", $"Staff {index:D2}",
                $"staff{index:D2}@example.test", ProfileType.Staff, staffStatus, staffRole));
            accounts.Add(((80100000 + index).ToString(CultureInfo.InvariantCulture), "Test", $"Doctor {index:D2}",
                $"doctor{index:D2}@example.test", ProfileType.Doctor, index % 5 == 0 ? AccountStatus.Suspended : AccountStatus.Active, null));
            accounts.Add(((80300000 + index).ToString(CultureInfo.InvariantCulture), "Test", $"Patient {index:D2}",
                $"patient{index:D2}@example.test", ProfileType.Patient,
                index % 3 == 0 ? AccountStatus.PendingVerification : index % 5 == 0 ? AccountStatus.Suspended : AccountStatus.Active, null));
        }
        Guid? receptionistId = null;

        foreach (var account in accounts)
        {
            var existing = await db.Users.Where(user => user.Email == account.Email || user.NationalIdentificationNumber == account.Identification).ToListAsync();
            if (existing.Count != 0)
            {
                if (existing.Count == 1 && existing[0].Email == account.Email &&
                    existing[0].NationalIdentificationNumber == account.Identification && existing[0].ProfileType == account.Profile)
                {
                    if (account.Role == StaffRole.Receptionist && account.Status == AccountStatus.Active)
                        receptionistId = existing[0].Id;
                    continue;
                }
                throw new InvalidOperationException($"Test account {account.Email} conflicts with an existing account.");
            }

            var now = DateTimeOffset.UtcNow;
            var user = new User
            {
                FirstName = account.FirstName, LastName = account.LastName, Email = account.Email,
                NationalIdentificationNumber = account.Identification, ProfileType = account.Profile,
                AccountStatus = account.Status, PasswordHash = string.Empty, CreatedAt = now, UpdatedAt = now
            };
            user.PasswordHash = passwordHasher.HashPassword(user, password);
            db.Users.Add(user);
            if (account.Role == StaffRole.Receptionist && account.Status == AccountStatus.Active)
                receptionistId = user.Id;
            if (account.Profile == ProfileType.Patient)
            {
                var verified = account.Status != AccountStatus.PendingVerification;
                db.Patients.Add(new Patient
                {
                    UserId = user.Id, PhoneNumber = "+598 99 000 000", DateOfBirth = new DateOnly(1990, 1, 1),
                    IdentityVerifiedAt = verified ? now : null, IdentityVerifiedByUserId = verified ? receptionistId : null
                });
            }
            else
            {
                var employeeNumber = await UserService.RegisterEmployeeNumberAsync(db, user.Id);
                if (account.Profile == ProfileType.Doctor)
                    db.Doctors.Add(new Doctor { UserId = user.Id, EmployeeNumber = employeeNumber, MedicalLicenseNumber = $"TEST-MED-{account.Identification}" });
                else
                    db.Staff.Add(new StaffProfile { UserId = user.Id, EmployeeNumber = employeeNumber, StaffRole = account.Role!.Value });
            }
        }

        await db.SaveChangesAsync();
        await SeedMedicalSpecialtiesAsync(db);
    }

    private static async Task SeedMedicalSpecialtiesAsync(HospitalDbContext db)
    {
        (Guid Id, string Name, string[] DoctorIdentifications)[] specialties =
        [
            (new Guid("32833083-a269-4e0f-8ce7-c90ca3efe92d"), "Cardiology", ["80000001", "80100001"]),
            (new Guid("39b6fec1-6d47-4bd0-9723-404e3f3cfa90"), "General Medicine", ["80100001"]),
            (new Guid("138c8b90-156b-4d4e-8316-b956232336b3"), "Dermatology", ["80100002"]),
            (new Guid("08841b94-9067-4ad0-8d3a-e45dfad07359"), "Endocrinology", ["80100003"]),
            (new Guid("96241e64-d23c-4b6e-925a-571ae008eb40"), "Gastroenterology", ["80100004"]),
            (new Guid("39eab365-55f2-41b2-9621-37f84b2de5fc"), "Neurology", ["80100006"]),
            (new Guid("ecf9cc22-efe5-43fe-8aa8-787c6c9b5c96"), "Ophthalmology", ["80100007"]),
            (new Guid("05a0ff17-db49-434f-8374-f2923489e61d"), "Pediatrics", ["80100008"])
        ];

        foreach (var specialty in specialties)
        {
            if (!await db.MedicalSpecialties.AnyAsync(existing => existing.Id == specialty.Id))
                db.MedicalSpecialties.Add(new MedicalSpecialty { Id = specialty.Id, Name = specialty.Name });
        }
        await db.SaveChangesAsync();

        var identifications = specialties.SelectMany(specialty => specialty.DoctorIdentifications).Distinct().ToArray();
        var doctors = await (
            from doctor in db.Doctors
            join user in db.Users on doctor.UserId equals user.Id
            where user.NationalIdentificationNumber != null && identifications.Contains(user.NationalIdentificationNumber)
            select new { doctor.Id, user.NationalIdentificationNumber }
        ).ToDictionaryAsync(doctor => doctor.NationalIdentificationNumber!, doctor => doctor.Id);

        foreach (var specialty in specialties)
        {
            foreach (var identification in specialty.DoctorIdentifications)
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "DoctorSpecialties" ("DoctorId", "MedicalSpecialtyId")
                    VALUES ({doctors[identification]}, {specialty.Id})
                    ON CONFLICT ("DoctorId", "MedicalSpecialtyId") DO NOTHING
                    """);
            }
        }
    }
}
