using HospitalPlatform.Api.Features.Staff.DTOs;
using HospitalPlatform.Api.Features.Staff.Services;
using HospitalPlatform.Api.Features.Users.DTOs;
using HospitalPlatform.Api.Infrastructure.Http;
using HospitalPlatform.Api.Infrastructure.Middleware.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalPlatform.Api.Features.Staff.Controllers;

[ApiController]
[Route("api/staff")]
[Authorize]
public class StaffController : ControllerBase
{
    // //////////////////////////////////////////
    // Dependencies
    // //////////////////////////////////////////
    private readonly IStaffService _service;

    public StaffController(IStaffService service)
    {
        _service = service;
    }

    // //////////////////////////////////////////
    // Directory
    // //////////////////////////////////////////
    [Authorize(Roles = "Administrator")]
    [HttpGet]
    [ProducesResponseType<PagedResponse<StaffDirectoryItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<StaffDirectoryItem>>> GetDirectory([FromQuery] StaffDirectoryQuery query, CancellationToken cancellationToken)
    {
        return Ok(await _service.GetDirectoryAsync(query, cancellationToken));
    }

    [Authorize(Roles = "Administrator")]
    [HttpGet("{staffId}")]
    [ProducesResponseType<StaffDirectoryItem>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffDirectoryItem>> GetById(Guid staffId, CancellationToken cancellationToken)
    {
        return Ok(await _service.GetByIdAsync(staffId, cancellationToken));
    }

    [Authorize(Roles = "Administrator")]
    [HttpPut("{staffId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid staffId, UpdateEmployeeRequest request, CancellationToken cancellationToken)
    {
        await _service.UpdateAsync(staffId, request, cancellationToken);
        return NoContent();
    }

    // //////////////////////////////////////////
    // Registration
    // //////////////////////////////////////////
    [Authorize(Roles = "Administrator")]
    [HttpPost("register")]
    [ProducesResponseType<RegisterStaffResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<RegisterStaffResponse>> Register(RegisterStaffRequest request)
    {
        var response = await _service.RegisterAsync(request);
        return StatusCode(StatusCodes.Status201Created, response);
    }
}
