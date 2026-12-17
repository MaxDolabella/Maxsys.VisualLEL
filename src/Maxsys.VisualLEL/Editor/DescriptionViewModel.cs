using System;
using System.Collections.Generic;
using System.Windows.Input;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Editor;

/// <summary>Uma noção ou um impacto na tela: o texto e os trechos que citam símbolos.</summary>
public sealed class DescriptionViewModel : ViewModelBase
{
    private static readonly IReadOnlyList<TermMatch> NoMatches = new List<TermMatch>();

    private readonly SymbolViewModel _owner;
    private IReadOnlyList<TermMatch> _matches = NoMatches;

    public DescriptionViewModel(Description model, SymbolViewModel owner)
    {
        Model = model;
        _owner = owner;
        RemoveCommand = new RelayCommand(() => _owner.RemoveDescription(this));
    }

    public Description Model { get; }

    public string Text => Model.Text;

    /// <summary>Termos do léxico encontrados no texto (links, links desfeitos e o próprio símbolo).</summary>
    public IReadOnlyList<TermMatch> Matches
    {
        get => _matches;
        private set
        {
            _matches = value;
            RaisePropertyChanged();
        }
    }

    /// <summary>A caixa de texto deste item deve pegar o foco assim que aparecer (item recém-criado).</summary>
    public bool FocusWhenLoaded { get; set; }

    public ICommand RemoveCommand { get; }

    /// <summary>Chamado pela caixa de texto a cada alteração feita pelo usuário.</summary>
    public void OnTextEdited(string newText)
    {
        Model.Text = newText;

        // As posições antigas não valem mais. Melhor o sublinhado sumir por um instante que ficar torto.
        Matches = NoMatches;

        _owner.Editor.OnDescriptionEdited();
    }

    /// <summary>Recalcula os links do texto.</summary>
    public void RefreshMatches(TermIndex index)
    {
        Matches = SymbolLocator.Locate(Model.Text, index, _owner.Model.Id, UnlinkedTerms.GetKeys(_owner.Model));
    }

    /// <summary>O texto foi alterado por fora da caixa (renomear símbolo): a caixa precisa recarregar.</summary>
    public void NotifyTextReplaced()
    {
        RaisePropertyChanged(nameof(Text));
    }

    /// <summary>Ctrl+clique num link.</summary>
    public void ActivateLink(TermMatch match)
    {
        _owner.Editor.NavigateTo(match.SymbolId);
    }

    /// <summary>
    /// "Desfazer link" do menu de contexto: o termo clicado vira texto comum em todas as
    /// descrições do símbolo (regra 7).
    /// </summary>
    public void Unlink(TermMatch match)
    {
        string? term = GetMatchedText(match);
        if (term != null)
        {
            _owner.Unlink(term);
        }
    }

    /// <summary>"Refazer link" do menu de contexto: o termo clicado volta a virar link.</summary>
    public void Relink(TermMatch match)
    {
        _owner.Relink(GetMatchedText(match));
    }

    /// <summary>
    /// O trecho do texto que casou com o termo, ou <c>null</c> se o trecho não cabe mais no
    /// texto (logo depois de uma edição os termos podem estar defasados por um instante).
    /// </summary>
    private string? GetMatchedText(TermMatch match)
    {
        bool isStale = match.End > Model.Text.Length;
        return isStale ? null : Model.Text.Substring(match.Start, match.Length);
    }
}
