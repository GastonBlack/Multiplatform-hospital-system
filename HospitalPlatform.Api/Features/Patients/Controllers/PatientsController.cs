using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HospitalPlatform.Api.Features.Patients.DTOs;
using HospitalPlatform.Api.Features.Patients.Services;
using System.ComponentModel.DataAnnotations;
using HospitalPlatform.Api.Features.Users.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalPlatform.Api.Features.Patients.Controllers;

[ApiController]
[Route("api/patients")]
public class PatientsController : ControllerBase
{
    // //////////////////////////////////////////
    // Dependencies
    // //////////////////////////////////////////
    private readonly IPatientService _registrationService;

    public PatientsController(IPatientService registrationService)
    {
        _registrationService = registrationService;
    }

    // //////////////////////////////////////////
    // Registration
    // //////////////////////////////////////////
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<ActionResult<RegisterPatientResponse>> Register(RegisterPatientRequest request)
    {
        var response = await _registrationService.RegisterAsync(request);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    // //////////////////////////////////////////
    // Identity verification
    // //////////////////////////////////////////
    [Authorize]
    [Authorize(Roles = "Receptionist,Administrator")]
    [HttpGet("lookup")]
    [ProducesResponseType<PatientLookupResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PatientLookupResponse>> FindByIdentification(
        [FromQuery, Required, NationalIdentificationNumber] string nationalIdentificationNumber, CancellationToken cancellationToken)
    {
        return Ok(await _registrationService.FindByIdentificationAsync(nationalIdentificationNumber, cancellationToken));
    }

    [Authorize]
    [Authorize(Roles = "Receptionist")]
    [HttpPost("{patientId:guid}/verify-identity")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> VerifyIdentity(Guid patientId, CancellationToken cancellationToken)
    {
        var receptionistId = Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
        await _registrationService.VerifyIdentityAsync(receptionistId, patientId, cancellationToken);
        return NoContent();
    }

    // //////////////////////////////////////////
    // Current patient profile
    // //////////////////////////////////////////
    [Authorize(Policy = "AuthenticatedAccount", Roles = "Patient")]
    [HttpGet("me")]
    public async Task<ActionResult<GetPatientProfile>> GetPatientProfile()
    {
        var userId = Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
        var response = await _registrationService.GetPatientProfileAsync(userId);
        return Ok(response);
    }
}
