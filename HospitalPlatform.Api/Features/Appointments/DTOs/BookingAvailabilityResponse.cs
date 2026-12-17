using System.Text.Json.Serialization;

namespace HospitalPlatform.Api.Features.Appointments.DTOs;

public record AvailabilityCalendarResponse(string Month, IReadOnlyList<DateOnly> AvailableDates);

public record DoctorAvailableSlotsResponse(Guid DoctorId, string FirstName, string LastName, List<BookingSlotResponse> Slots);

public record BookingSlotResponse(
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    [property: JsonConverter(typeof(JsonStringEnumConverter<BookingSlotStatus>))] BookingSlotStatus Status);

public enum BookingSlotStatus
{
    Available,
    Booked
}
