namespace Maxsys.VisualLEL.Completion;

/// <summary>Uma sugestão para a lista do IntelliSense: o identificador e o texto que o explica.</summary>
public sealed class CompletionEntry
{
    public CompletionEntry(string identifier, string lexiconName, string description)
    {
        Identifier = identifier;
        LexiconName = lexiconName;
        Description = description;
    }

    /// <summary>O que é inserido no código, ex.: <c>paredeDeFogo</c>.</summary>
    public string Identifier { get; }

    /// <summary>Nome do léxico de onde o símbolo veio; aparece ao lado do item na lista.</summary>
    public string LexiconName { get; }

    /// <summary>Texto do painel de descrição: símbolo, tipo e a primeira noção.</summary>
    public string Description { get; }
}
