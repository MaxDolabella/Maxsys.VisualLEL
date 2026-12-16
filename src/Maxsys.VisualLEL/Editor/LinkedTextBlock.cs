using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Maxsys.VisualLEL.Linking;

namespace Maxsys.VisualLEL.Editor;

/// <summary>
/// Texto de uma noção ou impacto só para leitura: os trechos que citam outro símbolo viram
/// links de um clique. É o par de <see cref="LinkTextBox"/>, que é a versão para editar.
/// </summary>
public sealed class LinkedTextBlock : TextBlock
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source),
        typeof(DescriptionViewModel),
        typeof(LinkedTextBlock),
        new PropertyMetadata(null, (sender, e) => ((LinkedTextBlock)sender).OnSourceChanged(
            e.OldValue as DescriptionViewModel, e.NewValue as DescriptionViewModel)));

    public LinkedTextBlock()
    {
        TextWrapping = TextWrapping.Wrap;
    }

    /// <summary>A noção/impacto mostrada.</summary>
    public DescriptionViewModel? Source
    {
        get => (DescriptionViewModel?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    private void OnSourceChanged(DescriptionViewModel? oldSource, DescriptionViewModel? newSource)
    {
        if (oldSource != null)
        {
            oldSource.PropertyChanged -= OnSourcePropertyChanged;
        }

        if (newSource != null)
        {
            newSource.PropertyChanged += OnSourcePropertyChanged;
        }

        Rebuild();
    }

    private void OnSourcePropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        bool affectsContent = e.PropertyName == nameof(DescriptionViewModel.Matches)
            || e.PropertyName == nameof(DescriptionViewModel.Text);

        if (affectsContent)
        {
            Rebuild();
        }
    }

    /// <summary>Remonta o texto: pedaços comuns intercalados com os links.</summary>
    private void Rebuild()
    {
        Inlines.Clear();

        DescriptionViewModel? source = Source;
        if (source == null)
        {
            return;
        }

        string text = source.Text;
        int position = 0;

        // "Self" (o próprio símbolo) é texto comum e não precisa de tratamento.
        IEnumerable<TermMatch> matches = source.Matches
            .Where(match => match.Kind != MatchKind.Self)
            .OrderBy(match => match.Start);

        foreach (TermMatch match in matches)
        {
            // Logo depois de uma troca de texto os trechos podem estar defasados por um instante.
            bool isStale = match.Start < position || match.End > text.Length;
            if (isStale)
            {
                continue;
            }

            Inlines.Add(new Run(text.Substring(position, match.Start - position)));

            string matchedText = text.Substring(match.Start, match.Length);
            Inlines.Add(match.Kind == MatchKind.Link
                ? CreateLink(source, match, matchedText)
                : CreateUnlinkedRun(source, match, matchedText));

            position = match.End;
        }

        Inlines.Add(new Run(text.Substring(position)));
    }

    private static Inline CreateLink(DescriptionViewModel source, TermMatch match, string text)
    {
        var link = new Hyperlink(new Run(text))
        {
            ToolTip = "Abrir este símbolo",
            ContextMenu = CreateMenu("Desfazer link", () => source.Unlink(match)),
        };

        link.SetResourceReference(TextElement.ForegroundProperty, ThemeKeys.LinkBrush);
        link.Click += (_, __) => source.ActivateLink(match);
        return link;
    }

    /// <summary>Link desfeito à mão: parece texto comum, mas o botão direito oferece refazer.</summary>
    private static Inline CreateUnlinkedRun(DescriptionViewModel source, TermMatch match, string text)
    {
        return new Run(text) { ContextMenu = CreateMenu("Refazer link", () => source.Relink(match)) };
    }

    private static ContextMenu CreateMenu(string header, System.Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, __) => action();

        var menu = new ContextMenu();
        menu.Items.Add(item);
        return menu;
    }
}
