using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Data;
using PersonalFinance.API.Exceptions;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Services.Implementations;

public sealed class UserService(
    ApplicationDbContext db,
    ICurrentUser currentUser,
    IPasswordHasher<User> passwordHasher,
    TimeProvider timeProvider) : IUserService
{
    public async Task<UserResponse> GetCurrentAsync(CancellationToken cancellationToken) =>
        UserResponse.FromEntity(await LoadCurrentUserAsync(cancellationToken));

    public async Task<UserResponse> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await LoadCurrentUserAsync(cancellationToken);

        user.DisplayName = request.DisplayName.Trim();
        user.BaseCurrency = request.BaseCurrency;
        await db.SaveChangesAsync(cancellationToken);

        return UserResponse.FromEntity(user);
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await LoadCurrentUserAsync(cancellationToken);

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword);
        if (result == PasswordVerificationResult.Failed)
        {
            // 400, not 401: the caller IS authenticated. Clients treat 401 as
            // "my token expired" and would start a pointless refresh.
            throw new BadRequestException("The current password is incorrect.");
        }

        // Both changes or neither: a changed password must always end the old sessions.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword);
        await db.SaveChangesAsync(cancellationToken);
        await AuthService.RevokeAllAsync(db, user.Id, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<User> LoadCurrentUserAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        return await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User not found.");
    }
}
