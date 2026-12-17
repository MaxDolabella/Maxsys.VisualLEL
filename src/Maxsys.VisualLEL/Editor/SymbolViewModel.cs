using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Editor;

/// <summary>Uma opção do combo "Tipo": o valor do enum e o texto em pt-BR.</summary>
public sealed class SymbolTypeOption
{
    public SymbolTypeOption(SymbolType value, string label)
    {
        Value = value;
        Label = label;
    }

    public SymbolType Value { get; }

    public string Label { get; }
}

/// <summary>Um símbolo na tela: item da lista à esquerda e conteúdo do formulário à direita.</summary>
public sealed class SymbolViewModel : ViewModelBase
{
    private const string UNNAMED = "(sem nome)";

    public static IReadOnlyList<SymbolTypeOption> TypeOptions { get; } = new[]
    {
        new SymbolTypeOption(SymbolType.Unclassified, "Não classificado"),
        new SymbolTypeOption(SymbolType.Subject, "Sujeito"),
        new SymbolTypeOption(SymbolType.Object, "Objeto"),
        new SymbolTypeOption(SymbolType.Verb, "Verbo"),
        new SymbolTypeOption(SymbolType.State, "Estado"),
    };

    /// <summary>Marcador da lista para símbolo com erro ou aviso.</summary>
    public const string WARNING_MARKER = "⚠";

    /// <summary>Marcador da lista para símbolo que só tem informação.</summary>
    public const string INFO_MARKER = "ⓘ";

    private string _newSynonymText = "";
    private string _issueMarker = WARNING_MARKER;
    private bool _hasIssues;
    private string _issueSummary = "";
    private bool _isUnlinkedExpanded;

    public SymbolViewModel(Symbol model, LexiconEditorViewModel editor)
    {
        Model = model;
        Editor = editor;

        Synonyms = new ObservableCollection<string>(model.Synonyms);
        Synonyms.CollectionChanged += (_, __) =>
        {
            RaisePropertyChanged(nameof(SynonymsText));
            RaisePropertyChanged(nameof(HasSynonyms));
        };
        Notions = new ObservableCollection<DescriptionViewModel>(model.Notions.Select(Wrap));
        Impacts = new ObservableCollection<DescriptionViewModel>(model.Impacts.Select(Wrap));
        Unlinked = new ObservableCollection<string>(UnlinkedTerms.InOrder(model));

        AddSynonymCommand = new RelayCommand(AddSynonym);
        RemoveSynonymCommand = new RelayCommand(parameter => RemoveSynonym(parameter as string));
        AddNotionCommand = new RelayCommand(() => AddDescription(Model.Notions, Notions));
        AddImpactCommand = new RelayCommand(() => AddDescription(Model.Impacts, Impacts));
        ToggleUnlinkedCommand = new RelayCommand(() => IsUnlinkedExpanded = !IsUnlinkedExpanded);
        RelinkCommand = new RelayCommand(parameter => Relink(parameter as string));
    }

    public Symbol Model { get; }

    public LexiconEditorViewModel Editor { get; }

    /// <summary>
    /// Nome na caixa do formulário. Gravar aqui passa pelo fluxo de renomear do editor (que
    /// pode perguntar se troca o nome nos textos e pode ser cancelado).
    /// </summary>
    public string Name
    {
        get => Model.Name;
        set => Editor.RenameSymbol(this, value);
    }

    /// <summary>Nome mostrado na lista.</summary>
    public string DisplayName => string.IsNullOrWhiteSpace(Model.Name) ? UNNAMED : Model.Name;

    public SymbolType Type
    {
        get => Model.Type;
        set
        {
            if (Model.Type == value)
            {
                return;
            }

            Model.Type = value;
            RaisePropertyChanged();
            RaisePropertyChanged(nameof(TypeLabel));
            RaisePropertyChanged(nameof(IsClassified));
            Editor.RaiseModified();
        }
    }

    /// <summary>O tipo por extenso ("Objeto"), para a ficha de leitura.</summary>
    public string TypeLabel => TypeOptions.First(option => option.Value == Model.Type).Label;

    /// <summary>O símbolo já tem tipo escolhido (a ficha de leitura só mostra o tipo nesse caso).</summary>
    public bool IsClassified => Model.Type != SymbolType.Unclassified;

    public ObservableCollection<string> Synonyms { get; }

    /// <summary>Os sinônimos numa linha só, para a ficha de leitura.</summary>
    public string SynonymsText => string.Join(", ", Synonyms);

    public bool HasSynonyms => Synonyms.Count > 0;

    public ObservableCollection<DescriptionViewModel> Notions { get; }

    public ObservableCollection<DescriptionViewModel> Impacts { get; }

    public IEnumerable<DescriptionViewModel> AllDescriptions => Notions.Concat(Impacts);

    /// <summary>
    /// Os links desfeitos à mão: termos que, nas noções e nos impactos deste símbolo, ficam
    /// como texto comum. Em ordem alfabética.
    /// </summary>
    public ObservableCollection<string> Unlinked { get; }

