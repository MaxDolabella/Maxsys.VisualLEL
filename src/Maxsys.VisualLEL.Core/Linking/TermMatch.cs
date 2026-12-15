using System;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Linking;

/// <summary>Um termo do léxico encontrado num texto.</summary>
public sealed class TermMatch
{
    public TermMatch(int start, int length, Guid symbolId, MatchKind kind, bool matchedName)
    {
        Start = start;
        Length = length;
        SymbolId = symbolId;
        Kind = kind;
        MatchedName = matchedName;
    }

    /// <summary>Início do trecho no texto original (do começo da primeira palavra).</summary>
    public int Start { get; }

    /// <summary>Tamanho do trecho, até o fim da última palavra do termo.</summary>
    public int Length { get; }

    public int End => Start + Length;

    /// <summary>O símbolo citado.</summary>
    public Guid SymbolId { get; }

    public MatchKind Kind { get; }

    /// <summary><c>true</c>: casou com o nome do símbolo; <c>false</c>: com um sinônimo.</summary>
    public bool MatchedName { get; }

    public TextSpan Span => new TextSpan(Start, Length);
}
