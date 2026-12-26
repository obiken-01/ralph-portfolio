namespace Ralphy.Api.Features.Work;

internal static class WorkConflicts
{
    /// <summary>Whether an edit made offline is based on a copy that has changed since.</summary>
    /// <param name="expectedUpdatedAt">What the app last saw. Null means it does not ask.</param>
    public static bool IsOutdated(DateTime? expectedUpdatedAt, DateTime createdAt, DateTime? updatedAt) =>
        // UpdatedAt is empty until the first edit, so the creation time stands in.
        // The second of slack is because Postgres and .NET round times differently.
        expectedUpdatedAt is not null
        && (updatedAt ?? createdAt) > WorkTimeZone.ToUtc(expectedUpdatedAt.Value).AddSeconds(1);
}
