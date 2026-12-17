using System;
using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Linking;

/// <summary>
/// Quem cita quem no léxico. Só link de verdade conta: o símbolo citando a si mesmo
/// e os links desfeitos à mão ficam de fora.
/// </summary>
public sealed class ReferenceGraph
{
    private static readonly IReadOnlyCollection<Guid> Nobody = new List<Guid>();

    private readonly Dictionary<Guid, HashSet<Guid>> _references = new();
    private readonly Dictionary<Guid, HashSet<Guid>> _referencedBy = new();
    private readonly Dictionary<Guid, int> _descriptionsCiting = new();

    private ReferenceGraph()
    {
    }

    public static ReferenceGraph Build(Lexicon lexicon)
    {
        var graph = new ReferenceGraph();
        TermIndex index = TermIndex.Build(lexicon);

        foreach (Symbol symbol in lexicon.Symbols)
        {
            HashSet<string> unlinkedKeys = UnlinkedTerms.GetKeys(symbol);

            foreach (Description description in symbol.AllDescriptions)
            {
                // Distinct: duas citações na mesma descrição contam como uma descrição só.
                IEnumerable<Guid> citedSymbols = SymbolLocator
                    .Locate(description.Text, index, symbol.Id, unlinkedKeys)
                    .Where(match => match.Kind == MatchKind.Link)
                    .Select(match => match.SymbolId)
                    .Distinct();

                foreach (Guid citedSymbol in citedSymbols)
                {
                    graph.AddReference(from: symbol.Id, to: citedSymbol);
                }
            }
        }

        return graph;
    }

    /// <summary>Símbolos que <paramref name="symbolId"/> cita.</summary>
    public IReadOnlyCollection<Guid> GetReferences(Guid symbolId)
    {
        return _references.TryGetValue(symbolId, out HashSet<Guid>? cited) ? cited : Nobody;
    }

    /// <summary>Símbolos que citam <paramref name="symbolId"/>.</summary>
    public IReadOnlyCollection<Guid> GetReferencedBy(Guid symbolId)
    {
        return _referencedBy.TryGetValue(symbolId, out HashSet<Guid>? citing) ? citing : Nobody;
    }

    /// <summary>Quantas noções/impactos do léxico têm link para <paramref name="symbolId"/>.</summary>
    public int CountDescriptionsCiting(Guid symbolId)
    {
        return _descriptionsCiting.TryGetValue(symbolId, out int count) ? count : 0;
    }

    private void AddReference(Guid from, Guid to)
    {
        GetOrCreate(_references, from).Add(to);
        GetOrCreate(_referencedBy, to).Add(from);

        _descriptionsCiting[to] = CountDescriptionsCiting(to) + 1;
    }

    private static HashSet<Guid> GetOrCreate(Dictionary<Guid, HashSet<Guid>> map, Guid key)
    {
        if (!map.TryGetValue(key, out HashSet<Guid>? set))
        {
            set = new HashSet<Guid>();
            map[key] = set;
        }

        return set;
    }
}
