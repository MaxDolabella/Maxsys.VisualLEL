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

    // Dispara uma vez, logo depois do clique na lista: ver o "set" de SelectedSymbol.
    private readonly DispatcherTimer _leaveEditingTimer;
    private Guid? _symbolIdWantedAfterLeaving;

    private SymbolViewModel? _selectedSymbol;
    private bool _isEditing;

    // Preenchido enquanto o formulário está aberto: as alterações são um rascunho até o "Salvar".
    private LexiconDraft? _draft;

    // O símbolo que estava aberto antes de "Novo símbolo": é para ele que o "Cancelar" volta.
    private Guid? _symbolIdBeforeNew;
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

        _leaveEditingTimer = new DispatcherTimer { Interval = TimeSpan.Zero };
        _leaveEditingTimer.Tick += (_, __) => LeaveEditingThenSelect();

        AddSymbolCommand = new RelayCommand(AddSymbol);
        DeleteSymbolCommand = new RelayCommand(DeleteSelectedSymbol, () => SelectedSymbol != null);
        ValidateCommand = new RelayCommand(() => ValidateRequested?.Invoke(this, EventArgs.Empty));
        ExportHtmlCommand = new RelayCommand(() => ExportHtmlRequested?.Invoke(this, EventArgs.Empty));
        GoBackCommand = new RelayCommand(GoBack, () => _history.CanGoBack);
        GoForwardCommand = new RelayCommand(GoForward, () => _history.CanGoForward);
        EditCommand = new RelayCommand(StartEditing, () => SelectedSymbol != null);
        SaveEditingCommand = new RelayCommand(SaveEditing);
        CancelEditingCommand = new RelayCommand(DiscardDraft);
        NavigateCommand = new RelayCommand(parameter => NavigateTo((parameter as SymbolViewModel)?.Model.Id ?? Guid.Empty));

        RebuildSymbolList();
        SelectedSymbol = Symbols.FirstOrDefault();
    }

    /// <summary>Qualquer alteração do léxico (liga o asterisco de "modificado" da aba).</summary>
    public event EventHandler? Modified;

    /// <summary>O formulário abriu: daqui até "Salvar" ou "Cancelar" as alterações são um rascunho.</summary>
    public event EventHandler? EditingStarted;

    /// <summary>O rascunho foi descartado: o léxico voltou a ser o de quando o formulário abriu.</summary>
    public event EventHandler? EditingDiscarded;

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

            if (_isEditing)
            {
                // Clicaram em outro símbolo da lista com o formulário aberto. Sair do formulário
                // pode abrir uma pergunta e refazer a lista inteira, e fazer isso aqui, no meio
                // do clique, confunde o ListBox. Fica para logo depois do clique.
                _symbolIdWantedAfterLeaving = value?.Model.Id;
                _leaveEditingTimer.Start();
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
    /// Abre com "Editar" ou "Novo símbolo"; fecha com "Salvar", "Cancelar" ou ao sair do formulário.
    /// </summary>
    public bool IsEditing
    {
        get => _isEditing;
        private set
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

    /// <summary>"Salvar" do formulário: fica com as alterações e volta para a ficha de leitura.</summary>
    public ICommand SaveEditingCommand { get; }

    /// <summary>"Cancelar" do formulário: descarta as alterações e volta para a ficha de leitura.</summary>
    public ICommand CancelEditingCommand { get; }

    /// <summary>Navega para o símbolo passado como parâmetro (links do rodapé).</summary>
    public ICommand NavigateCommand { get; }

    /// <summary>Seleciona o símbolo (usado pela Error List). É o mesmo que navegar até ele.</summary>
    public void SelectSymbol(Guid symbolId) => NavigateTo(symbolId);

    /// <summary>Seleciona o símbolo e registra a visita no histórico (Ctrl+clique, rodapé, Error List).</summary>
    public void NavigateTo(Guid symbolId)
    {
        if (!LeaveEditing())
        {
            return;
        }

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
        if (!LeaveEditing())
        {
            return;
        }

        // O símbolo nasce dentro de um rascunho: cancelar o formulário faz ele deixar de existir.
        _symbolIdBeforeNew = SelectedSymbol?.Model.Id;
        EditingStarted?.Invoke(this, EventArgs.Empty);
        _draft = LexiconDraft.ForNewSymbol(Lexicon, out Symbol symbol);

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

        // "Excluir" no formulário de um símbolo novo é o mesmo que cancelar: ele ainda nem existia.
        if (_draft != null && _draft.IsNewSymbol)
        {
            DiscardDraft();
            return;
        }

        int citingTextCount = ReferenceGraph.Build(Lexicon).CountDescriptionsCiting(symbol.Model.Id);
        if (!_dialogs.ConfirmDelete(symbol.DisplayName, citingTextCount))
        {
            return;
        }

        if (_draft != null)
        {
            // Vai apagar o símbolo: as alterações do formulário não interessam mais. Descartar
            // troca os objetos da tela, então o símbolo é buscado de novo.
            DiscardDraft();
            symbol = SelectedSymbol;
            if (symbol == null)
            {
                return;
            }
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

    private void GoBack()
    {
        if (LeaveEditing())
        {
            NavigateThroughHistory(_history.GoBack());
        }
    }

    private void GoForward()
    {
        if (LeaveEditing())
        {
            NavigateThroughHistory(_history.GoForward());
        }
    }

    /// <summary>"Editar": abre o formulário do símbolo selecionado, começando um rascunho.</summary>
    private void StartEditing()
    {
        if (SelectedSymbol == null || _isEditing)
        {
            return;
        }

        EditingStarted?.Invoke(this, EventArgs.Empty);
        _draft = LexiconDraft.ForExistingSymbol(Lexicon);
        _symbolIdBeforeNew = null;
        IsEditing = true;
    }

    /// <summary>"Salvar": as alterações do rascunho já estão no léxico; é só deixar de poder desfazê-las.</summary>
    private void SaveEditing()
    {
        _draft = null;
        IsEditing = false;
    }

    /// <summary>
    /// O arquivo foi gravado com o formulário aberto: o rascunho entrou na gravação. O
    /// formulário continua aberto e o "Cancelar" passa a voltar para este ponto.
    /// </summary>
    public void OnFileSaved()
    {
        if (_draft != null)
        {
            _draft = LexiconDraft.ForExistingSymbol(Lexicon);
            _symbolIdBeforeNew = null;
        }
    }

    /// <summary>
    /// Sai do formulário quando o usuário foi fazer outra coisa sem clicar em Salvar nem em
    /// Cancelar. Símbolo novo em que nada foi preenchido é descartado sem pergunta; sem
    /// alteração, só fecha; com alteração, pergunta. Devolve <c>false</c> se o usuário
    /// preferiu continuar no formulário.
    /// </summary>
    private bool LeaveEditing()
    {
        if (!_isEditing || _draft == null)
        {
            IsEditing = false;
            return true;
        }

        if (!_draft.HasChanges(Lexicon))
        {
            if (_draft.IsNewSymbol)
            {
                DiscardDraft();
            }
            else
            {
                SaveEditing();
            }

            return true;
        }

        LeaveEditingChoice choice = _dialogs.AskLeaveEditing(SelectedSymbol?.DisplayName ?? "");

        switch (choice)
        {
            case LeaveEditingChoice.Save:
                SaveEditing();
                return true;

            case LeaveEditingChoice.Discard:
                DiscardDraft();
                return true;

            default:
                return false;
        }
    }

    /// <summary>Continuação do clique na lista com o formulário aberto (ver <see cref="SelectedSymbol"/>).</summary>
    private void LeaveEditingThenSelect()
    {
        _leaveEditingTimer.Stop();
        Guid? wantedId = _symbolIdWantedAfterLeaving;

        if (LeaveEditing())
        {
            // Busca pelo Id: descartar o rascunho troca os objetos da lista.
            SymbolViewModel? wanted = _allSymbols.FirstOrDefault(symbol => symbol.Model.Id == wantedId);
            if (wanted != null)
            {
                SelectedSymbol = wanted;
            }
        }

        // O ListBox já tinha marcado o item clicado; este aviso faz ele marcar o símbolo que ficou.
        RaisePropertyChanged(nameof(SelectedSymbol));
    }

    /// <summary>
    /// "Cancelar": volta o léxico ao que era quando o formulário abriu e refaz a tela a partir dele.
    /// </summary>
    private void DiscardDraft()
    {
        if (_draft == null)
        {
            IsEditing = false;
            return;
        }

        Guid? selectedId = _selectedSymbol?.Model.Id;
        Dictionary<Guid, SymbolViewModel> oldSymbols = _allSymbols.ToDictionary(symbol => symbol.Model.Id);

        _draft.Discard(Lexicon);
        _draft = null;

        // Os símbolos do léxico são objetos novos: os da tela são refeitos em cima deles.
        _allSymbols.Clear();
        foreach (Symbol model in Lexicon.Symbols)
        {
            var symbol = new SymbolViewModel(model, this);

            // Os marcadores da última validação continuam na lista.
            if (oldSymbols.TryGetValue(model.Id, out SymbolViewModel? old))
            {
                symbol.HasIssues = old.HasIssues;
                symbol.IssueMarker = old.IssueMarker;
                symbol.IssueSummary = old.IssueSummary;
            }

            _allSymbols.Add(symbol);
        }

        // Um símbolo novo cancelado deixou de existir: sai também do histórico.
        foreach (Guid removedId in oldSymbols.Keys.Where(id => Lexicon.FindSymbol(id) == null))
        {
            _history.Remove(removedId);
        }

        TermIndex = TermIndex.Build(Lexicon);
        RebuildSymbolList();

        _selectedSymbol = _allSymbols.FirstOrDefault(symbol => symbol.Model.Id == selectedId)
            ?? _allSymbols.FirstOrDefault(symbol => symbol.Model.Id == _symbolIdBeforeNew)
            ?? Symbols.FirstOrDefault();
        _symbolIdBeforeNew = null;
        _isEditing = false;

        RaisePropertyChanged(nameof(SelectedSymbol));
        RaisePropertyChanged(nameof(HasSelection));
        RaisePropertyChanged(nameof(HasNoSelection));
        RaiseEditingChanged();
        RefreshLinks();

        EditingDiscarded?.Invoke(this, EventArgs.Empty);
        TermsChanged?.Invoke(this, EventArgs.Empty);
    }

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
