using Pibbles.Diagnostics;
using Pibbles.Syntax;

namespace Pibbles.Tests.Syntax;

public class ParserTests
{
    [Theory]
    [InlineData("@pause 0.1", "0.1")]
    [InlineData("@pause 1.50", "1.50")]
    [InlineData("@pause 300ms", "0.3")]
    [InlineData("@pause 1.5s", "1.5")]
    [InlineData("@pause 79228162514264337593543950335", "79228162514264337593543950335")]
    [InlineData("@pause 1.12345678901234567890123456789", "1.1234567890123456789012345679")]
    public void Parse_NumberOrDuration_IsExactDecimalWithItsScale(string text, string expected)
    {
        var source = new SourceText("story.pib", $"== a.b\n{text}\n");

        var pause = (PauseStatementSyntax)SyntaxTree.Parse(source).Root.Nodes[0].Body[0];

        decimal value = pause.Duration switch
        {
            NumberLiteralSyntax number => number.Value,
            DurationLiteralSyntax duration => duration.Seconds,
            _ => throw new Xunit.Sdk.XunitException("Not a literal."),
        };
        Assert.Equal(expected, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Parse_AtWait_IsAnOrdinaryCommand()
    {
        var source = new SourceText("story.pib", "== a.b\n@wait 1s\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Empty(tree.Diagnostics);
        Assert.Equal("wait", Assert.IsType<CommandStatementSyntax>(tree.Root.Nodes[0].Body[0]).Command.Text);
    }

    [Theory]
    [InlineData("@pause 79228162514264337593543950336")]
    [InlineData("@pause 100000000000000000000000000000s")]
    public void Parse_NumberTooLarge_ReportsItAndMakesAnErrorNode(string text)
    {
        var source = new SourceText("story.pib", $"== a.b\n{text}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal("PIB1108", Assert.Single(tree.Diagnostics).Code);
        Assert.IsType<ErrorExpressionSyntax>(((PauseStatementSyntax)tree.Root.Nodes[0].Body[0]).Duration);
    }

    [Fact]
    public void Parse_DecomposedSpeakerAndValue_ReportsEachOnceAndReadsThemComposed()
    {
        var source = new SourceText("story.pib", "== a.b\nzoë (gaié): Salut.\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal([("PIB1407", new TextSpan(7, 4)), ("PIB1407", new TextSpan(13, 5))], tree.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Location.Span)));
        SpeakerSyntax speaker = Assert.IsType<TextLineSyntax>(tree.Root.Nodes[0].Body[0]).Speaker!;
        Assert.Equal(("zoë", "gaié"), (speaker.Name!.Text, Assert.Single(speaker.Values).Text));
    }

    [Fact]
    public void Parse_DecomposedNames_ReadsThemComposed()
    {
        var source = new SourceText("story.pib", "== a.café\n@set $café = true\nHi. #été\n@jump a.café\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        NodeSyntax node = tree.Root.Nodes[0];
        Assert.Equal(4, tree.Diagnostics.Count);
        Assert.Equal(
            ("a.caf\u00E9", "caf\u00E9", "\u00E9t\u00E9", "a.caf\u00E9"),
            (node.Name.Text, ((SetStatementSyntax)node.Body[0]).Variable.Name, Assert.Single(((TextLineSyntax)node.Body[1]).Tags).Name, ((JumpStatementSyntax)node.Body[2]).Target.Text));
    }

    [Fact]
    public void Parse_DecomposedNameThenMistake_ReportsBoth()
    {
        var source = new SourceText("story.pib", "== a.b\n@set $cafe\u0301 = )\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal(["PIB1407", "PIB1107"], tree.Diagnostics.Select(diagnostic => diagnostic.Code));
    }

    [Fact]
    public void Parse_FullWidthKeywordsAndNames_AreReportedAndReadNarrowed()
    {
        var source = new SourceText("story.pib", "== a.b\n@ｉｆ $met\n    ｇｕｉｄｅ: Wait{ｗ} here.\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal(["PIB1407", "PIB1407", "PIB1407"], tree.Diagnostics.Select(diagnostic => diagnostic.Code));
        var line = (TextLineSyntax)Assert.IsType<IfStatementSyntax>(tree.Root.Nodes[0].Body[0]).Body[0];
        Assert.Equal("guide", line.Speaker!.Name!.Text);
        Assert.IsType<InputWaitSyntax>(line.Content[1]);
    }

    [Fact]
    public void Parse_FullWidthDisplayNameKeyword_IsReportedAndSetsTheDisplayName()
    {
        var source = new SourceText("story.pib", "@actor guide\n    ｎａｍｅ: Ｇｕｉｄｅ\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal("PIB1407", Assert.Single(tree.Diagnostics).Code);
        Assert.Equal("Ｇｕｉｄｅ", ((ActorDeclarationSyntax)tree.Root.Declarations[0]).DisplayName);
    }

    [Fact]
    public void Parse_FullWidthBraceKeywords_AreReportedOnceEachAndReadAsConditionalText()
    {
        var source = new SourceText("story.pib", "== a.b\n{ｉｆ $met}yes{ｅｌｓｅ}no{/ｉｆ}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal([8, 20, 29], tree.Diagnostics.Select(diagnostic => diagnostic.Location.Span.Start));
        var conditional = Assert.IsType<ConditionalTextSyntax>(Assert.Single(((TextLineSyntax)tree.Root.Nodes[0].Body[0]).Content));
        Assert.NotNull(conditional.Else);
    }

    [Fact]
    public void Parse_AtWordWithNonAsciiDigitInAlternative_ReportsTheOpener()
    {
        var source = new SourceText("story.pib", "== fixture.start\n@cycle\n    - @if٣ $a\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Diagnostic diagnostic = Assert.Single(tree.Diagnostics);
        Assert.Equal(("PIB2502", "`@if` can't start an alternative."), (diagnostic.Code, diagnostic.Message));
    }

    [Theory]
    [InlineData("@cycle\n    - @elif $a\n", "PIB2502")]
    [InlineData("@cycle\n    - @if $a\n", "PIB2502")]
    [InlineData("@cycle\n    - @if $a:\n", "PIB2502")]
    [InlineData("@cycle\n    @var $a = 1\n", "PIB2501")]
    public void Parse_LineReportedInVariationBlock_ReportsNothingMoreOnIt(string block, string code)
    {
        var source = new SourceText("story.pib", $"== fixture.start\n{block}");

        Assert.Equal(code, Assert.Single(SyntaxTree.Parse(source).Diagnostics).Code);
    }

    [Theory]
    [InlineData("@prefix kitchen\n@prefix cellar", 1)]
    [InlineData("// A comment.\n\n@prefix kitchen\n== .door\n@prefix cellar", 3)]
    public void Parse_SecondPrefix_NamesLineOfFirst(string text, int line)
    {
        var source = new SourceText("story.pib", text);

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB1602", $"This file already has a `@prefix`, on line {line}."), (diagnostic.Code, diagnostic.Message));
    }

    [Theory]
    [InlineData("mira: I'm #winning today.", "what mira says", "mira: I'm \\#winning today.")]
    [InlineData("I'm #winning today.", "the text", "I'm \\#winning today.")]
    [InlineData("-> Go #show_disabled @once", "the option's text", "-> Go \\#show_disabled @once")]
    public void Parse_TextAfterTag_HelpNamesWhoseTextAndShowsFixedLine(string line, string owner, string fixedLine)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}  \n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        string tag = line[line.IndexOf('#', StringComparison.Ordinal)..].Split(' ')[0];
        Assert.Equal($"If `{tag}` is part of {owner}, put a backslash before the `#`:\n{fixedLine}", diagnostic.Help);
    }

    [Theory]
    [InlineData("mira: [b]I'm #winning[/b]", "#winning", "mira: [b]I'm \\#winning[/b]")]
    [InlineData("mira: {if $a}I'm #winning{/if}", "#winning", "mira: {if $a}I'm \\#winning{/if}")]
    [InlineData("mira: {if $a}I'm #winning {/if}", "#winning", "mira: {if $a}I'm \\#winning {/if}")]
    public void Parse_TagInsideOpenSpanOrBranch_ReportsTextAfterTagOnly(string line, string tag, string fixedLine)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB1201", $"If `{tag}` is part of what mira says, put a backslash before the `#`:\n{fixedLine}"), (diagnostic.Code, diagnostic.Help));
    }

    [Theory]
    [InlineData("-> [b]Email @home[/b] now")]
    [InlineData("-> {if $a}Email @home{/if} now")]
    public void Parse_ModifierLookalikeInsideOpenSpanOrBranch_IsUnexpected(string line)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB1103", "I didn't expect `@home` here."), (diagnostic.Code, diagnostic.Message));
    }

    [Theory]
    [InlineData("-> Email me @home")]
    [InlineData("-> [b]Email @home[/b] now")]
    [InlineData("-> {if $a}Email @home{/if} now")]
    public void Parse_UnknownModifierWhereTextWas_OffersTheEscape(string line)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB1103", "If `@home` is text, put a backslash before the `@`."), (diagnostic.Code, diagnostic.Help));
    }

    [Theory]
    [InlineData("mira: Go #team!")]
    [InlineData("Go #team!")]
    [InlineData("-> Go #team!")]
    public void Parse_MalformedTagNameAfterText_OffersTheEscape(string line)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB1202", "Write `#team_`.\nIf `#team!` is text, put a backslash before the `#`."), (diagnostic.Code, diagnostic.Help));
    }

    [Theory]
    [InlineData("-> Go @once #team!")]
    [InlineData("mira: Hi #thought #team!")]
    [InlineData("@call kitchen.door #team!")]
    public void Parse_MalformedTagNameThatIsNotText_OffersOnlyTheFix(string line)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB1202", "Write `#team_`."), (diagnostic.Code, diagnostic.Help));
    }

    [Theory]
    [InlineData("mira: Go #team! #thought")]
    [InlineData("-> Go #team! #thought")]
    [InlineData("-> Go @once #team! #thought")]
    [InlineData("@call kitchen.door #team! #thought")]
    [InlineData("@sequence #team! #thought\n    - a")]
    public void Parse_MalformedTagName_IsLeftOutOfTheTree(string line)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal("PIB1202", Assert.Single(tree.Diagnostics).Code);
        Assert.Equal(["thought"], TagsOf(tree.Root.Nodes[0].Body[0]).Select(tag => tag.Name));
    }

    [Fact]
    public void Parse_SecondMalformedTagName_OffersOnlyTheFix()
    {
        var source = new SourceText("story.pib", "== kitchen.door\nmira: Go #a! #team!\n");

        IEnumerable<string?> helps = SyntaxTree.Parse(source).Diagnostics.Select(diagnostic => diagnostic.Help);

        Assert.Equal(["Write `#a_`.\nIf `#a!` is text, put a backslash before the `#`.", "Write `#team_`."], helps);
    }

    [Theory]
    [InlineData("-> Email me @once @home")]
    [InlineData("-> Email me @once @once")]
    [InlineData("-> Email me @if true @if true")]
    public void Parse_UnexpectedAfterAModifier_OffersNoHelp(string line)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB1103", null), (diagnostic.Code, diagnostic.Help));
    }

    [Theory]
    [InlineData("mira: [b]x #thought", "PIB3101")]
    [InlineData("mira: {if $a}x #thought", "PIB3301")]
    [InlineData("-> [b]x @once", "PIB3101")]
    [InlineData("-> {if $a}x @once", "PIB3301")]
    public void Parse_ValidTagOrModifierAfterOpenSpanOrBranch_StillReportsUnclosed(string line, string code)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        Assert.Equal(code, Assert.Single(SyntaxTree.Parse(source).Diagnostics).Code);
    }

    [Theory]
    [InlineData("mira: Hi{w}", typeof(InputWaitSyntax))]
    [InlineData("mira: Hi{pause 0.5}", typeof(PauseSyntax))]
    public void Parse_WaitOrPausePoint_MakesItsOwnNode(string line, Type expected)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        var text = (TextLineSyntax)SyntaxTree.Parse(source).Root.Nodes[0].Body[0];

        Assert.IsType(expected, text.Content[^1]);
    }

