using System.Collections.Generic;
using System.Text;
using Dprint.Plugins.Fantomas.Configuration;
using Fantomas.Core;
using Microsoft.FSharp.Control;
using Microsoft.FSharp.Core;
using NUnit.Framework;

namespace Dprint.Plugins.Fantomas.Formatters;

[TestFixture]
public class FileFormatterTests
{
    /// <summary>
    /// Code that's formatted the same way by the plugin and Fantomas' public API.
    /// </summary>
    private static readonly string[] SameAsFantomasInputs =
    [
        "let   add x   y=x+y\n",
        "module Foo\ntype Person={Name:string;Age:int}\nlet people=[{Name=\"a\";Age=1};{Name=\"b\";Age=2}]\n",
        // each combination of defines is formatted, then the results are merged
        "module Bar\n#if DEBUG\nlet  mode=\"debug\"\n#else\nlet mode =   \"release\"\n#endif\nlet f x =\n  match x with\n  | Some y->y\n  | None->0\n",
        "#if A\nlet a=1\n#if B\nlet b=2\n#endif\n#else\nlet c   =3\n#endif\n",
        "// comment\nlet x =\n    async {\n        let! y=  z\n        return y }\n",
        "type C() =\n  member this.Do(a:int,b:int)=a+b\n  interface System.IDisposable with\n    member _.Dispose()=()\n",
    ];

    [Test]
    public void Format_PluginFileExtensions_Formats()
    {
        var formatter = CreateFormatter();

        foreach (var extension in Plugin.FileExtensions)
        {
            var input = extension == "fsi" ? "module A\nval   x : int\n" : "let   x=1\n";
            Assert.That(Format(formatter, $"file.{extension}", input), Is.Not.Null, extension);
        }
    }

    [TestCaseSource(nameof(SameAsFantomasInputs))]
    public void Format_Code_SameAsFantomas(string input)
    {
        var formatter = CreateFormatter(new() { ["newLineKind"] = "lf" });
        var config = formatter.Config.GetFormatConfig("");
        var expected = FSharpAsync
            .RunSynchronously(
                CodeFormatter.FormatDocumentAsync(false, input, config),
                FSharpOption<int>.None,
                FSharpOption<System.Threading.CancellationToken>.None
            )
            .Code;

        Assert.That(Format(formatter, "file.fs", input) ?? input, Is.EqualTo(expected));
    }

    [Test]
    public void Format_TestDataFiles_SameAsFantomas()
    {
        var formatter = CreateFormatter(new() { ["newLineKind"] = "lf" });
        var config = formatter.Config.GetFormatConfig("");

        foreach (var filePath in TestData.GetFilePaths())
        {
            var input = System.IO.File.ReadAllText(filePath);
            foreach (var variation in TestData.GetUnformattedVariations(input))
            {
                var isSignature = filePath.EndsWith(".fsi");
                var expected = FSharpAsync
                    .RunSynchronously(
                        CodeFormatter.FormatDocumentAsync(isSignature, variation.Text, config),
                        FSharpOption<int>.None,
                        FSharpOption<System.Threading.CancellationToken>.None
                    )
                    .Code;
                Assert.That(
                    Format(formatter, filePath, variation.Text) ?? variation.Text,
                    Is.EqualTo(expected),
                    $"{filePath} ({variation.Description})"
                );
            }
        }
    }

    [Test]
    public void Format_SignatureFile_ParsesAsSignature()
    {
        var formatter = CreateFormatter();
        var input = "module Foo\nval   add : int->int->int\n";

        Assert.That(
            Format(formatter, "file.fsi", input),
            Is.EqualTo("module Foo\n\nval add: int -> int -> int\n")
        );
        Assert.That(() => Format(formatter, "file.fs", input), Throws.InstanceOf<ParseException>());
    }

    [Test]
    public void Format_Formatted_NoChange()
    {
        var formatter = CreateFormatter();

        Assert.That(Format(formatter, "file.fs", "let add x y = x + y\n"), Is.Null);
    }

    [TestCase("\r\n")]
    [TestCase("\n")]
    public void Format_DefaultNewLineKind_UsesLineEndingsOfFile(string newLine)
    {
        var formatter = CreateFormatter();

        var result = Format(formatter, "file.fs", $"let f x ={newLine}  x+1{newLine}");

        Assert.That(result, Is.EqualTo($"let f x = x + 1{newLine}"));
    }

