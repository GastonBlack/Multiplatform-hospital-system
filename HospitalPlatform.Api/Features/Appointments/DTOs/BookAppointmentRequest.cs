using System.ComponentModel.DataAnnotations;

namespace HospitalPlatform.Api.Features.Appointments.DTOs;

public record BookAppointmentRequest(Guid DoctorId, Guid MedicalSpecialtyId, [Required] string StartTime);

public record PatientAppointmentResponse(
    Guid Id, Guid DoctorId, string DoctorFirstName, string DoctorLastName,
    Guid MedicalSpecialtyId, string MedicalSpecialtyName, DateTimeOffset StartTime, DateTimeOffset EndTime,
    string Status, string? CancellationReason);

public record BookableDoctorResponse(Guid DoctorId, string FirstName, string LastName);
