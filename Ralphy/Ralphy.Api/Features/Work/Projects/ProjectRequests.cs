using FluentValidation;
using Ralphy.Api.Entities.Enums;

namespace Ralphy.Api.Features.Work.Projects;

public class CreateProjectRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ColorHex { get; set; }
    public ProjectStatus Status { get; set; } = ProjectStatus.Planned;
    public DateOnly? StartDate { get; set; }
    public DateOnly? TargetEndDate { get; set; }
}

public class UpdateProjectRequest : CreateProjectRequest
{
    public DateOnly? ActualEndDate { get; set; }
    public int DisplayOrder { get; set; }
}

public class CreateProjectRequestValidator : AbstractValidator<CreateProjectRequest>
{
    public CreateProjectRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("A project needs a name.")
            .MaximumLength(150);

        RuleFor(x => x.ColorHex)
            .Matches("^#[0-9a-fA-F]{6}$")
            .When(x => !string.IsNullOrEmpty(x.ColorHex))
            .WithMessage("Colour must be a six-digit hex value like #3B82F6.");

        RuleFor(x => x.TargetEndDate)
            .GreaterThanOrEqualTo(x => x.StartDate!.Value)
            .When(x => x.StartDate.HasValue && x.TargetEndDate.HasValue)
            .WithMessage("Target end date cannot be before start date.");
    }
}

/// <summary>Resolved by exact type, so the derived request needs its own.</summary>
public class UpdateProjectRequestValidator : AbstractValidator<UpdateProjectRequest>
{
    public UpdateProjectRequestValidator()
    {
        Include(new CreateProjectRequestValidator());

        RuleFor(x => x.ActualEndDate)
            .GreaterThanOrEqualTo(x => x.StartDate!.Value)
            .When(x => x.StartDate.HasValue && x.ActualEndDate.HasValue)
            .WithMessage("Actual end date cannot be before start date.");
    }
}
