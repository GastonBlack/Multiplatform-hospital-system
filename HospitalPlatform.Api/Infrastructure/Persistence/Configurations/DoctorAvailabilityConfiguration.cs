using HospitalPlatform.Api.Features.Availability.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalPlatform.Api.Infrastructure.Persistence.Configurations;

public class DoctorAvailabilityConfiguration : IEntityTypeConfiguration<DoctorAvailability>
{
    public void Configure(EntityTypeBuilder<DoctorAvailability> builder)
    {
        builder.ToTable("DoctorAvailabilities", table =>
            table.HasCheckConstraint("CK_DoctorAvailabilities_TimeRange", "\"EndTime\" > \"StartTime\""));

        builder.HasOne(period => period.Doctor).WithMany()
            .HasForeignKey(period => period.DoctorId).OnDelete(DeleteBehavior.Restrict);
    }
}
