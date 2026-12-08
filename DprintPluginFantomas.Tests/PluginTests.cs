using System.Linq;
using System.Text;
using NUnit.Framework;

namespace Dprint.Plugins.Fantomas;

[TestFixture]
public class PluginTests
{
    [Test]
    public void GetPluginInfo_Gets()
    {
        var json = Encoding.UTF8.GetString(new Plugin().GetPluginInfo());
        Assert.That(json, Does.StartWith("""{"name":"dprint-plugin-fantomas","version":"""));
        Assert.That(
            json,
            Does.Match(
                """
                "version":"\d+\.\d+\.\d+"
                """.Trim()
            )
        );
        Assert.That(
            json,
            Does.Contain(
                """
                "configKey":"fantomas"
                """.Trim()
            )
        );
        Assert.That(
            json,
            Does.Match(
                """
                "configSchemaUrl":"https://plugins\.dprint\.dev/dprint/dprint-plugin-fantomas/\d+\.\d+\.\d+/schema\.json"
                """.Trim()
            )
        );
        Assert.That(
            json,
            Does.Contain(
                """
                "supportsRangeFormatting":false
                """.Trim()
            )
        );
    }

    [Test]
    public void GetLicenseText_Gets()
    {
        var licenseText = new Plugin().GetLicenseText();
        Assert.That(
            licenseText,
            Does.StartWith("Fantomas: Apache-2.0 - Copyright (c) 2013 Anh-Dung Phan")
        );
        Assert.That(licenseText, Does.Contain("The MIT License (MIT)"));
    }

    [Test]
    public void GetFileMatchingInfo_Gets()
    {
        Assert.That(
            ToString(new Plugin().GetFileMatchingInfo()),
            Is.EqualTo("""{"fileExtensions":["fs","fsi","fsx"],"fileNames":[]}""")
        );
    }

    [Test]
    public void RegisterConfig_GlobalAndPluginConfig_Resolves()
    {
        var plugin = new Plugin();
        plugin.RegisterConfig(
            1,
            ToBytes(
                """
                {
                  "global": { "lineWidth": 80, "indentWidth": 3, "useTabs": null, "newLineKind": "lf" },
                  "plugin": { "indentWidth": 2, "spaceBeforeColon": true, "multilineBracketStyle": "stroustrup" }
                }
                """
            )
        );

        Assert.That(ToString(plugin.GetConfigDiagnostics(1)), Is.EqualTo("[]"));
        var resolvedConfig = ToString(plugin.GetResolvedConfig(1));
        Assert.That(resolvedConfig, Does.StartWith("""{"lineWidth":80,"indentWidth":2,"""));
        Assert.That(resolvedConfig, Does.Contain(""","spaceBeforeColon":true,"""));
        Assert.That(resolvedConfig, Does.Contain(""","multilineBracketStyle":"stroustrup","""));
        Assert.That(
            resolvedConfig,
            Does.Contain(""","recordMultilineFormatter":"characterWidth",""")
        );
        Assert.That(resolvedConfig, Does.EndWith(""","newLineKind":"lf"}"""));
    }

    [Test]
    public void GetConfigDiagnostics_UnknownProperty_Diagnostic()
    {
        var plugin = new Plugin();
        plugin.RegisterConfig(1, ToBytes("""{ "global": {}, "plugin": { "unknownProp": [1] } }"""));

        Assert.That(
            ToString(plugin.GetConfigDiagnostics(1)),
            Is.EqualTo(
                """[{"propertyName":"unknownProp","message":"Unknown configuration property name."}]"""
            )
        );
    }

    [Test]
    public void GetConfigDiagnostics_ReleasedConfig_Throws()
    {
        var plugin = new Plugin();
        plugin.RegisterConfig(1, ToBytes("""{ "global": {}, "plugin": {} }"""));
        plugin.ReleaseConfig(1);

        Assert.That(
            () => plugin.GetConfigDiagnostics(1),
            Throws.Exception.With.Message.StartsWith("Could not find configuration id: 1")
        );
    }

    [Test]
    public void Format_FSharp_Formats()
    {
        var plugin = CreatePluginWithDefaultConfig();

        Assert.That(
            Format(plugin, "file.fs", "let   add x   y=x+y\n"),
            Is.EqualTo("let add x y = x + y\n")
        );
        Assert.That(Format(plugin, "file.fs", "let add x y = x + y\n"), Is.Null);
        Assert.That(
            Format(plugin, "file.fsi", "module A\nval   add : int->int->int\n"),
            Is.EqualTo("module A\n\nval add: int -> int -> int\n")
        );
        Assert.That(
            Format(plugin, "file.fsx", "#r \"nuget: Foo\"\nlet x=1\n"),
            Is.EqualTo("#r \"nuget: Foo\"\nlet x = 1\n")
        );
    }

    [Test]
    public void Format_OverrideConfig_UsesOverride()
    {
        var plugin = CreatePluginWithDefaultConfig();
        var text = "let f x =\n    match x with\n    | 1 -> Foo(1)\n    | _ -> 0\n";

        var result = plugin.Format(
            1,
            "file.fs",
            ToBytes(text),
            null,
            ToBytes("""{ "indentWidth": 2, "spaceBeforeUppercaseInvocation": true }""")
        );

        Assert.That(
            ToString(result!),
            Is.EqualTo("let f x =\n  match x with\n  | 1 -> Foo (1)\n  | _ -> 0\n")
        );
        // the override shouldn't be remembered
        Assert.That(Format(plugin, "file.fs", text), Is.Null);
    }

    [Test]
    public void Format_Range_NoChange()
    {
        var plugin = CreatePluginWithDefaultConfig();
        var text = "let   x=1\n";

        Assert.That(plugin.Format(1, "file.fs", ToBytes(text), (0, 5), null), Is.Null);
        // the whole file
        Assert.That(
            ToString(plugin.Format(1, "file.fs", ToBytes(text), (0, text.Length), null)!),
            Is.EqualTo("let x = 1\n")
        );
    }

    [Test]
    public void Format_Utf16_KeepsEncoding()
    {
        var plugin = CreatePluginWithDefaultConfig();
        var encoding = new UnicodeEncoding(bigEndian: false, byteOrderMark: true);

        var result = plugin.Format(
            1,
            "file.fs",
            encoding.GetPreamble().Concat(encoding.GetBytes("let   x=1\n")).ToArray(),
            null,
            null
        );

        Assert.That(
            result,
            Is.EqualTo(encoding.GetPreamble().Concat(encoding.GetBytes("let x = 1\n")).ToArray())
        );
    }

    private static Plugin CreatePluginWithDefaultConfig()
    {
        var plugin = new Plugin();
        plugin.RegisterConfig(
            1,
            ToBytes("""{ "global": {}, "plugin": { "newLineKind": "lf" } }""")
        );
        return plugin;
    }

    private static string? Format(Plugin plugin, string filePath, string text)
    {
        var result = plugin.Format(1, filePath, ToBytes(text), null, null);
        return result is null ? null : ToString(result);
    }

    private static byte[] ToBytes(string text) => Encoding.UTF8.GetBytes(text);

    private static string ToString(byte[] bytes) => Encoding.UTF8.GetString(bytes);
}
