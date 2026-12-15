using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Maxsys.VisualLEL.Commands;
using Maxsys.VisualLEL.Editor;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Services;
using Maxsys.VisualLEL.Storage;
using Maxsys.VisualLEL.Validation;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace Maxsys.VisualLEL;

/// <summary>
/// Ponto de entrada da extensão. O VS cria esta classe na primeira vez que precisa dela
/// (abrir um <c>.lel</c> ou clicar num dos comandos) e chama <see cref="InitializeAsync"/>.
/// </summary>
/// <remarks>
/// Os atributos abaixo viram registro do VS na instalação:
/// <list type="bullet">
/// <item><c>ProvideEditorFactory</c> + <c>ProvideEditorExtension</c>: "arquivo .lel abre com este editor".</item>
/// <item><c>ProvideEditorLogicalView</c>: o editor é uma visão de designer (formulário), não de código.</item>
/// <item><c>ProvideUIContextRule</c>: cria o contexto "há um .lel selecionado", que o .vsct usa para
/// mostrar o comando "Validar léxico" só nesses arquivos, sem precisar carregar o pacote.</item>
/// </list>
/// </remarks>
[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[Guid(PackageGuids.PACKAGE_STRING)]
[ProvideMenuResource("Menus.ctmenu", 1)]
[ProvideEditorFactory(typeof(LexiconEditorFactory), PackageIds.EDITOR_NAME_RESOURCE, TrustLevel = __VSEDITORTRUSTLEVEL.ETL_AlwaysTrusted)]
[ProvideEditorExtension(typeof(LexiconEditorFactory), LexiconFile.EXTENSION, 50)]
[ProvideEditorLogicalView(typeof(LexiconEditorFactory), VSConstants.LOGVIEWID.Designer_string)]
[ProvideUIContextRule(
    PackageGuids.LEL_FILE_SELECTED_UICONTEXT_STRING,
    name: "Arquivo LEL selecionado",
    expression: "LelFile",
    termNames: new[] { "LelFile" },
    termValues: new[] { @"HierSingleSelectionName:\.lel$" })]
public sealed class VisualLelPackage : AsyncPackage
{
    private const string VALID_LEXICON_MESSAGE = "Léxico válido: nenhum problema encontrado.";

    private ErrorListReporter? _errorList;

    protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
    {
        // Serviços do shell só podem ser usados na thread de UI.
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

        RegisterEditorFactory(new LexiconEditorFactory(this));

        _errorList = new ErrorListReporter(this, NavigateToSymbol);

        if (await GetServiceAsync(typeof(IMenuCommandService)) is OleMenuCommandService commandService)
        {
            AddLexiconCommand.Register(this, commandService);
            ValidateLexiconCommand.Register(this, commandService);
        }
    }

    /// <summary>Acesso aos serviços do shell para as classes da extensão (o GetService do pacote é protegido).</summary>
    internal object? GetShellService(Type serviceType) => GetService(serviceType);

    /// <summary>Manda o resultado de uma validação para a Error List (ou avisa na barra de status que está tudo certo).</summary>
    internal void ReportValidation(string filePath, IReadOnlyList<ValidationIssue> issues, bool showErrorList)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        _errorList?.Report(filePath, issues, showErrorList);

        if (issues.Count == 0 && GetService(typeof(SVsStatusbar)) is IVsStatusbar statusBar)
        {
            statusBar.SetText(VALID_LEXICON_MESSAGE);
        }
    }

    internal void ClearValidation(string filePath)
    {
        _errorList?.Clear(filePath);
    }

    /// <summary>
    /// Valida um arquivo <c>.lel</c> a pedido do menu de contexto: usa o que está na tela se o
    /// arquivo estiver aberto no editor (pode haver alteração não salva); senão, lê do disco.
    /// </summary>
    internal void ValidateFile(string filePath)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        LexiconEditorPane? openEditor = FindOpenEditor(filePath);
        if (openEditor != null)
        {
            openEditor.ValidateAndReport(showErrorList: true);
            return;
        }

        Lexicon lexicon;
        try
        {
            lexicon = LexiconFile.Load(filePath);
        }
        catch (Exception exception) when (
            exception is LexiconFormatException || exception is IOException || exception is UnauthorizedAccessException)
        {
            VsShellUtilities.ShowMessageBox(
                this,
                $"{Path.GetFileName(filePath)}: {exception.Message}",
                "Visual LEL",
                OLEMSGICON.OLEMSGICON_CRITICAL,
                OLEMSGBUTTON.OLEMSGBUTTON_OK,
                OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
            return;
        }

        ReportValidation(filePath, LexiconValidator.Validate(lexicon), showErrorList: true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _errorList?.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>Dois cliques num item da Error List: abre o léxico e seleciona o símbolo com problema.</summary>
    private void NavigateToSymbol(string filePath, Guid symbolId)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        IVsWindowFrame frame;
        try
        {
            VsShellUtilities.OpenDocument(this, filePath, Guid.Empty, out _, out _, out frame);
        }
        catch (Exception)
        {
            // O arquivo foi apagado ou ficou inválido depois da validação. Se era inválido, o
            // editor já mostrou o motivo; aqui só se evita uma segunda mensagem, crua, do VS.
            ClearValidation(filePath);
            return;
        }

        LexiconEditorPane? editor = GetEditor(frame);
        if (editor != null)
        {
            editor.ViewModel.SelectSymbol(symbolId);
            frame.Show();
        }
    }

    private LexiconEditorPane? FindOpenEditor(string filePath)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        bool isOpen = VsShellUtilities.IsDocumentOpen(this, filePath, Guid.Empty, out _, out _, out IVsWindowFrame frame);
        return isOpen ? GetEditor(frame) : null;
    }

    /// <summary>O nosso editor dentro de uma aba do VS, ou <c>null</c> se a aba é de outro editor.</summary>
    private static LexiconEditorPane? GetEditor(IVsWindowFrame? frame)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        if (frame == null)
        {
            return null;
        }

        frame.GetProperty((int)__VSFPROPID.VSFPROPID_DocView, out object view);
        return view as LexiconEditorPane;
    }
}
