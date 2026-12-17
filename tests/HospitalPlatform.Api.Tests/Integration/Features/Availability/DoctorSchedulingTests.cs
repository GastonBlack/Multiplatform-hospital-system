using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HospitalPlatform.Api.Features.Appointments.DTOs;
using HospitalPlatform.Api.Features.Appointments.Models;
using HospitalPlatform.Api.Features.Authentication.DTOs;
using HospitalPlatform.Api.Features.Availability.DTOs;
using HospitalPlatform.Api.Features.Doctors.DTOs;
using HospitalPlatform.Api.Features.MedicalSpecialties.DTOs;
using HospitalPlatform.Api.Features.Patients.DTOs;
using HospitalPlatform.Api.Features.Staff.DTOs;
using HospitalPlatform.Api.Features.Staff.Models;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Infrastructure.Persistence;
using HospitalPlatform.Api.Infrastructure.Persistence.Seeds;
using HospitalPlatform.Api.Tests.Shared.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalPlatform.Api.Tests.Integration.Features.Availability;

public class DoctorSchedulingTests
{
    private const string Password = "Ab1!_?xy";
    private const string AvailabilityPath = "/api/doctors/me/availability";
    private const string AppointmentsPath = "/api/doctors/me/appointments";

    [Fact]
    public async Task DoctorsManageTheirScheduleAndVerifiedPatientsCanBookAnAvailableSlot()
    {
        await using var factory = new HospitalApiFactory();
        await factory.InitializeAsync();
        using var administrator = CreateClient(factory);
        using var doctor = CreateClient(factory);
        using var otherDoctor = CreateClient(factory);

        using (var scope = factory.Services.CreateScope())
        {
            await DatabaseSeed.SeedAsync(scope.ServiceProvider.GetRequiredService<HospitalDbContext>(),
                scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(), Password, "90000001");
        }

        await LoginAsync(administrator, "90000001");
        var first = await RegisterDoctorAsync(administrator, "90000002");
        var second = await RegisterDoctorAsync(administrator, "90000003");
        await LoginAsync(doctor, "90000002");
        await LoginAsync(otherDoctor, "90000003");

        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            date = date.AddDays(1);

        string availability = $"{AvailabilityPath}?date={date:yyyy-MM-dd}";
        string schedule = $"{AppointmentsPath}?date={date:yyyy-MM-dd}";
        var window = new AvailabilityPeriodRequest($"{date:yyyy-MM-dd}T09:00:00-03:00", $"{date:yyyy-MM-dd}T11:00:00-03:00");

        using var forbidden = await administrator.GetAsync(schedule);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var noDate = await doctor.GetAsync(AvailabilityPath);
        Assert.Equal(HttpStatusCode.BadRequest, noDate.StatusCode);
        using var invalid = await doctor.PostAsJsonAsync(AvailabilityPath, window with { StartTime = $"{date:yyyy-MM-dd}T08:00:00-03:00" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var offsetRequired = await doctor.PostAsJsonAsync(AvailabilityPath, window with { StartTime = $"{date:yyyy-MM-dd}T09:00:00" });
        Assert.Equal(HttpStatusCode.BadRequest, offsetRequired.StatusCode);

        var writes = await Task.WhenAll(doctor.PostAsJsonAsync(AvailabilityPath, window),
            doctor.PostAsJsonAsync(AvailabilityPath, window));
        using var write1 = writes[0];
        using var write2 = writes[1];
        var created = Assert.Single(writes, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(writes, response => response.StatusCode == HttpStatusCode.Conflict);
        var period = await ReadAsync<AvailabilityPeriodResponse>(created);
        Assert.Equal(period, Assert.Single((await doctor.GetFromJsonAsync<List<AvailabilityPeriodResponse>>(availability))!));
        Assert.Empty((await otherDoctor.GetFromJsonAsync<List<AvailabilityPeriodResponse>>(availability))!);
        var periodPath = $"{AvailabilityPath}/{period.Id}";
        using var wrongDoctor = await otherDoctor.DeleteAsync(periodPath);
        Assert.Equal(HttpStatusCode.NotFound, wrongDoctor.StatusCode);

        var adjacent = window with { StartTime = window.EndTime, EndTime = $"{date:yyyy-MM-dd}T12:00:00-03:00" };
        using var adjacentResponse = await doctor.PostAsJsonAsync(AvailabilityPath, adjacent);
        Assert.Equal(HttpStatusCode.Created, adjacentResponse.StatusCode);
        var adjacentPeriod = await ReadAsync<AvailabilityPeriodResponse>(adjacentResponse);
        using var removed = await doctor.DeleteAsync($"{AvailabilityPath}/{adjacentPeriod.Id}");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        using var specialtyResponse = await administrator.PostAsJsonAsync("/api/medical-specialties",
            new MedicalSpecialtyRequest("Cardiology", true));
        var specialty = await ReadAsync<MedicalSpecialtyResponse>(specialtyResponse);
        var assignment = $"/api/doctors/{first.DoctorId}/specialties/{specialty.Id}";
        using var assigned = await administrator.PutAsync(assignment, null);
        Assert.Equal(HttpStatusCode.NoContent, assigned.StatusCode);

        using var otherSpecialtyResponse = await administrator.PostAsJsonAsync("/api/medical-specialties",
            new MedicalSpecialtyRequest("Neurology", true));
        var otherSpecialty = await ReadAsync<MedicalSpecialtyResponse>(otherSpecialtyResponse);
        var otherAssignment = $"/api/doctors/{first.DoctorId}/specialties/{otherSpecialty.Id}";
        using var otherAssigned = await administrator.PutAsync(otherAssignment, null);
        Assert.Equal(HttpStatusCode.NoContent, otherAssigned.StatusCode);

        var firstPatient = await RegisterPatientAsync(administrator, "90000004", "Ana");
        var otherPatient = await RegisterPatientAsync(administrator, "90000005", "Bruno");
        var pastStart = period.StartTime.AddDays(-14);
        var firstPastId = new Guid("10000000-0000-0000-0000-000000000001");
        var secondPastId = new Guid("20000000-0000-0000-0000-000000000002");
        var otherAppointmentId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.Appointments.AddRange(
                new Appointment
                {
                    Id = secondPastId, DoctorId = first.DoctorId, PatientId = firstPatient, MedicalSpecialtyId = specialty.Id,
                    StartTime = pastStart, EndTime = pastStart.AddMinutes(30), Status = AppointmentStatus.Cancelled,
                    CancellationReason = "Patient cancelled.", CreatedAt = now, UpdatedAt = now
                },
                new Appointment
                {
                    Id = firstPastId, DoctorId = first.DoctorId, PatientId = firstPatient, MedicalSpecialtyId = specialty.Id,
                    StartTime = pastStart, EndTime = pastStart.AddMinutes(30), Status = AppointmentStatus.Completed,
                    CreatedAt = now, UpdatedAt = now
                },
                new Appointment
                {
                    DoctorId = first.DoctorId, PatientId = firstPatient, MedicalSpecialtyId = otherSpecialty.Id,
                    StartTime = period.StartTime, EndTime = period.StartTime.AddMinutes(30), CreatedAt = now, UpdatedAt = now
                },
                new Appointment
                {
                    DoctorId = first.DoctorId, PatientId = firstPatient, MedicalSpecialtyId = specialty.Id,
                    StartTime = period.StartTime.AddMinutes(30), EndTime = period.StartTime.AddHours(1),
                    Status = AppointmentStatus.Cancelled, CreatedAt = now, UpdatedAt = now
                },
                new Appointment
                {
                    Id = otherAppointmentId, DoctorId = second.DoctorId, PatientId = otherPatient, MedicalSpecialtyId = specialty.Id,
                    StartTime = period.StartTime, EndTime = period.StartTime.AddMinutes(30), CreatedAt = now, UpdatedAt = now
                });
            await db.SaveChangesAsync();
        }

        var appointments = await doctor.GetFromJsonAsync<List<DoctorAppointmentResponse>>(schedule);
        var appointment = Assert.Single(appointments!, item => item.Status == "Scheduled");
        Assert.Equal(firstPatient, appointment.PatientId);
        Assert.Equal("Ana", appointment.PatientFirstName);
        Assert.Equal("Scheduled", appointment.Status);

        var agendaPath = $"/api/doctors/me/agenda?date={date:yyyy-MM-dd}";
        var agenda = await doctor.GetFromJsonAsync<DoctorAgendaResponse>(agendaPath);
        Assert.NotNull(agenda);
        Assert.Equal(date, agenda.Date);
        Assert.Equal(firstPatient, Assert.Single(agenda.Appointments, item => item.Status == "Scheduled").PatientId);
        Assert.Single(agenda.Appointments, item => item.Status == "Cancelled");
        Assert.Equal(
            new[] { period.StartTime.AddMinutes(30), period.StartTime.AddHours(1), period.StartTime.AddHours(1.5) },
            agenda.FreeSlots.Select(slot => slot.StartTime));
        Assert.All(agenda.FreeSlots, slot => Assert.Equal(TimeSpan.FromMinutes(30), slot.EndTime - slot.StartTime));

        var otherAgenda = await otherDoctor.GetFromJsonAsync<DoctorAgendaResponse>(agendaPath);
        Assert.NotNull(otherAgenda);
        Assert.Equal(17, otherAgenda.FreeSlots.Count);
        Assert.Equal(otherPatient, Assert.Single(otherAgenda.Appointments).PatientId);

        var partialWindow = new AvailabilityPeriodRequest($"{date:yyyy-MM-dd}T11:10:00-03:00", $"{date:yyyy-MM-dd}T12:20:00-03:00");
        using var partial = await doctor.PostAsJsonAsync(AvailabilityPath, partialWindow);
        Assert.Equal(HttpStatusCode.Created, partial.StatusCode);
        var partialAgenda = await doctor.GetFromJsonAsync<DoctorAgendaResponse>(agendaPath);
        Assert.NotNull(partialAgenda);
        Assert.Equal(period.StartTime.AddHours(2.5), partialAgenda.FreeSlots.Last().StartTime);
        Assert.Equal(4, partialAgenda.FreeSlots.Count);
        var tomorrow = $"{AppointmentsPath}?date={date.AddDays(1):yyyy-MM-dd}";
        Assert.Empty((await doctor.GetFromJsonAsync<List<DoctorAppointmentResponse>>(tomorrow))!);

        using var shrink = await doctor.PutAsJsonAsync(periodPath, window with { StartTime = $"{date:yyyy-MM-dd}T10:00:00-03:00" });
        Assert.Equal(HttpStatusCode.Conflict, shrink.StatusCode);
        using var delete = await doctor.DeleteAsync(periodPath);
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        using var unassign = await administrator.DeleteAsync(otherAssignment);
        Assert.Equal(HttpStatusCode.Conflict, unassign.StatusCode);
        using var update = await doctor.PutAsJsonAsync(periodPath, window with { EndTime = $"{date:yyyy-MM-dd}T10:30:00-03:00" });
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);

        using var patient = CreateClient(factory);
        using var anotherPatient = CreateClient(factory);
        using var receptionist = CreateClient(factory);
        using var staff = await administrator.PostAsJsonAsync("/api/staff/register", new RegisterStaffRequest
        {
            FirstName = "Test", LastName = "Receptionist", Email = "receptionist@example.test",
            NationalIdentificationNumber = "90000006", Password = Password, StaffRole = StaffRole.Receptionist
        });
        staff.EnsureSuccessStatusCode();
        await LoginAsync(receptionist, "90000006");
        await LoginAsync(patient, "90000004");
        await LoginAsync(anotherPatient, "90000005");

        const string bookingPath = "/api/appointments";
        var booking = new BookAppointmentRequest(first.DoctorId, specialty.Id, $"{date:yyyy-MM-dd}T09:30:00-03:00");
        using var pending = await patient.PostAsJsonAsync(bookingPath, booking);
        Assert.Equal(HttpStatusCode.Forbidden, pending.StatusCode);
        using var firstVerification = await receptionist.PostAsync($"/api/patients/{firstPatient}/verify-identity", null);
        using var otherVerification = await receptionist.PostAsync($"/api/patients/{otherPatient}/verify-identity", null);
        Assert.Equal(HttpStatusCode.NoContent, firstVerification.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, otherVerification.StatusCode);

        using var anonymous = CreateClient(factory);
        var mixedPath = $"{bookingPath}/available-slots?medicalSpecialtyId={specialty.Id}&date={date:yyyy-MM-dd}&doctorId={first.DoctorId}";
        var mixed = await anonymous.GetFromJsonAsync<List<DoctorAvailableSlotsResponse>>(mixedPath);
        var mixedSlots = Assert.Single(mixed!).Slots;
        Assert.Equal(new[]
        {
            new BookingSlotResponse(period.StartTime, period.StartTime.AddMinutes(30), BookingSlotStatus.Booked),
            new BookingSlotResponse(period.StartTime.AddMinutes(30), period.StartTime.AddHours(1), BookingSlotStatus.Available),
            new BookingSlotResponse(period.StartTime.AddHours(1), period.StartTime.AddHours(1.5), BookingSlotStatus.Available),
            new BookingSlotResponse(period.StartTime.AddHours(2.5), period.StartTime.AddHours(3), BookingSlotStatus.Available)
        }, mixedSlots);

        var providers = await patient.GetFromJsonAsync<List<BookableDoctorResponse>>(
            $"{bookingPath}/doctors?medicalSpecialtyId={specialty.Id}");
        Assert.Equal(first.DoctorId, Assert.Single(providers!).DoctorId);

        var slotsPath = $"{bookingPath}/slots?doctorId={first.DoctorId}&medicalSpecialtyId={specialty.Id}&date={date:yyyy-MM-dd}";
        var slots = await patient.GetFromJsonAsync<List<DoctorAgendaSlot>>(slotsPath);
        Assert.Contains(slots!, slot => slot.StartTime == period.StartTime.AddMinutes(30));

        using var offGrid = await patient.PostAsJsonAsync(bookingPath, booking with { StartTime = $"{date:yyyy-MM-dd}T09:15:00-03:00" });
        Assert.Equal(HttpStatusCode.BadRequest, offGrid.StatusCode);
        using var outsideAvailability = await patient.PostAsJsonAsync(bookingPath, booking with { StartTime = $"{date:yyyy-MM-dd}T16:00:00-03:00" });
        Assert.Equal(HttpStatusCode.Conflict, outsideAvailability.StatusCode);
        using var wrongSpecialty = await patient.PostAsJsonAsync(bookingPath, booking with { DoctorId = second.DoctorId });
        Assert.Equal(HttpStatusCode.Conflict, wrongSpecialty.StatusCode);

        var bookingAttempts = await Task.WhenAll(patient.PostAsJsonAsync(bookingPath, booking),
            anotherPatient.PostAsJsonAsync(bookingPath, booking));
        using var firstBooking = bookingAttempts[0];
        using var secondBooking = bookingAttempts[1];
        var winner = Assert.Single(bookingAttempts, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(bookingAttempts, response => response.StatusCode == HttpStatusCode.Conflict);
        var saved = await ReadAsync<PatientAppointmentResponse>(winner);
        Assert.Equal("Scheduled", saved.Status);
        Assert.Equal(TimeSpan.FromMinutes(30), saved.EndTime - saved.StartTime);
        var winnerClient = winner == firstBooking ? patient : anotherPatient;
        var loserClient = winner == firstBooking ? anotherPatient : patient;
        var myAppointmentsPath = $"{bookingPath}/me?date={date:yyyy-MM-dd}";
        var winnerAppointments = await winnerClient.GetFromJsonAsync<List<PatientAppointmentResponse>>(myAppointmentsPath);
        var loserAppointments = await loserClient.GetFromJsonAsync<List<PatientAppointmentResponse>>(myAppointmentsPath);
        Assert.Contains(winnerAppointments!, item => item.Id == saved.Id);
        Assert.DoesNotContain(loserAppointments!, item => item.Id == saved.Id);

        var patientDay = await patient.GetFromJsonAsync<List<PatientAppointmentResponse>>(myAppointmentsPath);
        Assert.NotNull(patientDay);
        Assert.DoesNotContain(patientDay, item => item.Id == otherAppointmentId || item.Id == firstPastId || item.Id == secondPastId);
        Assert.Contains(patientDay, item => item.Status == "Scheduled");

        var patientHistory = await patient.GetFromJsonAsync<List<PatientAppointmentResponse>>($"{bookingPath}/me");
        Assert.NotNull(patientHistory);
        Assert.Equal(new[] { firstPastId, secondPastId }, patientHistory.Take(2).Select(item => item.Id));
        Assert.Equal("Completed", patientHistory[0].Status);
        Assert.Equal("Cancelled", patientHistory[1].Status);
        Assert.Equal("Patient cancelled.", patientHistory[1].CancellationReason);
        Assert.Equal(patientDay.Select(item => item.Id), patientHistory.Skip(2).Select(item => item.Id));
        Assert.Equal(patientHistory.OrderBy(item => item.StartTime).ThenBy(item => item.Id).Select(item => item.Id),
            patientHistory.Select(item => item.Id));
        Assert.DoesNotContain(patientHistory, item => item.Id == otherAppointmentId);

        var otherHistory = await anotherPatient.GetFromJsonAsync<List<PatientAppointmentResponse>>($"{bookingPath}/me");
        Assert.NotNull(otherHistory);
        Assert.Contains(otherHistory, item => item.Id == otherAppointmentId);
        Assert.DoesNotContain(otherHistory, item => item.Id == firstPastId || item.Id == secondPastId);
        using var wrongRole = await doctor.GetAsync($"{bookingPath}/me");
        Assert.Equal(HttpStatusCode.Forbidden, wrongRole.StatusCode);
        using var invalidHistoryDate = await patient.GetAsync($"{bookingPath}/me?date=not-a-date");
        Assert.Equal(HttpStatusCode.BadRequest, invalidHistoryDate.StatusCode);
        var updatedSlots = await patient.GetFromJsonAsync<List<DoctorAgendaSlot>>(slotsPath);
        Assert.DoesNotContain(updatedSlots!, slot => slot.StartTime == saved.StartTime);

        using var discovery = CreateClient(factory);
        var newDate = date.AddDays(1);
        while (newDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            newDate = newDate.AddDays(1);

        using var secondAssignment = await administrator.PutAsync($"/api/doctors/{second.DoctorId}/specialties/{specialty.Id}", null);
        Assert.Equal(HttpStatusCode.NoContent, secondAssignment.StatusCode);
        using var sameDay = await otherDoctor.PostAsJsonAsync(AvailabilityPath,
            new AvailabilityPeriodRequest($"{date:yyyy-MM-dd}T09:00:00-03:00", $"{date:yyyy-MM-dd}T10:00:00-03:00"));
        Assert.Equal(HttpStatusCode.Created, sameDay.StatusCode);
        using var finalPeriod = await otherDoctor.PostAsJsonAsync(AvailabilityPath,
            new AvailabilityPeriodRequest($"{newDate:yyyy-MM-dd}T14:00:00-03:00", $"{newDate:yyyy-MM-dd}T14:30:00-03:00"));
        Assert.Equal(HttpStatusCode.Created, finalPeriod.StatusCode);

        var daily = $"{bookingPath}/available-slots?medicalSpecialtyId={specialty.Id}&date={date:yyyy-MM-dd}";
        var allDoctors = await discovery.GetFromJsonAsync<List<DoctorAvailableSlotsResponse>>(daily);
        Assert.Equal(new[] { first.DoctorId, second.DoctorId }.Order(), allDoctors!.Select(item => item.DoctorId).Order());
        var filtered = await discovery.GetFromJsonAsync<List<DoctorAvailableSlotsResponse>>($"{daily}&doctorId={first.DoctorId}");
        Assert.Equal(first.DoctorId, Assert.Single(filtered!).DoctorId);
        Assert.Equal(updatedSlots!, Assert.Single(filtered!).Slots.Where(slot => slot.Status == BookingSlotStatus.Available)
            .Select(slot => new DoctorAgendaSlot(slot.StartTime, slot.EndTime)).ToList());

        var calendarPath = $"{bookingPath}/availability-calendar?medicalSpecialtyId={specialty.Id}&month={newDate:yyyy-MM}";
        var calendar = await discovery.GetFromJsonAsync<AvailabilityCalendarResponse>(calendarPath);
        Assert.NotNull(calendar);
        Assert.Equal($"{newDate:yyyy-MM}", calendar.Month);
        Assert.Contains(newDate, calendar.AvailableDates);
        var firstCalendar = await discovery.GetFromJsonAsync<AvailabilityCalendarResponse>($"{calendarPath}&doctorId={first.DoctorId}");
        Assert.Contains(newDate, firstCalendar!.AvailableDates);

        var finalDayPath = $"{bookingPath}/available-slots?medicalSpecialtyId={specialty.Id}&date={newDate:yyyy-MM-dd}&doctorId={second.DoctorId}";
        var finalDay = await discovery.GetFromJsonAsync<List<DoctorAvailableSlotsResponse>>(finalDayPath);
        Assert.Equal(BookingSlotStatus.Available, Assert.Single(Assert.Single(finalDay!).Slots).Status);
        using var finalBooking = await patient.PostAsJsonAsync(bookingPath,
            new BookAppointmentRequest(second.DoctorId, specialty.Id, $"{newDate:yyyy-MM-dd}T14:00:00-03:00"));
        Assert.Equal(HttpStatusCode.Created, finalBooking.StatusCode);
        var fullyBooked = await discovery.GetFromJsonAsync<List<DoctorAvailableSlotsResponse>>(finalDayPath);
        Assert.Equal(second.DoctorId, Assert.Single(fullyBooked!).DoctorId);
        Assert.Equal(BookingSlotStatus.Booked, Assert.Single(Assert.Single(fullyBooked!).Slots).Status);
        using var raw = System.Text.Json.JsonDocument.Parse(await discovery.GetStringAsync(finalDayPath));
        var bookedSlot = raw.RootElement[0].GetProperty("slots")[0];
        Assert.Equal("Booked", bookedSlot.GetProperty("status").GetString());
        Assert.Equal(new[] { "endTime", "startTime", "status" },
            bookedSlot.EnumerateObject().Select(property => property.Name).Order());
        var refreshed = await discovery.GetFromJsonAsync<AvailabilityCalendarResponse>($"{calendarPath}&doctorId={second.DoctorId}");
        Assert.DoesNotContain(newDate, refreshed!.AvailableDates);

        var horizon = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
            DateTimeOffset.UtcNow, "America/Montevideo").DateTime).AddMonths(6);
        var automaticDate = horizon;
        while (automaticDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            automaticDate = automaticDate.AddDays(-1);
        var beyond = horizon.AddDays(1);
        while (beyond.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            beyond = beyond.AddDays(1);

        var automaticSlots = await discovery.GetFromJsonAsync<List<DoctorAvailableSlotsResponse>>(
            $"{bookingPath}/available-slots?medicalSpecialtyId={specialty.Id}&date={automaticDate:yyyy-MM-dd}&doctorId={first.DoctorId}");
        Assert.Equal(18, Assert.Single(automaticSlots!).Slots.Count);
        using var automaticBooking = await patient.PostAsJsonAsync(bookingPath,
            new BookAppointmentRequest(first.DoctorId, specialty.Id, $"{automaticDate:yyyy-MM-dd}T09:00:00-03:00"));
        Assert.Equal(HttpStatusCode.Created, automaticBooking.StatusCode);
        using var invalidOverride = await doctor.PostAsJsonAsync(AvailabilityPath,
            new AvailabilityPeriodRequest($"{automaticDate:yyyy-MM-dd}T10:00:00-03:00", $"{automaticDate:yyyy-MM-dd}T11:00:00-03:00"));
        Assert.Equal(HttpStatusCode.Conflict, invalidOverride.StatusCode);
        using var beyondHorizon = await patient.PostAsJsonAsync(bookingPath,
            new BookAppointmentRequest(first.DoctorId, specialty.Id, $"{beyond:yyyy-MM-dd}T09:00:00-03:00"));
        Assert.Equal(HttpStatusCode.BadRequest, beyondHorizon.StatusCode);
        var beyondSlots = await discovery.GetFromJsonAsync<List<DoctorAvailableSlotsResponse>>(
            $"{bookingPath}/available-slots?medicalSpecialtyId={specialty.Id}&date={beyond:yyyy-MM-dd}");
        Assert.Empty(beyondSlots!);

        using var inactive = await administrator.PutAsJsonAsync($"/api/medical-specialties/{specialty.Id}",
            new MedicalSpecialtyRequest("Cardiology", false));
        Assert.Equal(HttpStatusCode.NoContent, inactive.StatusCode);
        Assert.Empty((await discovery.GetFromJsonAsync<List<DoctorAvailableSlotsResponse>>(daily))!);
        var inactiveCalendar = await discovery.GetFromJsonAsync<AvailabilityCalendarResponse>(calendarPath);
        Assert.Empty(inactiveCalendar!.AvailableDates);

        using var invalidMonth = await discovery.GetAsync($"{bookingPath}/availability-calendar?medicalSpecialtyId={specialty.Id}&month=2026-13");
        using var invalidDate = await discovery.GetAsync($"{bookingPath}/available-slots?medicalSpecialtyId={specialty.Id}&date=12-21-2026");
        Assert.Equal(HttpStatusCode.BadRequest, invalidMonth.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidDate.StatusCode);
    }

    private static HttpClient CreateClient(HospitalApiFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task LoginAsync(HttpClient client, string identification)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { NationalIdentificationNumber = identification, Password = Password });
        var tokens = await ReadAsync<AuthenticationResponse>(response);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
    }

    private static async Task<RegisterDoctorResponse> RegisterDoctorAsync(HttpClient client, string identification)
    {
        using var response = await client.PostAsJsonAsync("/api/doctors/register", new RegisterDoctorRequest
        {
            FirstName = "Test", LastName = "Doctor", Email = $"doctor{identification}@example.test",
            NationalIdentificationNumber = identification, Password = Password, MedicalLicenseNumber = $"MED-{identification}"
        });
        return await ReadAsync<RegisterDoctorResponse>(response);
    }

    private static async Task<Guid> RegisterPatientAsync(HttpClient client, string identification, string firstName)
    {
        using var response = await client.PostAsJsonAsync("/api/patients/register", new RegisterPatientRequest
        {
            FirstName = firstName, LastName = "Perez", Email = $"patient{identification}@example.test",
            NationalIdentificationNumber = identification, Password = Password,
            PhoneNumber = "+598 99 123 456", DateOfBirth = new DateOnly(2000, 1, 1)
        });
        return (await ReadAsync<RegisterPatientResponse>(response)).PatientId;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) where T : class
    {
        response.EnsureSuccessStatusCode();
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>());
    }
}
