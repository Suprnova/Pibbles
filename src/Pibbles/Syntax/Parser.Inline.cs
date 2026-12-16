using System.Buffers;
using System.Text;
using Pibbles.Diagnostics;

namespace Pibbles.Syntax;

/// <summary>
/// Inline text: plain text and escapes, read character by character, with <c>[…]</c> and <c>{…}</c> read in code mode by
/// the same lexer and expression parser as <c>@</c> lines. Reading stops at the end of the region, at a tag, at an
/// option's first modifier, at a markup close that belongs to an enclosing span, and at an <c>{elif}</c>, <c>{else}</c>
/// or <c>{/…}</c> boundary.
/// </summary>
internal sealed partial class Parser
{
    private static readonly SearchValues<char> InlineBreaks = SearchValues.Create("\\[{#@\uFFFC［「【｛『＃＠");

    private int inlinePosition;
    private int inlineEnd;
    private bool inOption;
    private bool inBranch;
    private List<string> openMarkup = [];
    private (string Name, TextSpan Span, int End)? pendingClose;
    private Action? deferredUnclosed;

    /// <summary>The run of text being read. Every run is flushed before reading moves into a nested span or branch, so they all share it.</summary>
    private readonly StringBuilder inlineText = new();

    /// <summary>Parses the inline text of one line, from <paramref name="start"/> to where its tags or modifiers begin, with trailing whitespace trimmed.</summary>
    private InlineSyntax[] ParseInlineText(int start, int end, bool option)
    {
        inlinePosition = start;
        inlineEnd = end;
        inOption = option;
        pendingClose = null;
        deferredUnclosed = null;
        pairedLookalikes.Clear();

        List<InlineSyntax> items = inlineLists.Rent();
        ParseInlineItems(items, trimEnd: true);
        while (AtInline('{'))
        {
            SkipStrayKeyword();
            ParseInlineItems(items, trimEnd: true);
        }

        if (items is [.., TextRunSyntax last] && Whitespace.TrimEnd(last.Text) is var trimmed && trimmed.Length < last.Text.Length)
        {
            items.RemoveAt(items.Count - 1);
            if (trimmed.Length > 0)
                items.Add(new TextRunSyntax(trimmed.ToString()) { Span = last.Span with { Length = last.Span.Length - (last.Text.Length - trimmed.Length) } });
        }

        return inlineLists.ToArray(items);
    }

    /// <summary>Reads items into <paramref name="items"/> up to the end of the region or a boundary. With <paramref name="trimEnd"/>, a final text run that reaches the end of the region, a tag or a modifier is made without its trailing whitespace.</summary>
    private void ParseInlineItems(List<InlineSyntax> items, bool trimEnd = false)
    {
        int textStart = inlinePosition;

        while (inlinePosition < inlineEnd && !AtTagStart() && !AtModifierStart())
        {
            char c = source.Text[inlinePosition];
            if (c is '\\')
            {
                ReadEscape();
                continue;
            }

            if (c is not ('[' or '{'))
            {
                if (c is '\uFFFC')
                    Fail(DiagnosticCatalog.ObjectReplacementCharacter, new(inlinePosition, 1));
                else if (IsLookalikeStart(c))
                    ReportLookalike();

                ReadOnlySpan<char> rest = source.Text.AsSpan(inlinePosition + 1, inlineEnd - inlinePosition - 1);
                int next = rest.IndexOfAny(InlineBreaks);
                int length = 1 + (next < 0 ? rest.Length : next);
                inlineText.Append(source.Text, inlinePosition, length);
                inlinePosition += length;
                continue;
            }

            if (c is '{' && BraceKeyword().Word is "elif" or "else" or "/")
                break;

            Flush(items, textStart, inlinePosition);
            if (c is '[' && IsMarkupClose())
            {
                if (ReadMarkupClose())
                    break;
            }
            else
            {
                items.Add(c is '[' ? ParseMarkup() : BraceKeyword().Word is "if" ? ParseConditionalText() : ParsePoint());
            }

            textStart = inlinePosition;
        }

        int end = inlinePosition;
        if (trimEnd && (end >= inlineEnd || AtTagStart() || AtModifierStart()))
            end -= TrimEndOfText();

        Flush(items, textStart, end);
    }

    private void Flush(List<InlineSyntax> items, int textStart, int end)
    {
        if (inlineText.Length == 0)
            return;

        items.Add(new TextRunSyntax(inlineText.ToString()) { Span = new(textStart, end - textStart) });
        inlineText.Clear();
    }

