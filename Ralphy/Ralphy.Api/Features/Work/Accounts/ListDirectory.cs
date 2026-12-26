using Microsoft.EntityFrameworkCore;
using Ralphy.Infrastructure.Data;

namespace Ralphy.Api.Features.Work.Accounts;

/// <summary>What a picker needs and nothing more. Every signed-in person can read it, so no email.</summary>
public class DirectoryEntry
{
    public Guid PublicId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class ListDirectory(AppDbContext db)
{
    /// <summary>Active accounts only: someone who can't sign in would never see what they were given.</summary>
    public Task<List<DirectoryEntry>> HandleAsync(CancellationToken ct) =>
        db.WorkUsers
            .Where(u => u.IsActive)
            .OrderBy(u => u.Username)
            .Select(u => new DirectoryEntry { PublicId = u.PublicId, DisplayName = u.Username, IsActive = u.IsActive })
            .ToListAsync(ct);
}
