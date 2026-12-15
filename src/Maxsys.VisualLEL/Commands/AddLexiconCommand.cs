using System;
using System.ComponentModel.Design;
using System.IO;
using Maxsys.VisualLEL.Dialogs;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Services;
using Maxsys.VisualLEL.Storage;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace Maxsys.VisualLEL.Commands;

/// <summary>
/// Comando "Adicionar > Léxico (LEL)…" do menu de contexto do Solution Explorer: pede o nome,
/// cria o <c>.lel</c> vazio no lugar clicado, inclui na solution e abre o editor.
/// </summary>
internal sealed class AddLexiconCommand
{
    private const string MESSAGE_TITLE = "Visual LEL";

    private readonly VisualLelPackage _package;

    private AddLexiconCommand(VisualLelPackage package)
    {
        _package = package;
    }

    public static void Register(VisualLelPackage package, OleMenuCommandService commandService)
    {
        var command = new AddLexiconCommand(package);
        var commandId = new CommandID(PackageGuids.CommandSet, PackageIds.ADD_LEXICON_COMMAND);

        commandService.AddCommand(new MenuCommand(command.Execute, commandId));
    }

    private void Execute(object sender, EventArgs e)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        AddTarget? target = SolutionExplorerSelection.GetAddTarget(_package);
        if (target == null)
        {
            ShowMessage("Selecione a solution, uma solution folder, um projeto ou uma pasta de projeto.", OLEMSGICON.OLEMSGICON_INFO);
            return;
        }

        string? filePath = AskFilePath(target.Directory);
        if (filePath == null)
        {
            return;
        }

        try
        {
            Lexicon lexicon = LexiconFile.CreateEmpty(Path.GetFileNameWithoutExtension(filePath));
            LexiconFile.Save(filePath, lexicon);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            ShowMessage($"Não foi possível criar \"{filePath}\": {exception.Message}", OLEMSGICON.OLEMSGICON_CRITICAL);
            return;
        }

        try
        {
            target.Include(filePath);
        }
        catch (Exception exception)
        {
            // O arquivo já existe no disco; só não entrou na solution (o DTE pode recusar por
            // vários motivos). Avisa e abre assim mesmo, em vez de deixar o arquivo esquecido.
            ShowMessage(
                $"O léxico foi criado em \"{filePath}\", mas não foi possível incluí-lo na solution: {exception.Message}",
                OLEMSGICON.OLEMSGICON_WARNING);
        }

        VsShellUtilities.OpenDocument(_package, filePath);
    }

    /// <summary>
    /// Pergunta o nome até ele ser um arquivo que ainda não existe na pasta. Devolve o
    /// caminho completo, ou <c>null</c> se o usuário cancelou.
    /// </summary>
    private string? AskFilePath(string directory)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        while (true)
        {
            var dialog = new NameDialog();
            bool confirmed = dialog.ShowModal() == true;
            if (!confirmed)
            {
                return null;
            }

            string fileName = WithLexiconExtension(dialog.LexiconName);
            string filePath = Path.Combine(directory, fileName);

            if (!File.Exists(filePath))
            {
                return filePath;
            }

            ShowMessage($"Já existe um arquivo \"{fileName}\" nesta pasta.", OLEMSGICON.OLEMSGICON_WARNING);
        }
    }

    /// <summary>Acrescenta ".lel", a não ser que o usuário já tenha digitado.</summary>
    private static string WithLexiconExtension(string name)
    {
        bool alreadyHasExtension = name.EndsWith(LexiconFile.EXTENSION, StringComparison.OrdinalIgnoreCase);
        return alreadyHasExtension ? name : name + LexiconFile.EXTENSION;
    }

    private void ShowMessage(string message, OLEMSGICON icon)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        VsShellUtilities.ShowMessageBox(
            _package, message, MESSAGE_TITLE, icon, OLEMSGBUTTON.OLEMSGBUTTON_OK, OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
    }
}
