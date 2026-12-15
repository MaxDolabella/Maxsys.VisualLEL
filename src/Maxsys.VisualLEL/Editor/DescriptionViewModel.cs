using System;
using System.Collections.Generic;
using System.Windows.Input;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Editor;

/// <summary>Uma edição do texto: em <c>Offset</c> saíram <c>RemovedLength</c> caracteres e entraram <c>AddedLength</c>.</summary>
public readonly struct TextEdit
{
    public TextEdit(int offset, int removedLength, int addedLength)
    {
        Offset = offset;
        RemovedLength = removedLength;
        AddedLength = addedLength;
    }

    public int Offset { get; }

    public int RemovedLength { get; }

    public int AddedLength { get; }
}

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
    public void OnTextEdited(string newText, IEnumerable<TextEdit> edits)
    {
        foreach (TextEdit edit in edits)
        {
            UnlinkedSpans.ApplyEdit(Model.Unlinked, edit.Offset, edit.RemovedLength, edit.AddedLength);
        }

        Model.Text = newText;

        // As posições antigas não valem mais. Melhor o sublinhado sumir por um instante que ficar torto.
        Matches = NoMatches;

        _owner.Editor.OnDescriptionEdited();
    }

    /// <summary>Recalcula os links do texto e descarta registros de link desfeito que perderam o sentido.</summary>
    public void RefreshMatches(TermIndex index)
    {
        IReadOnlyList<TermMatch> matches = SymbolLocator.Locate(Model.Text, index, _owner.Model.Id, Model.Unlinked);
        UnlinkedSpans.Prune(Model.Unlinked, matches);
        Matches = matches;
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

    /// <summary>"Desfazer link" do menu de contexto: o trecho vira texto comum e fica registrado (regra 7).</summary>
    public void Unlink(TermMatch match)
    {
        if (!Model.Unlinked.Contains(match.Span))
        {
            Model.Unlinked.Add(match.Span);
        }

        _owner.Editor.OnLinkToggled();
    }

    /// <summary>"Refazer link" do menu de contexto: apaga o registro.</summary>
    public void Relink(TermMatch match)
    {
        Model.Unlinked.Remove(match.Span);
        _owner.Editor.OnLinkToggled();
    }
}
