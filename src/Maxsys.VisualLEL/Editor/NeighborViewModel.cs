using System;
using System.Linq;

namespace Maxsys.VisualLEL.Editor;

/// <summary>Um símbolo vizinho do selecionado, como aparece no diagrama.</summary>
public sealed class NeighborViewModel
{
    public NeighborViewModel(SymbolViewModel symbol, bool isMutual)
    {
        Symbol = symbol;
        IsMutual = isMutual;
    }

    /// <summary>O símbolo vizinho; é o que o clique no diagrama abre.</summary>
    public SymbolViewModel Symbol { get; }

    /// <summary>O vizinho cita o símbolo selecionado e também é citado por ele (seta de duas pontas).</summary>
    public bool IsMutual { get; }

    public string DisplayName => Symbol.DisplayName;

    /// <summary>Dica ao passar o mouse: o nome, a primeira noção e, se for o caso, que a citação é mútua.</summary>
    public string Summary
    {
        get
        {
            string? firstNotion = Symbol.Model.Notions
                .Select(notion => notion.Text.Trim())
                .FirstOrDefault(text => text.Length > 0);

            string summary = firstNotion == null
                ? DisplayName
                : DisplayName + Environment.NewLine + firstNotion;

            return IsMutual
                ? summary + Environment.NewLine + "(citação mútua: um cita o outro)"
                : summary;
        }
    }
}
