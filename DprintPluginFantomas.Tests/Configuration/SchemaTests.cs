using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Dprint.Plugins.Fantomas.Formatters;
using NUnit.Framework;

namespace Dprint.Plugins.Fantomas.Configuration;

/// <summary>
/// Generates the JSON schema of the plugin's configuration, which is published with each release.
/// </summary>
[TestFixture]
public class SchemaTests
{
    private const string UpdateEnvVarName = "UPDATE";

    private static readonly (string Title, string Description)[] Sections =
    [
        (FantomasOptions.GeneralSection, "The width, indentation, and newlines of all the code."),
        (
            FantomasOptions.SpacingSection,
            "The spaces around parentheses, colons, commas, and semicolons."
        ),
        (
            FantomasOptions.WidthSection,
            "When expressions, records, arrays, lists, and bindings stay on one line, and how brackets that span lines are formatted."
        ),
        (
            FantomasOptions.GResearchSection,
            "Settings for the [G-Research style guide](https://github.com/G-Research/fsharp-formatting-conventions). It recommends turning on all of them."
        ),
        (FantomasOptions.OtherSection, "Blank lines and the Elmish style."),
    ];

    [Test]
    public void Schema_Generated_SameAsFile()
    {
        var filePath = Path.Combine(GetRepositoryRootDir(), "deployment", "schema.json");
        var expected = GenerateSchema();

        if (Environment.GetEnvironmentVariable(UpdateEnvVarName) == "1")
            File.WriteAllText(filePath, expected);

        var actual = File.Exists(filePath)
            ? File.ReadAllText(filePath).ReplaceLineEndings("\n")
            : "";
        Assert.That(
            actual,
            Is.EqualTo(expected),
            $"The schema is out of date. Run the tests with the {UpdateEnvVarName}=1 environment variable to update it."
        );
    }

    /// <summary>
    /// The examples on dprint.dev show what each value does, so they need to differ.
    /// </summary>
    [Test]
    public void Examples_EachValue_FormatsDifferently()
    {
        foreach (var option in FantomasOptions.All.Where(o => o.Example != null))
        {
            var input = string.Join("\n", option.Example!) + "\n";
            var outputs = GetValues(option)
                .Select(value =>
                {
                    var (config, diagnostics) = ConfigurationResolver.Resolve(
                        new(),
                        new Dictionary<string, object> { [option.Name] = value }
                    );
                    Assert.That(diagnostics, Is.Empty, option.Name);
                    var bytes = Encoding.UTF8.GetBytes(input);
                    var result = new FileFormatter(config).Format("example.fs", bytes, null);
                    return Encoding.UTF8.GetString(result ?? bytes);
                })
                .ToList();
            Assert.That(outputs.Distinct().Count(), Is.EqualTo(outputs.Count), option.Name);
        }
    }

    [Test]
    public void Sections_EveryOptionSection_Exists()
    {
        foreach (var option in FantomasOptions.All)
            Assert.That(Sections.Select(s => s.Title), Does.Contain(option.Section), option.Name);
    }

    private static string GenerateSchema()
    {
        var (defaultConfig, _) = ConfigurationResolver.Resolve(
            new(),
            new Dictionary<string, object>()
        );
        using var stream = new MemoryStream();
        using (
            var writer = new Utf8JsonWriter(
                stream,
                new JsonWriterOptions
                {
                    Indented = true,
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                }
            )
        )
        {
            writer.WriteStartObject();
            writer.WriteString("$schema", "http://json-schema.org/draft-07/schema#");
            // the version is filled in when releasing
            writer.WriteString(
                "$id",
                "https://plugins.dprint.dev/dprint/dprint-plugin-fantomas/0.0.0/schema.json"
            );
            writer.WriteString("type", "object");
            WritePluginPage(writer);
            WritePlayground(writer);
            WriteSections(writer);
            writer.WriteStartObject("properties");
            foreach (var option in FantomasOptions.All)
            {
                WriteOption(writer, option, defaultConfig.Options[option.Name]);
                if (option.Name == "indentWidth")
                    WriteNewLineKind(writer);
            }
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()).ReplaceLineEndings("\n") + "\n";
    }

    /// <summary>
    /// Writes the plugin's details and the overview of its page on dprint.dev,
    /// which are written in the schema file rather than generated.
    /// </summary>
    private static void WritePluginPage(Utf8JsonWriter writer)
    {
        var filePath = Path.Combine(GetRepositoryRootDir(), "deployment", "schema.json");
        if (!File.Exists(filePath))
            return;
        using var existing = JsonDocument.Parse(File.ReadAllText(filePath));
        foreach (var name in new[] { "x-plugin", "x-overview" })
        {
            if (existing.RootElement.TryGetProperty(name, out var value))
            {
                writer.WritePropertyName(name);
                value.WriteTo(writer);
            }
        }
    }

