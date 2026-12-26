using Ralphy.Domain.Entities.Work;

namespace Ralphy.Infrastructure.Data
{
    /// <summary>
    /// Who can see what in the Work module, in one place. Every read and every
    /// write starts from one of these; querying Projects or WorkItems without it
    /// means a guessed id reaches someone else's work.
    ///
    /// It sits in this project, not in a slice, only because WorkItemRepository
    /// needs it until time logs have moved.
    /// </summary>
    public static class WorkVisibility
    {
        /// <summary>
        /// A project is visible exactly when you are a member of it. Ownership is
        /// not a separate case: the creator gets an Admin ProjectMember row in the
        /// same save, so a project with no members is visible to nobody.
        /// </summary>
        public static IQueryable<Project> VisibleTo(this IQueryable<Project> projects, int userId) =>
            projects.Where(p => p.Members.Any(m => m.WorkUserId == userId));

        /// <summary>
        /// A task is visible if it has no project and you created it, or if it
        /// belongs to a project you are a member of.
        /// </summary>
        public static IQueryable<WorkItem> VisibleTo(this IQueryable<WorkItem> items, int userId) =>
            items.Where(w =>
                (w.ProjectId == null && w.CreatedByUserId == userId) ||
                (w.ProjectId != null && w.Project!.Members.Any(m => m.WorkUserId == userId)));
    }
}
