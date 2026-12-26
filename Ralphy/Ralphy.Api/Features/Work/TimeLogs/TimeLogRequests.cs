using FluentValidation;

namespace Ralphy.Api.Features.Work.TimeLogs;

public abstract class SaveTimeLogRequest
{
    public string TaskDescription { get; set; } = string.Empty;
    public DateTime LoggedAt { get; set; }
    public decimal Duration { get; set; }

    /// <summary>The public id of the task the time was spent on, if any.</summary>
    public Guid? WorkItemId { get; set; }
}

public class CreateTimeLogRequest : SaveTimeLogRequest
{
    /// <summary>
    /// The id an offline app already gave the log. Sending the same one again
    /// returns the stored log, so the hours are not booked twice.
    /// </summary>
    public Guid? PublicId { get; set; }
}

public class UpdateTimeLogRequest : SaveTimeLogRequest
{
    /// <summary>
    /// The UpdatedAt the app last saw. If the log has changed since, the edit is
    /// refused with 409 and the current log. Left out, the last write wins.
    /// </summary>
    public DateTime? ExpectedUpdatedAt { get; set; }
}

/// <summary>What holds for new logs and edits alike.</summary>
public class SaveTimeLogRequestValidator : AbstractValidator<SaveTimeLogRequest>
{
    public SaveTimeLogRequestValidator()
    {
        RuleFor(x => x.TaskDescription)
            .NotEmpty().WithMessage("A time log needs a description.")
            .MaximumLength(500);

        RuleFor(x => x.Duration)
            .GreaterThan(0).WithMessage("Duration must be greater than zero.")
            .LessThanOrEqualTo(24).WithMessage("A single log cannot exceed 24 hours.");
    }

    /// <summary>
    /// The date limits catch a device with a wrong clock, whose hours would land in
    /// the wrong report without anyone noticing. A whole day ahead is allowed,
    /// because people fill in today's hours before they have worked them.
    /// </summary>
    internal static bool IsNotTooFarAhead(DateTime loggedAt) =>
        WorkTimeZone.ToUtc(loggedAt) <= DateTime.UtcNow.AddHours(24);
}

public class CreateTimeLogRequestValidator : AbstractValidator<CreateTimeLogRequest>
{
    public CreateTimeLogRequestValidator()
    {
        Include(new SaveTimeLogRequestValidator());

        RuleFor(x => x.LoggedAt)
            .Must(loggedAt => SaveTimeLogRequestValidator.IsNotTooFarAhead(loggedAt)
                && WorkTimeZone.ToUtc(loggedAt) >= DateTime.UtcNow.AddDays(-90))
            .WithMessage("loggedAt must be within the last 90 days and no more than 24 hours ahead. "
                + "Check the device clock.");

        // What an unset field in a client turns into. Accepted, it would collide
        // with the next such request from anyone.
        RuleFor(x => x.PublicId)
            .NotEqual(Guid.Empty)
            .When(x => x.PublicId.HasValue)
            .WithMessage("publicId must be a real GUID, not an empty one.");
    }
}

/// <summary>
/// No limit on how old: the site sends the date back on every edit, so one would
/// make an old log impossible to correct.
/// </summary>
public class UpdateTimeLogRequestValidator : AbstractValidator<UpdateTimeLogRequest>
{
    public UpdateTimeLogRequestValidator()
    {
        Include(new SaveTimeLogRequestValidator());

        RuleFor(x => x.LoggedAt)
            .Must(SaveTimeLogRequestValidator.IsNotTooFarAhead)
            .WithMessage("loggedAt cannot be more than 24 hours ahead. Check the device clock.");
    }
}
