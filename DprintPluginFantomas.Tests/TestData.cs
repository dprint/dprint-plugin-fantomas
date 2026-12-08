using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Dprint.Plugins.Fantomas;

/// <summary>
/// The F# files in the TestData directory, which are formatted by the tests.
/// </summary>
public static class TestData
{
    public static IReadOnlyList<string> GetFilePaths()
    {
        var dir = Path.Combine(GetRepositoryRootDir(), "DprintPluginFantomas.Tests", "TestData");
        var filePaths = Directory
            .EnumerateFiles(dir)
            .Where(path => Plugin.FileExtensions.Contains(Path.GetExtension(path).TrimStart('.')))
            .Order()
            .ToList();
        Assert.That(filePaths, Has.Count.GreaterThanOrEqualTo(3));
        return filePaths;
    }

    /// <summary>
    /// Gets the text along with variations of it that need formatting. The text has LF newlines.
    /// </summary>
    public static IEnumerable<(string Description, string Text)> GetUnformattedVariations(
        string text
    )
    {
        text = text.ReplaceLineEndings("\n");
        var lines = text.Split('\n');
        yield return ("original", text);
        // F# is indentation sensitive, so these keep the indentation
        yield return (
            "trailing whitespace",
            string.Join("\n", lines.Select(line => line.Contains('"') ? line : line + "  "))
        );
        yield return (
            "extra spaces",
            string.Join(
                "\n",
                lines.Select(line =>
                    line.TrimStart().StartsWith("//") || line.Contains('"')
                        ? line
                        : line.Replace(" = ", "  =  ").Replace(", ", " ,  ")
                )
            )
        );
        yield return (
            "no blank lines",
            string.Join("\n", lines.Where(line => line.Length > 0)) + "\n"
        );
    }

    public static string GetRepositoryRootDir()
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "DprintPluginFantomas.sln")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new Exception("Could not find the root directory of the repository.");
    }
}
