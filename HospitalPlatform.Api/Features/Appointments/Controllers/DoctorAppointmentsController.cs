using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HospitalPlatform.Api.Features.Appointments.DTOs;
using HospitalPlatform.Api.Features.Appointments.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalPlatform.Api.Features.Appointments.Controllers;

[ApiController]
[Route("api/doctors/me/appointments")]
[Authorize]
[Authorize(Roles = "Doctor")]
public class DoctorAppointmentsController(IAppointmentService service) : ControllerBase
{
    [HttpGet("/api/doctors/me/agenda")]
    public Task<DoctorAgendaResponse> GetAgenda([FromQuery, Required] DateOnly? date, CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
        return service.GetDoctorAgendaAsync(userId, date!.Value, cancellationToken);
    }

    [HttpGet]
    public Task<List<DoctorAppointmentResponse>> List([FromQuery, Required] DateOnly? date, CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
        return service.ListDoctorAppointmentsAsync(userId, date!.Value, cancellationToken);
    }
}
