using System;
using System.ComponentModel.Design;
using Maxsys.VisualLEL.Services;
using Maxsys.VisualLEL.Storage;
using Microsoft.VisualStudio.Shell;

namespace Maxsys.VisualLEL.Commands;

/// <summary>
/// Comando "Validar léxico" do menu de contexto de um arquivo <c>.lel</c> no Solution Explorer.
/// </summary>
internal sealed class ValidateLexiconCommand
{
    private readonly VisualLelPackage _package;

    private ValidateLexiconCommand(VisualLelPackage package)
    {
        _package = package;
    }

    public static void Register(VisualLelPackage package, OleMenuCommandService commandService)
    {
        var command = new ValidateLexiconCommand(package);
        var commandId = new CommandID(PackageGuids.CommandSet, PackageIds.VALIDATE_LEXICON_COMMAND);

        var menuCommand = new OleMenuCommand(command.Execute, commandId);
        menuCommand.BeforeQueryStatus += command.UpdateVisibility;
        commandService.AddCommand(menuCommand);
    }

    /// <summary>
    /// Antes de o pacote carregar, quem decide a visibilidade é a regra do .vsct. Depois de
    /// carregado, o VS passa a perguntar aqui: mesma regra, só para arquivo .lel.
    /// </summary>
    private void UpdateVisibility(object sender, EventArgs e)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        var menuCommand = (OleMenuCommand)sender;
        menuCommand.Visible = GetSelectedLexiconPath() != null;
    }

    private void Execute(object sender, EventArgs e)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        string? filePath = GetSelectedLexiconPath();
        if (filePath != null)
        {
            _package.ValidateFile(filePath);
        }
    }

    private string? GetSelectedLexiconPath()
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        string? filePath = SolutionExplorerSelection.GetSelectedFilePath(_package);
        bool isLexicon = filePath != null && filePath.EndsWith(LexiconFile.EXTENSION, StringComparison.OrdinalIgnoreCase);

        return isLexicon ? filePath : null;
    }
}
