using System.ComponentModel.DataAnnotations;

namespace HospitalPlatform.Api.Features.Availability.DTOs;

public record AvailabilityPeriodRequest(
    [Required] string StartTime,
    [Required] string EndTime);

public record AvailabilityPeriodResponse(Guid Id, DateTimeOffset StartTime, DateTimeOffset EndTime);
