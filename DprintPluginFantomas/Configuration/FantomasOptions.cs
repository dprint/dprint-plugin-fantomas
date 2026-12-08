using System;
using System.Collections.Generic;
using Fantomas.Core;

namespace Dprint.Plugins.Fantomas.Configuration;

public enum OptionKind
{
    /// <summary>
    /// An integer that's 0 or more.
    /// </summary>
    Int,

    /// <summary>
    /// An integer that's 1 or more.
    /// </summary>
    PositiveInt,
    Bool,
    MultilineFormatter,
    MultilineBracketStyle,
}

/// <summary>
/// A Fantomas setting that can be specified in the plugin's configuration.
/// </summary>
/// <param name="Name">The property name in the configuration.</param>
/// <param name="Section">The heading the property is shown under on dprint.dev.</param>
/// <param name="GetDefault">Gets the value from Fantomas' configuration.</param>
/// <param name="Example">Code that formats differently with each value, shown on dprint.dev.</param>
public record FantomasOption(
    string Name,
    string Section,
    string Description,
    OptionKind Kind,
    Func<FormatConfig, object> GetDefault,
    string[]? Example = null
);

/// <summary>
/// The Fantomas settings, in the order of Fantomas' documentation.
/// </summary>
/// <remarks>
/// The names are Fantomas' names in camel case, except for the ones that dprint has a global
/// property for (ex. <c>lineWidth</c> instead of <c>maxLineLength</c>).
/// </remarks>
public static class FantomasOptions
{
    public const string GeneralSection = "General";
    public const string SpacingSection = "Spacing";
    public const string WidthSection = "Maximum widths";
    public const string GResearchSection = "G-Research style";
    public const string OtherSection = "Other";

