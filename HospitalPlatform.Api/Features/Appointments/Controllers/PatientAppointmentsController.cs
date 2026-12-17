using System.Globalization;
using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HospitalPlatform.Api.Features.Appointments.DTOs;
using HospitalPlatform.Api.Features.Appointments.Services;
using HospitalPlatform.Api.Infrastructure.Middleware.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalPlatform.Api.Features.Appointments.Controllers;

[ApiController]
[Route("api/appointments")]
[Authorize]
[Authorize(Roles = "Patient")]
public class PatientAppointmentsController(IAppointmentService service) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("doctors")]
    public Task<List<BookableDoctorResponse>> ListDoctors(
        [FromQuery, Required] Guid? medicalSpecialtyId, CancellationToken cancellationToken)
    {
        return service.ListBookableDoctorsAsync(medicalSpecialtyId!.Value, cancellationToken);
    }

    [AllowAnonymous]
    [HttpGet("slots")]
    public Task<List<DoctorAgendaSlot>> ListSlots(
        [FromQuery, Required] Guid? doctorId, [FromQuery, Required] Guid? medicalSpecialtyId,
        [FromQuery, Required] DateOnly? date, CancellationToken cancellationToken)
    {
        return service.ListBookableSlotsAsync(doctorId!.Value, medicalSpecialtyId!.Value, date!.Value, cancellationToken);
    }

    [AllowAnonymous]
    [HttpGet("availability-calendar")]
    public Task<AvailabilityCalendarResponse> GetAvailabilityCalendar(
        [FromQuery, Required] Guid? medicalSpecialtyId, [FromQuery, Required] string month,
        [FromQuery] Guid? doctorId, CancellationToken cancellationToken)
    {
        return service.GetAvailabilityCalendarAsync(medicalSpecialtyId!.Value, month, doctorId, cancellationToken);
    }

    [AllowAnonymous]
    [HttpGet("available-slots")]
    public Task<List<DoctorAvailableSlotsResponse>> ListAvailableSlots(
        [FromQuery, Required] Guid? medicalSpecialtyId, [FromQuery, Required] string date,
        [FromQuery] Guid? doctorId, CancellationToken cancellationToken)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            throw new BadRequestException("Provide a date in YYYY-MM-DD format.");

        return service.ListAvailableSlotsAsync(medicalSpecialtyId!.Value, day, doctorId, cancellationToken);
    }

    [HttpGet("me")]
    public Task<List<PatientAppointmentResponse>> ListMine([FromQuery] DateOnly? date, CancellationToken cancellationToken)
    {
        return service.ListPatientAppointmentsAsync(CurrentUserId, date, cancellationToken);
    }

    [HttpPost]
    [ProducesResponseType<PatientAppointmentResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PatientAppointmentResponse>> Book(BookAppointmentRequest request, CancellationToken cancellationToken)
    {
        return StatusCode(StatusCodes.Status201Created, await service.BookAsync(CurrentUserId, request, cancellationToken));
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
