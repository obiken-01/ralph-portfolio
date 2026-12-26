using FluentValidation;
using Ralphy.Api.Portfolio.DTOs.Posts;

namespace Ralphy.Api.Portfolio.Validators.Posts
{
    public class CreatePostValidator : AbstractValidator<CreatePostDto>
    {
        public CreatePostValidator()
        {
            RuleFor(x => x.Title)
                .NotEmpty().WithMessage("Title is required")
                .MaximumLength(200).WithMessage("Title cannot exceed 200 characters");

            // Content is optional as of v2.0 — a photo-first post needs no prose.

            RuleFor(x => x.LocationId)
                .GreaterThan(0).WithMessage("A location is required");

            RuleFor(x => x.VideoUrl)
                .Must(url => Uri.TryCreate(url, UriKind.Absolute, out _))
                .When(x => !string.IsNullOrEmpty(x.VideoUrl))
                .WithMessage("Invalid video URL format");
        }
    }
}
