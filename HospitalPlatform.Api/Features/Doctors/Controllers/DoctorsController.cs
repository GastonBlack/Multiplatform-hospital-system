using HospitalPlatform.Api.Features.Doctors.DTOs;
using HospitalPlatform.Api.Features.Doctors.Services;
using HospitalPlatform.Api.Features.MedicalSpecialties.DTOs;
using HospitalPlatform.Api.Infrastructure.Http;
using HospitalPlatform.Api.Infrastructure.Middleware.Responses;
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
    [HttpGet("{doctorId:guid}/specialties")]
    public Task<List<MedicalSpecialtyResponse>> ListSpecialties(Guid doctorId, CancellationToken cancellationToken)
    {
        return _service.ListSpecialtiesAsync(doctorId, cancellationToken);
    }

    [Authorize(Roles = "Administrator")]
    [HttpPut("{doctorId:guid}/specialties/{specialtyId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AssignSpecialty(Guid doctorId, Guid specialtyId, CancellationToken cancellationToken)
    {
        await _service.AssignSpecialtyAsync(doctorId, specialtyId, cancellationToken);
        return NoContent();
    }

    [Authorize(Roles = "Administrator")]
    [HttpDelete("{doctorId:guid}/specialties/{specialtyId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveSpecialty(Guid doctorId, Guid specialtyId, CancellationToken cancellationToken)
    {
        await _service.RemoveSpecialtyAsync(doctorId, specialtyId, cancellationToken);
        return NoContent();
    }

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

    [Authorize(Roles = "Administrator")]
    [HttpPut("{doctorId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid doctorId, UpdateDoctorRequest request, CancellationToken cancellationToken)
    {
        await _service.UpdateAsync(doctorId, request, cancellationToken);
        return NoContent();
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
