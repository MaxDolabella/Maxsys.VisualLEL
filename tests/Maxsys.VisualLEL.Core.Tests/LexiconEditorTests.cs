using System;
using Maxsys.VisualLEL.Editing;
using Maxsys.VisualLEL.Model;
using Xunit;
using static Maxsys.VisualLEL.Tests.TestLexicons;

namespace Maxsys.VisualLEL.Tests;

public class LexiconEditorTests
{
    [Fact]
    public void AddSymbol_picks_free_default_name()
    {
        var lexicon = new Lexicon();

        Symbol first = LexiconEditor.AddSymbol(lexicon);
        Symbol second = LexiconEditor.AddSymbol(lexicon);
        Symbol third = LexiconEditor.AddSymbol(lexicon);

        Assert.Equal("Novo símbolo", first.Name);
        Assert.Equal("Novo símbolo 2", second.Name);
        Assert.Equal("Novo símbolo 3", third.Name);
        Assert.Equal(SymbolType.Unclassified, first.Type);
        Assert.Equal(3, lexicon.Symbols.Count);
    }

    [Fact]
    public void AddSymbol_treats_names_as_equal_ignoring_case_and_accents()
    {
        var lexicon = new Lexicon();
        lexicon.Add("NOVO SIMBOLO");

        Assert.Equal("Novo símbolo 2", LexiconEditor.AddSymbol(lexicon).Name);
    }

    [Fact]
    public void RenameSymbol_updates_texts_and_unlinked_terms()
    {
        var lexicon = new Lexicon();
        Symbol fogo = lexicon.Add("Fogo");
        Symbol brigadista = lexicon.Add("Brigadista", notion: "Apaga o fogo e teme o Fogo.");
        Description notion = brigadista.Notions[0];
        brigadista.Unlinked.Add("fogo");

        int replaced = LexiconEditor.RenameSymbol(lexicon, fogo.Id, "Chama viva", updateTexts: true);

        Assert.Equal(2, replaced);
        Assert.Equal("Apaga o Chama viva e teme o Chama viva.", notion.Text);
        Assert.Equal(new[] { "Chama viva" }, brigadista.Unlinked);
        Assert.Equal("Chama viva", fogo.Name);
        Assert.Equal(new[] { "Chama viva:Unlinked", "Chama viva:Unlinked" },
            Kinds(lexicon, notion.Text, owner: "Brigadista", brigadista.Unlinked.ToArray()));
    }

    [Fact]
    public void RenameSymbol_leaves_other_unlinked_terms_alone()
    {
        var lexicon = new Lexicon();
        Symbol fogo = lexicon.Add("Fogo");
        lexicon.Add("Parede");
        Symbol brigadista = lexicon.Add("Brigadista", notion: "Do fogo para a parede.");
        brigadista.Unlinked.Add("parede");

        LexiconEditor.RenameSymbol(lexicon, fogo.Id, "Incêndio", updateTexts: true);

        Assert.Equal("Do Incêndio para a parede.", brigadista.Notions[0].Text);
        Assert.Equal(new[] { "parede" }, brigadista.Unlinked);
    }

    [Fact]
    public void RenameSymbol_keeps_term_unlinked_when_new_name_has_punctuation_at_the_edges()
    {
        var lexicon = new Lexicon();
        Symbol fogo = lexicon.Add("Fogo");
        Symbol brigadista = lexicon.Add("Brigadista", notion: "O fogo arde e a Parede cai.");
        lexicon.Add("Parede");
        Description notion = brigadista.Notions[0];
        brigadista.Unlinked.Add("fogo");
        brigadista.Unlinked.Add("Parede");

        LexiconEditor.RenameSymbol(lexicon, fogo.Id, "(Fogo: chama)", updateTexts: true);

        // O termo vai da primeira à última PALAVRA do nome novo: os parênteses ficam de fora.
        Assert.Equal("O (Fogo: chama) arde e a Parede cai.", notion.Text);
        Assert.Equal(new[] { "Fogo: chama:Unlinked", "Parede:Unlinked" },
            Kinds(lexicon, notion.Text, owner: "Brigadista", brigadista.Unlinked.ToArray()));
    }

    [Fact]
    public void RenameSymbol_drops_unlinked_term_when_new_name_has_no_words()
    {
        var lexicon = new Lexicon();
        Symbol fogo = lexicon.Add("Fogo");
        Symbol brigadista = lexicon.Add("Brigadista", notion: "Apaga o fogo.");
        brigadista.Unlinked.Add("Fogo");

        LexiconEditor.RenameSymbol(lexicon, fogo.Id, "???", updateTexts: true);

        Assert.Empty(brigadista.Unlinked);
    }

