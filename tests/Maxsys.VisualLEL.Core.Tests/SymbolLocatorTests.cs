using Maxsys.VisualLEL.Model;
using Xunit;
using static Maxsys.VisualLEL.Tests.TestLexicons;

namespace Maxsys.VisualLEL.Tests;

public class SymbolLocatorTests
{
    private static readonly string[] NoSynonyms = new string[0];

    private static readonly Lexicon Fire = Lex(
        ("Parede", NoSynonyms),
        ("Fogo", NoSynonyms),
        ("Parede de fogo", new[] { "Paredes de fogo" }),
        ("Fogo amigo", NoSynonyms),
        ("Chuva", NoSynonyms),
        ("Brigadista", NoSynonyms));

    [Theory]
    [InlineData("a parede de fogo avançou", new[] { "parede de fogo→Parede de fogo" })] // regra 3
    [InlineData("o fogo atingiu a parede", new[] { "fogo→Fogo", "parede→Parede" })] // regra 3
    [InlineData("PAREDE DE FOGO", new[] { "PAREDE DE FOGO→Parede de fogo" })] // regra 2
    [InlineData("ação do fógo", new[] { "fógo→Fogo" })] // regra 2
    [InlineData("um vento fogoso", new string[0])] // regra 1
    [InlineData("o guarda-chuva", new string[0])] // regra 1, hífen une
    [InlineData("fogo-amigo", new string[0])] // regra 1, hífen une
    [InlineData("parede de fogo amigo", new[] { "parede de fogo→Parede de fogo" })] // regra 4
    [InlineData("o fogo amigo", new[] { "fogo amigo→Fogo amigo" })]
    [InlineData("as paredes de fogo", new[] { "paredes de fogo→Parede de fogo" })] // regra 5, sinônimo
    [InlineData("as paredes altas", new string[0])] // regra 5, sem plural automático
    [InlineData("parede de madeira", new[] { "parede→Parede" })] // prefixo que não fecha
    [InlineData("parede de", new[] { "parede→Parede" })] // termo longo cortado pelo fim do texto
    [InlineData("parede\nde fogo", new[] { "parede\nde fogo→Parede de fogo" })] // quebra de linha no meio
    [InlineData("parede, de fogo", new[] { "parede, de fogo→Parede de fogo" })] // pontuação só separa
    [InlineData("fogo fogo", new[] { "fogo→Fogo", "fogo→Fogo" })]
    public void Locate_finds_links(string text, string[] expected)
    {
        Assert.Equal(expected, Links(Fire, text));
    }

    [Fact]
    public void Own_name_consumes_words_but_is_not_a_link() // regra 6
    {
        string[] kinds = Kinds(Fire, "A parede de fogo barra o Brigadista", owner: "Parede de fogo");

        Assert.Equal(new[] { "parede de fogo:Self", "Brigadista:Link" }, kinds);
    }

    [Fact]
    public void Own_synonym_is_self_too()
    {
        Assert.Equal(new[] { "paredes de fogo:Self" }, Kinds(Fire, "paredes de fogo", owner: "Parede de fogo"));
    }

    [Fact]
    public void Match_reports_whether_it_matched_the_name_or_a_synonym()
    {
        var matches = Locate(Fire, "parede de fogo e paredes de fogo");

        Assert.Equal(2, matches.Count);
        Assert.True(matches[0].MatchedName);
        Assert.False(matches[1].MatchedName);
    }

    [Fact]
    public void Match_positions_refer_to_the_original_text()
    {
        var match = Assert.Single(Locate(Fire, "ver a  Parede   de\tFogo."));

        Assert.Equal(7, match.Start);
        Assert.Equal(16, match.Length);
    }

    [Fact]
    public void Duplicate_term_always_resolves_to_same_symbol()
    {
        // "CHAMA" vem antes de "FOGO" na ordem alfabética, então Chama fica com o termo "fogo".
        Lexicon lexicon = Lex(("Fogo", NoSynonyms), ("Chama", new[] { "Fogo" }));

        Assert.Equal(new[] { "fogo→Chama" }, Links(lexicon, "o fogo"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("---")]
    [InlineData("...")]
    public void Blank_terms_never_match(string blankName)
    {
        Lexicon lexicon = Lex((blankName, new[] { blankName }), ("Fogo", NoSynonyms));

        Assert.Equal(new[] { "fogo→Fogo" }, Links(lexicon, "o fogo --- ... arde"));
    }

    [Fact]
    public void Empty_text_and_empty_lexicon_return_no_matches()
    {
        Assert.Empty(Locate(Fire, ""));
        Assert.Empty(Locate(Lex(), "o fogo"));
    }

    // Regra 7: o link é desfeito pelo termo, para o texto inteiro.

    [Fact]
    public void Unlinked_term_affects_every_occurrence_ignoring_case_and_accents()
    {
        string[] kinds = Kinds(Fire, "o fogo e o FOGO", owner: null, "Fogo");

        Assert.Equal(new[] { "fogo:Unlinked", "FOGO:Unlinked" }, kinds);
    }

    [Fact]
    public void Unlinked_compound_does_not_fall_apart()
    {
        string[] kinds = Kinds(Fire, "a parede de fogo", owner: null, "Parede de fogo");

        Assert.Equal(new[] { "parede de fogo:Unlinked" }, kinds);
    }

    [Fact]
    public void Unlinked_term_does_not_affect_other_terms()
    {
        // Desfazer "Parede de fogo" não desfaz o sinônimo "Paredes de fogo" nem o símbolo "Fogo".
        string[] kinds = Kinds(Fire, "as paredes de fogo e o fogo", owner: null, "Parede de fogo");

        Assert.Equal(new[] { "paredes de fogo:Link", "fogo:Link" }, kinds);
    }

    [Fact]
    public void Unlinked_text_that_is_no_term_is_ignored()
    {
        Assert.Equal(new[] { "fogo:Link" }, Kinds(Fire, "o fogo", owner: null, "o fogo"));
    }

    [Fact]
    public void Unlinked_term_does_not_affect_a_compound_that_contains_it()
    {
        // "Fogo" está desfeito, mas o termo casado ali é "parede de fogo".
        Assert.Equal(new[] { "parede de fogo:Link" }, Kinds(Fire, "a parede de fogo", owner: null, "Fogo"));
    }
}
