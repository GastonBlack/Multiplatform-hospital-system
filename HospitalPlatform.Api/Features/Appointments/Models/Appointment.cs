using HospitalPlatform.Api.Features.Doctors.Models;
using HospitalPlatform.Api.Features.MedicalSpecialties.Models;
using HospitalPlatform.Api.Features.Patients.Models;

namespace HospitalPlatform.Api.Features.Appointments.Models;

public class Appointment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required Guid PatientId { get; set; }
    public required Guid DoctorId { get; set; }
    public required Guid MedicalSpecialtyId { get; set; }
    public required DateTimeOffset StartTime { get; set; }
    public required DateTimeOffset EndTime { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;
    public string? CancellationReason { get; set; }
    public required DateTimeOffset CreatedAt { get; set; }
    public required DateTimeOffset UpdatedAt { get; set; }
    public Doctor Doctor { get; set; } = null!;
    public Patient Patient { get; set; } = null!;
    public MedicalSpecialty MedicalSpecialty { get; set; } = null!;
}

public enum AppointmentStatus
{
    Scheduled,
    Cancelled,
    Completed
}
