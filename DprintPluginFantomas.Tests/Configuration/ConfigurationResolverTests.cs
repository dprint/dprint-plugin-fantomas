using System.Collections.Generic;
using System.Linq;
using Fantomas.Core;
using NUnit.Framework;

namespace Dprint.Plugins.Fantomas.Configuration;

[TestFixture]
public class ConfigurationResolverTests
{
    [Test]
    public void Resolve_Default_UsesFantomasDefaults()
    {
        var (config, diagnostics) = ConfigurationResolver.Resolve(
            new(),
            new Dictionary<string, object>()
        );

        Assert.That(diagnostics, Is.Empty);
        Assert.That(config.NewLineKind, Is.EqualTo(NewLineKind.Auto));
        // everything besides the newline matches Fantomas' defaults
        var formatConfig = config.GetFormatConfig("a\n");
        Assert.That(formatConfig.EndOfLine, Is.EqualTo(EndOfLineStyle.LF));
        foreach (var property in typeof(FormatConfig).GetProperties())
        {
            if (property.GetMethod!.IsStatic || property.Name == "EndOfLine")
                continue;
            Assert.That(
                property.GetValue(formatConfig),
                Is.EqualTo(property.GetValue(FormatConfig.Default)),
                property.Name
            );
        }
    }

    [Test]
    public void Resolve_EveryFantomasOption_HasAProperty()
    {
        // FormatConfig's properties, besides the newline that's resolved for each file
        var fantomasProperties = typeof(FormatConfig)
            .GetProperties()
            .Where(p => p.DeclaringType == typeof(FormatConfig) && p.CanRead)
            .Where(p => p.GetMethod!.IsPublic && !p.GetMethod.IsStatic)
            .Select(p => p.Name)
            .Where(name => name is not ("EndOfLine" or "IsStroustrupStyle"))
            .ToList();

        Assert.That(FantomasOptions.All, Has.Count.EqualTo(fantomasProperties.Count));
    }

    [Test]
    public void Resolve_GlobalConfig_Applies()
    {
        var globalConfig = new GlobalConfiguration
        {
            LineWidth = 80,
            IndentWidth = 2,
            UseTabs = true,
            NewLineKind = "crlf",
        };

        var (config, diagnostics) = ConfigurationResolver.Resolve(
            globalConfig,
            new Dictionary<string, object>()
        );

        Assert.That(diagnostics, Is.Empty);
        Assert.That(config.Options["lineWidth"], Is.EqualTo(80));
        Assert.That(config.Options["indentWidth"], Is.EqualTo(2));
        Assert.That(config.NewLineKind, Is.EqualTo(NewLineKind.Crlf));
        Assert.That(config.GetFormatConfig("a\n").EndOfLine, Is.EqualTo(EndOfLineStyle.CRLF));
    }

    [Test]
    public void Resolve_PluginConfig_OverridesGlobalConfig()
    {
        var globalConfig = new GlobalConfiguration
        {
            LineWidth = 80,
            IndentWidth = 2,
            NewLineKind = "crlf",
        };

        var (config, diagnostics) = ConfigurationResolver.Resolve(
            globalConfig,
            new Dictionary<string, object>
            {
                ["lineWidth"] = 100,
                ["indentWidth"] = 3,
                ["newLineKind"] = "lf",
                ["spaceBeforeColon"] = true,
                ["maxIfThenShortWidth"] = 20,
                ["recordMultilineFormatter"] = "numberOfItems",
                ["multilineBracketStyle"] = "stroustrup",
            }
        );

        Assert.That(diagnostics, Is.Empty);
        var formatConfig = config.GetFormatConfig("a\r\n");
        Assert.That(formatConfig.MaxLineLength, Is.EqualTo(100));
        Assert.That(formatConfig.IndentSize, Is.EqualTo(3));
        Assert.That(formatConfig.EndOfLine, Is.EqualTo(EndOfLineStyle.LF));
        Assert.That(formatConfig.SpaceBeforeColon, Is.True);
        Assert.That(formatConfig.MaxIfThenShortWidth, Is.EqualTo(20));
        Assert.That(
            formatConfig.RecordMultilineFormatter,
            Is.EqualTo(MultilineFormatterType.NumberOfItems)
        );
        Assert.That(
            formatConfig.MultilineBracketStyle,
            Is.EqualTo(MultilineBracketStyle.Stroustrup)
        );
    }

    [Test]
    public void Resolve_InvalidValues_Diagnostics()
    {
        var (config, diagnostics) = ConfigurationResolver.Resolve(
            new(),
            new Dictionary<string, object>
            {
                ["lineWidth"] = 0,
                ["maxRecordWidth"] = -1,
                ["maxArrayOrListWidth"] = 0,
                ["spaceBeforeColon"] = "yes",
                ["multilineBracketStyle"] = "other",
                ["newLineKind"] = "cr",
                ["useTabs"] = true,
            }
        );

        Assert.That(
            diagnostics.Select(d => (d.PropertyName, d.Message)),
            Is.EquivalentTo(
                new[]
                {
                    ("lineWidth", "Value must be greater than 0."),
                    ("maxRecordWidth", "Value must be 0 or greater."),
                    ("spaceBeforeColon", "Value must be a Boolean"),
                    (
                        "multilineBracketStyle",
                        "Unknown value: other. Expected one of: cramped, aligned, stroustrup"
                    ),
                    ("newLineKind", "Unknown new line kind: cr"),
                    ("useTabs", "Unknown configuration property name."),
                }
            )
        );
        // invalid values fall back to the defaults
        Assert.That(config.Options["lineWidth"], Is.EqualTo(FormatConfig.Default.MaxLineLength));
        Assert.That(config.Options["maxArrayOrListWidth"], Is.EqualTo(0));
    }

    [Test]
    public void ToDictionary_Default_HasEveryProperty()
    {
        var (config, _) = ConfigurationResolver.Resolve(new(), new Dictionary<string, object>());

        var dictionary = config.ToDictionary();

        Assert.That(
            dictionary.Keys,
            Is.EquivalentTo(FantomasOptions.All.Select(o => o.Name).Append("newLineKind"))
        );
        Assert.That(dictionary["multilineBracketStyle"], Is.EqualTo("aligned"));
        Assert.That(dictionary["recordMultilineFormatter"], Is.EqualTo("characterWidth"));
    }
}