    [Theory]
    [InlineData("-> Knock{w}", "{w}")]
    [InlineData("-> Knock{pause 0.5}", "{pause}")]
    [InlineData("-> Knock{page}", "{page}")]
    public void Parse_WaitOrPauseInOption_NamesThePointWritten(string line, string point)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n    mira: Hi\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(($"An option's text can't contain `{point}`.", "PIB2101"), (diagnostic.Message, diagnostic.Code));
    }

    [Theory]
    [InlineData("w", "0.5", "To pause for that long, write `{pause 0.5}`.")]
    [InlineData("w", "$delay", "To pause for that long, write `{pause $delay}`.")]
    [InlineData("page", "2", "Remove `2`.")]
    [InlineData("br", "(1 + 1)", "Remove `(1 + 1)`.")]
    [InlineData("w", "-1", "To pause for that long, write `{pause -1}`.")]
    [InlineData("page", "-", "Remove `-`.")]
    public void Parse_ValueAfterPointThatTakesNone_NamesThePointAndOffersAFix(string point, string value, string help)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\nmira: Hi{{{point} {value}}} there\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB3202", $"`{{{point}}}` takes no value, so I can't use `{value}` after it.", help), (diagnostic.Code, diagnostic.Message, diagnostic.Help));
    }

    [Theory]
    [InlineData("{p}", "To break the page, write `{page}`.")]
    [InlineData("{p 0.5}", "To break the page, write `{page}`. To pause for that long, write `{pause 0.5}`.")]
    [InlineData("{p -1}", "To break the page, write `{page}`. To pause for that long, write `{pause -1}`.")]
    public void Parse_OldPageBreak_NamesThePointAndOffersThePageBreak(string point, string help)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\nmira: Hi{point} there\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Diagnostic diagnostic = Assert.Single(tree.Diagnostics);
        Assert.Equal(("PIB3201", $"I don't know what `{point}` means.", help), (diagnostic.Code, diagnostic.Message, diagnostic.Help));
    }

    [Fact]
    public void Parse_OldPageBreakInOption_IsReportedOnce()
    {
        var source = new SourceText("story.pib", "== kitchen.door\n-> Knock{p}\n    mira: Hi\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal("PIB3201", diagnostic.Code);
    }

    [Theory]
    [InlineData("{speed 2 3}")]
    [InlineData("{pause 1 2}")]
    public void Parse_SecondValueAfterPointThatTakesOne_IsUnexpectedNotPointTakesNoValue(string point)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\nmira: Hi{point} there\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal("PIB1103", diagnostic.Code);
    }

    [Fact]
    public void Parse_PauseWithoutDuration_ReportsMissingValueAndKeepsThePoint()
    {
        var source = new SourceText("story.pib", "== kitchen.door\nmira: Hi{pause}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var pause = (PauseSyntax)((TextLineSyntax)tree.Root.Nodes[0].Body[0]).Content[^1];
        Assert.Equal(("PIB1107", true), (Assert.Single(tree.Diagnostics).Code, pause.Duration is ErrorExpressionSyntax));
    }

    [Theory]
    [InlineData("@var door_open = false", "door_open", "@var $door_open = false")]
    [InlineData("@var door_open: bool = false // note", "door_open", "@var $door_open: bool = false")]
    [InlineData("@var .attempts = 0", ".attempts", "@var $.attempts = 0")]
    public void Parse_VariableDeclarationWithoutDollar_ReportsItOnceAndKeepsTheDeclaration(string line, string name, string corrected)
    {
        var source = new SourceText("story.pib", $"{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var declaration = (VariableDeclarationSyntax)tree.Root.Declarations[0];
        Diagnostic diagnostic = Assert.Single(tree.Diagnostics);
        Assert.Equal(("PIB2301", $"Write `{corrected}`.", name), (diagnostic.Code, diagnostic.Help, declaration.Variable.Name));
        Assert.IsNotType<ErrorExpressionSyntax>(declaration.Value);
    }

    [Fact]
    public void Parse_SetWithoutDollar_ReportsItOnceAndKeepsTheStatement()
    {
        var source = new SourceText("story.pib", "== a.b\n@set door_open = true // note\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var set = (SetStatementSyntax)tree.Root.Nodes[0].Body[0];
        Diagnostic diagnostic = Assert.Single(tree.Diagnostics);
        Assert.Equal(("PIB2301", "Write `@set $door_open = true`.", "door_open"), (diagnostic.Code, diagnostic.Help, set.Variable.Name));
    }

    [Theory]
    [InlineData("mira: [b]unclosed")]
    [InlineData("mira: {$unclosed")]
    [InlineData("-> [b]unclosed")]
    public void Parse_UnclosedAtEndOfLineWithTrailingWhitespace_StaysInsideTheLine(string line)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}  \t\n");

        StatementSyntax statement = SyntaxTree.Parse(source).Root.Nodes[0].Body[0];

        Assert.All(NodeFields.DescendantsAndSelf(statement), node => Assert.True(node.Span.End <= statement.Span.End, $"{node.GetType().Name} at {node.Span} ends after its line."));
    }

    [Theory]
    [InlineData("mira: Hello there. // said warmly", "mira: Hello there.", "said warmly")]
    [InlineData("The kitchen smells of coffee.//touching", "The kitchen smells of coffee.", "touching")]
    [InlineData("mira: Hi {$name}// touching a closer", "mira: Hi {$name}", "touching a closer")]
    [InlineData("mira: Hi #thought #box:phone // after tags", "mira: Hi #thought #box:phone", "after tags")]
    [InlineData("mira (sad): // still sad", "mira (sad):", "still sad")]
    [InlineData("-> Go // polite", "-> Go", "polite")]
    [InlineData("-> Go @if $a @once // after modifiers", "-> Go @if $a @once", "after modifiers")]
    [InlineData("-> Go #thought // after a tag", "-> Go #thought", "after a tag")]
    [InlineData("mira: Banner //// longer", "mira: Banner", "// longer")]
    public void Parse_CommentAtEndOfLine_EndsTheLineBeforeIt(string line, string content, string comment)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Empty(tree.Diagnostics);
        Comment found = Assert.Single(tree.Comments);
        Assert.Equal(("== kitchen.door\n" + content).Length, tree.Root.Nodes[0].Body[0].Span.End);
        Assert.Equal((comment, false), (found.Text, found.OnOwnLine));
    }

    [Fact]
    public void Parse_TagValueFollowedByOtherSpaceSeparator_EndsAtIt()
    {
        var source = new SourceText("story.pib", $"== kitchen.door\nmira: Hi #box:phone{Spaces.Ideographic}#thought\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var line = (TextLineSyntax)tree.Root.Nodes[0].Body[0];
        Assert.Equal(["box:phone", "thought:"], line.Tags.Select(tag => $"{tag.Name}:{tag.Value}"));
        Assert.Empty(tree.Diagnostics);
    }

    [Fact]
    public void Parse_OtherSpaceSeparators_AreSpeakerSpacingAndTrimmedFromText()
    {
        var source = new SourceText("story.pib", $"== kitchen.door\nguide{Spaces.NoBreak}:{Spaces.Ideographic}Bonjour.{Spaces.NarrowNoBreak}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var line = (TextLineSyntax)tree.Root.Nodes[0].Body[0];
        Assert.Equal(("guide", "Bonjour."), (line.Speaker!.Name!.Text, ((TextRunSyntax)Assert.Single(line.Content)).Text));
        Assert.Empty(tree.Diagnostics);
    }

    [Fact]
    public void Parse_DashFollowedByOtherSpaceSeparator_IsAnAlternative()
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n@cycle\n    -{Spaces.Ideographic}mira: Hi\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var variation = (VariationStatementSyntax)tree.Root.Nodes[0].Body[0];
        Assert.Equal((1, 0), (Assert.Single(variation.Alternatives).Body.Count, tree.Diagnostics.Count));
    }

    [Fact]
    public void Parse_DisplayNameAndCommentAroundOtherSpaceSeparators_AreTrimmed()
    {
        var source = new SourceText("story.pib", $"@actor mira\n    name:{Spaces.Ideographic}Mira{Spaces.NoBreak}//{Spaces.Ideographic}said warmly{Spaces.NoBreak}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var actor = (ActorDeclarationSyntax)tree.Root.Declarations[0];
        Assert.Equal(("Mira", "said warmly"), (actor.DisplayName, Assert.Single(tree.Comments).Text));
    }

    [Fact]
    public void Parse_CommentAfterTextInAlternative_EndsTheAlternativeBeforeIt()
    {
        var source = new SourceText("story.pib", "== kitchen.door\n@sequence\n    - mira: Hi // said warmly\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var variation = (VariationStatementSyntax)tree.Root.Nodes[0].Body[0];
        Assert.Equal("@sequence\n    - mira: Hi".Length, variation.Alternatives[0].Span.End - variation.Span.Start);
    }

    [Theory]
    [InlineData("mira: Visit https:\\//example.com", "Visit https://example.com")]
    [InlineData("mira: A \\//B", "A //B")]
    public void Parse_EscapedSlashes_AreTextNotAComment(string line, string text)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var content = (TextRunSyntax)((TextLineSyntax)tree.Root.Nodes[0].Body[0]).Content[0];
        Assert.Equal((text, 0, 0), (content.Text, tree.Diagnostics.Count, tree.Comments.Count));
    }

    [Theory]
    [InlineData("mira: Hi {f(\"a//b\")}")]
    [InlineData("mira: Hi #link:https://example.com")]
    [InlineData("-> Go @if f(\"a//b\")")]
    [InlineData("@jolt \"a//b\"")]
    public void Parse_SlashesInStringOrTagValue_AreNotAComment(string line)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal((0, 0), (tree.Diagnostics.Count, tree.Comments.Count));
    }

    [Theory]
    [InlineData("mira: Hi {$name // }", "PIB3301")]
    [InlineData("mira: Hi {if $a}yes // {/if}", "PIB3301")]
    [InlineData("mira: Hi [wave 1 // ]x[/wave]", "PIB3301")]
    [InlineData("mira: [b]bold // [/b]", "PIB3101")]
    public void Parse_CommentInsideBracketsOrSpan_LeavesItUnclosed(string line, string code)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal((code, 1), (Assert.Single(tree.Diagnostics).Code, tree.Comments.Count));
    }

    [Theory]
    [InlineData("mira: Hi {$name // }", "Close it on the same line. The `//` on this line starts a comment that runs to the end of it, so put the closer before the `//`.")]
    [InlineData("mira: [b]bold // [/b]", "Close it on the same line with `[/b]`. The `//` on this line starts a comment that runs to the end of it, so put the closer before the `//`.")]
    [InlineData("mira: Hi {$name", "Close it on the same line.")]
    [InlineData("mira: [b]bold", "Close it on the same line with `[/b]`.")]
    public void Parse_UnclosedWhereACommentMayHaveTakenTheCloser_SaysSoInTheHelp(string line, string help)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(help, diagnostic.Help);
    }

    [Theory]
    [InlineData("name: Mira Okafor // the cast list", "Mira Okafor")]
    [InlineData("name: Mira//Okafor", "Mira")]
    [InlineData("name: Mira \\ Okafor", "Mira \\ Okafor")]
    public void Parse_CommentAfterDisplayName_EndsTheName(string property, string displayName)
    {
        var source = new SourceText("story.pib", $"@actor mira\n    {property}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var actor = (ActorDeclarationSyntax)tree.Root.Declarations[0];
        Assert.Equal((displayName, 0), (actor.DisplayName, tree.Diagnostics.Count));
    }

    [Theory]
    [InlineData("@actor mira\n    name: Mira // the cast list\n", "@actor mira\n    name: Mira")]
    [InlineData("@narration\n    pose: idle // the default\n", "@narration\n    pose: idle")]
    public void Parse_SpeakerBlockEndingInComment_EndsBeforeIt(string text, string spanned)
    {
        var source = new SourceText("story.pib", text);

        TextSpan span = SyntaxTree.Parse(source).Root.Declarations[0].Span;

        Assert.Equal(spanned, text.Substring(span.Start, span.Length));
    }

    [Theory]
    [InlineData("mira: Hi. // a greeting", "mira: Hi.")]
    [InlineData("-> Go // an option", "-> Go")]
    [InlineData("@jump kitchen.door // a jump", "@jump kitchen.door")]
    [InlineData("@jump \"//\" // a string", "@jump \"//\"")]
    public void Parse_LineOutsideNodeWithComment_IsReportedUpToTheComment(string line, string reported)
    {
        var source = new SourceText("story.pib", $"{line}\n");

        TextSpan span = Assert.Single(SyntaxTree.Parse(source).Diagnostics, diagnostic => diagnostic.Code is "PIB1009").Location.Span;

        Assert.Equal(reported, line.Substring(span.Start, span.Length));
    }

    [Theory]
    [InlineData("mira (happy): Hi.", new[] { "happy" }, true)]
    [InlineData("mira (happy, shake, pan_left): Hi.", new[] { "happy", "shake", "pan_left" }, true)]
    [InlineData("mira(shake ,happy) : Hi.", new[] { "shake", "happy" }, true)]
    [InlineData("mira (happy, shake):", new[] { "happy", "shake" }, false)]
    [InlineData("mira: Hi.", new string[0], true)]
    [InlineData("mira（happy、shake）：Hi.", new[] { "happy", "shake" }, true)]
    [InlineData("mira (happy，shake) : Hi.", new[] { "happy", "shake" }, true)]
    [InlineData("mira（happy） : Hi.", new[] { "happy" }, true)]
    [InlineData("mira (happy, shake)：", new[] { "happy", "shake" }, false)]
    public void Parse_SpeakerValues_AreTheNamesInTheParenthesisInTheOrderWritten(string line, string[] values, bool hasText)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var text = (TextLineSyntax)tree.Root.Nodes[0].Body[0];
        Assert.Equal(values, text.Speaker!.Values.Select(value => value.Text));
        Assert.Equal((hasText, 0), (text.Content.Count > 0, tree.Diagnostics.Count));
    }

    [Theory]
    [InlineData("mira (to Rex): Hi.")]
    [InlineData("mira (happy,): Hi.")]
    [InlineData("mira (): Hi.")]
    [InlineData("mira (happy) shake: Hi.")]
    public void Parse_ParenthesisThatIsNotAListOfNames_IsNarrationForTheBinderToReport(string line)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var text = (TextLineSyntax)tree.Root.Nodes[0].Body[0];
        Assert.Null(text.Speaker);
    }

    [Theory]
    [InlineData("(shake): The floor rumbles.", new[] { "shake" }, true)]
    [InlineData("(shake, orbit_scene):", new[] { "shake", "orbit_scene" }, false)]
    [InlineData("( shake ,orbit ) : Spacing doesn't matter.", new[] { "shake", "orbit" }, true)]
    [InlineData("（shake、orbit）：The floor rumbles.", new[] { "shake", "orbit" }, true)]
    [InlineData("（shake）：", new[] { "shake" }, false)]
    public void Parse_NarrationParenthesis_HasValuesAndNoName(string line, string[] values, bool hasText)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var text = (TextLineSyntax)tree.Root.Nodes[0].Body[0];
        Assert.Null(text.Speaker!.Name);
        Assert.Equal(values, text.Speaker.Values.Select(value => value.Text));
        Assert.Equal((hasText, 0), (text.Content.Count > 0, tree.Diagnostics.Count));
    }

    [Theory]
    [InlineData("(to the room): Hi.")]
    [InlineData("(aside) more: Hi.")]
    [InlineData("(Note: this is an aside) and more.")]
    [InlineData("(shake):Hi.")]
    [InlineData("\\(shake): Hi.")]
    [InlineData("\\（shake）：Hi.")]
    [InlineData("（to the room）：Hi.")]
    public void Parse_ParenthesisAtTheStartThatIsNotNarrationsValues_IsNarration(string line)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var text = (TextLineSyntax)tree.Root.Nodes[0].Body[0];
        Assert.Null(text.Speaker);
    }

    [Fact]
    public void Parse_EscapedFullWidthColon_IsNarrationThatShowsTheColon()
    {
        var source = new SourceText("story.pib", "== kitchen.door\n他说\\：“你好。”\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var text = (TextLineSyntax)tree.Root.Nodes[0].Body[0];
        Assert.Equal((null, "他说：“你好。”", 0), (text.Speaker, ((TextRunSyntax)Assert.Single(text.Content)).Text, tree.Diagnostics.Count));
    }

    [Fact]
    public void Parse_NarrationBlock_TakesTheLinesOfAnActorsBlock()
    {
        var source = new SourceText("story.pib", "@narration\n    name: Narrator\n    no pose\n    camera += orbit_scene\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var narration = (NarrationDeclarationSyntax)tree.Root.Declarations[0];
        Assert.Equal(["pose:Drop", "camera:Add"], narration.Channels.Select(edit => $"{edit.Channel.Text}:{edit.Edit}"));
        Assert.Equal(("Narrator", 0), (narration.DisplayName, tree.Diagnostics.Count));
    }

    [Fact]
    public void Parse_NarrationWithNoBlock_IsReportedAsMissingItsBlock()
    {
        var source = new SourceText("story.pib", "@narration\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal("PIB1004", Assert.Single(tree.Diagnostics).Code);
    }

    [Theory]
    [InlineData("== kitchen.door\n@if $open foo\n")]
    [InlineData("== kitchen.door\n@once foo\n")]
    [InlineData("== kitchen.door\n@sequence foo\n")]
    [InlineData("@actor mira foo\n")]
    [InlineData("@narration foo\n")]
    public void Parse_OpenerWithLeftoverTextAndNoBlock_ReportsOnlyTheLeftover(string text)
    {
        var source = new SourceText("story.pib", text);

        Assert.Equal("PIB1103", Assert.Single(SyntaxTree.Parse(source).Diagnostics).Code);
    }

    [Theory]
    [InlineData("@actor mira\n    name: Mira\n    name: Mira Okafor\n")]
    [InlineData("@narration\n    name: Mira\n    pose: idle\n    name: Mira Okafor\n")]
    public void Parse_RepeatedDisplayName_IsReportedOnceAndTheFirstIsKept(string text)
    {
        var source = new SourceText("story.pib", text);

        SyntaxTree tree = SyntaxTree.Parse(source);

        string? displayName = tree.Root.Declarations[0] switch
        {
            ActorDeclarationSyntax actor => actor.DisplayName,
            NarrationDeclarationSyntax narration => narration.DisplayName,
            _ => null,
        };
        Assert.Equal(("PIB2001", "Mira"), (Assert.Single(tree.Diagnostics).Code, displayName));
    }

    [Fact]
    public void Parse_ChannelDeclarations_HaveValuesOrNone()
    {
        var source = new SourceText("story.pib", "@channel pose: neutral, happy\n@channel effect\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var channels = tree.Root.Declarations.Cast<ChannelDeclarationSyntax>().ToArray();
        Assert.Equal(["pose", "effect"], channels.Select(channel => channel.Name.Text));
        Assert.Equal([2, 0], channels.Select(channel => channel.Values.Count));
        Assert.Empty(tree.Diagnostics);
    }

    [Fact]
    public void Parse_ActorBlock_ReadsReplacingAddingAndDroppingLinesInOrder()
    {
        var source = new SourceText("story.pib", "@actor mira\n    no camera, effect\n    name: Mira\n    pose: idle, scanning // two poses\n    mood += calm\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var actor = (ActorDeclarationSyntax)tree.Root.Declarations[0];
        Assert.Equal(
            ["camera:Drop:", "effect:Drop:", "pose:Replace:idle,scanning", "mood:Add:calm"],
            actor.Channels.Select(edit => $"{edit.Channel.Text}:{edit.Edit}:{string.Join(',', edit.Values.Select(value => value.Text))}"));
        Assert.Equal(("Mira", 0), (actor.DisplayName, tree.Diagnostics.Count));
    }

    [Fact]
    public void Parse_ActorBlockLineThatIsNoneOfThose_IsReportedAndSkipped()
    {
        var source = new SourceText("story.pib", "@actor mira\n    mood\n    pose: idle\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var actor = (ActorDeclarationSyntax)tree.Root.Declarations[0];
        Assert.Equal((1, 1), (tree.Diagnostics.Count, actor.Channels.Count));
    }

    [Theory]
    [InlineData("mood", "`mood`")]
    [InlineData("@set $x = 1", "`@set`")]
    [InlineData("-> Go", "`->`")]
    [InlineData("== kitchen.door", "`==`")]
    [InlineData("- Hm.", "`-`")]
    public void Parse_ActorBlockLineThatIsNoneOfThose_NamesItsFirstWord(string line, string word)
    {
        var source = new SourceText("story.pib", $"@actor mira\n    {line}\n");

        Assert.Equal($"I didn't expect {word} here.", Assert.Single(SyntaxTree.Parse(source).Diagnostics).Message);
    }

    [Fact]
    public void Parse_OverIndentedActorBlockLine_IsReportedAndRead()
    {
        var source = new SourceText("story.pib", "@actor mira\n    name: Mira\n        pose: idle\n    mood += calm\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        var actor = (ActorDeclarationSyntax)tree.Root.Declarations[0];
        Assert.Equal("PIB1003", Assert.Single(tree.Diagnostics).Code);
        Assert.Equal(["pose", "mood"], actor.Channels.Select(edit => edit.Channel.Text));
    }

    [Fact]
    public void Parse_DisplayNameThatIsOnlyAComment_ReportsMissingName()
    {
        var source = new SourceText("story.pib", "@actor mira\n    name: // Mira\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal(("PIB1107", 1), (Assert.Single(tree.Diagnostics).Code, tree.Comments.Count));
    }

    [Theory]
    [InlineData("mira: Hi /// note", 1, 0)]
    [InlineData("-> Go /// note", 1, 0)]
    [InlineData("@jump kitchen.door /// note", 1, 0)]
    [InlineData("mira: Hi //// banner", 0, 1)]
    [InlineData("mira: Hi ///// banner", 0, 1)]
    public void Parse_NoteAfterContent_IsReportedAndNotRecordedUnlessItHasFourSlashes(string line, int diagnostics, int comments)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal((diagnostics, comments), (tree.Diagnostics.Count, tree.Comments.Count));
    }

    [Theory]
    [InlineData("@jump \"abc", "PIB1104")]
    [InlineData("@jump 1x", "PIB1105")]
    [InlineData("@foo #a!b", "PIB1202")]
    [InlineData("mira: {pause \"abc}", "PIB1104")]
    [InlineData("mira: #a!b more", "PIB1202")]
    [InlineData("mira: [///", "PIB1005")]
    public void Parse_TokenTheLexerReported_IsNotReportedAgain(string line, string code)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{line}\n");

        Assert.Equal(code, Assert.Single(SyntaxTree.Parse(source).Diagnostics).Code);
    }

    [Fact]
    public void Parse_SeparateLexerProblemsOnOneLine_AreEachReported()
    {
        var source = new SourceText("story.pib", "== kitchen.door\n@foo \"\\n\" 1x\n");

        Assert.Equal(["PIB1101", "PIB1105"], SyntaxTree.Parse(source).Diagnostics.Select(diagnostic => diagnostic.Code));
    }

    [Theory]
    [InlineData("{if $a}x{else}y{else}z{/if}", "`{else}`")]
    [InlineData("{if $a}x{else}y{elif $b}z{/if}", "`{elif $b}`")]
    [InlineData("[b]x{else}y[/b]", "`{else}`")]
    [InlineData("[b]x{/if}y[/b]", "`{/if}`")]
    public void Parse_MisplacedBranchKeyword_IsUnexpectedNotAMissingCloser(string text, string keyword)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\nmira: {text}\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB1103", $"I didn't expect {keyword} here."), (diagnostic.Code, diagnostic.Message));
    }

    [Fact]
    public void Parse_SpanCutByItsBranchsEnd_IsUnclosed()
    {
        var source = new SourceText("story.pib", "== kitchen.door\nmira: {if $a}x[b]y{else}z[/b]{/if}\n");

        Assert.Equal("PIB3101", Assert.Single(SyntaxTree.Parse(source).Diagnostics).Code);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData(" #a", "a")]
    [InlineData(" #a #b #c", "a b c")]
    public void Parse_TextLineTags_KeepsEachInOrder(string tags, string expected)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\nmira: Hi.{tags}\n");

        var line = (TextLineSyntax)SyntaxTree.Parse(source).Root.Nodes[0].Body[0];

        Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries), line.Tags.Select(tag => tag.Name));
    }

    [Fact]
    public void Parse_NodeWithOneStatement_KeepsIt()
    {
        var source = new SourceText("story.pib", "== kitchen.door\nmira: Hi.\n");

        NodeSyntax node = SyntaxTree.Parse(source).Root.Nodes[0];

        Assert.Equal("Hi.", Assert.IsType<TextRunSyntax>(Assert.Single(Assert.IsType<TextLineSyntax>(Assert.Single(node.Body)).Content)).Text);
    }

    [Theory]
    [InlineData("@shake", "")]
    [InlineData("@shake 1", "1")]
    [InlineData("@shake 1 2", "1 2")]
    public void Parse_CommandArguments_KeepsEachInOrder(string text, string expected)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{text}\n");

        var command = (CommandStatementSyntax)SyntaxTree.Parse(source).Root.Nodes[0].Body[0];

        Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries), command.Arguments.Select(argument => ((NumberLiteralSyntax)argument.Value).Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void Parse_StrayElseInText_KeepsTheTextOnBothSides()
    {
        var source = new SourceText("story.pib", "== kitchen.door\nmira: x{else}y\n");

        var line = (TextLineSyntax)SyntaxTree.Parse(source).Root.Nodes[0].Body[0];

        Assert.Equal(["x", "y"], line.Content.Select(item => ((TextRunSyntax)item).Text));
    }

    [Fact]
    public void Parse_StrayElseInMarkup_KeepsTheTextOnBothSidesInTheSpan()
    {
        var source = new SourceText("story.pib", "== kitchen.door\nmira: [b]x{else}y[/b]\n");

        var line = (TextLineSyntax)SyntaxTree.Parse(source).Root.Nodes[0].Body[0];

        Assert.Equal(["x", "y"], Assert.IsType<MarkupSyntax>(Assert.Single(line.Content)).Content.Select(item => ((TextRunSyntax)item).Text));
    }

    [Theory]
    [InlineData("[i][b]x[/i#x]", "PIB1202")]
    [InlineData("[i][c][b]x[/i \"abc]", "PIB1104")]
    public void Parse_MalformedCloseOfAnOuterSpan_IsLexedOnce(string text, string code)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\nmira: {text}\n");

        Assert.Equal(code, Assert.Single(SyntaxTree.Parse(source).Diagnostics).Code);
    }

    [Fact]
    public void Parse_VariablesBeforeHeaderOrEndOfFile_BelongToTheFile()
    {
        var source = new SourceText("story.pib", "== kitchen.door\nmira: Hi\n@var $a = 1\n// A comment.\n\n@var $b = 2\n== kitchen.window\nmira: Bye\n@var $c = 3\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Empty(tree.Diagnostics);
        Assert.Equal(
            [nameof(NodeSyntax), nameof(VariableDeclarationSyntax), nameof(VariableDeclarationSyntax), nameof(NodeSyntax), nameof(VariableDeclarationSyntax)],
            tree.Root.Members.Select(member => member.GetType().Name));
        Assert.All(tree.Root.Nodes, node => Assert.Single(node.Body));
    }

    [Fact]
    public void Parse_VariableWithNodeLinesAfterIt_IsReportedOnceAndTheLinesStayInTheNode()
    {
        var source = new SourceText("story.pib", "== kitchen.door\n@var $a = 1\nmira: Hi\n== kitchen.window\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal("PIB1008", Assert.Single(tree.Diagnostics).Code);
        Assert.Single(tree.Root.Nodes[0].Body);
    }

    [Fact]
    public void Parse_MarkersTypedThroughInputMethodInCode_ReadAsTheMarkers()
    {
        var source = new SourceText("story.pib", "== a.b\n@jump ime。case\n@pause ０。５s\n@if has_item（“key”）\n    mira: Found it.\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        IReadOnlyList<StatementSyntax> body = tree.Root.Nodes[0].Body;
        var condition = (CallExpressionSyntax)((IfStatementSyntax)body[2]).Condition;
        Assert.Equal(
            ("ime.case", 0.5m, "has_item", "key"),
            (((JumpStatementSyntax)body[0]).Target.Text, ((DurationLiteralSyntax)((PauseStatementSyntax)body[1]).Duration).Seconds, condition.Function.Text, ((StringLiteralSyntax)condition.Arguments[0]).Value));
        Assert.Single(((IfStatementSyntax)body[2]).Body);
        Assert.All(tree.Diagnostics, diagnostic => Assert.Equal("PIB1106", diagnostic.Code));
    }

    [Fact]
    public void Parse_ParenthesisTouchingNot_IsTheOperatorAndAParenthesizedOperand()
    {
        var source = new SourceText("story.pib", "== a.b\n@if not($met)\n    mira: Hi.\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        ExpressionSyntax condition = ((IfStatementSyntax)tree.Root.Nodes[0].Body[0]).Condition;
        Assert.Empty(tree.Diagnostics);
        Assert.True(condition is UnaryExpressionSyntax { Operator: UnaryOperator.Not, Operand: ParenthesizedExpressionSyntax { Expression: VariableExpressionSyntax { Name: "met" } } });
    }

    [Fact]
    public void Parse_ParenthesisTouchingAndOrOr_IsTheOperatorAndAParenthesizedOperand()
    {
        var source = new SourceText("story.pib", "== a.b\n@if $a and($b) or($c)\n    mira: Hi.\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        ExpressionSyntax condition = ((IfStatementSyntax)tree.Root.Nodes[0].Body[0]).Condition;
        Assert.Empty(tree.Diagnostics);
        Assert.True(condition is BinaryExpressionSyntax
        {
            Operator: BinaryOperator.Or,
            Left: BinaryExpressionSyntax { Operator: BinaryOperator.And, Right: ParenthesizedExpressionSyntax },
            Right: ParenthesizedExpressionSyntax,
        });
    }

    [Fact]
    public void Parse_MarkerTypedThroughInputMethod_NamesItAndGivesTheLineHalfWidth()
    {
        var source = new SourceText("story.pib", "== a.b\n@set ＄met ＝ true\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal(
            [
                ("PIB1106", "I read `＄` (U+FF04) as `$`, but markers are typed half-width.", "Write `@set $met = true`, typing markers in your input method's direct (half-width) mode."),
                ("PIB1106", "I read `＝` (U+FF1D) as `=`, but markers are typed half-width.", "Write `@set $met = true`, typing markers in your input method's direct (half-width) mode."),
            ],
            tree.Diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Message, diagnostic.Help)));
    }

    [Fact]
    public void Parse_MarkerTypedThroughInputMethodBeforeAnotherProblem_ReportsBoth()
    {
        var source = new SourceText("story.pib", "== a.b\n@set ＄met ＝\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        Assert.Equal(["PIB1106", "PIB1106", "PIB1107"], tree.Diagnostics.OrderBy(diagnostic => diagnostic.Location.Span.Start).Select(diagnostic => diagnostic.Code));
    }

    [Fact]
    public void Parse_LineMarkersTypedThroughInputMethod_KeepTheLinesAfterThem()
    {
        var source = new SourceText("story.pib", "＝＝ kitchen.door\n＠if $met\n    mira: Yes.\nー＞ はい\n    mira: OK.\n@cycle\n    ー　one\n    － two\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        NodeSyntax node = Assert.Single(tree.Root.Nodes);
        Assert.Equal("kitchen.door", node.Name.Text);
        Assert.Single(((IfStatementSyntax)node.Body[0]).Body);
        Assert.Single(Assert.Single(((ChoiceSyntax)node.Body[1]).Options).Body);
        Assert.Equal(2, ((VariationStatementSyntax)node.Body[2]).Alternatives.Count);
        Assert.Equal(5, tree.Diagnostics.Count(diagnostic => diagnostic.Code is "PIB1106"));
        Assert.Equal(5, tree.Diagnostics.Count);
    }

    [Theory]
    [InlineData("＝＝ a.b", "Write `== a.b`, typing markers in your input method's direct (half-width) mode. If `＝＝` is text, put a backslash before the `＝`.")]
    [InlineData("== a.b\n＠jump c", "Write `@jump c`, typing markers in your input method's direct (half-width) mode. If `＠` is text, put a backslash before the `＠`.")]
    [InlineData("== a.b\nー＞ はい", "Write `-> はい`, typing markers in your input method's direct (half-width) mode. If `ー＞` is text, put a backslash before the `＞`.")]
    [InlineData("== a.b\n@cycle\n    ー　one", "Write `-　one`, typing markers in your input method's direct (half-width) mode.")]
    public void Parse_LineMarkerTypedThroughInputMethod_OffersTheEscapeWhereOneWorks(string text, string help)
    {
        var source = new SourceText("story.pib", text);

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB1106", help), (diagnostic.Code, diagnostic.Help));
    }

    [Theory]
    [InlineData("mira: 【b】粗体【/b】", "【b】", "[b]")]
    [InlineData("mira: 待って｛ｗ｝。", "｛ｗ｝", "{w}")]
    [InlineData("・・ メモ", "・・", "//")]
    [InlineData("、、 待修改", "、、", "//")]
    public void Parse_TextLikeMarkerTypedThroughInputMethod_WarnsAndNamesTheMarker(string line, string written, string marker)
    {
        var source = new SourceText("story.pib", $"== a.b\n{line}\n");

        Diagnostic diagnostic = SyntaxTree.Parse(source).Diagnostics[0];

        Assert.Equal(
            ("PIB1102", DiagnosticSeverity.Warning, $"I show `{written}` as text, but it looks like `{marker}` typed through an input method.", $"Write `{marker}`, typing markers in your input method's direct (half-width) mode. If `{written}` is text, put a backslash before the `{written[0]}`."),
            (diagnostic.Code, diagnostic.Severity, diagnostic.Message, diagnostic.Help));
    }

    [Fact]
    public void Parse_ModifierLikeMarkerTypedThroughInputMethod_StaysOptionText()
    {
        var source = new SourceText("story.pib", "== a.b\n-> はい ＠if $met\n");

        SyntaxTree tree = SyntaxTree.Parse(source);

        OptionSyntax option = Assert.Single(((ChoiceSyntax)tree.Root.Nodes[0].Body[0]).Options);
        Assert.Equal(("はい ＠if $met", null), (((TextRunSyntax)Assert.Single(option.Text)).Text, option.Condition));
        Assert.Equal("PIB1102", Assert.Single(tree.Diagnostics).Code);
    }

    [Theory]
    [InlineData("@var $a = 1", "Move it above the first `==` line, or below the node's last line. To change a variable here, use `@set`.")]
    [InlineData("@command knock()", "Only `@var` can go between nodes. Move this above the first `==` line, or into another file.")]
    public void Parse_DeclarationInNode_SaysWhereItsKindCanGo(string declaration, string help)
    {
        var source = new SourceText("story.pib", $"== kitchen.door\n{declaration}\nmira: Hi\n");

        Diagnostic diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);

        Assert.Equal(("PIB1008", $"`{declaration.Split(' ')[0]}` can't go inside a node.", help), (diagnostic.Code, diagnostic.Message, diagnostic.Help));
    }

    private static IReadOnlyList<TagSyntax> TagsOf(StatementSyntax statement) => statement switch
    {
        TextLineSyntax line => line.Tags,
        ChoiceSyntax choice => choice.Options[0].Tags,
        CallStatementSyntax call => call.Tags,
        VariationStatementSyntax variation => variation.Tags,
        _ => throw new ArgumentException($"{statement.GetType().Name} has no tags.", nameof(statement)),
    };
}