    public static readonly IReadOnlyList<FantomasOption> All =
    [
        new(
            "lineWidth",
            GeneralSection,
            "The column where Fantomas breaks F# constructs into new lines. Fantomas' `max_line_length`.",
            OptionKind.PositiveInt,
            c => c.MaxLineLength
        ),
        new(
            "indentWidth",
            GeneralSection,
            "The number of spaces for an indent. Fantomas' `indent_size`.",
            OptionKind.PositiveInt,
            c => c.IndentSize
        ),
        new(
            "insertFinalNewline",
            GeneralSection,
            "Adds a newline at the end of the file.",
            OptionKind.Bool,
            c => c.InsertFinalNewline,
            ["let a = 42"]
        ),
        new(
            "spaceBeforeParameter",
            SpacingSection,
            "Adds a space after the name of a function and before the opening parenthesis of the first parameter. This affects function definitions.",
            OptionKind.Bool,
            c => c.SpaceBeforeParameter,
            ["let value (a: int) = x", "let DumpTrace() = ()"]
        ),
        new(
            "spaceBeforeLowercaseInvocation",
            SpacingSection,
            "Adds a space after the name of a lowercase function and before the opening parenthesis of the first argument. This affects function invocations in expressions and patterns. Only the name right before the parenthesis decides whether this or `spaceBeforeUppercaseInvocation` applies, and neither applies unless what's called is a plain dotted name.",
            OptionKind.Bool,
            c => c.SpaceBeforeLowercaseInvocation,
            ["value (a, b)", "startTimer ()", "", "match x with", "| value (a, b) -> ()"]
        ),
        new(
            "spaceBeforeUppercaseInvocation",
            SpacingSection,
            "Adds a space after the name of an uppercase function and before the opening parenthesis of the first argument. This affects function invocations in expressions and patterns. Only the name right before the parenthesis decides whether this or `spaceBeforeLowercaseInvocation` applies, and neither applies unless what's called is a plain dotted name.",
            OptionKind.Bool,
            c => c.SpaceBeforeUppercaseInvocation,
            ["Value(a, b)", "person.ToString()", "", "match x with", "| Value(a, b) -> ()"]
        ),
        new(
            "spaceBeforeClassConstructor",
            SpacingSection,
            "Adds a space after a type name and before the class constructor.",
            OptionKind.Bool,
            c => c.SpaceBeforeClassConstructor,
            ["type Person() =", "    class", "    end"]
        ),
        new(
            "spaceBeforeMember",
            SpacingSection,
            "Adds a space after a member name and before the opening parenthesis of the first parameter.",
            OptionKind.Bool,
            c => c.SpaceBeforeMember,
            [
                "type Person() =",
                "    member this.Walk(distance: int) = ()",
                "    member this.Sleep() = ignore",
                "    member __.singAlong() = ()",
            ]
        ),
        new(
            "spaceBeforeColon",
            SpacingSection,
            "Adds a space before `:`. Not every `:` is affected.",
            OptionKind.Bool,
            c => c.SpaceBeforeColon,
            [
                "type Point = { x: int; y: int }",
                "let myValue: int = 42",
                "let update (msg: Msg) (model: Model) : Model = model",
            ]
        ),
        new(
            "spaceAfterComma",
            SpacingSection,
            "Adds a space after `,` in tuples.",
            OptionKind.Bool,
            c => c.SpaceAfterComma,
            ["myValue.SomeFunction(foo, bar, somethingElse)", "(a, b, c)"]
        ),
        new(
            "spaceBeforeSemicolon",
            SpacingSection,
            "Adds a space before `;` in records, arrays, lists, etc.",
            OptionKind.Bool,
            c => c.SpaceBeforeSemicolon,
            ["let a = [ 1; 2; 3 ]", "let b = [| foo; bar |]", "type C = { X: int; Y: int }"]
        ),
        new(
            "spaceAfterSemicolon",
            SpacingSection,
            "Adds a space after `;` in records, arrays, lists, etc.",
            OptionKind.Bool,
            c => c.SpaceAfterSemicolon,
            ["let a = [ 1; 2; 3 ]", "let b = [| foo; bar |]", "type C = { X: int; Y: int }"]
        ),
        new(
            "spaceAroundDelimiter",
            SpacingSection,
            "Adds a space inside delimiters like `[`, `[|` and `{`.",
            OptionKind.Bool,
            c => c.SpaceAroundDelimiter,
            ["let a = [ 1; 2; 3 ]", "let b = [| 4; 5; 6 |]"]
        ),
        new(
            "maxIfThenShortWidth",
            WidthSection,
            "The maximum width of an if/then expression without an else for it to stay on one line.",
            OptionKind.Int,
            c => c.MaxIfThenShortWidth
        ),
        new(
            "maxIfThenElseShortWidth",
            WidthSection,
            "The maximum width of an if/then/else expression for it to stay on one line.",
            OptionKind.Int,
            c => c.MaxIfThenElseShortWidth
        ),
        new(
            "maxInfixOperatorExpression",
            WidthSection,
            "The maximum width of an infix expression for it to stay on one line.",
            OptionKind.Int,
            c => c.MaxInfixOperatorExpression
        ),
        new(
            "maxRecordWidth",
            WidthSection,
            "The maximum width of a record for it to stay on one line. Only used when `recordMultilineFormatter` is `characterWidth`.",
            OptionKind.Int,
            c => c.MaxRecordWidth
        ),
        new(
            "maxRecordNumberOfItems",
            WidthSection,
            "The maximum number of fields of a record for it to stay on one line. Only used when `recordMultilineFormatter` is `numberOfItems`.",
            OptionKind.Int,
            c => c.MaxRecordNumberOfItems
        ),
        new(
            "recordMultilineFormatter",
            WidthSection,
            "What decides whether a record goes on multiple lines. Records still go on multiple lines when they don't fit in `lineWidth`.",
            OptionKind.MultilineFormatter,
            c => c.RecordMultilineFormatter,
            [
                "type R = { x: int }",
                "type S = { x: int; y: string }",
                "let myRecord = { r = 3 }",
                "let myRecord' = { r with x = 3; y = \"hello\" }",
            ]
        ),
        new(
            "maxArrayOrListWidth",
            WidthSection,
            "The maximum width of an array or list for it to stay on one line. Only used when `arrayOrListMultilineFormatter` is `characterWidth`.",
            OptionKind.Int,
            c => c.MaxArrayOrListWidth
        ),
        new(
            "maxArrayOrListNumberOfItems",
            WidthSection,
            "The maximum number of items in an array or list for it to stay on one line. Only used when `arrayOrListMultilineFormatter` is `numberOfItems`.",
            OptionKind.Int,
            c => c.MaxArrayOrListNumberOfItems
        ),
        new(
            "arrayOrListMultilineFormatter",
            WidthSection,
            "What decides whether an array or list goes on multiple lines. They still go on multiple lines when they don't fit in `lineWidth`.",
            OptionKind.MultilineFormatter,
            c => c.ArrayOrListMultilineFormatter,
            ["let myArray = [| one; two; three |]"]
        ),
        new(
            "maxValueBindingWidth",
            WidthSection,
            "The maximum width of a `let` or member value binding for it to stay on one line. The width is of the pattern and the expression, not the keywords.",
            OptionKind.Int,
            c => c.MaxValueBindingWidth
        ),
        new(
            "maxFunctionBindingWidth",
            WidthSection,
            "The maximum width of the expression of a function or member binding for it to stay on one line.",
            OptionKind.Int,
            c => c.MaxFunctionBindingWidth
        ),
        new(
            "multilineBracketStyle",
            WidthSection,
            "How brackets of records, arrays and lists that span multiple lines are formatted.",
            OptionKind.MultilineBracketStyle,
            c => c.MultilineBracketStyle,
            [
                "let myRecord =",
                "    { Level = 1",
                "      Progress = \"foo\"",
                "      Bar = \"bar\"",
                "      Street = \"Bakerstreet\"",
                "      Number = 42 }",
                "",
                "type Range =",
                "    { From: float",
                "      To: float",
                "      FileName: string }",
            ]
        ),
        new(
            "newlineBeforeMultilineComputationExpression",
            WidthSection,
            "Adds a newline before a computation expression that spans multiple lines.",
            OptionKind.Bool,
            c => c.NewlineBeforeMultilineComputationExpression,
            [
                "let something =",
                "    task {",
                "        let! thing = otherThing ()",
                "        return 5",
                "    }",
            ]
        ),
        new(
            "newlineBetweenTypeDefinitionAndMembers",
            GResearchSection,
            "Adds a blank line between a type definition and its first member.",
            OptionKind.Bool,
            c => c.NewlineBetweenTypeDefinitionAndMembers,
            [
                "type Range =",
                "    { From: float",
                "      To: float }",
                "    member this.Length = this.To - this.From",
            ]
        ),
        new(
            "alignFunctionSignatureToIndentation",
            GResearchSection,
            "When a function signature is wider than `lineWidth`, also puts the equals sign and return type on their own lines.",
            OptionKind.Bool,
            c => c.AlignFunctionSignatureToIndentation,
            [
                "[<FunctionName(\"FormatCode\")>]",
                "let run ([<HttpTrigger(AuthorizationLevel.Anonymous, \"get\", \"post\", Route = \"{*any}\")>] req: HttpRequest) (log: ILogger) : HttpResponse =",
                "    Http.main CodeFormatter.GetVersion format FormatConfig.FormatConfig.Default log req",
            ]
        ),
        new(
            "alternativeLongMemberDefinitions",
            GResearchSection,
            "An alternative way to format long member and constructor definitions, which mostly differs in where the equals sign and return type go.",
            OptionKind.Bool,
            c => c.AlternativeLongMemberDefinitions,
            [
                "type D() =",
                "    member _.LongMethodWithLotsOfParameters(aVeryLongParam: AVeryLongTypeThatYouNeedToUse, aSecondVeryLongParam: AVeryLongTypeThatYouNeedToUse, aThirdVeryLongParam: AVeryLongTypeThatYouNeedToUse) : ReturnType =",
                "        42",
            ]
        ),
        new(
            "multiLineLambdaClosingNewline",
            GResearchSection,
            "Puts the closing parenthesis of a multiline lambda argument on the next line.",
            OptionKind.Bool,
            c => c.MultiLineLambdaClosingNewline,
            [
                "let printListWithOffset a list1 =",
                "    List.iter",
                "        (fun { ItemOne = a } ->",
                "            // print",
                "            printfn \"%s\" a)",
                "        list1",
            ]
        ),
        new(
            "experimentalKeepIndentInBranch",
            GResearchSection,
            "Keeps the last branch of a match or if/then/else expression at the indentation of the whole expression, when it already was. Experimental.",
            OptionKind.Bool,
            c => c.ExperimentalKeepIndentInBranch,
            [
                "let main argv =",
                "    let args = parse argv",
                "    if args.DryRun = RunMode.Dry then",
                "        printfn \"Would execute actions\"",
                "        0",
                "    else",
                "    let output = Library.execute args",
                "    0",
            ]
        ),
        new(
            "barBeforeDiscriminatedUnionDeclaration",
            GResearchSection,
            "Always adds a `|` before each case of a discriminated union declaration. Otherwise it's left out of short single-case unions.",
            OptionKind.Bool,
            c => c.BarBeforeDiscriminatedUnionDeclaration,
            ["type MyDU = Short of int"]
        ),
        new(
            "blankLinesAroundNestedMultilineExpressions",
            OtherSection,
            "Surrounds nested multiline expressions with blank lines. Existing blank lines are kept.",
            OptionKind.Bool,
            c => c.BlankLinesAroundNestedMultilineExpressions,
            [
                "let topLevelFunction () =",
                "    printfn \"Something to print\"",
                "    try",
                "        nothing ()",
                "    with ex ->",
                "        splash ()",
                "    ()",
            ]
        ),
        new(
            "keepMaxNumberOfBlankLines",
            OtherSection,
            "The maximum number of consecutive blank lines to keep from the input. It doesn't limit the blank lines Fantomas adds.",
            OptionKind.Int,
            c => c.KeepMaxNumberOfBlankLines
        ),
        new(
            "experimentalElmish",
            OtherSection,
            "Applies the stroustrup bracket style to the last one or two array or list arguments of a function application. Always on when `multilineBracketStyle` is `stroustrup`.",
            OptionKind.Bool,
            c => c.ExperimentalElmish,
            [
                "let singleList =",
                "    Html.div [ Html.h1 [ str \"Some title\" ]; Html.ul [ for p in model.Points do Html.li [ str $\"%i{p.X}, %i{p.Y}\" ] ] ]",
            ]
        ),
    ];

