using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Storage;

namespace Maxsys.VisualLEL.Editing;

/// <summary>
/// O rascunho de uma edição: existe enquanto o formulário de um símbolo está aberto. Guarda
/// uma "foto" do léxico de antes, para o "Cancelar" poder voltar tudo ao que era. A foto é do
/// léxico inteiro, e não só do símbolo, porque renomear trocando o nome nos textos mexe em
/// outros símbolos.
/// </summary>
public sealed class LexiconDraft
{
    // O léxico para onde o "Cancelar" volta.
    private readonly string _textToRestore;

    // O léxico no instante em que o formulário abriu. Num símbolo novo é diferente do de cima:
    // já tem o símbolo recém-criado, e é contra ele que se mede "alguma coisa foi preenchida?".
    private readonly string _textWhenOpened;

    private LexiconDraft(string textToRestore, string textWhenOpened, bool isNewSymbol)
    {
        _textToRestore = textToRestore;
        _textWhenOpened = textWhenOpened;
        IsNewSymbol = isNewSymbol;
    }

    /// <summary>O formulário é de um símbolo criado agora: descartar o rascunho apaga o símbolo.</summary>
    public bool IsNewSymbol { get; }

    /// <summary>Começa a edição de um símbolo que já existe.</summary>
    public static LexiconDraft ForExistingSymbol(Lexicon lexicon)
    {
        string text = LexiconSerializer.Serialize(lexicon);
        return new LexiconDraft(text, text, isNewSymbol: false);
    }

    /// <summary>Cria um símbolo já dentro de um rascunho ("Novo símbolo").</summary>
    public static LexiconDraft ForNewSymbol(Lexicon lexicon, out Symbol added)
    {
        string textBeforeAdding = LexiconSerializer.Serialize(lexicon);
        added = LexiconEditor.AddSymbol(lexicon);

        return new LexiconDraft(textBeforeAdding, LexiconSerializer.Serialize(lexicon), isNewSymbol: true);
    }

    /// <summary>Alguma coisa mudou no léxico desde que o formulário abriu.</summary>
    public bool HasChanges(Lexicon lexicon)
    {
        return LexiconSerializer.Serialize(lexicon) != _textWhenOpened;
    }

    /// <summary>
    /// Volta o léxico ao que era antes do rascunho. Os símbolos são trocados por objetos
    /// novos: quem guardava referência aos antigos precisa buscá-los de novo pelo Id.
    /// </summary>
    public void Discard(Lexicon lexicon)
    {
        Lexicon restored = LexiconSerializer.Deserialize(_textToRestore);

        lexicon.Name = restored.Name;
        lexicon.Description = restored.Description;
        lexicon.Symbols.Clear();
        lexicon.Symbols.AddRange(restored.Symbols);
    }
}
