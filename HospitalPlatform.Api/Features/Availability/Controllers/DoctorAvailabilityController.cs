using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HospitalPlatform.Api.Features.Availability.DTOs;
using HospitalPlatform.Api.Features.Availability.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalPlatform.Api.Features.Availability.Controllers;

[ApiController]
[Route("api/doctors/me/availability")]
[Authorize]
[Authorize(Roles = "Doctor")]
public class DoctorAvailabilityController(IAvailabilityService service) : ControllerBase
{
    [HttpGet]
    public Task<List<AvailabilityPeriodResponse>> List([FromQuery, Required] DateOnly? date, CancellationToken cancellationToken)
    {
        return service.ListAsync(CurrentUserId, date!.Value, cancellationToken);
    }

    [HttpPost]
    [ProducesResponseType<AvailabilityPeriodResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<AvailabilityPeriodResponse>> Create(AvailabilityPeriodRequest request, CancellationToken cancellationToken)
    {
        return StatusCode(StatusCodes.Status201Created, await service.CreateAsync(CurrentUserId, request, cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(Guid id, AvailabilityPeriodRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateAsync(CurrentUserId, id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(CurrentUserId, id, cancellationToken);
        return NoContent();
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
