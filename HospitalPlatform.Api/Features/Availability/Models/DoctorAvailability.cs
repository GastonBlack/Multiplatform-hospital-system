using HospitalPlatform.Api.Features.Doctors.Models;

namespace HospitalPlatform.Api.Features.Availability.Models;

public class DoctorAvailability
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required Guid DoctorId { get; set; }
    public required DateTimeOffset StartTime { get; set; }
    public required DateTimeOffset EndTime { get; set; }
    public Doctor Doctor { get; set; } = null!;
}
