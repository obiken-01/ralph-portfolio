using FluentValidation;
using Ralphy.Api.Entities.Enums;

namespace Ralphy.Api.Features.Work.Tasks;

public class CreateTaskRequest
{
    /// <summary>
    /// The id an offline app already gave the task. Sending the same one again
    /// returns the stored task. Ignored on an edit, where the address names the task.
    /// </summary>
    public Guid? PublicId { get; set; }

    /// <summary>When it was really finished, for a change made offline. Read only when the status is Done.</summary>
    public DateTime? CompletedAt { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string? Description { get; set; }
    public WorkItemStatus Status { get; set; } = WorkItemStatus.Todo;
    public WorkItemPriority Priority { get; set; } = WorkItemPriority.Normal;
    public DateOnly? StartDate { get; set; }
    public DateOnly? DueDate { get; set; }

    /// <summary>Null on a new task means standalone, private to its creator. On an edit it means "no change".</summary>
    public Guid? ProjectPublicId { get; set; }

    public Guid? AssigneePublicId { get; set; }
    public List<int> LabelIds { get; set; } = new();
}

public class UpdateTaskRequest : CreateTaskRequest
{
    /// <summary>
    /// The UpdatedAt the app last saw. If the task has changed since, the edit is
    /// refused with 409 and the current task. Left out, the last write wins.
    ///
    /// Not the same as WorkItem.RowVersion, which guards two people dragging one
    /// card at the same moment. An app that was offline for two days can't hold that.
    /// </summary>
    public DateTime? ExpectedUpdatedAt { get; set; }

    /// <summary>Takes the task out of its project. Ignored when ProjectPublicId is given.</summary>
    public bool ClearProject { get; set; }
}

public class CreateTaskRequestValidator : AbstractValidator<CreateTaskRequest>
{
    public CreateTaskRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("A task needs a title.")
            .MaximumLength(200);

        RuleFor(x => x.Summary).MaximumLength(280);

        // What an unset field in a client turns into. Accepted, it would collide
        // with the next such request from anyone.
        RuleFor(x => x.PublicId)
            .NotEqual(Guid.Empty)
            .When(x => x.PublicId.HasValue)
            .WithMessage("publicId must be a real GUID, not an empty one.");

        RuleFor(x => x.DueDate)
            .GreaterThanOrEqualTo(x => x.StartDate!.Value)
            .When(x => x.StartDate.HasValue && x.DueDate.HasValue)
            .WithMessage("Due date cannot be before start date.");
    }
}

/// <summary>Resolved by exact type, so the derived request needs its own.</summary>
public class UpdateTaskRequestValidator : AbstractValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator() => Include(new CreateTaskRequestValidator());
}
