using Ralphy.Domain.Entities.Work;

namespace Ralphy.Api.Features.Work.Labels;

public class LabelView
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = string.Empty;
}

internal static class LabelViews
{
    public static LabelView ToView(this Label label) => new()
    {
        Id = label.Id,
        Name = label.Name,
        ColorHex = label.ColorHex,
    };
}