    /// <summary>
    /// Gets the configuration values of a multiline formatter or bracket style.
    /// </summary>
    public static IReadOnlyList<string> GetEnumValues(OptionKind kind)
    {
        return kind switch
        {
            OptionKind.MultilineFormatter => ["characterWidth", "numberOfItems"],
            OptionKind.MultilineBracketStyle => ["cramped", "aligned", "stroustrup"],
            _ => [],
        };
    }

    /// <summary>
    /// Gets the configuration value of a Fantomas enum value.
    /// </summary>
    public static string ToConfigValue(object value)
    {
        return value switch
        {
            MultilineFormatterType { IsCharacterWidth: true } => "characterWidth",
            MultilineFormatterType { IsNumberOfItems: true } => "numberOfItems",
            MultilineBracketStyle { IsCramped: true } => "cramped",
            MultilineBracketStyle { IsAligned: true } => "aligned",
            MultilineBracketStyle { IsStroustrup: true } => "stroustrup",
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
        };
    }

    /// <summary>
    /// Creates Fantomas' configuration from the resolved values.
    /// </summary>
    public static FormatConfig CreateFormatConfig(
        IReadOnlyDictionary<string, object> values,
        EndOfLineStyle endOfLine
    )
    {
        return new FormatConfig(
            indentSize: Int("indentWidth"),
            maxLineLength: Int("lineWidth"),
            endOfLine: endOfLine,
            insertFinalNewline: Bool("insertFinalNewline"),
            spaceBeforeParameter: Bool("spaceBeforeParameter"),
            spaceBeforeLowercaseInvocation: Bool("spaceBeforeLowercaseInvocation"),
            spaceBeforeUppercaseInvocation: Bool("spaceBeforeUppercaseInvocation"),
            spaceBeforeClassConstructor: Bool("spaceBeforeClassConstructor"),
            spaceBeforeMember: Bool("spaceBeforeMember"),
            spaceBeforeColon: Bool("spaceBeforeColon"),
            spaceAfterComma: Bool("spaceAfterComma"),
            spaceBeforeSemicolon: Bool("spaceBeforeSemicolon"),
            spaceAfterSemicolon: Bool("spaceAfterSemicolon"),
            spaceAroundDelimiter: Bool("spaceAroundDelimiter"),
            maxIfThenShortWidth: Int("maxIfThenShortWidth"),
            maxIfThenElseShortWidth: Int("maxIfThenElseShortWidth"),
            maxInfixOperatorExpression: Int("maxInfixOperatorExpression"),
            maxRecordWidth: Int("maxRecordWidth"),
            maxRecordNumberOfItems: Int("maxRecordNumberOfItems"),
            recordMultilineFormatter: MultilineFormatter("recordMultilineFormatter"),
            maxArrayOrListWidth: Int("maxArrayOrListWidth"),
            maxArrayOrListNumberOfItems: Int("maxArrayOrListNumberOfItems"),
            arrayOrListMultilineFormatter: MultilineFormatter("arrayOrListMultilineFormatter"),
            maxValueBindingWidth: Int("maxValueBindingWidth"),
            maxFunctionBindingWidth: Int("maxFunctionBindingWidth"),
            newlineBetweenTypeDefinitionAndMembers: Bool("newlineBetweenTypeDefinitionAndMembers"),
            alignFunctionSignatureToIndentation: Bool("alignFunctionSignatureToIndentation"),
            alternativeLongMemberDefinitions: Bool("alternativeLongMemberDefinitions"),
            multiLineLambdaClosingNewline: Bool("multiLineLambdaClosingNewline"),
            experimentalKeepIndentInBranch: Bool("experimentalKeepIndentInBranch"),
            blankLinesAroundNestedMultilineExpressions: Bool(
                "blankLinesAroundNestedMultilineExpressions"
            ),
            barBeforeDiscriminatedUnionDeclaration: Bool("barBeforeDiscriminatedUnionDeclaration"),
            multilineBracketStyle: BracketStyle("multilineBracketStyle"),
            keepMaxNumberOfBlankLines: Int("keepMaxNumberOfBlankLines"),
            newlineBeforeMultilineComputationExpression: Bool(
                "newlineBeforeMultilineComputationExpression"
            ),
            experimentalElmish: Bool("experimentalElmish")
        );

        int Int(string name) => (int)values[name];

        bool Bool(string name) => (bool)values[name];

        MultilineFormatterType MultilineFormatter(string name) =>
            (string)values[name] == "numberOfItems"
                ? MultilineFormatterType.NumberOfItems
                : MultilineFormatterType.CharacterWidth;

        MultilineBracketStyle BracketStyle(string name) =>
            (string)values[name] switch
            {
                "cramped" => MultilineBracketStyle.Cramped,
                "stroustrup" => MultilineBracketStyle.Stroustrup,
                _ => MultilineBracketStyle.Aligned,
            };
    }
}
