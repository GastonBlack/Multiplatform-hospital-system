using HospitalPlatform.Api.Features.MedicalSpecialties.DTOs;
using HospitalPlatform.Api.Features.MedicalSpecialties.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalPlatform.Api.Features.MedicalSpecialties.Controllers;

[ApiController]
[Route("api/medical-specialties")]
[Authorize]
[Authorize(Roles = "Administrator")]
public class MedicalSpecialtiesController(IMedicalSpecialtyService service) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public Task<List<MedicalSpecialtyResponse>> ListActive(CancellationToken cancellationToken)
    {
        return service.ListAsync(includeInactive: false, cancellationToken);
    }

    [HttpGet("all")]
    public Task<List<MedicalSpecialtyResponse>> ListAll(CancellationToken cancellationToken)
    {
        return service.ListAsync(includeInactive: true, cancellationToken);
    }

    [HttpPost]
    [ProducesResponseType<MedicalSpecialtyResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<MedicalSpecialtyResponse>> Create(
        MedicalSpecialtyRequest request, CancellationToken cancellationToken)
    {
        return StatusCode(StatusCodes.Status201Created, await service.CreateAsync(request, cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, MedicalSpecialtyRequest request, CancellationToken cancellationToken)
    {
        await service.UpdateAsync(id, request, cancellationToken);
        return NoContent();
    }
}