    private int TrimEndOfText()
    {
        int length = inlineText.Length;
        while (length > 0 && Whitespace.Is(inlineText[length - 1]))
            length--;

        int trimmed = inlineText.Length - length;
        inlineText.Length = length;
        return trimmed;
    }

    private void ReadEscape()
    {
        int start = inlinePosition++;
        if (inlinePosition >= inlineEnd)
        {
            Fail(DiagnosticCatalog.InvalidEscape, new(start, 1), "\\");
            return;
        }

        int length = char.IsSurrogatePair(source.Text, inlinePosition) ? 2 : 1;
        string escaped = source.Text.Substring(inlinePosition, length);
        if (!CodeLexer.IsEscapable(source.Text, inlinePosition))
            Fail(DiagnosticCatalog.InvalidEscape, new(start, length + 1), "\\" + escaped);

        inlineText.Append(escaped);
        inlinePosition += length;
    }

    private MarkupSyntax ParseMarkup()
    {
        int open = inlinePosition;
        StartCode(open + 1, new(open, 1));
        NameSyntax name = ExpectName("a markup name", "[");
        ArgumentSyntax[] arguments = ParseArguments(allowWait: false, out _);
        int tagEnd = CloseCode(TokenKind.CloseBracket, "]", "[", new(open, 1));

        List<InlineSyntax> content = inlineLists.Rent();
        if (TryEnter(new(open, 1)))
        {
            openMarkup.Add(name.Text);
            ParseInlineItems(content);
            while (pendingClose is null && !inBranch && AtInline('{'))
            {
                SkipStrayKeyword();
                ParseInlineItems(content);
            }

            openMarkup.RemoveAt(openMarkup.Count - 1);
            nesting--;
        }
        else
        {
            inlinePosition = inlineEnd;
        }

        int end = inlinePosition;
        if (pendingClose is not { } close)
        {
            ReportUnclosed(DiagnosticCatalog.UnclosedMarkup, new(open, tagEnd - open), name.Text, CommentHelp);
        }
        else if (close.Name == name.Text)
        {
            inlinePosition = end = close.End;
            pendingClose = null;
        }
        else
        {
            Fail(DiagnosticCatalog.MarkupOutOfOrder, close.Span, name.Text);
            end = close.Span.Start;
        }

        return new MarkupSyntax(name, arguments, inlineLists.ToArray(content)) { Span = new(open, end - open) };
    }

    private bool IsMarkupClose() => SkipWhitespace(inlinePosition + 1) is var slash && slash < inlineEnd && source.Text[slash] is '/';

    /// <summary>
    /// Reads <c>[/name]</c>. A close that belongs to an open span is left for that span, and returns <see langword="true"/>.
    /// A close already left for a span further out isn't read again. A close with no open span is reported and skipped.
    /// </summary>
    private bool ReadMarkupClose()
    {
        int open = inlinePosition;
        if (pendingClose?.Span.Start == open)
            return true;

        int slash = SkipWhitespace(open + 1);
        StartCode(slash + 1, new(open, slash + 1 - open));
        NameSyntax name = ExpectName("a markup name", "[/");
        int end = CloseCode(TokenKind.CloseBracket, "]", "[/", new(open, slash + 1 - open));
        var span = new TextSpan(open, end - open);

        if (!name.IsMissing && openMarkup.Contains(name.Text))
        {
            inlinePosition = open;
            pendingClose = (name.Text, span, end);
            return true;
        }

        if (!name.IsMissing)
            Fail(DiagnosticCatalog.UnopenedMarkup, span, name.Text);

        return false;
    }

    private InlineSyntax ParsePoint()
    {
        int open = inlinePosition;
        var openSpan = new TextSpan(open, 1);
        StartCode(open + 1, openSpan);

        (InlineSyntax point, string? optionForm) = ReadPointBody(open);
        CloseCode(TokenKind.CloseBrace, "}", "{", openSpan);
        point = point with { Span = new(open, inlinePosition - open) };

        if (inOption && optionForm is not null)
            Fail(DiagnosticCatalog.NotInOption, point.Span, optionForm);

        return point;
    }

