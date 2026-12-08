using System.Collections.Generic;
using System.Linq;
using Fantomas.Core;

namespace Dprint.Plugins.Fantomas.Configuration;

public static class ConfigurationResolver
{
    public static (
        ResolvedConfiguration Config,
        IReadOnlyList<ConfigurationDiagnostic> Diagnostics
    ) Resolve(GlobalConfiguration globalConfig, IReadOnlyDictionary<string, object> pluginConfig)
    {
        var context = new ConfigurationResolutionContext(pluginConfig);
        var defaults = FormatConfig.Default;
        var options = new Dictionary<string, object>();
        foreach (var option in FantomasOptions.All)
        {
            options[option.Name] =
                RemoveValue(context, option) ?? GetGlobalValue(option.Name) ?? GetDefault(option);
        }

        // Fantomas only indents with spaces, so the global useTabs is ignored
        var newLineKind =
            RemoveNewLineKind(context, "newLineKind")
            ?? (
                globalConfig.NewLineKind is null
                    ? null
                    : ParseNewLineKind(context, "newLineKind", globalConfig.NewLineKind)
            )
            ?? NewLineKind.Auto;

        foreach (var key in context.GetConfigKeys())
            context.AddDiagnostic(key, "Unknown configuration property name.");

        var config = new ResolvedConfiguration { Options = options, NewLineKind = newLineKind };
        return (config, context.Diagnostics);

        object? GetGlobalValue(string name)
        {
            return name switch
            {
                "lineWidth" => globalConfig.LineWidth,
                "indentWidth" => globalConfig.IndentWidth,
                _ => null,
            };
        }

        object GetDefault(FantomasOption option)
        {
            var value = option.GetDefault(defaults);
            return option.Kind is OptionKind.MultilineFormatter or OptionKind.MultilineBracketStyle
                ? FantomasOptions.ToConfigValue(value)
                : value;
        }
    }

    private static object? RemoveValue(
        ConfigurationResolutionContext context,
        FantomasOption option
    )
    {
        switch (option.Kind)
        {
            case OptionKind.Bool:
                return context.RemoveBool(option.Name);
            case OptionKind.Int:
            case OptionKind.PositiveInt:
                var minimum = option.Kind == OptionKind.PositiveInt ? 1 : 0;
                var intValue = context.RemoveInt(option.Name);
                if (intValue < minimum)
                {
                    context.AddDiagnostic(
                        option.Name,
                        minimum == 0
                            ? "Value must be 0 or greater."
                            : "Value must be greater than 0."
                    );
                    return null;
                }
                return intValue;
            default:
                var stringValue = context.RemoveString(option.Name);
                if (stringValue is null)
                    return null;
                var values = FantomasOptions.GetEnumValues(option.Kind);
                if (values.Contains(stringValue))
                    return stringValue;
                context.AddDiagnostic(
                    option.Name,
                    $"Unknown value: {stringValue}. Expected one of: {string.Join(", ", values)}"
                );
                return null;
        }
    }

    private static NewLineKind? RemoveNewLineKind(
        ConfigurationResolutionContext context,
        string propertyName
    )
    {
        var value = context.RemoveString(propertyName);
        return value is null ? null : ParseNewLineKind(context, propertyName, value);
    }

    private static NewLineKind? ParseNewLineKind(
        ConfigurationResolutionContext context,
        string propertyName,
        string value
    )
    {
        switch (value)
        {
            case "auto":
                return NewLineKind.Auto;
            case "lf":
                return NewLineKind.Lf;
            case "crlf":
                return NewLineKind.Crlf;
            case "system":
                return NewLineKind.System;
            default:
                context.AddDiagnostic(propertyName, $"Unknown new line kind: {value}");
                return null;
        }
    }
}
