namespace Maxsys.VisualLEL.Linking;

/// <summary>O que fazer com um termo encontrado no texto.</summary>
public enum MatchKind
{
    /// <summary>Vira link e conta como referência.</summary>
    Link,

    /// <summary>É o próprio símbolo dono do texto: fica como texto comum (regra 6).</summary>
    Self,

    /// <summary>O dono do texto tem este termo na lista de links desfeitos: fica como texto comum (regra 7).</summary>
    Unlinked,
}
