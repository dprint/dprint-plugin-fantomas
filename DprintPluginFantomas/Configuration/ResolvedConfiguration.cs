using System;
using System.Collections.Generic;
using Fantomas.Core;

namespace Dprint.Plugins.Fantomas.Configuration;

/// <summary>
/// The configuration used to format files.
/// </summary>
public class ResolvedConfiguration
{
    /// <summary>
    /// The value of each Fantomas option by its property name: an int, a bool, or a string for the
    /// options with a fixed set of values.
    /// </summary>
    public IReadOnlyDictionary<string, object> Options { get; init; } = null!;
    public NewLineKind NewLineKind { get; init; }

    /// <summary>
    /// Gets Fantomas' configuration for the text with "auto" resolved to the last line ending in the text.
    /// </summary>
    public FormatConfig GetFormatConfig(string text)
    {
        var endOfLine = GetNewLine(text) == "\r\n" ? EndOfLineStyle.CRLF : EndOfLineStyle.LF;
        return FantomasOptions.CreateFormatConfig(Options, endOfLine);
    }

    public Dictionary<string, object> ToDictionary()
    {
        var config = new Dictionary<string, object>(Options);
        config["newLineKind"] = NewLineKind;
        return config;
    }

    private string GetNewLine(string text)
    {
        switch (NewLineKind)
        {
            case NewLineKind.Lf:
                return "\n";
            case NewLineKind.Crlf:
                return "\r\n";
            case NewLineKind.System:
                return Environment.NewLine;
            default:
                var index = text.LastIndexOf('\n');
                return index > 0 && text[index - 1] == '\r' ? "\r\n" : "\n";
        }
    }
}

public enum NewLineKind
{
    Auto,
    Lf,
    Crlf,
    System,
}
