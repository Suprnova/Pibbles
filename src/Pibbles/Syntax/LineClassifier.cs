using Pibbles.Diagnostics;

namespace Pibbles.Syntax;

/// <summary>The lines layer's output: the token stream the parser reads, the comment lines, and the problems found on the way.</summary>
internal sealed record ClassifiedLines(IReadOnlyList<LineToken> Tokens, IReadOnlyList<Comment> Comments, IReadOnlyList<Diagnostic> Diagnostics);

/// <summary>
/// Splits a source file into lines, classifies each one by how it starts, and turns indentation into
/// indent and dedent tokens, following the lines layer of the grammar in <c>docs/language/reference.md</c>.
/// </summary>
/// <remarks>
/// Blank, comment and note lines don't take part in indentation, and don't appear in the token stream. Comment lines are
/// kept apart, for tools that read them.
/// </remarks>
internal sealed class LineClassifier
{
    private const char ByteOrderMark = '\uFEFF';

    private readonly SourceText source;
    private readonly MarkerFormLog? forms;
    /// <summary>The token stream, sized at 1.5 tokens per line: one per line, plus one per indent and dedent, which come to 1.34 per line in the benchmarks' generated story.</summary>
    private readonly List<LineToken> tokens;
    private readonly List<Comment> comments = [];
    private readonly List<Diagnostic> diagnostics = [];
    private readonly Stack<int> widths = new([0]);
    private char? indentCharacter;
    private LineKind lineAbove = LineKind.Blank;

    private LineClassifier(SourceText source, MarkerFormLog? forms)
    {
        this.source = source;
        this.forms = forms;
        tokens = new(source.LineCount + source.LineCount / 2 + 2);
    }

    /// <summary>Classifies <paramref name="source"/>'s lines.</summary>
    /// <param name="source">The file.</param>
    /// <param name="forms">Where a line marker typed through an input method is recorded, or <see langword="null"/> to classify without recording it.</param>
    public static ClassifiedLines Classify(SourceText source, MarkerFormLog? forms = null) => new LineClassifier(source, forms).Run();

    private ClassifiedLines Run()
    {
        for (int number = 0; number < source.LineCount; number++)
            Read(number);

        var end = new SourceLine(source.LineCount - 1, LineKind.EndOfFile, new(source.Text.Length, 0));
        for (; widths.Count > 1; widths.Pop())
            tokens.Add(new(LineTokenKind.Dedent, end));

        tokens.Add(new(LineTokenKind.Line, end));
        return new(tokens, comments, diagnostics);
    }

    private void Read(int number)
    {
        TextSpan span = source.GetLineSpan(number);
        int start = span.Start;
        if (number == 0 && source.Text.StartsWith(ByteOrderMark))
        {
            diagnostics.Report(source, DiagnosticCatalog.ByteOrderMark, new(start, 1));
            start++;
        }

        ReadOnlySpan<char> text = source.Text.AsSpan(start, span.End - start);

        ReadOnlySpan<char> content = Whitespace.TrimStart(text);
        var indentation = new TextSpan(start, text.Length - content.Length);
        var line = new SourceLine(number, KindOf(content), new(indentation.End, content.Length));
        if (forms is not null)
            RecordForms(content, indentation.End, line.Kind, forms);

        if (line.Kind is LineKind.Note)
            diagnostics.Report(source, DiagnosticCatalog.UnsupportedNote, new(indentation.End, 3));

        if (line.Kind is LineKind.Comment)
            comments.Add(Comment.Read(source.Text, line.Content, onOwnLine: true));

        if (line.Kind is LineKind.Blank or LineKind.Comment or LineKind.Note)
            return;

        Indent(line, indentation);
        tokens.Add(new(LineTokenKind.Line, line));
        lineAbove = line.Kind;
    }

    /// <summary>
    /// Classifies a line by how its content starts. A bare <c>-</c> is an alternative marker, like <c>- </c> followed by text.
    /// A header, <c>@</c> line or option marker typed through an input method, such as <c>＝＝</c>, <c>＠if</c> or <c>ー＞</c>,
    /// makes the same kind of line, since reading it as text would change what the lines after it belong to.
    /// </summary>
    internal static LineKind KindOf(ReadOnlySpan<char> content) => content switch
    {
        [] => LineKind.Blank,
        ['/', '/', ..] => Comment.IsNote(content) ? LineKind.Note : LineKind.Comment,
        ['=', '=', ..] => LineKind.Header,
        ['@', ..] => LineKind.At,
        ['-', '>', ..] => LineKind.Option,
        ['-', ..] when content.Length is 1 || Whitespace.Is(content[1]) => LineKind.Dash,
        ['=' or '＝', '=' or '＝', ..] => LineKind.Header,
        ['＠', _, ..] when char.IsLetter(content[1]) => LineKind.At,
        ['-' or '－' or 'ー', '>' or '＞' or '》', ..] => LineKind.Option,
        _ => LineKind.Text,
    };

