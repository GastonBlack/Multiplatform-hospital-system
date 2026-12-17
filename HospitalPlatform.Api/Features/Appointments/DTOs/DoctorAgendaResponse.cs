namespace HospitalPlatform.Api.Features.Appointments.DTOs;

public record DoctorAgendaResponse(
    DateOnly Date,
    IReadOnlyList<DoctorAgendaSlot> FreeSlots,
    IReadOnlyList<DoctorAppointmentResponse> Appointments);

public record DoctorAgendaSlot(DateTimeOffset StartTime, DateTimeOffset EndTime);
