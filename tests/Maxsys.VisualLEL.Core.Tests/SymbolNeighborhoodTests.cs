using System;
using System.Linq;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;
using Xunit;
using static Maxsys.VisualLEL.Tests.TestLexicons;

namespace Maxsys.VisualLEL.Tests;

public class SymbolNeighborhoodTests
{
    private static SymbolNeighborhood Neighborhood(Lexicon lexicon, string name)
    {
        return SymbolNeighborhood.Build(ReferenceGraph.Build(lexicon), lexicon.Get(name).Id);
    }

    private static string[] Names(Lexicon lexicon, System.Collections.Generic.IEnumerable<Neighbor> neighbors)
    {
        return neighbors
            .Select(neighbor => lexicon.FindSymbol(neighbor.SymbolId)!.Name + (neighbor.IsMutual ? " (mútuo)" : ""))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
    }

    private static Lexicon Fire()
    {
        var lexicon = new Lexicon();
        lexicon.Add("Brigadista", notion: "Apaga o Fogo.", impact: "Usa o Hidrante.");
        lexicon.Add("Fogo", notion: "Combatido pelo Brigadista.", impact: "Consome a Parede.");
        lexicon.Add("Parede", notion: "Estrutura.", impact: "Separa.");
        lexicon.Add("Hidrante", notion: "Ponto de água.", impact: "Alimenta.");
        lexicon.Add("Alarme", notion: "Chama o Brigadista.", impact: "Toca.");
        lexicon.Add("Rescaldo", notion: "Fim.", impact: "Nada.");
        return lexicon;
    }

    [Fact]
    public void Who_cites_goes_to_one_side_and_who_is_cited_to_the_other()
    {
        Lexicon lexicon = Fire();
        SymbolNeighborhood neighborhood = Neighborhood(lexicon, "Brigadista");

        Assert.Equal(new[] { "Alarme", "Fogo (mútuo)" }, Names(lexicon, neighborhood.CitedBy));
        Assert.Equal(new[] { "Hidrante" }, Names(lexicon, neighborhood.Cites));
        Assert.False(neighborhood.IsEmpty);
    }

    [Fact]
    public void Mutual_neighbor_appears_once_on_the_cited_by_side()
    {
        Lexicon lexicon = Fire();
        SymbolNeighborhood neighborhood = Neighborhood(lexicon, "Fogo");

        Assert.Equal(new[] { "Brigadista (mútuo)" }, Names(lexicon, neighborhood.CitedBy));
        Assert.Equal(new[] { "Parede" }, Names(lexicon, neighborhood.Cites));
    }

    [Fact]
    public void Symbol_only_cited_has_nothing_on_the_cites_side()
    {
        Lexicon lexicon = Fire();
        SymbolNeighborhood neighborhood = Neighborhood(lexicon, "Parede");

        Assert.Equal(new[] { "Fogo" }, Names(lexicon, neighborhood.CitedBy));
        Assert.Empty(neighborhood.Cites);
    }

    [Fact]
    public void Isolated_symbol_has_an_empty_neighborhood()
    {
        SymbolNeighborhood neighborhood = Neighborhood(Fire(), "Rescaldo");

        Assert.Empty(neighborhood.CitedBy);
        Assert.Empty(neighborhood.Cites);
        Assert.True(neighborhood.IsEmpty);
    }

    [Fact]
    public void Unknown_symbol_has_an_empty_neighborhood()
    {
        SymbolNeighborhood neighborhood = SymbolNeighborhood.Build(ReferenceGraph.Build(Fire()), Guid.NewGuid());

        Assert.True(neighborhood.IsEmpty);
    }
}