    [TestCase("let a =\n  1\r\nlet b = 2\r\n", "let a = 1\r\nlet b = 2\r\n")]
    [TestCase("let a =\r\n  1\r\nlet b = 2\n", "let a = 1\nlet b = 2\n")]
    public void Format_MixedLineEndings_UsesLastLineEndingOfFile(string input, string expected)
    {
        var formatter = CreateFormatter();

        Assert.That(Format(formatter, "file.fs", input), Is.EqualTo(expected));
    }

    [TestCase("lf", "\n")]
    [TestCase("crlf", "\r\n")]
    public void Format_NewLineKind_UsesItForAllLines(string newLineKind, string expectedNewLine)
    {
        var formatter = CreateFormatter(new() { ["newLineKind"] = newLineKind });

        foreach (var fileNewLine in new[] { "\n", "\r\n" })
        {
            var input = string.Join(fileNewLine, "(* a", "b *)", "let f x =", "  x+1", "");
            var expected = string.Join(expectedNewLine, "(* a", "b *)", "let f x = x + 1", "");
            Assert.That(Format(formatter, "file.fs", input) ?? input, Is.EqualTo(expected));
        }
    }

    [Test]
    public void Format_Config_UsesConfig()
    {
        var formatter = CreateFormatter(
            new()
            {
                ["lineWidth"] = 30,
                ["indentWidth"] = 2,
                ["spaceBeforeUppercaseInvocation"] = true,
                ["multilineBracketStyle"] = "stroustrup",
            }
        );

        Assert.That(
            Format(
                formatter,
                "file.fs",
                "let f x =\n    match x with\n    | Some y -> Foo(y)\n    | None -> 0\nlet r = { Name = \"aaaaaaaaaa\"; Age = 1000000 }\n"
            ),
            Is.EqualTo(
                "let f x =\n  match x with\n  | Some y -> Foo (y)\n  | None -> 0\n\nlet r = {\n  Name = \"aaaaaaaaaa\"\n  Age = 1000000\n}\n"
            )
        );
    }

    [Test]
    public void Format_WithBom_PreservesBom()
    {
        var formatter = CreateFormatter();
        var bom = Encoding.UTF8.GetPreamble();

        var result = formatter.Format(
            "file.fs",
            [.. bom, .. Encoding.UTF8.GetBytes("let   x=1\n")],
            null
        );

        Assert.That(result, Is.EqualTo((byte[])[.. bom, .. Encoding.UTF8.GetBytes("let x = 1\n")]));
    }

    [Test]
    public void Format_PartialRange_NoChange()
    {
        var formatter = CreateFormatter();
        var input = Encoding.UTF8.GetBytes("let   x=1\n");

        Assert.That(formatter.Format("file.fs", input, (0, 3)), Is.Null);
        Assert.That(formatter.Format("file.fs", input, (0, input.Length)), Is.Not.Null);
    }

    [Test]
    public void Format_SyntaxError_Throws()
    {
        var formatter = CreateFormatter();

        Assert.That(
            () => Format(formatter, "file.fs", "let x =  (\n"),
            Throws
                .InstanceOf<ParseException>()
                .With.Message.StartsWith("Fantomas could not parse the source:")
        );
    }

    [Test]
    public void Format_SyntaxErrorWithDefine_Throws()
    {
        var formatter = CreateFormatter();

        Assert.That(
            () => Format(formatter, "file.fs", "#if DEBUG\nlet x =  (\n#endif\nlet y = 1\n"),
            Throws.InstanceOf<DefineParseException>().With.Message.Contains("DEBUG")
        );
    }

    private static FileFormatter CreateFormatter(Dictionary<string, object>? pluginConfig = null)
    {
        var (config, diagnostics) = ConfigurationResolver.Resolve(new(), pluginConfig ?? new());
        Assert.That(diagnostics, Is.Empty);
        return new FileFormatter(config);
    }

    private static string? Format(FileFormatter formatter, string filePath, string text)
    {
        var result = formatter.Format(filePath, Encoding.UTF8.GetBytes(text), null);
        return result is null ? null : Encoding.UTF8.GetString(result);
    }
}
