using System;

namespace Maxsys.VisualLEL;

/// <summary>
/// GUIDs do pacote. Precisam bater com os &lt;GuidSymbol&gt; do VisualLelPackage.vsct.
/// </summary>
internal static class PackageGuids
{
    /// <summary>Identidade do VSPackage (atributo [Guid] da classe do pacote).</summary>
    public const string PACKAGE_STRING = "ade1d3e3-99de-41ee-8869-b4a65b3b6e6d";

    /// <summary>Conjunto de comandos: todo grupo e botão do .vsct vive neste GUID.</summary>
    public const string COMMAND_SET_STRING = "f6155ec7-06c4-400e-98a1-4bce3c30734a";

    /// <summary>Fábrica do editor de arquivos .lel.</summary>
    public const string EDITOR_FACTORY_STRING = "8df393d9-fcca-40ef-9dfa-6eda3fef2992";

    /// <summary>
    /// Contexto de interface "há um arquivo .lel selecionado no Solution Explorer". O VS
    /// liga e desliga sozinho (ver ProvideUIContextRule no pacote); serve para mostrar o
    /// comando "Validar léxico" só nesses arquivos.
    /// </summary>
    public const string LEL_FILE_SELECTED_UICONTEXT_STRING = "bc90f9a0-e0a4-416c-9060-f95046fbf9be";

    /// <summary>Identifica os itens que esta extensão põe na Error List.</summary>
    public const string ERROR_LIST_PROVIDER_STRING = "0a6061cf-0c2c-4152-ac6d-86219f8b9667";

    public static readonly Guid CommandSet = new Guid(COMMAND_SET_STRING);
    public static readonly Guid EditorFactory = new Guid(EDITOR_FACTORY_STRING);
    public static readonly Guid ErrorListProvider = new Guid(ERROR_LIST_PROVIDER_STRING);
}
