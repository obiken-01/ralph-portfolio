using FluentValidation;

namespace Ralphy.Api.Features.Work.Labels;

/// <summary>The body of both create and update.</summary>
public class SaveLabelRequest
{
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#9E9E9E";

    /// <summary>
    /// Names are stored lowercase so "Urgent" and "urgent" cannot coexist and
    /// split a filter in two.
    /// </summary>
    internal string StoredName => Name.Trim().ToLower();
}

public class SaveLabelRequestValidator : AbstractValidator<SaveLabelRequest>
{
    public SaveLabelRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("A label needs a name.")
            .MaximumLength(50);

        // Stops at the first failure so an empty colour is reported once.
        RuleFor(x => x.ColorHex)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Matches("^#[0-9a-fA-F]{6}$")
            .WithMessage("Colour must be a six-digit hex value like #9E9E9E.");
    }
}
