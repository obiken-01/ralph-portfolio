using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Ralphy.Tests;

/// <summary>
/// The API is one project, so the compiler no longer keeps its parts apart. These rules
/// used to be project references; see docs/ARCHITECTURE.md, "One project".
/// </summary>
public class FolderRulesTests
{
    [Theory]
    [InlineData("Entities", "Features|Portfolio|Data|Services|Common|Filters|Helpers|Middleware")]
    [InlineData("Features", "Portfolio")]
    [InlineData("Portfolio", "Features")]
    public void A_folder_does_not_use(string folder, string others)
    {
        var files = Directory.GetFiles(
            Path.Combine(ApiFolder(), folder), "*.cs", SearchOption.AllDirectories);
        var forbidden = new Regex($@"\bRalphy\.Api\.({others})\b");

        files.Should().NotBeEmpty();
        files.Where(file => forbidden.IsMatch(File.ReadAllText(file)))
            .Select(Path.GetFileName)
            .Should().BeEmpty();
    }

    private static string ApiFolder([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "Ralphy.Api");
}
