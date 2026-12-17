using System;
using System.Collections.Generic;
using System.Linq;

namespace Maxsys.VisualLEL.Model;

/// <summary>Um termo do léxico, com o que significa (noções) e o que provoca (impactos).</summary>
public sealed class Symbol
{
    /// <summary>Identidade estável: não muda quando o símbolo é renomeado.</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "";

    public SymbolType Type { get; set; } = SymbolType.Unclassified;

    /// <summary>Outras formas de escrever o símbolo (plural, flexão, apelido).</summary>
    public List<string> Synonyms { get; } = new();

    public List<Description> Notions { get; } = new();

    public List<Description> Impacts { get; } = new();

    /// <summary>
    /// Termos (nome ou sinônimo de outro símbolo) cujo link o usuário desfez à mão: nas noções
    /// e nos impactos deste símbolo eles ficam como texto comum (regra 7 do localizador).
    /// </summary>
    public List<string> Unlinked { get; } = new();

    /// <summary>Noções e depois impactos, na ordem do cadastro.</summary>
    public IEnumerable<Description> AllDescriptions => Notions.Concat(Impacts);
}