    /// <summary>Reads what's inside <c>{…}</c>. Returns the point, and how to name it if it's one that option text can't hold.</summary>
    private (InlineSyntax Point, string? OptionForm) ReadPointBody(int open)
    {
        Token first = token;
        ReadOnlySpan<char> text = CodeSpanOf(first.Span);
        switch (first.Kind)
        {
            case TokenKind.Variable:
                Advance();
                return (new InterpolationSyntax(new VariableExpressionSyntax(NameOf(first.Span)[1..]) { Span = first.Span }) { Span = default }, null);

            case TokenKind.AtWord:
                Advance();
                var command = new NameSyntax(NameOf(first.Span)[1..]) { Span = new(first.Span.Start + 1, first.Span.Length - 1) };
                ArgumentSyntax[] arguments = ParseArguments(allowWait: true, out CommandWait wait);
                return (new InlineCommandSyntax(command, arguments, wait) { Span = default }, $"{{{text}}}");

            case TokenKind.Name when text is "w":
                Advance();
                RejectValue("w");
                return (new InputWaitSyntax { Span = default }, "{w}");

            case TokenKind.Name when text is "pause":
                Advance();
                ExpressionSyntax duration = (token.Kind is TokenKind.CloseBrace or TokenKind.EndOfLine ? MissingValue() : ParseArgumentValue(argument: false)) ?? new ErrorExpressionSyntax { Span = new(previousEnd, 0) };
                return (new PauseSyntax(duration) { Span = default }, "{pause}");

            case TokenKind.Name when text is "speed":
                Advance();
                ExpressionSyntax? factor = token.Kind is TokenKind.CloseBrace or TokenKind.EndOfLine ? null : ParseArgumentValue(argument: false);
                return (new SpeedSyntax(factor) { Span = default }, "{speed}");

            case TokenKind.Name when text is "page":
                Advance();
                RejectValue("page");
                return (new PageBreakSyntax { Span = default }, "{page}");

            case TokenKind.Name when text is "p":
                Advance();
                string help = ReadPointValue() is { } value
                    ? $"To break the page, write `{{page}}`. To pause for that long, write `{{pause {TextOf(value)}}}`."
                    : "To break the page, write `{page}`.";
                Fail(DiagnosticCatalog.UnknownPoint, PointSpan(open), TextOf(PointSpan(open)), help);
                return (new PageBreakSyntax { Span = default }, null);

            case TokenKind.Name when text is "br":
                Advance();
                RejectValue("br");
                return (new LineBreakSyntax { Span = default }, null);

            case TokenKind.Name when text is "icon":
                Advance();
                return (new IconSyntax(ExpectName("an icon name", "{icon")) { Span = default }, null);

            case TokenKind.Name:
                Advance();
                if (token.Kind is TokenKind.CallOpen or TokenKind.OpenParen)
                    return (new InterpolationSyntax(ParseNameValue(first, argument: false)) { Span = default }, null);

                Fail(DiagnosticCatalog.UnknownPoint, PointSpan(open), TextOf(PointSpan(open)), DiagnosticCatalog.UnknownPointHelp);
                return (new InterpolationSyntax(new NameExpressionSyntax(text.ToString()) { Span = first.Span }) { Span = default }, null);

            default:
                Fail(DiagnosticCatalog.UnknownPoint, PointSpan(open), TextOf(PointSpan(open)), DiagnosticCatalog.UnknownPointHelp);
                return (new InterpolationSyntax(new ErrorExpressionSyntax { Span = new(open + 1, 0) }) { Span = default }, null);
        }
    }

    /// <summary>
    /// Reads what's written after the keyword of a point that takes no value, up to its <c>}</c>, without checking it, since
    /// it's rejected whatever it is. Returns where it is, or <see langword="null"/> if there is nothing.
    /// </summary>
    private TextSpan? ReadPointValue()
    {
        if (token.Kind is TokenKind.CloseBrace || AtLineEnd)
            return null;

        int start = token.Span.Start;
        while (token.Kind is not TokenKind.CloseBrace && !AtLineEnd)
            Advance();

        return new TextSpan(start, previousEnd - start);
    }

    /// <summary>Reports a value written after a point that takes none, such as <c>{w 0.5}</c>, and reads it so the point still closes.</summary>
    private void RejectValue(string point)
    {
        if (ReadPointValue() is not { } value)
            return;

        string written = TextOf(value);
        string help = point is "w" ? $"To pause for that long, write `{{pause {written}}}`." : $"Remove `{written}`.";
        Fail(DiagnosticCatalog.PointTakesNoValue, value, point, written, help);
    }

    private TextSpan PointSpan(int open) => new(open, FindCloser('}', open) - open);

