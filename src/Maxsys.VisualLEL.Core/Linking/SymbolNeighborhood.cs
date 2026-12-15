using System;
using System.Collections.Generic;
using System.Linq;

namespace Maxsys.VisualLEL.Linking;

/// <summary>Um vizinho do símbolo no diagrama.</summary>
public readonly struct Neighbor
{
    public Neighbor(Guid symbolId, bool isMutual)
    {
        SymbolId = symbolId;
        IsMutual = isMutual;
    }

    public Guid SymbolId { get; }

    /// <summary>A citação vale nos dois sentidos: o vizinho cita o símbolo e é citado por ele.</summary>
    public bool IsMutual { get; }
}

/// <summary>
/// A vizinhança de um símbolo, do jeito que o diagrama a mostra: de um lado quem o cita, do
/// outro quem ele cita. Cada vizinho aparece uma vez só.
/// </summary>
public sealed class SymbolNeighborhood
{
    private SymbolNeighborhood(IReadOnlyList<Neighbor> citedBy, IReadOnlyList<Neighbor> cites)
    {
        CitedBy = citedBy;
        Cites = cites;
    }

    /// <summary>
    /// Quem cita o símbolo (lado esquerdo do diagrama). Inclui os vizinhos de citação mútua,
    /// marcados com <see cref="Neighbor.IsMutual"/>.
    /// </summary>
    public IReadOnlyList<Neighbor> CitedBy { get; }

    /// <summary>
    /// Quem o símbolo cita (lado direito), menos os de citação mútua, que já estão em
    /// <see cref="CitedBy"/>.
    /// </summary>
    public IReadOnlyList<Neighbor> Cites { get; }

    public bool IsEmpty => CitedBy.Count == 0 && Cites.Count == 0;

    public static SymbolNeighborhood Build(ReferenceGraph graph, Guid symbolId)
    {
        var citingIds = new HashSet<Guid>(graph.GetReferencedBy(symbolId));
        var citedIds = new HashSet<Guid>(graph.GetReferences(symbolId));

        // Na citação mútua "ganha" o lado de quem cita: o vizinho fica à esquerda, marcado.
        List<Neighbor> citedBy = citingIds
            .Select(id => new Neighbor(id, isMutual: citedIds.Contains(id)))
            .ToList();

        List<Neighbor> cites = citedIds
            .Where(id => !citingIds.Contains(id))
            .Select(id => new Neighbor(id, isMutual: false))
            .ToList();

        return new SymbolNeighborhood(citedBy, cites);
    }
}
