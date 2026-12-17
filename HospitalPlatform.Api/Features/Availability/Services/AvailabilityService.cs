using HospitalPlatform.Api.Features.Appointments.Services;
using HospitalPlatform.Api.Features.Availability.DTOs;
using HospitalPlatform.Api.Features.Availability.Models;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Infrastructure.Middleware.Exceptions;
using HospitalPlatform.Api.Infrastructure.Persistence;
using HospitalPlatform.Api.Infrastructure.Scheduling;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalPlatform.Api.Features.Availability.Services;

public class AvailabilityService(HospitalDbContext db, IAppointmentService appointments) : IAvailabilityService
{
    public Task<List<AvailabilityPeriodResponse>> ListAsync(Guid userId, DateOnly date, CancellationToken cancellationToken)
    {
        var (start, end) = SchedulingTime.DayRange(date);
        return db.DoctorAvailabilities.AsNoTracking()
            .Where(period => period.Doctor.UserId == userId && period.StartTime >= start && period.StartTime < end)
            .OrderBy(period => period.StartTime)
            .Select(period => new AvailabilityPeriodResponse(period.Id, period.StartTime, period.EndTime))
            .ToListAsync(cancellationToken);
    }

    public async Task<AvailabilityPeriodResponse> CreateAsync(
        Guid userId, AvailabilityPeriodRequest request, CancellationToken cancellationToken)
    {
        var (start, end) = ParseRange(request);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var doctorId = await LockDoctorAsync(userId, cancellationToken);
        if (end <= DateTimeOffset.UtcNow)
            throw new BadRequestException("Availability must not be entirely in the past.");

        await EnsureFirstOverrideFitsAsync(doctorId, start, end, cancellationToken);
        var period = new DoctorAvailability { DoctorId = doctorId, StartTime = start, EndTime = end };
        db.DoctorAvailabilities.Add(period);
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new AvailabilityPeriodResponse(period.Id, period.StartTime, period.EndTime);
    }

    public async Task UpdateAsync(Guid userId, Guid id, AvailabilityPeriodRequest request, CancellationToken cancellationToken)
    {
        var (start, end) = ParseRange(request);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var period = await LockFuturePeriodAsync(userId, id, cancellationToken);
        if (start <= DateTimeOffset.UtcNow)
            throw new BadRequestException("Updated availability must start in the future.");

        await EnsureAppointmentsFitAsync(period, start, end, cancellationToken);
        if (SchedulingTime.HospitalDate(period.StartTime) != SchedulingTime.HospitalDate(start))
            await EnsureFirstOverrideFitsAsync(period.DoctorId, start, end, cancellationToken);
        period.StartTime = start;
        period.EndTime = end;
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var period = await LockFuturePeriodAsync(userId, id, cancellationToken);
        await EnsureAppointmentsFitAsync(period, null, null, cancellationToken);
        db.DoctorAvailabilities.Remove(period);
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<Guid> LockDoctorAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.FromSqlInterpolated(
            $"SELECT * FROM \"Users\" WHERE \"Id\" = {userId} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(cancellationToken);

        if (user is null || user.AccountStatus != AccountStatus.Active || user.ProfileType != ProfileType.Doctor)
            throw new ForbiddenException("An active doctor account is required.");

        var doctor = await db.Doctors.FromSqlInterpolated(
            $"SELECT * FROM \"Doctors\" WHERE \"UserId\" = {userId} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(cancellationToken);

        return doctor?.Id ?? throw new NotFoundException("Doctor not found.");
    }

    private async Task<DoctorAvailability> LockFuturePeriodAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var doctorId = await LockDoctorAsync(userId, cancellationToken);
        var period = await db.DoctorAvailabilities.SingleOrDefaultAsync(
            period => period.Id == id && period.DoctorId == doctorId, cancellationToken)
            ?? throw new NotFoundException("Availability period not found.");

        if (period.StartTime <= DateTimeOffset.UtcNow)
            throw new ConflictException("Only future availability can be changed.");

        return period;
    }

    private async Task EnsureFirstOverrideFitsAsync(Guid doctorId, DateTimeOffset start, DateTimeOffset end,
        CancellationToken cancellationToken)
    {
        var (dayStart, dayEnd) = SchedulingTime.DayRange(SchedulingTime.HospitalDate(start));
        var hasOverrides = await db.DoctorAvailabilities.AnyAsync(
            period => period.DoctorId == doctorId && period.StartTime >= dayStart && period.StartTime < dayEnd,
            cancellationToken);
        if (!hasOverrides && await appointments.HasScheduledOutsideRangeAsync(
                doctorId, dayStart, dayEnd, start, end, cancellationToken))
            throw new ConflictException("This change would invalidate a scheduled appointment.");
    }

    private async Task EnsureAppointmentsFitAsync(DoctorAvailability period, DateTimeOffset? start, DateTimeOffset? end,
        CancellationToken cancellationToken)
    {
        if (await appointments.HasScheduledOutsideRangeAsync(period.DoctorId, period.StartTime, period.EndTime,
                start, end, cancellationToken))
            throw new ConflictException("This change would invalidate a scheduled appointment.");
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: "EX_DoctorAvailabilities_Overlap" })
        {
            throw new ConflictException("Availability periods cannot overlap.");
        }
    }

    private static (DateTimeOffset Start, DateTimeOffset End) ParseRange(AvailabilityPeriodRequest request)
    {
        var start = SchedulingTime.ParseTimestamp(request.StartTime);
        var end = SchedulingTime.ParseTimestamp(request.EndTime);
        var localStart = TimeZoneInfo.ConvertTime(start, SchedulingTime.HospitalZone);
        var localEnd = TimeZoneInfo.ConvertTime(end, SchedulingTime.HospitalZone);

        if (end <= start || localStart.Date != localEnd.Date ||
            localStart.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
            localStart.TimeOfDay < TimeSpan.FromHours(9) || localEnd.TimeOfDay > TimeSpan.FromHours(18))
            throw new BadRequestException("Availability must fall within 09:00–18:00 on one weekday in America/Montevideo.");

        return (start, end);
    }
}