    /// <summary>Há algum link desfeito (a seção "Links desfeitos" só aparece nesse caso).</summary>
    public bool HasUnlinked => Unlinked.Count > 0;

    /// <summary>Título da seção, que também é o botão de abrir e fechar: "▸ LINKS DESFEITOS (2)".</summary>
    public string UnlinkedHeader => $"{(IsUnlinkedExpanded ? "▾" : "▸")} LINKS DESFEITOS ({Unlinked.Count})";

    /// <summary>A seção "Links desfeitos" está aberta. Começa fechada.</summary>
    public bool IsUnlinkedExpanded
    {
        get => _isUnlinkedExpanded;
        set
        {
            _isUnlinkedExpanded = value;
            RaisePropertyChanged();
            RaisePropertyChanged(nameof(UnlinkedHeader));
        }
    }

    /// <summary>Texto da caixa "novo sinônimo", ainda não adicionado.</summary>
    public string NewSynonymText
    {
        get => _newSynonymText;
        set
        {
            _newSynonymText = value;
            RaisePropertyChanged();
        }
    }

    /// <summary>O símbolo teve algum item na última validação (mostra o marcador na lista).</summary>
    public bool HasIssues
    {
        get => _hasIssues;
        set
        {
            _hasIssues = value;
            RaisePropertyChanged();
        }
    }

    /// <summary>O marcador ao lado do nome na lista: ⚠ para erro ou aviso, ⓘ quando só há informação.</summary>
    public string IssueMarker
    {
        get => _issueMarker;
        set
        {
            _issueMarker = value;
            RaisePropertyChanged();
        }
    }

    /// <summary>As mensagens da última validação, uma por linha (dica do marcador).</summary>
    public string IssueSummary
    {
        get => _issueSummary;
        set
        {
            _issueSummary = value;
            RaisePropertyChanged();
        }
    }

    public ICommand AddSynonymCommand { get; }

    public ICommand RemoveSynonymCommand { get; }

    public ICommand AddNotionCommand { get; }

    public ICommand AddImpactCommand { get; }

    public ICommand ToggleUnlinkedCommand { get; }

    /// <summary>O "×" de um termo da seção "Links desfeitos". O parâmetro é o termo.</summary>
    public ICommand RelinkCommand { get; }

    /// <summary>O editor trocou o nome no modelo: atualiza a caixa e a lista.</summary>
    public void NotifyNameChanged()
    {
        RaisePropertyChanged(nameof(Name));
        RaisePropertyChanged(nameof(DisplayName));
    }

    /// <summary>"Desfazer link": o termo passa a ser texto comum em todas as descrições deste símbolo (regra 7).</summary>
    public void Unlink(string term)
    {
        if (!UnlinkedTerms.Add(Model, term))
        {
            return;
        }

        RefreshUnlinked();
        Editor.OnLinkToggled();
    }

    /// <summary>"Refazer link": tira o termo da lista e ele volta a virar link.</summary>
    public void Relink(string? term)
    {
        if (term == null || !UnlinkedTerms.Remove(Model, term))
        {
            return;
        }

        RefreshUnlinked();
        Editor.OnLinkToggled();
    }

    /// <summary>A lista de links desfeitos do modelo mudou: refaz a da tela.</summary>
    public void RefreshUnlinked()
    {
        Unlinked.Clear();
        foreach (string term in UnlinkedTerms.InOrder(Model))
        {
            Unlinked.Add(term);
        }

        RaisePropertyChanged(nameof(HasUnlinked));
        RaisePropertyChanged(nameof(UnlinkedHeader));
    }

    public void RemoveDescription(DescriptionViewModel description)
    {
        if (Notions.Remove(description))
        {
            Model.Notions.Remove(description.Model);
        }
        else if (Impacts.Remove(description))
        {
            Model.Impacts.Remove(description.Model);
        }

        // Os links daquele texto sumiram: o "Referenciado por" de outros símbolos pode ter mudado.
        Editor.OnDescriptionEdited();
    }

    private DescriptionViewModel Wrap(Description description)
    {
        return new DescriptionViewModel(description, this);
    }

    private void AddDescription(List<Description> modelList, ObservableCollection<DescriptionViewModel> screenList)
    {
        var description = new Description();
        modelList.Add(description);

        screenList.Add(new DescriptionViewModel(description, this) { FocusWhenLoaded = true });
        Editor.RaiseModified();
    }

    private void AddSynonym()
    {
        string synonym = NewSynonymText.Trim();
        if (synonym.Length == 0)
        {
            return;
        }

        Model.Synonyms.Add(synonym);
        Synonyms.Add(synonym);
        NewSynonymText = "";

        Editor.OnTermsChanged();
    }

    private void RemoveSynonym(string? synonym)
    {
        if (synonym == null || !Synonyms.Remove(synonym))
        {
            return;
        }

        Model.Synonyms.Remove(synonym);
        Editor.OnTermsChanged();
    }
}
