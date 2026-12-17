using HospitalPlatform.Api.Features.Doctors.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalPlatform.Api.Infrastructure.Persistence.Configurations;

public class DoctorSpecialtyConfiguration : IEntityTypeConfiguration<DoctorSpecialty>
{
    public void Configure(EntityTypeBuilder<DoctorSpecialty> builder)
    {
        builder.HasOne(assignment => assignment.Doctor)
            .WithMany()
            .HasForeignKey(assignment => assignment.DoctorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(assignment => assignment.MedicalSpecialty)
            .WithMany()
            .HasForeignKey(assignment => assignment.MedicalSpecialtyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
