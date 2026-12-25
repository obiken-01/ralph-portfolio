using Ralphy.Domain.Entities.Work;

namespace Ralphy.Domain.Interfaces.Repositories.Work
{
    /// <summary>
    /// Only what WorkItemService still needs; the label endpoints use the database
    /// directly (Ralphy.Api/Features/Work/Labels). Goes away when tasks move too.
    ///
    /// Labels are workspace-wide, so unlike the other Work repositories this read
    /// takes no userId — there is nothing to scope it to.
    /// </summary>
    public interface ILabelRepository
    {
        Task<IReadOnlyList<Label>> GetAllAsync(CancellationToken ct = default);
    }
}