    [Fact]
    public void RenameSymbol_without_updateTexts_only_changes_name()
    {
        var lexicon = new Lexicon();
        Symbol fogo = lexicon.Add("Fogo");
        Symbol brigadista = lexicon.Add("Brigadista", notion: "Apaga o fogo.");

        int replaced = LexiconEditor.RenameSymbol(lexicon, fogo.Id, "Chama", updateTexts: false);

        Assert.Equal(0, replaced);
        Assert.Equal("Chama", fogo.Name);
        Assert.Equal("Apaga o fogo.", brigadista.Notions[0].Text);
    }

    [Fact]
    public void RenameSymbol_does_not_touch_synonym_matches()
    {
        var lexicon = new Lexicon();
        Symbol fogo = lexicon.Add("Fogo");
        fogo.Synonyms.Add("Fogos");
        Symbol brigadista = lexicon.Add("Brigadista", notion: "Apaga fogos e o fogo.");

        int replaced = LexiconEditor.RenameSymbol(lexicon, fogo.Id, "Chama", updateTexts: true);

        Assert.Equal(1, replaced);
        Assert.Equal("Apaga fogos e o Chama.", brigadista.Notions[0].Text);
    }

    [Fact]
    public void RenameSymbol_updates_own_descriptions_too()
    {
        var lexicon = new Lexicon();
        Symbol fogo = lexicon.Add("Fogo", notion: "O fogo queima.");

        LexiconEditor.RenameSymbol(lexicon, fogo.Id, "Chama", updateTexts: true);

        Assert.Equal("O Chama queima.", fogo.Notions[0].Text);
    }

    [Fact]
    public void RenameSymbol_respects_longest_match()
    {
        var lexicon = new Lexicon();
        Symbol fogo = lexicon.Add("Fogo");
        lexicon.Add("Parede de fogo");
        Symbol brigadista = lexicon.Add("Brigadista", notion: "Cruza a parede de fogo e apaga o fogo.");

        LexiconEditor.RenameSymbol(lexicon, fogo.Id, "Chama", updateTexts: true);

        Assert.Equal("Cruza a parede de fogo e apaga o Chama.", brigadista.Notions[0].Text);
    }

    [Fact]
    public void RenameSymbol_with_unknown_id_does_nothing()
    {
        var lexicon = new Lexicon();
        lexicon.Add("Fogo");

        Assert.Equal(0, LexiconEditor.RenameSymbol(lexicon, Guid.NewGuid(), "Chama", updateTexts: true));
        Assert.Equal("Fogo", lexicon.Symbols[0].Name);
    }

    [Fact]
    public void CountTextsCitingName_ignores_own_and_synonym_matches()
    {
        var lexicon = new Lexicon();
        Symbol fogo = lexicon.Add("Fogo", notion: "O fogo queima.");
        fogo.Synonyms.Add("Fogos");
        lexicon.Add("Brigadista", notion: "Apaga o fogo e o fogo.", impact: "Teme fogos.");
        lexicon.Add("Parede", notion: "Segura o fogo.");

        // Conta a noção de Brigadista (uma vez) e a de Parede; não conta o impacto (sinônimo) nem a própria noção.
        Assert.Equal(2, LexiconEditor.CountTextsCitingName(lexicon, fogo.Id));
    }

    [Fact]
    public void DeleteSymbol_removes_it()
    {
        var lexicon = new Lexicon();
        Symbol fogo = lexicon.Add("Fogo");
        lexicon.Add("Parede");

        LexiconEditor.DeleteSymbol(lexicon, fogo.Id);

        Assert.Equal("Parede", Assert.Single(lexicon.Symbols).Name);
    }
}

public class NavigationHistoryTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();
    private static readonly Guid D = Guid.NewGuid();

    [Fact]
    public void History_back_and_forward()
    {
        var history = new NavigationHistory();
        history.Visit(A);
        history.Visit(B);
        history.Visit(C);

        Assert.Equal(B, history.GoBack());
        Assert.Equal(A, history.GoBack());
        Assert.False(history.CanGoBack);
        Assert.Equal(B, history.GoForward());

        history.Visit(D);

        Assert.False(history.CanGoForward);
        Assert.Equal(B, history.GoBack());
    }

    [Fact]
    public void History_ignores_repeated_visit_to_current()
    {
        var history = new NavigationHistory();
        history.Visit(A);
        history.Visit(A);

        Assert.False(history.CanGoBack);
    }

    [Fact]
    public void History_forgets_removed_symbol()
    {
        var history = new NavigationHistory();
        history.Visit(A);
        history.Visit(B);
        history.Visit(C);

        history.Remove(B);

        Assert.Equal(A, history.GoBack());
        Assert.Equal(C, history.GoForward());
        Assert.False(history.CanGoForward);
    }

    [Fact]
    public void History_empty_returns_null()
    {
        var history = new NavigationHistory();

        Assert.Null(history.GoBack());
        Assert.Null(history.GoForward());
        Assert.False(history.CanGoBack);
        Assert.False(history.CanGoForward);

        history.Visit(A);
        history.Remove(A);

        Assert.Null(history.GoBack());
    }
}
