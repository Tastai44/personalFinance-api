namespace PersonalFinance.API.Models.DTOs.Requests;

public sealed record UpdateProfileRequest(string DisplayName, string BaseCurrency);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