    /// <summary>Records each character of the marker that starts <paramref name="content"/>, a line of kind <paramref name="kind"/>, that was typed through an input method.</summary>
    /// <param name="content">The line's content, from its first character that isn't indentation.</param>
    /// <param name="start">Where the content starts in the file.</param>
    /// <param name="kind">The line's kind, from <see cref="KindOf"/>.</param>
    /// <param name="forms">Where the forms are recorded.</param>
    internal static void RecordForms(ReadOnlySpan<char> content, int start, LineKind kind, MarkerFormLog forms)
    {
        int length = kind switch
        {
            LineKind.Header or LineKind.Option => 2,
            LineKind.At or LineKind.Dash => 1,
            _ => 0,
        };

        for (int i = 0; i < length; i++)
        {
            if (MarkerForms.Map(content[i], lineStart: true) is not '\0' and var marker)
                forms.Record(start + i, marker, escapable: kind is not LineKind.Dash);
        }
    }

    /// <summary>
    /// Emits the indents or dedents before a line. A line that lines up with no block joins the innermost block it fits in.
    /// A line that mixes tabs and spaces still indents by its width, so a region pasted with the other character keeps its
    /// structure, and only reports that it mixes them. So does a line that starts with another kind of space, except that
    /// it opens a block only under a line that can have one, so a paragraph indent after text is reported once.
    /// </summary>
    private void Indent(SourceLine line, TextSpan indentation)
    {
        bool nonIndenting = ReportNonIndentingSpace(indentation);
        bool mixed = nonIndenting || ReportMixedIndentation(indentation);

        if (indentation.Length > widths.Peek())
        {
            if (nonIndenting && lineAbove is not (LineKind.Option or LineKind.Dash or LineKind.At))
                return;

            widths.Push(indentation.Length);
            tokens.Add(new(LineTokenKind.Indent, line));
            return;
        }

        for (; indentation.Length < widths.Peek(); widths.Pop())
            tokens.Add(new(LineTokenKind.Dedent, line));

        if (indentation.Length != widths.Peek() && !mixed)
            diagnostics.Report(source, DiagnosticCatalog.InconsistentIndentation, indentation);
    }

    /// <summary>Reports a line whose indentation holds a space separator other than a space or a tab, which doesn't indent.</summary>
    private bool ReportNonIndentingSpace(TextSpan indentation)
    {
        ReadOnlySpan<char> text = source.Text.AsSpan(indentation.Start, indentation.Length);
        int index = text.IndexOfAnyExcept(' ', '\t');
        if (index < 0)
            return false;

        diagnostics.Report(source, DiagnosticCatalog.NonIndentingSpace, indentation, Describe(text[index]));
        return true;
    }

    private static string Describe(char space) => (int)space switch
    {
        0x00A0 => "U+00A0 (a no-break space)",
        0x202F => "U+202F (a narrow no-break space)",
        0x3000 => "U+3000 (an ideographic space)",
        _ => $"U+{(int)space:X4}",
    };

    /// <summary>Reports a line that indents differently from the file. The first indented line decides how the file indents.</summary>
    private bool ReportMixedIndentation(TextSpan indentation)
    {
        ReadOnlySpan<char> text = source.Text.AsSpan(indentation.Start, indentation.Length);
        if (text.IsEmpty)
            return false;

        indentCharacter ??= text[0];
        if (!text.ContainsAnyExcept(indentCharacter.Value))
            return false;

        string used = (text.ContainsAnyExcept('\t'), text.ContainsAnyExcept(' ')) switch
        {
            (true, true) => "tabs and spaces",
            (true, false) => "spaces",
            _ => "tabs",
        };

        diagnostics.Report(source, DiagnosticCatalog.MixedIndentation, indentation, used, indentCharacter is '\t' ? "tabs" : "spaces");
        return true;
    }
}
