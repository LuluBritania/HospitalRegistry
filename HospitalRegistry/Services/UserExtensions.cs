using System.Security.Claims;

namespace HospitalRegistry.Services;

/// <summary>Зручне читання даних поточного користувача з cookie (claims)</summary>
public static class UserExtensions
{
    public static int? GetInt(this ClaimsPrincipal user, string claimType)
    {
        var value = user.FindFirst(claimType)?.Value;
        return int.TryParse(value, out var id) ? id : null;
    }

    public static int? PatientId(this ClaimsPrincipal user) => user.GetInt("PatientId");
    public static int? DoctorId(this ClaimsPrincipal user) => user.GetInt("DoctorId");
    public static int? HospitalId(this ClaimsPrincipal user) => user.GetInt("HospitalId");
    public static string DisplayName(this ClaimsPrincipal user) => user.FindFirst("DisplayName")?.Value ?? user.Identity?.Name ?? "";
}
