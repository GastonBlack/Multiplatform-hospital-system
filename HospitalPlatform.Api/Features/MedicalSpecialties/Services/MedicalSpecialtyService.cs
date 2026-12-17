using HospitalPlatform.Api.Features.MedicalSpecialties.DTOs;
using HospitalPlatform.Api.Features.MedicalSpecialties.Models;
using HospitalPlatform.Api.Infrastructure.Middleware.Exceptions;
using HospitalPlatform.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HospitalPlatform.Api.Features.MedicalSpecialties.Services;

public class MedicalSpecialtyService(HospitalDbContext db) : IMedicalSpecialtyService
{
    public async Task LockForAssignmentAsync(Guid id, CancellationToken cancellationToken)
    {
        var specialty = await db.MedicalSpecialties.FromSqlInterpolated(
            $"SELECT * FROM \"MedicalSpecialties\" WHERE \"Id\" = {id} FOR SHARE")
            .AsNoTracking().SingleOrDefaultAsync(cancellationToken);

        if (specialty is null)
            throw new NotFoundException("Medical specialty not found.");
    }

    public Task<List<MedicalSpecialtyResponse>> ListAsync(bool includeInactive, CancellationToken cancellationToken)
    {
        return db.MedicalSpecialties.AsNoTracking()
            .Where(specialty => includeInactive || specialty.IsActive)
            .OrderBy(specialty => specialty.Name)
            .ThenBy(specialty => specialty.Id)
            .Select(specialty => new MedicalSpecialtyResponse(specialty.Id, specialty.Name, specialty.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<MedicalSpecialtyResponse> CreateAsync(MedicalSpecialtyRequest request, CancellationToken cancellationToken)
    {
        var specialty = new MedicalSpecialty { Name = request.Name.Trim(), IsActive = request.IsActive!.Value };
        db.MedicalSpecialties.Add(specialty);
        await db.SaveChangesAsync(cancellationToken);
        return new MedicalSpecialtyResponse(specialty.Id, specialty.Name, specialty.IsActive);
    }

    public async Task UpdateAsync(Guid id, MedicalSpecialtyRequest request, CancellationToken cancellationToken)
    {
        var specialty = await db.MedicalSpecialties.SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException("Medical specialty not found.");

        specialty.Name = request.Name.Trim();
        specialty.IsActive = request.IsActive!.Value;
        await db.SaveChangesAsync(cancellationToken);
    }
}
