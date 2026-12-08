using System;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace Dprint.Plugins.Fantomas.Wasm;

/// <summary>
/// Tests that run the plugin compiled to Wasm in dprint.
///
/// These only run when the <c>DPRINT_FANTOMAS_WASM_PATH</c> environment variable is set to the
/// path of the built .wasm file. They use the dprint executable at <c>DPRINT_PATH</c> or
/// otherwise the one on the path.
/// </summary>
[TestFixture]
[Category("Wasm")]
public class WasmPluginTests
{
    private const string DefaultConfig = """
        "newLineKind": "lf"
        """;

    private string _wasmPath = "";
    private string _cacheDir = "";

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        var wasmPath = Environment.GetEnvironmentVariable("DPRINT_FANTOMAS_WASM_PATH");
        if (string.IsNullOrEmpty(wasmPath))
            Assert.Ignore(
                "Set the DPRINT_FANTOMAS_WASM_PATH environment variable to run the Wasm tests."
            );
        _wasmPath = Path.GetFullPath(wasmPath);
        Assert.That(File.Exists(_wasmPath), $"Could not find Wasm file: {_wasmPath}");
        // share the cache directory so the plugin is only compiled once
        _cacheDir = Directory.CreateTempSubdirectory("dprint-plugin-fantomas-cache").FullName;
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        if (_cacheDir.Length > 0)
            DprintDirectory.DeleteDirectory(_cacheDir);
    }

    [Test]
    public void Fmt_FSharp_Formats()
    {
        using var dir = CreateDirectory(DefaultConfig);
        dir.WriteFile("file.fs", "let   add x   y=x+y\n");
        dir.WriteFile("formatted.fs", "let add x y = x + y\n");
        dir.WriteFile("file.fsi", "module A\nval   add : int->int->int\n");
        dir.WriteFile("file.fsx", "#r \"nuget: Foo\"\nlet x=1\n");
        dir.WriteFile(
            "defines.fs",
            "#if DEBUG\nlet  mode=\"debug\"\n#else\nlet mode =   \"release\"\n#endif\n"
        );

        var result = dir.Run("fmt");
        Assert.That(result.ExitCode, Is.Zero, result.Output);
        Assert.That(dir.ReadFile("file.fs"), Is.EqualTo("let add x y = x + y\n"));
        Assert.That(dir.ReadFile("formatted.fs"), Is.EqualTo("let add x y = x + y\n"));
        Assert.That(
            dir.ReadFile("file.fsi"),
            Is.EqualTo("module A\n\nval add: int -> int -> int\n")
        );
        Assert.That(dir.ReadFile("file.fsx"), Is.EqualTo("#r \"nuget: Foo\"\nlet x = 1\n"));
        Assert.That(
            dir.ReadFile("defines.fs"),
            Is.EqualTo("#if DEBUG\nlet mode = \"debug\"\n#else\nlet mode = \"release\"\n#endif\n")
        );
        Assert.That(dir.Run("check").ExitCode, Is.Zero);
    }

    [Test]
    public void Fmt_Config_UsesConfig()
    {
        using var dir = CreateDirectory(
            """
            "lineWidth": 30,
            "newLineKind": "lf",
            "fantomas": {
              "indentWidth": 2,
              "multilineBracketStyle": "stroustrup"
            }
            """
        );
        dir.WriteFile(
            "file.fs",
            "let f x =\n    match x with\n    | Some y -> y\n    | None -> 0\nlet r = { Name = \"aaaaaaaaaa\"; Age = 1000000 }\n"
        );

        var result = dir.Run("fmt");
        Assert.That(result.ExitCode, Is.Zero, result.Output);
        Assert.That(
            dir.ReadFile("file.fs"),
            Is.EqualTo(
                "let f x =\n  match x with\n  | Some y -> y\n  | None -> 0\n\nlet r = {\n  Name = \"aaaaaaaaaa\"\n  Age = 1000000\n}\n"
            )
        );
    }

    [Test]
    public void Fmt_NoNewLineKind_UsesLineEndingsOfFile()
    {
        using var dir = CreateDirectory("");
        dir.WriteFile("crlf.fs", "let f x =\r\n  x+1\r\n");
        dir.WriteFile("lf.fs", "let f x =\n  x+1\n");

        Assert.That(dir.Run("fmt").ExitCode, Is.Zero);
        Assert.That(dir.ReadFile("crlf.fs"), Is.EqualTo("let f x = x + 1\r\n"));
        Assert.That(dir.ReadFile("lf.fs"), Is.EqualTo("let f x = x + 1\n"));
    }

    [Test]
    public void Fmt_ConfigDiagnostics_Errors()
    {
        using var dir = CreateDirectory(
            """
            "fantomas": { "unknownProp": true, "spaceBeforeColon": "test" }
            """
        );
        dir.WriteFile("file.fs", "let   x=1\n");

        var result = dir.Run("fmt");
        Assert.That(result.ExitCode, Is.Not.Zero);
        Assert.That(
            result.Output,
            Does.Contain(
                "[dprint-plugin-fantomas]: Unknown configuration property name. (unknownProp)"
            )
        );
        Assert.That(result.Output, Does.Contain("(spaceBeforeColon)"));
        Assert.That(dir.ReadFile("file.fs"), Is.EqualTo("let   x=1\n"));
    }

    [Test]
    public void Fmt_SyntaxErrors_Errors()
    {
        using var dir = CreateDirectory(DefaultConfig);
        dir.WriteFile("file.fs", "let x =  (\n");
        dir.WriteFile("defines.fs", "#if DEBUG\nlet x =  (\n#endif\nlet y = 1\n");

        var result = dir.Run("fmt");
        Assert.That(result.ExitCode, Is.Not.Zero);
        Assert.That(result.Output, Does.Contain("Fantomas could not parse the source:"));
        Assert.That(result.Output, Does.Contain("DEBUG"));
        Assert.That(dir.ReadFile("file.fs"), Is.EqualTo("let x =  (\n"));
        Assert.That(
            dir.ReadFile("defines.fs"),
            Is.EqualTo("#if DEBUG\nlet x =  (\n#endif\nlet y = 1\n")
        );
    }

    [Test]
    public void OutputResolvedConfig_Outputs()
    {
        using var dir = CreateDirectory(
            """
            "indentWidth": 3,
            "newLineKind": "crlf",
            "fantomas": { "lineWidth": 100, "spaceBeforeColon": true }
            """
        );

        var result = dir.Run("output-resolved-config");
        Assert.That(result.ExitCode, Is.Zero, result.Output);
        Assert.That(result.Output, Does.Contain("\"lineWidth\": 100"));
        Assert.That(result.Output, Does.Contain("\"indentWidth\": 3"));
        Assert.That(result.Output, Does.Contain("\"newLineKind\": \"crlf\""));
        Assert.That(result.Output, Does.Contain("\"spaceBeforeColon\": true"));
        Assert.That(result.Output, Does.Contain("\"multilineBracketStyle\": \"aligned\""));
    }

    [Test]
    public void License_OutputsLicense()
    {
        using var dir = CreateDirectory(DefaultConfig);

        var result = dir.Run("license");
        Assert.That(result.ExitCode, Is.Zero, result.Output);
        Assert.That(result.Output, Does.Contain("==== DPRINT-PLUGIN-FANTOMAS LICENSE ===="));
        Assert.That(
            result.Output,
            Does.Contain(new Plugin().GetLicenseText().Split('\n')[0].Trim())
        );
    }

    [Test]
    public void Fmt_Encodings_KeepsEncoding()
    {
        using var dir = CreateDirectory(DefaultConfig);
        var text = "let   x=1\n// é\n";
        var expectedText = "let x = 1\n// é\n";
        var utf8Bom = Encoding.UTF8.GetPreamble();
        var utf16 = new UnicodeEncoding(bigEndian: false, byteOrderMark: true);
        dir.WriteFile("bom.fs", [.. utf8Bom, .. Encoding.UTF8.GetBytes(text)]);
        dir.WriteFile("utf16.fs", [.. utf16.GetPreamble(), .. utf16.GetBytes(text)]);

        var result = dir.Run("fmt");
        Assert.That(result.ExitCode, Is.Zero, result.Output);
        Assert.That(
            dir.ReadFileBytes("bom.fs"),
            Is.EqualTo((byte[])[.. utf8Bom, .. Encoding.UTF8.GetBytes(expectedText)])
        );
        Assert.That(
            dir.ReadFileBytes("utf16.fs"),
            Is.EqualTo((byte[])[.. utf16.GetPreamble(), .. utf16.GetBytes(expectedText)])
        );
        Assert.That(dir.Run("check").ExitCode, Is.Zero);
    }

    [Test]
    public void Fmt_InvalidUtf8_Errors()
    {
        using var dir = CreateDirectory(DefaultConfig);
        dir.WriteFile("file.fs", [.. Encoding.UTF8.GetBytes("let   x=1 // "), 0xFF, (byte)'\n']);

        var result = dir.Run("fmt");
        Assert.That(result.ExitCode, Is.Not.Zero);
        Assert.That(result.Output, Does.Contain("Error formatting"));
    }

    [Test]
    public void EditorService_CanFormat_CanFormat()
    {
        using var dir = CreateDirectory(DefaultConfig);
        using var editorService = dir.StartEditorService();

        foreach (var extension in Plugin.FileExtensions)
            Assert.That(
                editorService.CanFormat(dir.GetPath($"file.{extension}")),
                Is.True,
                extension
            );
    }

    [Test]
    public void EditorService_Format_Formats()
    {
        using var dir = CreateDirectory(DefaultConfig);
        using var editorService = dir.StartEditorService();

        Assert.That(
            editorService.FormatText(dir.GetPath("file.fs"), "let   x=1\n"),
            Is.EqualTo("let x = 1\n")
        );
        Assert.That(editorService.FormatText(dir.GetPath("file.fs"), "let x = 1\n"), Is.Null);
        // not a file the plugin formats
        Assert.That(editorService.FormatText(dir.GetPath("file.txt"), "let   x=1\n"), Is.Null);
    }

    [Test]
    public void EditorService_FormatRange_NoChange()
    {
        using var dir = CreateDirectory(DefaultConfig);
        using var editorService = dir.StartEditorService();
        var text = "let   x=1\nlet   y=2\n";

        Assert.That(
            editorService.FormatText(dir.GetPath("file.fs"), text, (0, "let   x=1".Length)),
            Is.Null
        );
    }

    [Test]
    public void EditorService_OverrideConfig_UsesOverride()
    {
        using var dir = CreateDirectory(DefaultConfig);
        using var editorService = dir.StartEditorService();
        var filePath = dir.GetPath("file.fs");
        var text = "let f x =\n    match x with\n    | 1 -> 2\n    | _ -> 0\n";

        Assert.That(
            editorService.FormatText(
                filePath,
                text,
                overrideConfigJson: """{ "indentWidth": 2 }"""
            ),
            Is.EqualTo("let f x =\n  match x with\n  | 1 -> 2\n  | _ -> 0\n")
        );
        // the override isn't remembered
        Assert.That(editorService.FormatText(filePath, text), Is.Null);
    }

    /// <summary>
    /// Ensures the Wasm build gives the same result as running the plugin's code on
    /// the .NET runtime by formatting the test data with both.
    /// </summary>
    [Test]
    public void EditorService_TestData_SameAsDotNetRuntime()
    {
        using var dir = CreateDirectory(DefaultConfig);
        using var editorService = dir.StartEditorService();
        var plugin = new Plugin();
        plugin.RegisterConfig(
            1,
            Encoding.UTF8.GetBytes("""{ "global": { "newLineKind": "lf" }, "plugin": {} }""")
        );

        foreach (var filePath in TestData.GetFilePaths())
        {
            var fileName = $"file{Path.GetExtension(filePath)}";
            foreach (
                var (description, text) in TestData.GetUnformattedVariations(
                    File.ReadAllText(filePath)
                )
            )
            {
                var fileBytes = Encoding.UTF8.GetBytes(text);
                var expected = plugin.Format(1, fileName, fileBytes, null, null);
                var actual = editorService.Format(dir.GetPath(fileName), fileBytes);
                Assert.That(
                    ToText(actual),
                    Is.EqualTo(ToText(expected)),
                    $"{filePath} ({description})"
                );
            }
        }
    }

    private DprintDirectory CreateDirectory(string config)
    {
        return new DprintDirectory(_wasmPath, _cacheDir, config);
    }

    private static string? ToText(byte[]? bytes) =>
        bytes is null ? null : Encoding.UTF8.GetString(bytes);
}
