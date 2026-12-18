using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Maxsys.VisualLEL.Export;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Storage;
using Maxsys.VisualLEL.Validation;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace Maxsys.VisualLEL.Editor;

/// <summary>
/// A aba de um arquivo <c>.lel</c> aberto. É ao mesmo tempo a tela (o conteúdo WPF) e o
/// "documento" para o Visual Studio: é por estas interfaces que o VS sabe se há alteração
/// pendente (asterisco na aba), manda salvar (Ctrl+S) e pede para recarregar.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>IVsPersistDocData</c>: carregar, salvar, fechar e "está modificado?".</item>
/// <item><c>IPersistFileFormat</c>: a gravação em si e os formatos do "Salvar como".</item>
/// <item><c>IVsFileChangeEvents</c>: aviso de que o arquivo mudou no disco.</item>
/// <item><c>IVsDocDataFileChangeControl</c>: o VS pede para ignorar esses avisos enquanto ele mesmo grava.</item>
/// </list>
/// </remarks>
public sealed class LexiconEditorPane : WindowPane,
    IVsPersistDocData, IPersistFileFormat, IVsFileChangeEvents, IVsDocDataFileChangeControl, IEditorDialogs
{
    private const string MESSAGE_TITLE = "Visual LEL";
    // Formato que o VS espera para o "Salvar como": descrição, filtro e uma linha vazia no fim.
    private const string FORMAT_LIST = "Léxico (*.lel)\n*.lel\n\n";
    private const uint NO_COOKIE = 0;

    // Respostas das caixas de mensagem do Windows.
    private const int ANSWER_YES = 6;
    private const int ANSWER_NO = 7;

    private readonly VisualLelPackage _package;
    private readonly LexiconEditorControl _control;

    private LexiconEditorViewModel _viewModel;
    private string _filePath = "";
    private bool _isDirty;

    // Como estava o "modificado" quando o formulário abriu: é para onde o "Cancelar" o devolve.
    private bool _wasDirtyBeforeEditing;

    // Vigia do arquivo no disco: o "cookie" é o recibo que o VS devolve para cancelar depois.
    private uint _fileChangeCookie = NO_COOKIE;
    private int _ignoreFileChangesCount;
    private DateTime _lastKnownWriteTimeUtc;

    public LexiconEditorPane(VisualLelPackage package)
        : base(null)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        _package = package;
        _control = new LexiconEditorControl();
        Content = _control;

        // Léxico vazio provisório, até o VS chamar LoadDocData com o arquivo de verdade.
        _viewModel = CreateViewModel(new Lexicon());
        _control.DataContext = _viewModel;
    }

    public string FilePath => _filePath;

    public LexiconEditorViewModel ViewModel => _viewModel;

    /// <summary>Roda a validação sobre o que está na tela e manda o resultado para a Error List.</summary>
    /// <param name="showErrorList">
    /// Trazer a Error List para a frente quando houver problema. Vale para o pedido explícito
    /// (botão ou menu); ao salvar, a lista só é atualizada, para não roubar o foco a cada Ctrl+S.
    /// </param>
    public void ValidateAndReport(bool showErrorList)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        IReadOnlyList<ValidationIssue> issues = LexiconValidator.Validate(_viewModel.Lexicon);

        _viewModel.ApplyValidation(issues);
        _package.ReportValidation(_filePath, issues, showErrorList);
    }

    // ---------------------------------------------------------------- IEditorDialogs

    public RenameChoice AskRename(string oldName, string newName, int citingTextCount)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        int answer = VsShellUtilities.ShowMessageBox(
            _package,
            $"\"{oldName}\" é citado em {citingTextCount} descrição(ões). Trocar por \"{newName}\" nesses textos?",
            MESSAGE_TITLE,
            OLEMSGICON.OLEMSGICON_QUERY,
            OLEMSGBUTTON.OLEMSGBUTTON_YESNOCANCEL,
            OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);

        return answer switch
        {
            ANSWER_YES => RenameChoice.UpdateTexts,
            ANSWER_NO => RenameChoice.NameOnly,
            _ => RenameChoice.Cancel,
        };
    }

    public LeaveEditingChoice AskLeaveEditing(string symbolName)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        // Sim = salva, Não = descarta, Cancelar = continua no formulário.
        int answer = VsShellUtilities.ShowMessageBox(
            _package,
            $"Salvar as alterações em \"{symbolName}\"?" + Environment.NewLine
                + "O formulário foi deixado sem Salvar nem Cancelar.",
            MESSAGE_TITLE,
            OLEMSGICON.OLEMSGICON_QUERY,
            OLEMSGBUTTON.OLEMSGBUTTON_YESNOCANCEL,
            OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);

        return answer switch
        {
            ANSWER_YES => LeaveEditingChoice.Save,
            ANSWER_NO => LeaveEditingChoice.Discard,
            _ => LeaveEditingChoice.Stay,
        };
    }

    public bool ConfirmDelete(string symbolName, int citingTextCount)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        string message = $"Excluir \"{symbolName}\"?";
        if (citingTextCount > 0)
        {
            message += Environment.NewLine
                + $"Ele é citado em {citingTextCount} descrição(ões); esses links deixarão de existir.";
        }

        int answer = VsShellUtilities.ShowMessageBox(
            _package,
            message,
            MESSAGE_TITLE,
            OLEMSGICON.OLEMSGICON_QUERY,
            OLEMSGBUTTON.OLEMSGBUTTON_YESNO,
            OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_SECOND);

        return answer == ANSWER_YES;
    }

    // ---------------------------------------------------------------- IVsPersistDocData

    int IVsPersistDocData.GetGuidEditorType(out Guid pClassID)
    {
        pClassID = PackageGuids.EditorFactory;
        return VSConstants.S_OK;
    }

    int IVsPersistDocData.IsDocDataDirty(out int pfDirty)
    {
        pfDirty = _isDirty ? 1 : 0;
        return VSConstants.S_OK;
    }

    int IVsPersistDocData.SetUntitledDocPath(string pszDocDataPath) => VSConstants.S_OK;

    int IVsPersistDocData.LoadDocData(string pszMkDocument)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        _filePath = pszMkDocument;

        if (!TryLoadFromDisk())
        {
            // E_ABORT: o VS desiste de abrir a aba sem mostrar um segundo erro; o arquivo fica intacto.
            return VSConstants.E_ABORT;
        }

        StartWatchingFile();
        return VSConstants.S_OK;
    }

    int IVsPersistDocData.SaveDocData(VSSAVEFLAGS dwSave, out string? pbstrMkDocumentNew, out int pfSaveCanceled)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        // O IVsUIShell cuida do "Salvar como" e acaba chamando o nosso IPersistFileFormat.Save.
        if (_package.GetShellService(typeof(SVsUIShell)) is not IVsUIShell uiShell)
        {
            pbstrMkDocumentNew = null;
            pfSaveCanceled = 0;
            return VSConstants.E_FAIL;
        }

        int result = uiShell.SaveDocDataToFile(dwSave, this, _filePath, out pbstrMkDocumentNew, out pfSaveCanceled);

        bool wasSaved = ErrorHandler.Succeeded(result) && pfSaveCanceled == 0;
        if (wasSaved)
        {
            // Salvar também valida, sem abrir a Error List.
            ValidateAndReport(showErrorList: false);
        }

        return result;
    }

    int IVsPersistDocData.Close()
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        StopWatchingFile();
        _package.ClearValidation(_filePath);
        return VSConstants.S_OK;
    }

    int IVsPersistDocData.OnRegisterDocData(uint docCookie, IVsHierarchy pHierNew, uint itemidNew) => VSConstants.S_OK;

    int IVsPersistDocData.RenameDocData(uint grfAttribs, IVsHierarchy pHierNew, uint itemidNew, string pszMkDocumentNew)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        // O arquivo foi renomeado ou movido pelo Solution Explorer: passa a vigiar o caminho novo.
        StopWatchingFile();
        _package.ClearValidation(_filePath);
        _filePath = pszMkDocumentNew;
        StartWatchingFile();

        return VSConstants.S_OK;
    }

    int IVsPersistDocData.IsDocDataReloadable(out int pfReloadable)
    {
        pfReloadable = 1;
        return VSConstants.S_OK;
    }

    int IVsPersistDocData.ReloadDocData(uint grfFlags)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        return TryLoadFromDisk() ? VSConstants.S_OK : VSConstants.E_FAIL;
    }

    // ---------------------------------------------------------------- IPersistFileFormat

    int IPersist.GetClassID(out Guid pClassID)
    {
        pClassID = PackageGuids.EditorFactory;
        return VSConstants.S_OK;
    }

    int IPersistFileFormat.GetClassID(out Guid pClassID)
    {
        pClassID = PackageGuids.EditorFactory;
        return VSConstants.S_OK;
    }

    int IPersistFileFormat.IsDirty(out int pfIsDirty)
    {
        pfIsDirty = _isDirty ? 1 : 0;
        return VSConstants.S_OK;
    }

    int IPersistFileFormat.InitNew(uint nFormatIndex) => VSConstants.S_OK;

    int IPersistFileFormat.Load(string pszFilename, uint grfMode, int fReadOnly)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        _filePath = pszFilename;
        return TryLoadFromDisk() ? VSConstants.S_OK : VSConstants.E_FAIL;
    }

    /// <summary>
    /// A gravação de fato. <paramref name="pszFilename"/> nulo significa "no arquivo atual";
    /// <paramref name="fRemember"/> diferente de zero significa "este passa a ser o arquivo do
    /// documento" (Salvar e Salvar como); zero é "Salvar cópia como".
    /// </summary>
    int IPersistFileFormat.Save(string? pszFilename, int fRemember, uint nFormatIndex)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        string targetPath = pszFilename ?? _filePath;
        bool isCurrentFile = string.Equals(targetPath, _filePath, StringComparison.OrdinalIgnoreCase);

        // Um nome digitado e ainda não confirmado (o foco continua na caixa) entra na gravação.
        _control.CommitPendingEdits();

        try
        {
            _viewModel.PruneUnlinkedTerms();
            LexiconFile.Save(targetPath, _viewModel.Lexicon);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            ShowError($"Não foi possível gravar \"{targetPath}\": {exception.Message}");
            return VSConstants.E_FAIL;
        }

        if (isCurrentFile || fRemember != 0)
        {
            if (!isCurrentFile)
            {
                // "Salvar como": os itens da Error List do caminho antigo não valem mais.
                StopWatchingFile();
                _package.ClearValidation(_filePath);
                _filePath = targetPath;
                StartWatchingFile();
            }

            _isDirty = false;

            // Gravou com o formulário aberto: o que estava nele agora é o arquivo, e o
            // "Cancelar" passa a voltar para este ponto.
            _wasDirtyBeforeEditing = false;
            _viewModel.OnFileSaved();

            RememberFileTimestamp();
        }

        return VSConstants.S_OK;
    }

    int IPersistFileFormat.SaveCompleted(string pszFilename) => VSConstants.S_OK;

    int IPersistFileFormat.GetCurFile(out string ppszFilename, out uint pnFormatIndex)
    {
        ppszFilename = _filePath;
        pnFormatIndex = 0;
        return VSConstants.S_OK;
    }

    int IPersistFileFormat.GetFormatList(out string ppszFormatList)
    {
        ppszFormatList = FORMAT_LIST;
        return VSConstants.S_OK;
    }

    // ---------------------------------------------------------------- Arquivo mudou no disco

    int IVsDocDataFileChangeControl.IgnoreFileChanges(int fIgnore)
    {
        if (fIgnore != 0)
        {
            _ignoreFileChangesCount++;
        }
        else if (_ignoreFileChangesCount > 0)
        {
            // Não se anota a data do arquivo aqui: quem suspendeu os avisos pode ter sido outro
            // (controle de versão, sistema de projeto) e trocado o arquivo. A nossa gravação já
            // anota a própria data em Save; qualquer outra mudança deve ser percebida depois.
            _ignoreFileChangesCount--;
        }

        return VSConstants.S_OK;
    }

    int IVsFileChangeEvents.FilesChanged(uint cChanges, string[] rgpszFile, uint[] rggrfChange)
    {
        // O aviso pode chegar fora da thread de UI; a tela só pode ser mexida nela.
        // O JoinableTaskFactory do pacote acompanha a tarefa (o VS espera por ela ao fechar).
        _ = _package.JoinableTaskFactory.RunAsync(async () =>
        {
            await _package.JoinableTaskFactory.SwitchToMainThreadAsync();
            OnFileChangedOnDisk();
        });

        return VSConstants.S_OK;
    }

    int IVsFileChangeEvents.DirectoryChanged(string pszDirectory) => VSConstants.S_OK;

    private void OnFileChangedOnDisk()
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        if (_ignoreFileChangesCount > 0 || !File.Exists(_filePath))
        {
            return;
        }

        // Mesma data da última leitura/gravação nossa: o aviso é eco do nosso próprio salvar.
        DateTime writeTimeUtc = File.GetLastWriteTimeUtc(_filePath);
        if (writeTimeUtc == _lastKnownWriteTimeUtc)
        {
            return;
        }

        // Anota já, para a mesma alteração não gerar a pergunta duas vezes.
        _lastKnownWriteTimeUtc = writeTimeUtc;

        if (_isDirty && !ConfirmDiscardChanges())
        {
            return;
        }

        TryLoadFromDisk();
    }

    private bool ConfirmDiscardChanges()
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        int answer = VsShellUtilities.ShowMessageBox(
            _package,
            $"\"{Path.GetFileName(_filePath)}\" foi alterado fora do editor. Recarregar e perder as alterações não salvas?",
            MESSAGE_TITLE,
            OLEMSGICON.OLEMSGICON_QUERY,
            OLEMSGBUTTON.OLEMSGBUTTON_YESNO,
            OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_SECOND);

        return answer == ANSWER_YES;
    }

    private void StartWatchingFile()
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        if (_package.GetShellService(typeof(SVsFileChangeEx)) is IVsFileChangeEx fileChange)
        {
            uint flags = (uint)(_VSFILECHANGEFLAGS.VSFILECHG_Time | _VSFILECHANGEFLAGS.VSFILECHG_Size);
            fileChange.AdviseFileChange(_filePath, flags, this, out _fileChangeCookie);
        }
    }

    private void StopWatchingFile()
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        if (_fileChangeCookie != NO_COOKIE && _package.GetShellService(typeof(SVsFileChangeEx)) is IVsFileChangeEx fileChange)
        {
            fileChange.UnadviseFileChange(_fileChangeCookie);
            _fileChangeCookie = NO_COOKIE;
        }
    }

    private void RememberFileTimestamp()
    {
        if (File.Exists(_filePath))
        {
            _lastKnownWriteTimeUtc = File.GetLastWriteTimeUtc(_filePath);
        }
    }

    // ---------------------------------------------------------------- Carga

    /// <summary>
    /// Lê o arquivo e troca o conteúdo da tela. Se o arquivo não for um léxico válido, mostra
    /// o motivo e mantém o que já estava na tela; nunca deixa um léxico em branco pronto para
    /// ser gravado por cima do arquivo problemático.
    /// </summary>
    private bool TryLoadFromDisk()
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        Lexicon lexicon;
        try
        {
            lexicon = LexiconFile.Load(_filePath);
        }
        catch (LexiconFormatException exception)
        {
            ShowError($"{Path.GetFileName(_filePath)}: {exception.Message}");
            return false;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            ShowError($"Não foi possível ler \"{_filePath}\": {exception.Message}");
            return false;
        }

        Guid? selectedSymbolId = _viewModel.SelectedSymbol?.Model.Id;

        _viewModel = CreateViewModel(lexicon);
        _control.DataContext = _viewModel;

        // Recarga: tenta continuar no mesmo símbolo (o Id não muda entre gravações).
        if (selectedSymbolId != null)
        {
            _viewModel.SelectSymbol(selectedSymbolId.Value);
        }

        _isDirty = false;
        RememberFileTimestamp();
        return true;
    }

    private LexiconEditorViewModel CreateViewModel(Lexicon lexicon)
    {
        var viewModel = new LexiconEditorViewModel(lexicon, this);

        viewModel.Modified += (_, __) => _isDirty = true;
        viewModel.EditingStarted += (_, __) => _wasDirtyBeforeEditing = _isDirty;
        viewModel.EditingDiscarded += (_, __) => _isDirty = _wasDirtyBeforeEditing;
        viewModel.ValidateRequested += (_, __) =>
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            ValidateAndReport(showErrorList: true);
        };
        viewModel.ExportHtmlRequested += (_, __) =>
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            ExportHtml();
        };

        return viewModel;
    }

    /// <summary>
    /// "Exportar HTML": pergunta onde gravar, gera a página e a abre no navegador. Exporta o
    /// que está na tela, mesmo que ainda não tenha sido salvo no <c>.lel</c>.
    /// </summary>
    private void ExportHtml()
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        // O nome ou o sinônimo que ainda está sendo digitado também entra na página.
        _control.CommitPendingEdits();

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Exportar léxico para HTML",
            Filter = "Página HTML (*.html)|*.html",
            DefaultExt = ".html",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = Path.GetFileNameWithoutExtension(_filePath) + ".html",
            InitialDirectory = Path.GetDirectoryName(_filePath),
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, HtmlExporter.Export(_viewModel.Lexicon), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            ShowError("Não foi possível gravar a página: " + exception.Message);
            return;
        }

        try
        {
            // UseShellExecute: abre com o programa padrão do Windows para .html (o navegador).
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception || exception is InvalidOperationException)
        {
            // A página foi gravada; só não deu para abri-la sozinha.
            ShowError("A página foi gravada em " + dialog.FileName + ", mas não foi possível abri-la: " + exception.Message);
        }
    }

    private void ShowError(string message)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        VsShellUtilities.ShowMessageBox(
            _package,
            message,
            MESSAGE_TITLE,
            OLEMSGICON.OLEMSGICON_CRITICAL,
            OLEMSGBUTTON.OLEMSGBUTTON_OK,
            OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
    }
}
