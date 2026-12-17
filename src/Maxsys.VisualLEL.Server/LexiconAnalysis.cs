using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Validation;
using Newtonsoft.Json.Linq;

namespace Maxsys.VisualLEL.Server;

/// <summary>
/// Monta a "análise" do léxico: tudo o que a tela precisa mostrar e que só o Core sabe
/// calcular. Para cada símbolo, os links de cada noção e impacto, os vizinhos (quem cita e
/// quem é citado) e os problemas da validação.
/// </summary>
public static class LexiconAnalysis
{
    public static JObject Build(Lexicon lexicon)
    {
        TermIndex index = TermIndex.Build(lexicon);
        ReferenceGraph graph = ReferenceGraph.Build(lexicon);
        ILookup<System.Guid, ValidationIssue> issuesBySymbol =
            LexiconValidator.Validate(lexicon).ToLookup(issue => issue.SymbolId);

        var symbols = new JArray();
        foreach (Symbol symbol in lexicon.GetSymbolsInOrder())
        {
            symbols.Add(WriteSymbol(symbol, index, graph, issuesBySymbol[symbol.Id]));
        }

        return new JObject
        {
            ["name"] = lexicon.Name,
            ["description"] = lexicon.Description,
            ["symbols"] = symbols,
        };
    }

    private static JObject WriteSymbol(
        Symbol symbol, TermIndex index, ReferenceGraph graph, IEnumerable<ValidationIssue> issues)
    {
        HashSet<string> unlinkedKeys = UnlinkedTerms.GetKeys(symbol);
        SymbolNeighborhood neighborhood = SymbolNeighborhood.Build(graph, symbol.Id);

        return new JObject
        {
            ["id"] = symbol.Id.ToString(),
            ["name"] = symbol.Name,
            ["type"] = symbol.Type.ToString(),
            ["synonyms"] = new JArray(symbol.Synonyms),
            ["notions"] = WriteDescriptions(symbol.Notions, symbol, index, unlinkedKeys),
            ["impacts"] = WriteDescriptions(symbol.Impacts, symbol, index, unlinkedKeys),
            ["unlinked"] = new JArray(UnlinkedTerms.InOrder(symbol)),
            ["citedBy"] = WriteNeighbors(neighborhood.CitedBy),
            ["cites"] = WriteNeighbors(neighborhood.Cites),
            ["issues"] = new JArray(issues.Select(WriteIssue)),
        };
    }

    private static JArray WriteDescriptions(
        List<Description> descriptions, Symbol owner, TermIndex index, HashSet<string> unlinkedKeys)
    {
        var result = new JArray();

        foreach (Description description in descriptions)
        {
            // "Self" (o símbolo citando a si mesmo) não vai: na tela ele é texto comum, sem menu.
            IEnumerable<JObject> matches = SymbolLocator
                .Locate(description.Text, index, owner.Id, unlinkedKeys)
                .Where(match => match.Kind != MatchKind.Self)
                .Select(match => new JObject
                {
                    ["start"] = match.Start,
                    ["length"] = match.Length,
                    ["symbolId"] = match.SymbolId.ToString(),
                    ["kind"] = match.Kind.ToString(),
                });

            result.Add(new JObject
            {
                ["text"] = description.Text,
                ["matches"] = new JArray(matches),
            });
        }

        return result;
    }

    private static JArray WriteNeighbors(IReadOnlyList<Neighbor> neighbors)
    {
        return new JArray(neighbors.Select(neighbor => new JObject
        {
            ["id"] = neighbor.SymbolId.ToString(),
            ["mutual"] = neighbor.IsMutual,
        }));
    }

    private static JObject WriteIssue(ValidationIssue issue)
    {
        return new JObject
        {
            ["severity"] = issue.Severity.ToString(),
            ["rule"] = issue.Rule.ToString(),
            ["message"] = issue.Message,
        };
    }
}
