using HospitalPlatform.Api.Features.Appointments.DTOs;

namespace HospitalPlatform.Api.Features.Appointments.Services;

public interface IAppointmentService
{
    Task<AvailabilityCalendarResponse> GetAvailabilityCalendarAsync(Guid specialtyId, string month, Guid? doctorId, CancellationToken cancellationToken);
    Task<List<DoctorAvailableSlotsResponse>> ListAvailableSlotsAsync(Guid specialtyId, DateOnly date, Guid? doctorId, CancellationToken cancellationToken);
    Task<List<BookableDoctorResponse>> ListBookableDoctorsAsync(Guid specialtyId, CancellationToken cancellationToken);
    Task<List<DoctorAgendaSlot>> ListBookableSlotsAsync(Guid doctorId, Guid specialtyId, DateOnly date, CancellationToken cancellationToken);
    Task<List<PatientAppointmentResponse>> ListPatientAppointmentsAsync(Guid userId, DateOnly? date, CancellationToken cancellationToken);
    Task<PatientAppointmentResponse> BookAsync(Guid userId, BookAppointmentRequest request, CancellationToken cancellationToken);
    Task<DoctorAgendaResponse> GetDoctorAgendaAsync(Guid userId, DateOnly date, CancellationToken cancellationToken);
    Task<List<DoctorAppointmentResponse>> ListDoctorAppointmentsAsync(Guid userId, DateOnly date, CancellationToken cancellationToken);
    Task<bool> HasScheduledOutsideRangeAsync(Guid doctorId, DateTimeOffset oldStart, DateTimeOffset oldEnd,
        DateTimeOffset? newStart, DateTimeOffset? newEnd, CancellationToken cancellationToken);
    Task<bool> HasFutureScheduledForSpecialtyAsync(Guid doctorId, Guid specialtyId, CancellationToken cancellationToken);
}
