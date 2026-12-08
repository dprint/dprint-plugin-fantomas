using System;
using System.Linq;
using System.Text;
using Dprint.Plugins.Fantomas.Configuration;
using Fantomas.Core;
using Fantomas.FCS.Diagnostics;
using Fantomas.FCS.Syntax;
using Fantomas.FCS.SyntaxTrivia;
using Fantomas.FCS.Text;
using Microsoft.FSharp.Collections;
using Microsoft.FSharp.Control;
using Microsoft.FSharp.Core;
using static Fantomas.FCS.Parse;

namespace Dprint.Plugins.Fantomas.Formatters;

/// <summary>
/// Formats files with Fantomas.
/// </summary>
public class FileFormatter
{
    public FileFormatter(ResolvedConfiguration config)
    {
        Config = config;
    }

    public ResolvedConfiguration Config { get; }

    /// <summary>
    /// Formats the file returning the formatted bytes or null when there was no change.
    /// </summary>
    public byte[]? Format(string filePath, byte[] code, (int Start, int End)? byteRange)
    {
        // Fantomas can only format a whole file
        if (byteRange is { } range && (range.Start > 0 || range.End < code.Length))
            return null;

        var encoding = DetectEncoding(code);
        var preambleLength = encoding.Preamble.Length;
        var text = encoding.GetString(code, preambleLength, code.Length - preambleLength);
        // the Fantomas CLI only formats files with this extension as signature files
        var isSignature = filePath.EndsWith(".fsi", StringComparison.Ordinal);
        var formatted = FormatDocument(isSignature, text, Config.GetFormatConfig(text));
        if (formatted == text)
            return null;
        // the Fantomas CLI doesn't write the formatted code when it's no longer valid
        var validation = RunSynchronously(
            CodeFormatter.ValidateFSharpCodeAsync(isSignature, formatted)
        );
        if (!validation.IsValid)
            throw new Exception(
                "Fantomas formatted the code into invalid F#, so it was left as it was. Please report this to Fantomas.\n"
                    + string.Join("\n", validation.Diagnostics.Select(FormatDiagnostic))
            );

        var bytes = GetBytes(formatted, encoding);
        return bytes.AsSpan().SequenceEqual(code) ? null : bytes;
    }

    /// <summary>
    /// Does the same as Fantomas' <c>CodeFormatter.FormatDocumentAsync</c>, but synchronously.
    /// </summary>
    /// <remarks>
    /// Fantomas parses and formats each combination of conditional defines with
    /// <c>Async.Parallel</c>, which needs a thread pool that the Wasm module doesn't have.
    /// </remarks>
    private static string FormatDocument(bool isSignature, string text, FormatConfig config)
    {
        var source = CodeFormatterImpl.getSourceText(text);
        var (baseTree, baseDiagnostics) = ParseFile(isSignature, source, FSharpList<string>.Empty);
        var directives = GetConditionalDirectives(baseTree);
        if (directives.IsEmpty)
        {
            if (HasErrors(baseDiagnostics))
                throw new ParseException(baseDiagnostics);
            return FormatAst(baseTree).Code;
        }

        var results = new System.Collections.Generic.List<Tuple<DefineCombination, FormatResult>>();
        var failures = new System.Collections.Generic.List<string>();
        foreach (var defineCombination in Defines.getDefineCombination(directives))
        {
            // the combination without defines was already parsed to find the directives
            var (tree, diagnostics) = defineCombination.Value.IsEmpty
                ? (baseTree, baseDiagnostics)
                : ParseFile(isSignature, source, defineCombination.Value);
            if (HasErrors(diagnostics))
            {
                failures.Add(
                    defineCombination.Value.IsEmpty
                        ? "no defines"
                        : string.Join(", ", defineCombination.Value)
                );
                continue;
            }
            results.Add(Tuple.Create(defineCombination, FormatAst(tree)));
        }
        if (failures.Count > 0)
            throw new DefineParseException(ListModule.OfSeq(failures));

        return results.Count == 1
            ? results[0].Item2.Code
            : MultipleDefineCombinations
                .mergeMultipleFormatResults(config, ListModule.OfSeq(results))
                .Code;

        FormatResult FormatAst(ParsedInput tree) =>
            CodeFormatterImpl.formatAST(
                tree,
                FSharpOption<ISourceText>.Some(source),
                config,
                FSharpOption<Position>.None
            );
    }

    private static (ParsedInput, FSharpList<FSharpParserDiagnostic>) ParseFile(
        bool isSignature,
        ISourceText source,
        FSharpList<string> defines
    )
    {
        var result = parseFile(isSignature, source, defines);
        return (result.Item1, result.Item2);
    }

    private static FSharpList<ConditionalDirectiveTrivia> GetConditionalDirectives(ParsedInput tree)
    {
        return tree switch
        {
            ParsedInput.ImplFile implFile => implFile.Item.trivia.ConditionalDirectives,
            ParsedInput.SigFile sigFile => sigFile.Item.trivia.ConditionalDirectives,
            _ => throw new InvalidOperationException("Unknown kind of parsed input."),
        };
    }

    /// <summary>
    /// Runs an F# async computation that doesn't wait on anything to completion on this thread.
    /// </summary>
    /// <remarks>
    /// <c>Async.RunSynchronously</c> waits for the computation on another thread, which the Wasm
    /// module doesn't have.
    /// </remarks>
    private static T RunSynchronously<T>(FSharpAsync<T> computation)
    {
        var task = FSharpAsync.StartImmediateAsTask(
            computation,
            FSharpOption<System.Threading.CancellationToken>.None
        );
        if (!task.IsCompleted)
            throw new InvalidOperationException(
                "Expected the computation to complete synchronously."
            );
        return task.GetAwaiter().GetResult();
    }

    private static bool HasErrors(FSharpList<FSharpParserDiagnostic> diagnostics)
    {
        return diagnostics.Any(d => d.Severity.IsError);
    }

    private static string FormatDiagnostic(FSharpParserDiagnostic diagnostic)
    {
        return diagnostic.Range is { } range
            ? $"{diagnostic.Message} ({range.Value.StartLine}:{range.Value.StartColumn + 1})"
            : diagnostic.Message;
    }

    private static byte[] GetBytes(string text, Encoding encoding)
    {
        var preamble = encoding.Preamble;
        var bytes = new byte[preamble.Length + encoding.GetByteCount(text)];
        preamble.CopyTo(bytes);
        encoding.GetBytes(text, 0, text.Length, bytes, preamble.Length);
        return bytes;
    }

    /// <summary>
    /// Gets the encoding based on the byte order mark, defaulting to UTF-8.
    /// </summary>
    private static Encoding DetectEncoding(byte[] code)
    {
        Encoding[] encodingsWithPreamble =
        [
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true),
            new UnicodeEncoding(bigEndian: false, byteOrderMark: true, throwOnInvalidBytes: true),
            new UnicodeEncoding(bigEndian: true, byteOrderMark: true, throwOnInvalidBytes: true),
        ];
        return encodingsWithPreamble.FirstOrDefault(encoding =>
                code.AsSpan().StartsWith(encoding.Preamble)
            )
            ?? new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    }
}
