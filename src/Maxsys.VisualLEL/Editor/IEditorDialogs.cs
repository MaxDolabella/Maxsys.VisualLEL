namespace Maxsys.VisualLEL.Editor;

/// <summary>Resposta à pergunta "trocar o nome antigo pelo novo nos textos?".</summary>
public enum RenameChoice
{
    /// <summary>Troca o nome e os trechos que o citavam.</summary>
    UpdateTexts,

    /// <summary>Troca só o nome; os links antigos deixam de existir.</summary>
    NameOnly,

    /// <summary>Desiste de renomear.</summary>
    Cancel,
}

/// <summary>
/// Perguntas que o editor faz ao usuário. É uma interface para o view model não depender
/// das caixas de mensagem do Visual Studio.
/// </summary>
public interface IEditorDialogs
{
    RenameChoice AskRename(string oldName, string newName, int citingTextCount);

    bool ConfirmDelete(string symbolName, int citingTextCount);
}