    /// <summary>
    /// Writes the unformatted code that the dprint.dev playground starts with.
    /// </summary>
    private static void WritePlayground(Utf8JsonWriter writer)
    {
        writer.WriteStartObject("x-playground");
        WriteLines(
            writer,
            "input",
            [
                "module Inventory",
                "",
                "open System",
                "",
                "type Item={Name:string;Price:decimal;Quantity:int}",
                "",
                "type Warehouse()=",
                "  let items=ResizeArray<Item>()",
                "  member this.Add(item:Item)=",
                "    if item.Quantity<0 then invalidArg (nameof item) \"Quantity can't be negative\"",
                "    items.Add item",
                "  member this.TotalValue=items|>Seq.sumBy(fun i->i.Price*decimal i.Quantity)",
                "",
                "let lowStock threshold (items:Item seq)=",
                "    items |> Seq.filter(fun i->i.Quantity<threshold) |> Seq.sortBy(fun i->i.Name) |> Seq.map(fun i->sprintf \"%s (%d left)\" i.Name i.Quantity)",
                "",
                "let describe=function",
                "  | {Quantity=0} -> \"sold out\"",
                "  | {Quantity=q} when q<5 -> \"low\"",
                "  | _ -> \"in stock\"",
            ]
        );
        writer.WriteEndObject();
    }

    private static void WriteSections(Utf8JsonWriter writer)
    {
        writer.WriteStartArray("x-sections");
        foreach (var (title, description) in Sections)
        {
            writer.WriteStartObject();
            writer.WriteString("title", title);
            writer.WriteString("description", description);
            writer.WriteStartArray("properties");
            foreach (var option in FantomasOptions.All.Where(o => o.Section == title))
            {
                writer.WriteStringValue(option.Name);
                if (option.Name == "indentWidth")
                    writer.WriteStringValue("newLineKind");
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void WriteOption(
        Utf8JsonWriter writer,
        FantomasOption option,
        object defaultValue
    )
    {
        writer.WriteStartObject(option.Name);
        writer.WriteString("description", option.Description);
        switch (defaultValue)
        {
            case int intValue:
                writer.WriteNumber("default", intValue);
                writer.WriteString("type", "integer");
                writer.WriteNumber("minimum", option.Kind == OptionKind.PositiveInt ? 1 : 0);
                break;
            case bool boolValue:
                writer.WriteBoolean("default", boolValue);
                writer.WriteString("type", "boolean");
                break;
            case string stringValue:
                writer.WriteString("default", stringValue);
                writer.WriteString("type", "string");
                writer.WriteStartArray("oneOf");
                foreach (var value in FantomasOptions.GetEnumValues(option.Kind))
                    WriteConst(writer, value, GetValueDescription(value));
                writer.WriteEndArray();
                break;
        }
        if (option.Example != null)
        {
            writer.WriteStartObject("x-example");
            WriteLines(writer, "input", option.Example);
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }

    private static void WriteNewLineKind(Utf8JsonWriter writer)
    {
        writer.WriteStartObject("newLineKind");
        writer.WriteString("description", "The kind of newline to use.");
        writer.WriteString("default", "auto");
        writer.WriteString("type", "string");
        writer.WriteStartArray("oneOf");
        WriteConst(
            writer,
            "auto",
            "For each file, uses the newline kind found at the end of the last line."
        );
        WriteConst(writer, "crlf", "Uses carriage return, line feed.");
        WriteConst(writer, "lf", "Uses line feed.");
        WriteConst(
            writer,
            "system",
            "Uses line feed, because the plugin is unable to see the system standard."
        );
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static string GetValueDescription(string value)
    {
        return value switch
        {
            "characterWidth" => "Goes on multiple lines when it's wider than its maximum width.",
            "numberOfItems" =>
                "Goes on multiple lines when it has more than its maximum number of items.",
            "cramped" =>
                "Puts the first item on the line of the opening bracket and the closing bracket after the last item.",
            "aligned" => "Puts the brackets on their own lines, aligned with each other.",
            "stroustrup" =>
                "Puts the opening bracket at the end of the line before and the closing bracket on its own line.",
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    private static IEnumerable<object> GetValues(FantomasOption option)
    {
        return option.Kind == OptionKind.Bool
            ? [true, false]
            : FantomasOptions.GetEnumValues(option.Kind);
    }

    private static void WriteConst(Utf8JsonWriter writer, string value, string description)
    {
        writer.WriteStartObject();
        writer.WriteString("const", value);
        writer.WriteString("description", description);
        writer.WriteEndObject();
    }

    private static void WriteLines(Utf8JsonWriter writer, string name, IEnumerable<string> lines)
    {
        writer.WriteStartArray(name);
        foreach (var line in lines)
            writer.WriteStringValue(line);
        writer.WriteEndArray();
    }

    private static string GetRepositoryRootDir()
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "DprintPluginFantomas.sln")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new Exception("Could not find the root directory of the repository.");
    }
}
