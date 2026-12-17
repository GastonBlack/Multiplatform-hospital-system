using HospitalPlatform.Api.Features.Appointments.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HospitalPlatform.Api.Infrastructure.Persistence.Configurations;

public class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("Appointments", table =>
        {
            table.HasCheckConstraint("CK_Appointments_TimeRange", "\"EndTime\" - \"StartTime\" = interval '30 minutes'");
            table.HasCheckConstraint("CK_Appointments_Status", "\"Status\" IN ('Scheduled', 'Cancelled', 'Completed')");
        });

        builder.Property(appointment => appointment.Status).HasConversion<string>();
        builder.HasOne(appointment => appointment.Doctor).WithMany()
            .HasForeignKey(appointment => appointment.DoctorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(appointment => appointment.Patient).WithMany()
            .HasForeignKey(appointment => appointment.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(appointment => appointment.MedicalSpecialty).WithMany()
            .HasForeignKey(appointment => appointment.MedicalSpecialtyId).OnDelete(DeleteBehavior.Restrict);
    }
}
