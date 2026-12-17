namespace HospitalPlatform.Api.Features.Appointments.DTOs;

public record DoctorAppointmentResponse(
    Guid Id,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    Guid MedicalSpecialtyId,
    string MedicalSpecialtyName,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    string Status);
