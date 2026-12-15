using System;
using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Text;

namespace Maxsys.VisualLEL.Model;

/// <summary>Um léxico: o conteúdo de um arquivo <c>.lel</c> (um domínio).</summary>
public sealed class Lexicon
{
    /// <summary>Versão do formato de arquivo que esta versão da extensão grava.</summary>
    public const int CURRENT_VERSION = 1;

    public int Version { get; set; } = CURRENT_VERSION;

    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    public List<Symbol> Symbols { get; } = new();

    public Symbol? FindSymbol(Guid id)
    {
        return Symbols.FirstOrDefault(symbol => symbol.Id == id);
    }

    /// <summary>
    /// Símbolos em ordem alfabética, ignorando maiúsculas e acentos, com o Id como
    /// desempate. É a ordem usada na lista do editor, no arquivo gravado e para decidir
    /// quem fica com um termo repetido.
    /// </summary>
    public List<Symbol> GetSymbolsInOrder()
    {
        return Symbols
            .OrderBy(symbol => TextNormalizer.Normalize(symbol.Name), StringComparer.Ordinal)
            .ThenBy(symbol => symbol.Id)
            .ToList();
    }
}
