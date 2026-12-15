using System.Collections.Generic;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;
using Xunit;
using static Maxsys.VisualLEL.Tests.TestLexicons;

namespace Maxsys.VisualLEL.Tests;

/// <summary>Texto de referência: "o fogo arde", com o registro (2,4) sobre "fogo".</summary>
public class UnlinkedSpansTests
{
    [Theory]
    [InlineData(0, 0, 3, 5)] // inserção antes → desloca
    [InlineData(2, 0, 3, 5)] // inserção exatamente no início → desloca
    [InlineData(0, 1, 0, 1)] // remoção antes → desloca para trás
    [InlineData(6, 0, 3, 2)] // inserção exatamente no fim → inalterado
    [InlineData(7, 2, 0, 2)] // remoção depois → inalterado
    public void ApplyEdit_keeps_span(int offset, int removed, int added, int expectedStart)
    {
        var spans = new List<TextSpan> { new TextSpan(2, 4) };

        UnlinkedSpans.ApplyEdit(spans, offset, removed, added);

        Assert.Equal(new[] { new TextSpan(expectedStart, 4) }, spans);
    }

    [Theory]
    [InlineData(4, 0, 1)] // inserção dentro
    [InlineData(1, 2, 0)] // remoção atravessando o início
    [InlineData(5, 3, 0)] // remoção atravessando o fim
    [InlineData(2, 4, 4)] // substituição do trecho inteiro
    [InlineData(0, 11, 0)] // apagou tudo
    public void ApplyEdit_drops_touched_span(int offset, int removed, int added)
    {
        var spans = new List<TextSpan> { new TextSpan(2, 4) };

        UnlinkedSpans.ApplyEdit(spans, offset, removed, added);

        Assert.Empty(spans);
    }

    [Fact]
    public void ApplyEdit_handles_each_span_independently()
    {
        var spans = new List<TextSpan> { new TextSpan(2, 4), new TextSpan(11, 4) };

        UnlinkedSpans.ApplyEdit(spans, offset: 8, removedLength: 0, addedLength: 2);

        Assert.Equal(new[] { new TextSpan(2, 4), new TextSpan(13, 4) }, spans);
    }

    [Fact]
    public void Prune_removes_spans_without_unlinked_match()
    {
        Lexicon lexicon = Lex(("Fogo", new string[0]));
        var spans = new List<TextSpan> { new TextSpan(2, 4), new TextSpan(0, 3) };
        var matches = Locate(lexicon, "o fogo", owner: null, spans.ToArray());

        bool removed = UnlinkedSpans.Prune(spans, matches);

        Assert.True(removed);
        Assert.Equal(new[] { new TextSpan(2, 4) }, spans);
    }

    [Fact]
    public void Prune_returns_false_when_nothing_is_removed()
    {
        Lexicon lexicon = Lex(("Fogo", new string[0]));
        var spans = new List<TextSpan> { new TextSpan(2, 4) };
        var matches = Locate(lexicon, "o fogo", owner: null, spans.ToArray());

        Assert.False(UnlinkedSpans.Prune(spans, matches));
        Assert.Single(spans);
    }
}
