using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;
using Xunit;
using static Maxsys.VisualLEL.Tests.TestLexicons;

namespace Maxsys.VisualLEL.Tests;

public class UnlinkedTermsTests
{
    [Fact]
    public void Add_keeps_one_entry_per_term()
    {
        var symbol = new Symbol { Name = "Brigadista" };

        Assert.True(UnlinkedTerms.Add(symbol, " Fogo "));
        Assert.False(UnlinkedTerms.Add(symbol, "FOGO"));
        Assert.False(UnlinkedTerms.Add(symbol, "..."));

        Assert.Equal(new[] { "Fogo" }, symbol.Unlinked);
    }

    [Fact]
    public void Remove_ignores_case_and_accents()
    {
        var symbol = new Symbol { Name = "Brigadista" };
        symbol.Unlinked.Add("Incêndio");
        symbol.Unlinked.Add("Parede");

        Assert.True(UnlinkedTerms.Remove(symbol, "incendio"));
        Assert.False(UnlinkedTerms.Remove(symbol, "Chuva"));

        Assert.Equal(new[] { "Parede" }, symbol.Unlinked);
    }

    [Fact]
    public void InOrder_sorts_ignoring_case_and_accents()
    {
        var symbol = new Symbol { Name = "Brigadista" };
        symbol.Unlinked.Add("parede");
        symbol.Unlinked.Add("Água");
        symbol.Unlinked.Add("Fogo");

        Assert.Equal(new[] { "Água", "Fogo", "parede" }, UnlinkedTerms.InOrder(symbol));
    }

    [Fact]
    public void Prune_keeps_only_terms_of_other_symbols()
    {
        Lexicon lexicon = Lex(("Fogo", new[] { "Chamas" }), ("Brigadista", new[] { "Bombeiro" }));
        Symbol brigadista = lexicon.Get("Brigadista");
        brigadista.Unlinked.Add("fogo"); // nome de outro símbolo: fica
        brigadista.Unlinked.Add("chamas"); // sinônimo de outro símbolo: fica
        brigadista.Unlinked.Add("Parede"); // não é termo de ninguém: sai
        brigadista.Unlinked.Add("Bombeiro"); // é termo do próprio símbolo: sai

        bool removedAny = UnlinkedTerms.Prune(brigadista, TermIndex.Build(lexicon));

        Assert.True(removedAny);
        Assert.Equal(new[] { "fogo", "chamas" }, brigadista.Unlinked);
    }

    [Fact]
    public void Prune_reports_when_nothing_changed()
    {
        Lexicon lexicon = Lex(("Fogo", new string[0]), ("Brigadista", new string[0]));
        Symbol brigadista = lexicon.Get("Brigadista");
        brigadista.Unlinked.Add("Fogo");

        Assert.False(UnlinkedTerms.Prune(brigadista, TermIndex.Build(lexicon)));
    }
}
