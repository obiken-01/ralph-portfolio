using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Work;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Accounts;

/// <summary>What the account handlers have in common.</summary>
internal static class AccountRules
{
    public static async Task<WorkUser> AccountAsync(this AppDbContext db, Guid publicId, CancellationToken ct) =>
        await db.WorkUsers.FirstOrDefaultAsync(u => u.PublicId == publicId, ct)
            ?? throw new KeyNotFoundException("User not found");

    /// <summary>
    /// Capitals make no difference: people don't type their email the same way twice.
    /// </summary>
    public static async Task EnsureFreeAsync(
        this AppDbContext db, string username, string email, Guid? exceptPublicId, CancellationToken ct)
    {
        var others = db.WorkUsers.Where(u => u.PublicId != exceptPublicId);

        if (await others.AnyAsync(u => u.Email.ToLower() == email.ToLower(), ct))
            throw new InvalidOperationException("Email is already in use");

        if (await others.AnyAsync(u => u.Username.ToLower() == username.ToLower(), ct))
            throw new InvalidOperationException("Username is already in use");
    }
}
