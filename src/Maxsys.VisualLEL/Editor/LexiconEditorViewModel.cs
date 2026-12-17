using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using Maxsys.VisualLEL.Editing;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Text;
using Maxsys.VisualLEL.Validation;

namespace Maxsys.VisualLEL.Editor;

/// <summary>
/// Estado da tela do editor de um léxico: lista de símbolos, símbolo selecionado, busca,
/// navegação e as operações que mexem no léxico inteiro. As regras em si (links, validação,
/// renomear) estão no projeto Core; aqui só se decide quando chamá-las.
/// </summary>
public sealed class LexiconEditorViewModel : ViewModelBase
{
    /// <summary>Espera depois da última tecla antes de remarcar os links, para não pesar na digitação.</summary>
    private const int RELINK_DELAY_MS = 250;

    private readonly IEditorDialogs _dialogs;
    private readonly List<SymbolViewModel> _allSymbols;
    private readonly NavigationHistory _history = new();
    private readonly DispatcherTimer _relinkTimer;

    private SymbolViewModel? _selectedSymbol;
    private bool _isEditing;
    private string _searchText = "";
    private IReadOnlyList<SymbolViewModel> _referencedBy = new List<SymbolViewModel>();
    private IReadOnlyList<NeighborViewModel> _citedByNeighbors = new List<NeighborViewModel>();
    private IReadOnlyList<NeighborViewModel> _citesNeighbors = new List<NeighborViewModel>();

    // Ligado enquanto a lista da tela é refeita: nesse meio-tempo o ListBox "desseleciona" tudo e não queremos obedecer.
    private bool _isRebuildingList;

    // Ligado durante voltar/avançar: essa visita não deve entrar de novo no histórico.
    private bool _isNavigatingHistory;

    public LexiconEditorViewModel(Lexicon lexicon, IEditorDialogs dialogs)
    {
        Lexicon = lexicon;
        _dialogs = dialogs;
        _allSymbols = lexicon.Symbols.Select(symbol => new SymbolViewModel(symbol, this)).ToList();
        TermIndex = TermIndex.Build(lexicon);

        _relinkTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(RELINK_DELAY_MS) };
        _relinkTimer.Tick += (_, __) => RefreshLinks();

        AddSymbolCommand = new RelayCommand(AddSymbol);
        DeleteSymbolCommand = new RelayCommand(DeleteSelectedSymbol, () => SelectedSymbol != null);
        ValidateCommand = new RelayCommand(() => ValidateRequested?.Invoke(this, EventArgs.Empty));
        ExportHtmlCommand = new RelayCommand(() => ExportHtmlRequested?.Invoke(this, EventArgs.Empty));
        GoBackCommand = new RelayCommand(GoBack, () => _history.CanGoBack);
        GoForwardCommand = new RelayCommand(GoForward, () => _history.CanGoForward);
        EditCommand = new RelayCommand(() => IsEditing = true, () => SelectedSymbol != null);
        FinishEditingCommand = new RelayCommand(() => IsEditing = false);
        NavigateCommand = new RelayCommand(parameter => NavigateTo((parameter as SymbolViewModel)?.Model.Id ?? Guid.Empty));

