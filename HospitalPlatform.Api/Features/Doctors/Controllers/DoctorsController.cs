using HospitalPlatform.Api.Features.Doctors.DTOs;
using HospitalPlatform.Api.Features.Doctors.Services;
using HospitalPlatform.Api.Infrastructure.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalPlatform.Api.Features.Doctors.Controllers;

[ApiController]
[Route("api/doctors")]
[Authorize]
public class DoctorsController : ControllerBase
{
    // //////////////////////////////////////////
    // Dependencies
    // //////////////////////////////////////////
    private readonly IDoctorService _service;

    public DoctorsController(IDoctorService service)
    {
        _service = service;
    }

    // //////////////////////////////////////////
    // Directory
    // //////////////////////////////////////////
    [Authorize(Roles = "Administrator")]
    [HttpGet]
    [ProducesResponseType<PagedResponse<DoctorDirectoryItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<DoctorDirectoryItem>>> GetDirectory([FromQuery] DoctorDirectoryQuery query, CancellationToken cancellationToken)
    {
        return Ok(await _service.GetDirectoryAsync(query, cancellationToken));
    }

    [Authorize(Roles = "Administrator")]
    [HttpGet("{doctorId}")]
    [ProducesResponseType<DoctorDirectoryItem>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DoctorDirectoryItem>> GetById(Guid doctorId, CancellationToken cancellationToken)
    {
        return Ok(await _service.GetByIdAsync(doctorId, cancellationToken));
    }

    // //////////////////////////////////////////
    // Registration
    // //////////////////////////////////////////
    [Authorize(Roles = "Administrator")]
    [HttpPost("register")]
    [ProducesResponseType<RegisterDoctorResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<RegisterDoctorResponse>> Register(RegisterDoctorRequest request)
    {
        var response = await _service.RegisterAsync(request);
        return StatusCode(StatusCodes.Status201Created, response);
    }
}