    private ConditionalTextSyntax ParseConditionalText()
    {
        int open = inlinePosition;
        var openSpan = new TextSpan(open, BraceKeyword().End - open);
        CheckBraceKeywordForm("if", openSpan.End);
        ExpressionSyntax condition = ParseBranchCondition(openSpan);
        InlineSyntax[] content = ParseBranchContent(openSpan);

        List<ElseIfTextSyntax> elseIfs = textBranchLists.Rent();
        ElseTextSyntax? @else = null;
        bool closed = false;
        while (AtInline('{') && !closed)
        {
            int branch = inlinePosition;
            (string? word, int keywordEnd) = BraceKeyword();
            var keywordSpan = new TextSpan(branch, keywordEnd - branch);
            if (word is "elif" && @else is null)
            {
                CheckBraceKeywordForm(word, keywordEnd);
                ExpressionSyntax branchCondition = ParseBranchCondition(keywordSpan);
                InlineSyntax[] branchContent = ParseBranchContent(keywordSpan);
                elseIfs.Add(new(branchCondition, branchContent) { Span = new(branch, inlinePosition - branch) });
            }
            else if (word is "else" && @else is null)
            {
                CheckBraceKeywordForm(word, keywordEnd);
                StartCode(keywordEnd, keywordSpan);
                CloseCode(TokenKind.CloseBrace, "}", "{else", keywordSpan);
                InlineSyntax[] branchContent = ParseBranchContent(keywordSpan);
                @else = new(branchContent) { Span = new(branch, inlinePosition - branch) };
            }
            else if (word is "/")
            {
                StartCode(keywordEnd, keywordSpan);
                if (IsWord("if"))
                    Advance();
                else
                    Fail(DiagnosticCatalog.Missing, new(previousEnd, 0), "`if`", "{/");

                CloseCode(TokenKind.CloseBrace, "}", "{/", keywordSpan);
                closed = true;
            }
            else if (@else is not null && word is "elif" or "else")
            {
                SkipStrayKeyword();
                InlineSyntax[] rest = ParseBranchContent(keywordSpan);
                @else = new([.. @else.Content, .. rest]) { Span = new(@else.Span.Start, inlinePosition - @else.Span.Start) };
            }
            else
            {
                break;
            }
        }

        if (!closed)
            ReportUnclosed(DiagnosticCatalog.Unclosed, openSpan, "{/if}", "{if}", CommentHelp);

        return new(condition, content, textBranchLists.ToArray(elseIfs), @else) { Span = new(open, inlinePosition - open) };
    }

    /// <summary>
    /// Reports a span or branch left open. A tag or modifier ends the text, so one left open at a misplaced tag or modifier is
    /// the tag's or modifier's problem: the report waits for <see cref="ReportDeferredUnclosed"/>, which the rest of the line
    /// gets to pre-empt.
    /// </summary>
    private void ReportUnclosed(DiagnosticDescriptor descriptor, TextSpan span, params object?[] arguments)
    {
        if (AtTagStart() || AtModifierStart())
            deferredUnclosed ??= () => Fail(descriptor, span, arguments);
        else
            Fail(descriptor, span, arguments);
    }

    /// <summary>Reports the span or branch left open at a tag or modifier, unless the line's tags or modifiers had a problem of their own.</summary>
    private void ReportDeferredUnclosed() => deferredUnclosed?.Invoke();

    private ExpressionSyntax ParseBranchCondition(TextSpan keyword)
    {
        StartCode(keyword.End, keyword);
        ExpressionSyntax condition = ParseExpression();
        CloseCode(TokenKind.CloseBrace, "}", TextOf(keyword), keyword);
        return condition;
    }

    /// <summary>
    /// Parses one branch of conditional text, opened by the keyword at <paramref name="opener"/>. Markup can't cross a branch
    /// boundary, so each branch starts with no open spans. Past the nesting limit the branch is reported and left unread.
    /// </summary>
    private InlineSyntax[] ParseBranchContent(TextSpan opener)
    {
        if (!TryEnter(opener))
        {
            inlinePosition = inlineEnd;
            return [];
        }

        List<string> outer = openMarkup;
        bool outerBranch = inBranch;
        openMarkup = [];
        inBranch = true;
        List<InlineSyntax> content = inlineLists.Rent();
        ParseInlineItems(content);
        openMarkup = outer;
        inBranch = outerBranch;
        nesting--;
        return inlineLists.ToArray(content);
    }

