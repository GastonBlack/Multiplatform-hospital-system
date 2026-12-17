using System.Globalization;
using HospitalPlatform.Api.Infrastructure.Middleware.Exceptions;

namespace HospitalPlatform.Api.Infrastructure.Scheduling;

internal static class SchedulingTime
{
    public static readonly TimeSpan SlotDuration = TimeSpan.FromMinutes(30);
    public static readonly TimeZoneInfo HospitalZone = TimeZoneInfo.FindSystemTimeZoneById("America/Montevideo");

    public static (DateTimeOffset Start, DateTimeOffset End) DayRange(DateOnly date)
    {
        if (date == DateOnly.MinValue || date == DateOnly.MaxValue)
            throw new BadRequestException("Provide a valid hospital date.");

        var start = TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), HospitalZone);
        var end = TimeZoneInfo.ConvertTimeToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue), HospitalZone);
        return (start, end);
    }

    public static DateOnly HospitalDate(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, HospitalZone).DateTime);

    public static DateOnly LastBookableDate(DateTimeOffset now) => HospitalDate(now).AddMonths(6);

    public static DateTimeOffset HospitalTime(DateOnly date, int hour) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(new TimeOnly(hour, 0)), HospitalZone);

    public static DateTimeOffset ParseTimestamp(string value)
    {
        string[] formats = ["yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFK", "yyyy-MM-dd'T'HH:mmK"];
        if (!(value.EndsWith('Z') || (value.Length >= 6 && value[^6] is '+' or '-' && value[^3] == ':')) ||
            !DateTimeOffset.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var timestamp))
            throw new BadRequestException("Provide an ISO 8601 timestamp with an explicit UTC offset.");

        return timestamp.ToUniversalTime();
    }
}
