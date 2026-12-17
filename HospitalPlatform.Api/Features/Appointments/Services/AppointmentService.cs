using System.Data;
using System.Globalization;
using HospitalPlatform.Api.Features.Appointments.DTOs;
using HospitalPlatform.Api.Features.Appointments.Models;
using HospitalPlatform.Api.Infrastructure.Persistence;
using HospitalPlatform.Api.Infrastructure.Scheduling;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Infrastructure.Middleware.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalPlatform.Api.Features.Appointments.Services;

public class AppointmentService(HospitalDbContext db) : IAppointmentService
{
    public Task<List<BookableDoctorResponse>> ListBookableDoctorsAsync(Guid specialtyId, CancellationToken cancellationToken)
    {
        return BookableDoctors(specialtyId).ToListAsync(cancellationToken);
    }

    private IQueryable<BookableDoctorResponse> BookableDoctors(Guid specialtyId, Guid? doctorId = null)
    {
        return (
            from assignment in db.DoctorSpecialties.AsNoTracking()
            join user in db.Users on assignment.Doctor.UserId equals user.Id
            where assignment.MedicalSpecialtyId == specialtyId && assignment.MedicalSpecialty.IsActive &&
                user.AccountStatus == AccountStatus.Active && (doctorId == null || assignment.DoctorId == doctorId)
            orderby user.LastName, user.FirstName, assignment.DoctorId
            select new BookableDoctorResponse(assignment.DoctorId, user.FirstName, user.LastName)
        );
    }