        RebuildSymbolList();
        SelectedSymbol = Symbols.FirstOrDefault();
    }

    /// <summary>Qualquer alteração do léxico (liga o asterisco de "modificado" da aba).</summary>
    public event EventHandler? Modified;

    /// <summary>Um nome ou sinônimo foi criado, alterado ou apagado.</summary>
    public event EventHandler? TermsChanged;

    /// <summary>O usuário clicou em "Validar".</summary>
    public event EventHandler? ValidateRequested;

    /// <summary>O usuário clicou em "Exportar HTML".</summary>
    public event EventHandler? ExportHtmlRequested;

    /// <summary>A tela deve pôr o foco na caixa Nome, com o texto selecionado (símbolo recém-criado).</summary>
    public event EventHandler? FocusNameRequested;

    public Lexicon Lexicon { get; }

    /// <summary>Termos do léxico, refeito a cada mudança de nome ou sinônimo.</summary>
    public TermIndex TermIndex { get; private set; }

    /// <summary>Símbolos mostrados na lista: já filtrados pela busca e em ordem alfabética.</summary>
    public ObservableCollection<SymbolViewModel> Symbols { get; } = new();

    public SymbolViewModel? SelectedSymbol
    {
        get => _selectedSymbol;
        set
        {
            if (_isRebuildingList || ReferenceEquals(_selectedSymbol, value))
            {
                return;
            }

            _selectedSymbol = value;

            // Todo símbolo abre para leitura; editar é sempre um pedido explícito.
            _isEditing = false;

            if (value != null && !_isNavigatingHistory)
            {
                _history.Visit(value.Model.Id);
            }

            RaisePropertyChanged();
            RaisePropertyChanged(nameof(HasSelection));
            RaisePropertyChanged(nameof(HasNoSelection));
            RaiseEditingChanged();
            RefreshLinks();
        }
    }

    /// <summary>
    /// O símbolo selecionado está aberto para edição (formulário) em vez de leitura (ficha).
    /// Volta para leitura sozinho ao trocar de símbolo.
    /// </summary>
    public bool IsEditing
    {
        get => _isEditing;
        set
        {
            if (_isEditing == value)
            {
                return;
            }

            _isEditing = value;
            RaiseEditingChanged();
        }
    }

    /// <summary>Mostrar a ficha de leitura: há símbolo selecionado e ele não está em edição.</summary>
    public bool IsShowingDetails => _selectedSymbol != null && !_isEditing;

    /// <summary>Mostrar o formulário: há símbolo selecionado e ele está em edição.</summary>
    public bool IsShowingForm => _selectedSymbol != null && _isEditing;

    private void RaiseEditingChanged()
    {
        RaisePropertyChanged(nameof(IsEditing));
        RaisePropertyChanged(nameof(IsShowingDetails));
        RaisePropertyChanged(nameof(IsShowingForm));
    }

    public bool HasSelection => _selectedSymbol != null;

    public bool HasNoSelection => _selectedSymbol == null;

    /// <summary>Filtro da lista: casa com nome ou sinônimo, ignorando maiúsculas e acentos.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
            {
                return;
            }

            _searchText = value;
            RaisePropertyChanged();
            RebuildSymbolList();
        }
    }

    /// <summary>Símbolos que citam o selecionado, em ordem alfabética (rodapé da tela).</summary>
    public IReadOnlyList<SymbolViewModel> ReferencedBy
    {
        get => _referencedBy;
        private set
        {
            _referencedBy = value;
            RaisePropertyChanged();
            RaisePropertyChanged(nameof(IsReferencedByNobody));
        }
    }

    public bool IsReferencedByNobody => _referencedBy.Count == 0;

    /// <summary>Diagrama, lado esquerdo: quem cita o selecionado (inclui os de citação mútua).</summary>
    public IReadOnlyList<NeighborViewModel> CitedByNeighbors => _citedByNeighbors;

    /// <summary>Diagrama, lado direito: quem o selecionado cita (menos os de citação mútua).</summary>
    public IReadOnlyList<NeighborViewModel> CitesNeighbors => _citesNeighbors;

    /// <summary>Há um símbolo selecionado e ele não tem vizinho nenhum (símbolo isolado).</summary>
    public bool HasNoNeighbors => _selectedSymbol != null && _citedByNeighbors.Count == 0 && _citesNeighbors.Count == 0;

    public ICommand AddSymbolCommand { get; }

    public ICommand DeleteSymbolCommand { get; }

    public ICommand ValidateCommand { get; }

    public ICommand ExportHtmlCommand { get; }

    public ICommand GoBackCommand { get; }

    public ICommand GoForwardCommand { get; }

    /// <summary>Abre o símbolo selecionado para edição.</summary>
    public ICommand EditCommand { get; }

    /// <summary>Fecha a edição e volta para a ficha de leitura.</summary>
    public ICommand FinishEditingCommand { get; }

    /// <summary>Navega para o símbolo passado como parâmetro (links do rodapé).</summary>
    public ICommand NavigateCommand { get; }

    /// <summary>Seleciona o símbolo (usado pela Error List). É o mesmo que navegar até ele.</summary>
    public void SelectSymbol(Guid symbolId) => NavigateTo(symbolId);

    /// <summary>Seleciona o símbolo e registra a visita no histórico (Ctrl+clique, rodapé, Error List).</summary>
    public void NavigateTo(Guid symbolId)
    {
        SymbolViewModel? target = _allSymbols.FirstOrDefault(symbol => symbol.Model.Id == symbolId);
        if (target == null)
        {
            return;
        }

        // O destino está escondido pelo filtro? Limpa a busca para ele aparecer na lista.
        if (!Symbols.Contains(target))
        {
            SearchText = "";
        }

        SelectedSymbol = target;
    }

    public void RaiseModified()
    {
        Modified?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Um texto de noção/impacto mudou: marca como modificado e agenda a remarcação dos links.</summary>
    public void OnDescriptionEdited()
    {
        RaiseModified();

        _relinkTimer.Stop();
        _relinkTimer.Start();
    }

    /// <summary>Um link foi desfeito ou refeito à mão: remarca na hora.</summary>
    public void OnLinkToggled()
    {
        RaiseModified();
        RefreshLinks();
    }

    /// <summary>Um nome ou sinônimo mudou: os links de todo o léxico podem ter mudado.</summary>
    public void OnTermsChanged()
    {
        TermIndex = TermIndex.Build(Lexicon);
        RaiseModified();
        RefreshLinks();
        TermsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Chamado quando a caixa Nome é confirmada com outro valor.</summary>
    public void RenameSymbol(SymbolViewModel symbol, string? typedName)
    {
        string newName = (typedName ?? "").Trim();
        string oldName = symbol.Model.Name;

        if (newName == oldName)
        {
            return;
        }

        bool updateTexts = false;
        int citingTextCount = LexiconEditor.CountTextsCitingName(Lexicon, symbol.Model.Id);

        if (citingTextCount > 0)
        {
            RenameChoice choice = _dialogs.AskRename(oldName, newName, citingTextCount);

            if (choice == RenameChoice.Cancel)
            {
                // Devolve o nome antigo à caixa.
                symbol.NotifyNameChanged();
                return;
            }

            updateTexts = choice == RenameChoice.UpdateTexts;
        }

        LexiconEditor.RenameSymbol(Lexicon, symbol.Model.Id, newName, updateTexts);

        symbol.NotifyNameChanged();
        RebuildSymbolList();

        if (updateTexts && SelectedSymbol != null)
        {
            // O símbolo na tela pode ter tido textos trocados: as caixas precisam recarregar.
            foreach (DescriptionViewModel description in SelectedSymbol.AllDescriptions)
            {
                description.NotifyTextReplaced();
            }
        }

        if (updateTexts)
        {
            // O nome antigo também foi trocado nas listas de links desfeitos.
            RefreshUnlinkedLists();
        }

        OnTermsChanged();
    }

    /// <summary>Marca na lista os símbolos com problema na validação que acabou de rodar.</summary>
    public void ApplyValidation(IReadOnlyList<ValidationIssue> issues)
    {
        ILookup<Guid, ValidationIssue> issuesBySymbol = issues.ToLookup(issue => issue.SymbolId);

        foreach (SymbolViewModel symbol in _allSymbols)
        {
            List<ValidationIssue> symbolIssues = issuesBySymbol[symbol.Model.Id].ToList();

            // Símbolo que só tem informações ganha o ⓘ; com qualquer erro ou aviso, o ⚠.
            bool hasErrorOrWarning = symbolIssues.Any(issue => issue.Severity != ValidationSeverity.Info);

            symbol.HasIssues = symbolIssues.Count > 0;
            symbol.IssueMarker = hasErrorOrWarning ? SymbolViewModel.WARNING_MARKER : SymbolViewModel.INFO_MARKER;
            symbol.IssueSummary = string.Join(Environment.NewLine, symbolIssues.Select(issue => issue.Message));
        }
    }

    /// <summary>
    /// Descarta, no léxico inteiro, os links desfeitos cujo termo não é mais nome nem sinônimo
    /// de outro símbolo. Chamado antes de gravar, para o arquivo não carregar termo morto.
    /// </summary>
    public void PruneUnlinkedTerms()
    {
        bool removedAny = false;

        foreach (Symbol symbol in Lexicon.Symbols)
        {
            removedAny |= UnlinkedTerms.Prune(symbol, TermIndex);
        }

        if (removedAny)
        {
            RefreshUnlinkedLists();
        }
    }

    /// <summary>As listas de links desfeitos do modelo mudaram por fora da tela: refaz as da tela.</summary>
    private void RefreshUnlinkedLists()
    {
        foreach (SymbolViewModel symbol in _allSymbols)
        {
            symbol.RefreshUnlinked();
        }
    }

    /// <summary>Remarca os links das caixas do símbolo selecionado e refaz o "Referenciado por".</summary>
    private void RefreshLinks()
    {
        _relinkTimer.Stop();

        if (SelectedSymbol == null)
        {
            ReferencedBy = new List<SymbolViewModel>();
            SetNeighbors(new List<NeighborViewModel>(), new List<NeighborViewModel>());
            return;
        }

        foreach (DescriptionViewModel description in SelectedSymbol.AllDescriptions)
        {
            description.RefreshMatches(TermIndex);
        }

        ReferenceGraph graph = ReferenceGraph.Build(Lexicon);
        IReadOnlyCollection<Guid> citingIds = graph.GetReferencedBy(SelectedSymbol.Model.Id);

        ReferencedBy = InAlphabeticalOrder(_allSymbols.Where(symbol => citingIds.Contains(symbol.Model.Id))).ToList();

        SymbolNeighborhood neighborhood = SymbolNeighborhood.Build(graph, SelectedSymbol.Model.Id);
        SetNeighbors(ToNeighborViewModels(neighborhood.CitedBy), ToNeighborViewModels(neighborhood.Cites));
    }

    /// <summary>Troca os vizinhos do Core pelos da tela, em ordem alfabética.</summary>
    private List<NeighborViewModel> ToNeighborViewModels(IReadOnlyList<Neighbor> neighbors)
    {
        Dictionary<Guid, bool> isMutualById = neighbors.ToDictionary(neighbor => neighbor.SymbolId, neighbor => neighbor.IsMutual);

        return InAlphabeticalOrder(_allSymbols.Where(symbol => isMutualById.ContainsKey(symbol.Model.Id)))
            .Select(symbol => new NeighborViewModel(symbol, isMutualById[symbol.Model.Id]))
            .ToList();
    }

    private void SetNeighbors(List<NeighborViewModel> citedBy, List<NeighborViewModel> cites)
    {
        _citedByNeighbors = citedBy;
        _citesNeighbors = cites;

        RaisePropertyChanged(nameof(CitedByNeighbors));
        RaisePropertyChanged(nameof(CitesNeighbors));
        RaisePropertyChanged(nameof(HasNoNeighbors));
    }

    private void AddSymbol()
    {
        Symbol symbol = LexiconEditor.AddSymbol(Lexicon);
        var viewModel = new SymbolViewModel(symbol, this);
        _allSymbols.Add(viewModel);

        // Com filtro ativo o símbolo novo ficaria escondido.
        _searchText = "";
        RaisePropertyChanged(nameof(SearchText));
        RebuildSymbolList();

        SelectedSymbol = viewModel;
        OnTermsChanged();

        // Símbolo novo está vazio: já abre no formulário, com o foco no nome.
        IsEditing = true;
        FocusNameRequested?.Invoke(this, EventArgs.Empty);
    }

    private void DeleteSelectedSymbol()
    {
        SymbolViewModel? symbol = SelectedSymbol;
        if (symbol == null)
        {
            return;
        }

        int citingTextCount = ReferenceGraph.Build(Lexicon).CountDescriptionsCiting(symbol.Model.Id);
        if (!_dialogs.ConfirmDelete(symbol.DisplayName, citingTextCount))
        {
            return;
        }

        // Guarda o vizinho na lista antes de apagar, para a seleção não cair no vazio.
        int index = Symbols.IndexOf(symbol);
        SymbolViewModel? neighbor = Symbols.ElementAtOrDefault(index + 1) ?? Symbols.ElementAtOrDefault(index - 1);

        LexiconEditor.DeleteSymbol(Lexicon, symbol.Model.Id);
        _allSymbols.Remove(symbol);
        _history.Remove(symbol.Model.Id);

        RebuildSymbolList();
        SelectedSymbol = neighbor;

        OnTermsChanged();
    }

    private void GoBack() => NavigateThroughHistory(_history.GoBack());

    private void GoForward() => NavigateThroughHistory(_history.GoForward());

    private void NavigateThroughHistory(Guid? symbolId)
    {
        if (symbolId == null)
        {
            return;
        }

        _isNavigatingHistory = true;
        try
        {
            NavigateTo(symbolId.Value);
        }
        finally
        {
            _isNavigatingHistory = false;
        }
    }

    /// <summary>Refaz a lista da tela (filtro + ordem alfabética) sem perder o símbolo selecionado.</summary>
    private void RebuildSymbolList()
    {
        string filter = TextNormalizer.Normalize(SearchText.Trim());

        List<SymbolViewModel> wanted = InAlphabeticalOrder(_allSymbols.Where(symbol => MatchesFilter(symbol, filter))).ToList();

        _isRebuildingList = true;
        try
        {
            // A lista é ajustada no lugar (tira, move, insere) em vez de esvaziada e refeita.
            // Esvaziar destruiria os itens da tela no meio de um clique: renomear um símbolo e
            // clicar em outro confirmaria o nome mas perderia o clique.
            foreach (SymbolViewModel symbol in Symbols.Except(wanted).ToList())
            {
                Symbols.Remove(symbol);
            }

            for (int position = 0; position < wanted.Count; position++)
            {
                int currentPosition = Symbols.IndexOf(wanted[position]);

                if (currentPosition < 0)
                {
                    Symbols.Insert(position, wanted[position]);
                }
                else if (currentPosition != position)
                {
                    Symbols.Move(currentPosition, position);
                }
            }
        }
        finally
        {
            _isRebuildingList = false;
        }

        // Se o selecionado saiu e voltou (ou foi movido), este aviso faz o ListBox marcá-lo de novo.
        RaisePropertyChanged(nameof(SelectedSymbol));
    }

    private static bool MatchesFilter(SymbolViewModel symbol, string normalizedFilter)
    {
        if (normalizedFilter.Length == 0)
        {
            return true;
        }

        return TextNormalizer.Normalize(symbol.Model.Name).Contains(normalizedFilter)
            || symbol.Model.Synonyms.Any(synonym => TextNormalizer.Normalize(synonym).Contains(normalizedFilter));
    }

    private static IEnumerable<SymbolViewModel> InAlphabeticalOrder(IEnumerable<SymbolViewModel> symbols)
    {
        return symbols
            .OrderBy(symbol => TextNormalizer.Normalize(symbol.Model.Name), StringComparer.Ordinal)
            .ThenBy(symbol => symbol.Model.Id);
    }
}
