using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using Maxsys.VisualLEL.Linking;

namespace Maxsys.VisualLEL.Editor;

/// <summary>
/// Caixa de texto de uma noção ou impacto. É um <see cref="TextBox"/> comum, com três
/// acréscimos: o sublinhado dos links (desenhado por <see cref="LinkUnderlineAdorner"/>),
/// o Ctrl+clique que navega para o símbolo citado e as opções "Desfazer link" e
/// "Refazer link" no menu de contexto.
/// </summary>
public sealed class LinkTextBox : TextBox
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source),
        typeof(DescriptionViewModel),
        typeof(LinkTextBox),
        new PropertyMetadata(null, (sender, e) => ((LinkTextBox)sender).OnSourceChanged(
            e.OldValue as DescriptionViewModel, e.NewValue as DescriptionViewModel)));

    private static readonly IReadOnlyList<TermMatch> NoMatches = new List<TermMatch>();

    private LinkUnderlineAdorner? _adorner;

    // Ligado enquanto a caixa recebe o texto do view model: essa "alteração" não é digitação.
    private bool _isLoadingText;

    public LinkTextBox()
    {
        AcceptsReturn = true;
        TextWrapping = TextWrapping.Wrap;

        // Um ContextMenu vazio garante que o evento ContextMenuOpening aconteça; o conteúdo é montado nele.
        ContextMenu = new ContextMenu();

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += (_, __) => RedrawUnderlines();
        AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, __) => RedrawUnderlines()));
    }

    /// <summary>A noção/impacto que esta caixa edita.</summary>
    public DescriptionViewModel? Source
    {
        get => (DescriptionViewModel?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>Os termos encontrados no texto, na última remarcação.</summary>
    internal IReadOnlyList<TermMatch> CurrentMatches => Source?.Matches ?? NoMatches;

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e);

        if (_isLoadingText || Source == null)
        {
            return;
        }

        IEnumerable<TextEdit> edits = e.Changes.Select(change =>
            new TextEdit(change.Offset, change.RemovedLength, change.AddedLength));

        Source.OnTextEdited(Text, edits);
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        bool isCtrlClick = Keyboard.Modifiers == ModifierKeys.Control;
        TermMatch? match = isCtrlClick ? FindMatchAt(e.GetPosition(this)) : null;

        if (match != null && match.Kind == MatchKind.Link)
        {
            // Handled: o clique não deve também mover o cursor de texto.
            e.Handled = true;
            Source?.ActivateLink(match);
            return;
        }

        base.OnPreviewMouseLeftButtonDown(e);
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);
        UpdateCursor(e.GetPosition(this));
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        UpdateCursor(Mouse.GetPosition(this));
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        UpdateCursor(Mouse.GetPosition(this));
    }

    protected override void OnContextMenuOpening(ContextMenuEventArgs e)
    {
        // CursorLeft negativo significa que o menu foi aberto pelo teclado: usa a posição do cursor de texto.
        bool openedByMouse = e.CursorLeft >= 0;
        TermMatch? match = openedByMouse
            ? FindMatchAt(new Point(e.CursorLeft, e.CursorTop))
            : FindMatchAtCharacter(CaretIndex);

        ContextMenu = BuildContextMenu(match);
        base.OnContextMenuOpening(e);
    }

    private ContextMenu BuildContextMenu(TermMatch? match)
    {
        var menu = new ContextMenu();
        menu.Items.Add(new MenuItem { Header = "Recortar", Command = ApplicationCommands.Cut, CommandTarget = this });
        menu.Items.Add(new MenuItem { Header = "Copiar", Command = ApplicationCommands.Copy, CommandTarget = this });
        menu.Items.Add(new MenuItem { Header = "Colar", Command = ApplicationCommands.Paste, CommandTarget = this });

        // As duas opções de link só existem aqui, e só quando o clique foi sobre um trecho desses.
        if (match != null && match.Kind == MatchKind.Link)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateLinkMenuItem("Desfazer link", () => Source?.Unlink(match)));
        }
        else if (match != null && match.Kind == MatchKind.Unlinked)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateLinkMenuItem("Refazer link", () => Source?.Relink(match)));
        }

        return menu;
    }

    private static MenuItem CreateLinkMenuItem(string header, System.Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, __) => action();
        return item;
    }

    /// <summary>O termo sob um ponto da caixa, ou <c>null</c> se o ponto não está sobre um termo.</summary>
    private TermMatch? FindMatchAt(Point point)
    {
        // snapToText false: clique no espaço em branco depois do texto não conta como "em cima da letra".
        int characterIndex = GetCharacterIndexFromPoint(point, snapToText: false);
        return characterIndex < 0 ? null : FindMatchAtCharacter(characterIndex);
    }

    private TermMatch? FindMatchAtCharacter(int characterIndex)
    {
        return CurrentMatches.FirstOrDefault(match => characterIndex >= match.Start && characterIndex < match.End);
    }

    /// <summary>Com Ctrl pressionado sobre um link, o cursor vira "mão".</summary>
    private void UpdateCursor(Point mousePosition)
    {
        bool isCtrlPressed = Keyboard.Modifiers == ModifierKeys.Control;
        TermMatch? match = isCtrlPressed ? FindMatchAt(mousePosition) : null;
        bool isOverLink = match != null && match.Kind == MatchKind.Link;

        // null devolve o cursor normal de texto.
        Cursor = isOverLink ? Cursors.Hand : null;
        ForceCursor = isOverLink;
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

        LoadTextFromSource();
        RedrawUnderlines();
    }

    private void OnSourcePropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DescriptionViewModel.Matches))
        {
            RedrawUnderlines();
        }
        else if (e.PropertyName == nameof(DescriptionViewModel.Text) && Source != null && Text != Source.Text)
        {
            // O texto mudou por fora da caixa (renomear símbolo trocando os textos).
            LoadTextFromSource();
        }
    }

    private void LoadTextFromSource()
    {
        _isLoadingText = true;
        try
        {
            Text = Source?.Text ?? "";
        }
        finally
        {
            _isLoadingText = false;
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AdornerLayer? layer = AdornerLayer.GetAdornerLayer(this);

        if (layer != null && _adorner == null)
        {
            _adorner = new LinkUnderlineAdorner(this);
            layer.Add(_adorner);
        }

        if (Source != null && Source.FocusWhenLoaded)
        {
            Source.FocusWhenLoaded = false;
            Focus();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_adorner != null)
        {
            AdornerLayer.GetAdornerLayer(this)?.Remove(_adorner);
            _adorner = null;
        }
    }

    private void RedrawUnderlines()
    {
        _adorner?.InvalidateVisual();
    }
}
