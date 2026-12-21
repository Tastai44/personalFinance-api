namespace PersonalFinance.API.Services.Interfaces;

/// <summary>The authenticated user making the current request.</summary>
public interface ICurrentUser
{
    Guid UserId { get; }
}