    /// <summary>Reports an <c>{elif}</c>, <c>{else}</c> or <c>{/…}</c> that no open <c>{if}</c> can take, and reads past it.</summary>
    private void SkipStrayKeyword()
    {
        int close = FindCloser('}', inlinePosition);
        var stray = new TextSpan(inlinePosition, close - inlinePosition);
        FailUnexpected(stray);
        inlinePosition = close;
    }

    /// <summary>
    /// Reads the tags that end a line, from the inline position. Anything after them is reported. Text after a tag means
    /// the tag was probably meant as text, so the line then has no tags.
    /// </summary>
    private TagSyntax[] ParseTrailingTags()
    {
        List<TagSyntax> tags = tagLists.Rent();
        bool first = true;
        for (int position = SkipWhitespace(inlinePosition); position < inlineEnd; position = SkipWhitespace(inlinePosition))
        {
            inlinePosition = position;
            if (!AtTagStart())
            {
                if (tags.Count > 0)
                    ReportTextAfterTag(tags[0]);

                return [];
            }

            lexer.Start(new(position, inlineEnd - position), tagMayBeText: first);
            first = false;
            Token tag = NextToken();
            if (!malformedTag)
                tags.Add(TagFrom(tag));

            inlinePosition = tag.Span.End;
        }

        return tagLists.ToArray(tags);
    }

    /// <summary>Starts reading code mode at <paramref name="start"/>, up to the end of the inline region.</summary>
    private void StartCode(int start, TextSpan previous)
    {
        lexer.Start(new(start, inlineEnd - start));
        previousEnd = previous.End;
        previousSpan = previous;
        token = NextToken();
    }

    /// <summary>
    /// Ends a stretch of code mode at its closing <c>]</c> or <c>}</c>, and returns inline reading to just after it. When the
    /// closer is missing, reports it and resumes after the next closer character, or at the end of the region.
    /// </summary>
    private int CloseCode(TokenKind closer, string closerText, string opener, TextSpan openSpan)
    {
        if (token.Kind == closer)
        {
            inlinePosition = token.Span.End;
            return inlinePosition;
        }

        int? resume = NextCloser(closerText[0], previousEnd);
        if (token.Kind is TokenKind.EndOfLine || resume is null)
            Fail(DiagnosticCatalog.Unclosed, openSpan, closerText, opener, CommentHelp);
        else
            FailUnexpected(token.Span);

        inlinePosition = resume ?? inlineEnd;
        return inlinePosition;
    }

    /// <summary>The position just after the next <paramref name="closer"/> from <paramref name="from"/>, or the end of the region.</summary>
    private int FindCloser(char closer, int from) => NextCloser(closer, from) ?? inlineEnd;

    /// <summary>The position just after the next <paramref name="closer"/> from <paramref name="from"/>, or <see langword="null"/> if the region has none.</summary>
    private int? NextCloser(char closer, int from)
    {
        int index = from < inlineEnd ? source.Text.IndexOf(closer, from, inlineEnd - from) : -1;
        return index < 0 ? null : index + 1;
    }

    /// <summary>Checks the form of a keyword <see cref="BraceKeyword"/> read, once its branch is taken, since the code lexer never reads it.</summary>
    /// <param name="word">The keyword.</param>
    /// <param name="end">Where it ends.</param>
    private void CheckBraceKeywordForm(string word, int end) => CheckNameForm(new(end - word.Length, word.Length));

    /// <summary>The keyword fused with the <c>{</c> at the inline position (<c>if</c>, <c>elif</c>, <c>else</c> or <c>/</c>), and where it ends.</summary>
    private (string? Word, int End) BraceKeyword()
    {
        int start = SkipWhitespace(inlinePosition + 1);
        if (start < inlineEnd && source.Text[start] is '/')
            return ("/", start + 1);

        int end = Identifiers.Skip(source.Text, start, inlineEnd);
        return code.AsSpan(start, end - start) switch
        {
            "if" => ("if", end),
            "elif" => ("elif", end),
            "else" => ("else", end),
            _ => (null, start),
        };
    }

    private bool AtInline(char c) => inlinePosition < inlineEnd && source.Text[inlinePosition] == c;

    private bool AtTagStart() =>
        AtInline('#') && inlinePosition + 1 < inlineEnd && char.IsLetter(source.Text, inlinePosition + 1);

    private bool AtModifierStart() =>
        inOption && AtInline('@') && inlinePosition + 1 < inlineEnd && char.IsLetter(source.Text, inlinePosition + 1);

    private int SkipWhitespace(int position) => Whitespace.Skip(source.Text, position, inlineEnd);
}
