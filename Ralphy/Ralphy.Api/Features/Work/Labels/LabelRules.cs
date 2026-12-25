using Microsoft.EntityFrameworkCore;
using Ralphy.Application.DTOs.Work.Labels;
using Ralphy.Domain.Entities.Work;

namespace Ralphy.Api.Features.Work.Labels;

/// <summary>What create and update have in common.</summary>
internal static class LabelRules
{
    public static async Task EnsureNameIsFreeAsync(
        this DbSet<Label> labels, string name, int? exceptId, CancellationToken ct)
    {
        if (await labels.AnyAsync(l => l.Name == name && l.Id != exceptId, ct))
            throw new InvalidOperationException($"A label named \"{name}\" already exists.");
    }

    public static LabelDto ToDto(this Label label) => new()
    {
        Id = label.Id,
        Name = label.Name,
        ColorHex = label.ColorHex,
    };
}
