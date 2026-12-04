using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HospitalPlatform.Api.Features.Users.DTOs;

namespace HospitalPlatform.Api.Features.Doctors.DTOs;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class UpdateDoctorRequest : UpdateEmployeeRequest
{
    [Required(ErrorMessage = "Medical license number is required.")]
    public required string MedicalLicenseNumber { get; set; }
}
