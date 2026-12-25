using FluentAssertions;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace Ralphy.Tests.Contract;

/// <summary>
/// Compares text with a file committed next to the tests.
///
/// When a difference is intended, run the tests once with UPDATE_SNAPSHOTS=1 and
/// commit the changed file; the diff is then the description of the API change.
/// </summary>
public static class Snapshot
{
    public static void Match(string name, string actual, [CallerFilePath] string caller = "")
    {
        var path = Path.Combine(Path.GetDirectoryName(caller)!, "Snapshots", name + ".txt");
        actual = actual.ReplaceLineEndings("\n").TrimEnd() + "\n";

        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, actual);
            return;
        }

        File.Exists(path).Should().BeTrue($"{path} should be committed");

        var expected = File.ReadAllText(path).ReplaceLineEndings("\n").Split('\n');
        var lines = actual.Split('\n');

        lines.Except(expected).Should().BeEmpty($"{name}.txt does not have these lines");
        expected.Except(lines).Should().BeEmpty($"{name}.txt has lines the API no longer produces");
        lines.Should().Equal(expected, $"the order in {name}.txt is part of the contract");
    }

    /// <summary>Property names and value types, without the values themselves.</summary>
    public static string Shape(JsonElement element, int indent = 0)
    {
        var pad = new string(' ', indent);

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var text = new StringBuilder("{\n");
                foreach (var property in element.EnumerateObject())
                    text.Append($"{pad}  {property.Name}: {Shape(property.Value, indent + 2)}\n");
                return text.Append($"{pad}}}").ToString();

            case JsonValueKind.Array:
                return element.GetArrayLength() == 0
                    ? "[]"
                    : $"[{Shape(element[0], indent)}]";

            case JsonValueKind.True or JsonValueKind.False:
                return "bool";

            default:
                return element.ValueKind.ToString().ToLowerInvariant();
        }
    }
}
