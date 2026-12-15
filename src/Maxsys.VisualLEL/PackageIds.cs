namespace Maxsys.VisualLEL;

/// <summary>
/// Ids de comando. Precisam bater com os &lt;IDSymbol&gt; do VisualLelPackage.vsct.
/// </summary>
internal static class PackageIds
{
    /// <summary>"Léxico (LEL)…" no submenu Adicionar do menu de contexto do Solution Explorer.</summary>
    public const int ADD_LEXICON_COMMAND = 0x0100;

    /// <summary>"Validar léxico" no menu de contexto de um arquivo .lel.</summary>
    public const int VALIDATE_LEXICON_COMMAND = 0x0101;

    public const int ADD_LEXICON_GROUP = 0x1000;
    public const int VALIDATE_LEXICON_GROUP = 0x1001;

    /// <summary>Id, dentro do VSPackage.resx, do nome do editor mostrado em "Abrir com...".</summary>
    public const short EDITOR_NAME_RESOURCE = 110;
}