    public async Task<AvailabilityCalendarResponse> GetAvailabilityCalendarAsync(Guid specialtyId, string month,
        Guid? doctorId, CancellationToken cancellationToken)
    {
        if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var firstDay) ||
            firstDay == DateOnly.MinValue || firstDay == new DateOnly(9999, 12, 1))
            throw new BadRequestException("Provide a supported month in YYYY-MM format.");

        var now = DateTimeOffset.UtcNow;
        var today = SchedulingTime.HospitalDate(now);
        var lastDay = SchedulingTime.LastBookableDate(now);
        var nextMonth = firstDay.AddMonths(1);
        var from = firstDay > today ? firstDay : today;
        var through = nextMonth.AddDays(-1) < lastDay ? nextMonth.AddDays(-1) : lastDay;
        if (from > through)
            return new AvailabilityCalendarResponse(month, []);

        var (start, _) = SchedulingTime.DayRange(from);
        var (_, end) = SchedulingTime.DayRange(through);
        var availability = await LoadBookableAvailabilityAsync(specialtyId, doctorId, start, end, cancellationToken);
        var occupied = availability.Occupied.ToLookup(item => item.DoctorId, item => item.Slot);
        var periods = availability.Periods.ToLookup(
            item => (item.DoctorId, SchedulingTime.HospitalDate(item.Slot.StartTime)), item => item.Slot);
        var dates = Enumerable.Range(from.DayNumber, through.DayNumber - from.DayNumber + 1)
            .Select(DateOnly.FromDayNumber)
            .Where(date => availability.Doctors.Any(doctor => CalculateSlots(
                date, periods[(doctor.DoctorId, date)].ToList(), occupied[doctor.DoctorId], now)
                .Any(slot => slot.Status == BookingSlotStatus.Available)))
            .ToList();

        return new AvailabilityCalendarResponse(month, dates);
    }

    public async Task<List<DoctorAvailableSlotsResponse>> ListAvailableSlotsAsync(Guid specialtyId, DateOnly date,
        Guid? doctorId, CancellationToken cancellationToken)
    {
        var (start, end) = SchedulingTime.DayRange(date);
        var availability = await LoadBookableAvailabilityAsync(specialtyId, doctorId, start, end, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var periods = availability.Periods.ToLookup(item => item.DoctorId, item => item.Slot);
        var occupied = availability.Occupied.ToLookup(item => item.DoctorId, item => item.Slot);

        return availability.Doctors.Select(doctor => new DoctorAvailableSlotsResponse(
                doctor.DoctorId, doctor.FirstName, doctor.LastName,
                CalculateSlots(date, periods[doctor.DoctorId].ToList(), occupied[doctor.DoctorId], now).ToList()))
            .Where(doctor => doctor.Slots.Count > 0)
            .ToList();
    }

    public async Task<List<DoctorAgendaSlot>> ListBookableSlotsAsync(Guid doctorId, Guid specialtyId, DateOnly date,
        CancellationToken cancellationToken)
    {
        var doctors = await ListAvailableSlotsAsync(specialtyId, date, doctorId, cancellationToken);
        return doctors.Count == 0 ? [] : FreeSlots(doctors[0].Slots);
    }

    private async Task<(List<BookableDoctorResponse> Doctors, List<DoctorSlotRange> Periods, List<DoctorSlotRange> Occupied)>
        LoadBookableAvailabilityAsync(Guid specialtyId, Guid? doctorId, DateTimeOffset start, DateTimeOffset end,
            CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var doctors = await BookableDoctors(specialtyId, doctorId)
            .ToListAsync(cancellationToken);

        if (doctors.Count == 0)
            return (doctors, [], []);

        var doctorIds = doctors.Select(doctor => doctor.DoctorId).ToArray();
        var periods = await db.DoctorAvailabilities.AsNoTracking()
            .Where(period => doctorIds.Contains(period.DoctorId) && period.StartTime >= start && period.StartTime < end)
            .Select(period => new DoctorSlotRange(period.DoctorId, new DoctorAgendaSlot(period.StartTime, period.EndTime)))
            .ToListAsync(cancellationToken);
        var occupied = await db.Appointments.AsNoTracking()
            .Where(appointment => doctorIds.Contains(appointment.DoctorId) && appointment.Status == AppointmentStatus.Scheduled &&
                appointment.StartTime < end && start < appointment.EndTime)
            .Select(appointment => new DoctorSlotRange(appointment.DoctorId,
                new DoctorAgendaSlot(appointment.StartTime, appointment.EndTime)))
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return (doctors, periods, occupied);
    }

    private sealed record DoctorSlotRange(Guid DoctorId, DoctorAgendaSlot Slot);

    public Task<List<PatientAppointmentResponse>> ListPatientAppointmentsAsync(Guid userId, DateOnly? date,
        CancellationToken cancellationToken)
    {
        var appointments = db.Appointments.AsNoTracking()
            .Where(appointment => appointment.Patient.UserId == userId);

        if (date is { } hospitalDate)
        {
            var (start, end) = SchedulingTime.DayRange(hospitalDate);
            appointments = appointments.Where(appointment => appointment.StartTime >= start && appointment.StartTime < end);
        }

        return (
            from appointment in appointments
            join doctor in db.Users on appointment.Doctor.UserId equals doctor.Id
            orderby appointment.StartTime, appointment.Id
            select new PatientAppointmentResponse(appointment.Id, appointment.DoctorId, doctor.FirstName, doctor.LastName,
                appointment.MedicalSpecialtyId, appointment.MedicalSpecialty.Name, appointment.StartTime, appointment.EndTime,
                appointment.Status.ToString(), appointment.CancellationReason)
        ).ToListAsync(cancellationToken);
    }

    public async Task<PatientAppointmentResponse> BookAsync(Guid userId, BookAppointmentRequest request, CancellationToken cancellationToken)
    {
        if (request.DoctorId == Guid.Empty || request.MedicalSpecialtyId == Guid.Empty)
            throw new BadRequestException("A doctor and medical specialty are required.");

        var start = SchedulingTime.ParseTimestamp(request.StartTime);
        var localStart = TimeZoneInfo.ConvertTime(start, SchedulingTime.HospitalZone);
        if (localStart.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
            localStart.Hour is < 9 or >= 18 || localStart.TimeOfDay.Ticks % SchedulingTime.SlotDuration.Ticks != 0)
            throw new BadRequestException("Choose a half-hour slot between 09:00 and 18:00 on a weekday in America/Montevideo.");

        var end = start + SchedulingTime.SlotDuration;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var doctorUserId = await db.Doctors.Where(doctor => doctor.Id == request.DoctorId)
            .Select(doctor => (Guid?)doctor.UserId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Doctor not found.");

        var users = await db.Users.FromSqlInterpolated(
            $"SELECT * FROM \"Users\" WHERE \"Id\" IN ({userId}, {doctorUserId}) ORDER BY \"Id\" FOR SHARE")
            .AsNoTracking().ToListAsync(cancellationToken);
        var patientUser = users.SingleOrDefault(user => user.Id == userId);
        if (patientUser is null || patientUser.AccountStatus != AccountStatus.Active || patientUser.ProfileType != ProfileType.Patient)
            throw new ForbiddenException("An active patient account is required.");

        var patient = await db.Patients.AsNoTracking().SingleOrDefaultAsync(patient => patient.UserId == userId, cancellationToken);
        if (patient?.IdentityVerifiedAt is null)
            throw new ForbiddenException("Patient identity must be verified before booking.");

        var doctorUser = users.Single(user => user.Id == doctorUserId);
        var specialty = await db.MedicalSpecialties.FromSqlInterpolated(
            $"SELECT * FROM \"MedicalSpecialties\" WHERE \"Id\" = {request.MedicalSpecialtyId} FOR SHARE")
            .AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Medical specialty not found.");
        var doctor = await db.Doctors.FromSqlInterpolated(
            $"SELECT * FROM \"Doctors\" WHERE \"Id\" = {request.DoctorId} FOR UPDATE")
            .AsNoTracking().SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Doctor not found.");

        if (doctor.UserId != doctorUserId || doctorUser.AccountStatus != AccountStatus.Active || !specialty.IsActive ||
            !await db.DoctorSpecialties.AnyAsync(
                assignment => assignment.DoctorId == doctor.Id && assignment.MedicalSpecialtyId == specialty.Id, cancellationToken))
            throw new ConflictException("The doctor and specialty are no longer available for booking.");

        var now = DateTimeOffset.UtcNow;
        if (start <= now)
            throw new BadRequestException("The appointment must start in the future.");

        var date = SchedulingTime.HospitalDate(start);
        if (date > SchedulingTime.LastBookableDate(now))
            throw new BadRequestException("The appointment must be within the next six months.");

        var (dayStart, dayEnd) = SchedulingTime.DayRange(date);
        var periods = await db.DoctorAvailabilities.AsNoTracking()
            .Where(period => period.DoctorId == doctor.Id && period.StartTime >= dayStart && period.StartTime < dayEnd)
            .Select(period => new DoctorAgendaSlot(period.StartTime, period.EndTime))
            .ToListAsync(cancellationToken);
        if (periods.Count > 0 && !periods.Any(period => period.StartTime <= start && end <= period.EndTime))
            throw new ConflictException("The requested slot is outside the doctor's availability.");

        if (await db.Appointments.AnyAsync(appointment => appointment.DoctorId == doctor.Id &&
            appointment.Status == AppointmentStatus.Scheduled && start < appointment.EndTime && appointment.StartTime < end, cancellationToken))
            throw new ConflictException("The requested slot is already booked.");

        var booking = new Appointment
        {
            PatientId = patient.Id, DoctorId = doctor.Id, MedicalSpecialtyId = specialty.Id,
            StartTime = start, EndTime = end, CreatedAt = now, UpdatedAt = now
        };

        db.Appointments.Add(booking);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: "EX_Appointments_ScheduledOverlap" })
        {
            throw new ConflictException("The requested slot is already booked.");
        }

        await transaction.CommitAsync(cancellationToken);
        return new PatientAppointmentResponse(booking.Id, doctor.Id, doctorUser.FirstName, doctorUser.LastName,
            specialty.Id, specialty.Name, start, end, booking.Status.ToString(), booking.CancellationReason);
    }

    public async Task<DoctorAgendaResponse> GetDoctorAgendaAsync(Guid userId, DateOnly date, CancellationToken cancellationToken)
    {
        var (dayStart, dayEnd) = SchedulingTime.DayRange(date);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var appointments = await ListDoctorAppointmentsAsync(userId, date, cancellationToken);
        var periods = await db.DoctorAvailabilities.AsNoTracking()
            .Where(period => period.Doctor.UserId == userId && period.StartTime >= dayStart && period.StartTime < dayEnd)
            .Select(period => new DoctorAgendaSlot(period.StartTime, period.EndTime))
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var occupied = appointments.Where(appointment => appointment.Status == nameof(AppointmentStatus.Scheduled))
            .Select(appointment => new DoctorAgendaSlot(appointment.StartTime, appointment.EndTime));
        return new DoctorAgendaResponse(date, FreeSlots(CalculateSlots(date, periods, occupied, DateTimeOffset.UtcNow)), appointments);
    }

    private static List<DoctorAgendaSlot> FreeSlots(IEnumerable<BookingSlotResponse> slots) =>
        slots.Where(slot => slot.Status == BookingSlotStatus.Available)
            .Select(slot => new DoctorAgendaSlot(slot.StartTime, slot.EndTime)).ToList();

    private static IEnumerable<BookingSlotResponse> CalculateSlots(DateOnly date, List<DoctorAgendaSlot> periods,
        IEnumerable<DoctorAgendaSlot> scheduled, DateTimeOffset now)
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
            date < SchedulingTime.HospitalDate(now) || date > SchedulingTime.LastBookableDate(now))
            yield break;

        var opening = SchedulingTime.HospitalTime(date, 9);
        var closing = SchedulingTime.HospitalTime(date, 18);
        var duration = SchedulingTime.SlotDuration;
        for (var start = opening; start < closing; start += duration)
        {
            var end = start + duration;
            if (start > now &&
                end <= closing &&
                (periods.Count == 0 || periods.Any(period => period.StartTime <= start && end <= period.EndTime)))
            {
                var status = scheduled.Any(appointment => start < appointment.EndTime && appointment.StartTime < end)
                    ? BookingSlotStatus.Booked
                    : BookingSlotStatus.Available;
                yield return new BookingSlotResponse(start, end, status);
            }
        }
    }

    public async Task<List<DoctorAppointmentResponse>> ListDoctorAppointmentsAsync(Guid userId, DateOnly date, CancellationToken cancellationToken)
    {
        var (start, end) = SchedulingTime.DayRange(date);
        return await (
            from appointment in db.Appointments.AsNoTracking()
            join user in db.Users on appointment.Patient.UserId equals user.Id
            where appointment.Doctor.UserId == userId && appointment.StartTime >= start && appointment.StartTime < end
            orderby appointment.StartTime, appointment.Id
            select new DoctorAppointmentResponse(
                appointment.Id, appointment.PatientId, user.FirstName, user.LastName,
                appointment.MedicalSpecialtyId, appointment.MedicalSpecialty.Name,
                appointment.StartTime, appointment.EndTime, appointment.Status.ToString())
        ).ToListAsync(cancellationToken);
    }

    public Task<bool> HasScheduledOutsideRangeAsync(Guid doctorId, DateTimeOffset oldStart, DateTimeOffset oldEnd,
        DateTimeOffset? newStart, DateTimeOffset? newEnd, CancellationToken cancellationToken)
    {
        return db.Appointments.AnyAsync(appointment =>
            appointment.DoctorId == doctorId && appointment.Status == AppointmentStatus.Scheduled &&
            appointment.StartTime >= oldStart && appointment.EndTime <= oldEnd &&
            (newStart == null || newEnd == null || appointment.StartTime < newStart || appointment.EndTime > newEnd),
            cancellationToken);
    }

    public Task<bool> HasFutureScheduledForSpecialtyAsync(Guid doctorId, Guid specialtyId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        return db.Appointments.AnyAsync(appointment =>
            appointment.DoctorId == doctorId && appointment.MedicalSpecialtyId == specialtyId &&
            appointment.Status == AppointmentStatus.Scheduled && appointment.StartTime > now, cancellationToken);
    }
}
