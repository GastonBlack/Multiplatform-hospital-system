using HospitalPlatform.Api.Features.Appointments.Models;
using HospitalPlatform.Api.Features.Availability.Models;
using HospitalPlatform.Api.Features.Authentication.Models;
using HospitalPlatform.Api.Features.Doctors.Models;
using HospitalPlatform.Api.Features.MedicalSpecialties.Models;
using HospitalPlatform.Api.Features.Patients.Models;
using HospitalPlatform.Api.Features.Staff.Models;
using HospitalPlatform.Api.Features.Users.Models;
using Microsoft.EntityFrameworkCore;

namespace HospitalPlatform.Api.Infrastructure.Persistence;

public class HospitalDbContext(DbContextOptions<HospitalDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<DoctorAvailability> DoctorAvailabilities => Set<DoctorAvailability>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<DoctorSpecialty> DoctorSpecialties => Set<DoctorSpecialty>();
    public DbSet<MedicalSpecialty> MedicalSpecialties => Set<MedicalSpecialty>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<EmployeeNumberRegistration> EmployeeNumbers => Set<EmployeeNumberRegistration>();
    public DbSet<AuthenticationSession> AuthenticationSessions => Set<AuthenticationSession>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasPostgresExtension("btree_gist");
        modelBuilder.HasSequence<long>("EmployeeNumberSequence").StartsAt(1).IncrementsBy(1);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HospitalDbContext).Assembly);
    }
}
