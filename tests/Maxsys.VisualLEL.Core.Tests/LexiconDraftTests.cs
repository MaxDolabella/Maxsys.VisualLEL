using System.Linq;
using Maxsys.VisualLEL.Editing;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Storage;
using Xunit;

namespace Maxsys.VisualLEL.Core.Tests;

public class LexiconDraftTests
{
    private static Lexicon CreateLexicon()
    {
        var lexicon = new Lexicon { Name = "Incêndio" };

        var fogo = new Symbol { Name = "Fogo" };
        fogo.Notions.Add(new Description { Text = "Consome a Parede." });

        var parede = new Symbol { Name = "Parede" };
        parede.Notions.Add(new Description { Text = "Segura o Fogo." });

        lexicon.Symbols.Add(fogo);
        lexicon.Symbols.Add(parede);
        return lexicon;
    }

    [Fact]
    public void Existing_symbol_without_edits_has_no_changes()
    {
        Lexicon lexicon = CreateLexicon();

        LexiconDraft draft = LexiconDraft.ForExistingSymbol(lexicon);

        Assert.False(draft.IsNewSymbol);
        Assert.False(draft.HasChanges(lexicon));
    }

    [Fact]
    public void Discard_undoes_every_kind_of_edit()
    {
        Lexicon lexicon = CreateLexicon();
        string before = LexiconSerializer.Serialize(lexicon);
        Symbol fogo = lexicon.Symbols.Single(symbol => symbol.Name == "Fogo");
        Symbol parede = lexicon.Symbols.Single(symbol => symbol.Name == "Parede");

        LexiconDraft draft = LexiconDraft.ForExistingSymbol(lexicon);

        // Renomear trocando nos textos mexe também no outro símbolo.
        LexiconEditor.RenameSymbol(lexicon, fogo.Id, "Chama", updateTexts: true);
        fogo.Type = SymbolType.State;
        fogo.Synonyms.Add("Chamas");
        fogo.Impacts.Add(new Description { Text = "Assusta." });
        UnlinkedTerms.Add(fogo, "Parede");

        Assert.True(draft.HasChanges(lexicon));
        Assert.Equal("Segura o Chama.", parede.Notions[0].Text);

        draft.Discard(lexicon);

        Assert.Equal(before, LexiconSerializer.Serialize(lexicon));
        Assert.NotNull(lexicon.FindSymbol(fogo.Id));
    }

    [Fact]
    public void New_symbol_untouched_has_no_changes_and_discard_removes_it()
    {
        Lexicon lexicon = CreateLexicon();
        string before = LexiconSerializer.Serialize(lexicon);

        LexiconDraft draft = LexiconDraft.ForNewSymbol(lexicon, out Symbol added);

        Assert.True(draft.IsNewSymbol);
        Assert.Equal(3, lexicon.Symbols.Count);
        Assert.False(draft.HasChanges(lexicon));

        draft.Discard(lexicon);

        Assert.Null(lexicon.FindSymbol(added.Id));
        Assert.Equal(before, LexiconSerializer.Serialize(lexicon));
    }

    [Fact]
    public void New_symbol_with_something_filled_in_has_changes()
    {
        Lexicon lexicon = CreateLexicon();
        LexiconDraft draft = LexiconDraft.ForNewSymbol(lexicon, out Symbol added);

        added.Notions.Add(new Description { Text = "Apaga o Fogo." });

        Assert.True(draft.HasChanges(lexicon));
    }
}
