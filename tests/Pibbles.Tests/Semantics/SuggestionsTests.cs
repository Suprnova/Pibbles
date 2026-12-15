using Pibbles.Semantics;

namespace Pibbles.Tests.Semantics;

public class SuggestionsTests
{
    public static TheoryData<string, string[], string?> Cases { get; } = new()
    {
        { "thougth", ["thought", "show_disabled"], "thought" },
        { "postion", ["position", "portion"], "position" },
        { "Position", ["position"], "position" },
        { "ab", ["ac"], "ac" },
        { "ab", ["xy"], null },
        { "window", ["wind"], "wind" },
        { "window", ["win"], null },
        { "fridge", ["position", "room"], null },
        { "anything", [], null },
        { "y", ["u", "x"], null },
        { "e", ["b"], null },
        { "E", ["b", "e"], "e" },
        { "ｈａｐｐｙ", ["calm", "happy"], "happy" },
        { "ＨＡＰＰＹ１", ["happy1"], "happy1" },
        { "ｈ", ["h"], "h" },
        { "\U00020BB7\U00020BB7\U00020BB7", ["\U00020BB8\U00020BB7\U00020BB7"], "\U00020BB8\U00020BB7\U00020BB7" },
        { "\U00020BB7\U00020BB7\U00020BB7", ["\U00020BB8\U00020BB8\U00020BB7"], null },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Closest_Name_ReturnsNearestCandidateWithinLimit(string name, string[] candidates, string? expected) =>
        Assert.Equal(expected, Suggestions.Closest(name, candidates));

    [Fact]
    public void Closest_NamePastTheCap_ReturnsNull()
    {
        string name = new('a', Suggestions.MaxLetters + 1);

        Assert.Null(Suggestions.Closest(name, [name]));
    }

    [Fact]
    public void Closest_NameAtTheCap_ReturnsCandidateOneEditAway()
    {
        string candidate = new('a', Suggestions.MaxLetters);

        Assert.Equal(candidate, Suggestions.Closest(candidate[..^1] + "b", [candidate]));
    }

    [Fact]
    public void Closest_CandidateFarLongerThanName_SkipsItWithoutMeasuringIt()
    {
        string name = new('a', Suggestions.MaxLetters);
        string candidate = new('a', 200_000);
        long before = GC.GetAllocatedBytesForCurrentThread();

        string? closest = Suggestions.Closest(name, [candidate]);

        Assert.Null(closest);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 16_000_000);
    }
}
