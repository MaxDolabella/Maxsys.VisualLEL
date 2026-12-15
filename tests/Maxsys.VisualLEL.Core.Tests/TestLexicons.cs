using System;
using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Tests;

/// <summary>Atalhos para montar léxicos e ler o resultado do localizador nos testes.</summary>
internal static class TestLexicons
{
    /// <summary>Monta um léxico só com nomes e sinônimos.</summary>
    public static Lexicon Lex(params (string name, string[] synonyms)[] symbols)
    {
        var lexicon = new Lexicon();

        foreach ((string name, string[] synonyms) in symbols)
        {
            var symbol = new Symbol { Name = name };
            symbol.Synonyms.AddRange(synonyms);
            lexicon.Symbols.Add(symbol);
        }

        return lexicon;
    }

    /// <summary>Acrescenta um símbolo com uma noção e um impacto (qualquer um pode ser nulo).</summary>
    public static Symbol Add(this Lexicon lexicon, string name, string? notion = null, string? impact = null)
    {
        var symbol = new Symbol { Name = name };

        if (notion != null)
        {
            symbol.Notions.Add(new Description(notion));
        }

        if (impact != null)
        {
            symbol.Impacts.Add(new Description(impact));
        }

        lexicon.Symbols.Add(symbol);
        return symbol;
    }

    public static Symbol Get(this Lexicon lexicon, string name)
    {
        return lexicon.Symbols.Single(symbol => symbol.Name == name);
    }

    public static IReadOnlyList<TermMatch> Locate(Lexicon lexicon, string text, string? owner = null, params TextSpan[] unlinked)
    {
        Guid ownerId = owner == null ? Guid.Empty : lexicon.Get(owner).Id;
        return SymbolLocator.Locate(text, TermIndex.Build(lexicon), ownerId, unlinked);
    }

    /// <summary>Só os links, no formato "trecho→NomeDoSímbolo".</summary>
    public static string[] Links(Lexicon lexicon, string text, string? owner = null, params TextSpan[] unlinked)
    {
        return Locate(lexicon, text, owner, unlinked)
            .Where(match => match.Kind == MatchKind.Link)
            .Select(match => $"{text.Substring(match.Start, match.Length)}→{lexicon.FindSymbol(match.SymbolId)!.Name}")
            .ToArray();
    }

    /// <summary>Todos os termos casados, no formato "trecho:Kind".</summary>
    public static string[] Kinds(Lexicon lexicon, string text, string? owner = null, params TextSpan[] unlinked)
    {
        return Locate(lexicon, text, owner, unlinked)
            .Select(match => $"{text.Substring(match.Start, match.Length)}:{match.Kind}")
            .ToArray();
    }
}
