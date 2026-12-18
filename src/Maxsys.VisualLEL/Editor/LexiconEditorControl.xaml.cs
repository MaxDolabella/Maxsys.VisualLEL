using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace Maxsys.VisualLEL.Editor;

/// <summary>
/// A tela do editor de léxico: lista de símbolos à esquerda, a ficha do símbolo no meio (para
/// ler ou, depois de "Editar", para alterar) e o diagrama à direita.
/// </summary>
public partial class LexiconEditorControl : UserControl
{
    private LexiconEditorViewModel? _viewModel;

    /// <summary>Largura da coluna do símbolo antes de o diagrama ser escondido.</summary>
    private GridLength _symbolColumnWidth;

    public LexiconEditorControl()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel != null)
        {
            _viewModel.FocusNameRequested -= OnFocusNameRequested;
        }

        _viewModel = e.NewValue as LexiconEditorViewModel;

        if (_viewModel != null)
        {
            _viewModel.FocusNameRequested += OnFocusNameRequested;
        }
    }

    /// <summary>Símbolo recém-criado: foco no Nome com o texto selecionado, pronto para digitar por cima.</summary>
    private void OnFocusNameRequested(object? sender, EventArgs e)
    {
        // Força a tela a se arrumar já: o formulário acabou de aparecer no lugar da ficha de
        // leitura, e antes disso a caixa ainda não aceitaria o foco.
        UpdateLayout();

        NameBox.Focus();
        NameBox.SelectAll();
    }

    /// <summary>
    /// Confirma o que está digitado mas ainda não foi gravado no símbolo: o nome na caixa Nome
    /// e o sinônimo na caixa de sinônimo (as duas só confirmam sozinhas ao perder o foco).
    /// Chamado antes de salvar e antes de navegar pelo teclado, para o texto pendente não se perder.
    /// </summary>
    public void CommitPendingEdits()
    {
        BindingExpression? binding = NameBox.GetBindingExpression(TextBox.TextProperty);
        binding?.UpdateSource();

        CommitPendingSynonym();
    }

    /// <summary>
    /// Sair da caixa de sinônimo com texto digitado adiciona o sinônimo, igual ao Enter.
    /// Sem isso o texto ficava parado na caixa com cara de cadastrado, e não era gravado.
    /// </summary>
    private void OnSynonymBoxLostFocus(object sender, RoutedEventArgs e)
    {
        CommitPendingSynonym();
    }

    /// <summary>
    /// Mostra ou esconde o diagrama. Com ele à vista, a coluna do símbolo tem largura fixa e o
    /// diagrama fica com o resto; escondido, a coluna do símbolo ocupa tudo. A largura que a
    /// pessoa tinha deixado é guardada para voltar igual.
    /// </summary>
    private void OnToggleDiagramClick(object sender, RoutedEventArgs e)
    {
        bool isShowing = DiagramPanel.Visibility == Visibility.Visible;
        var wholeSpace = new GridLength(1, GridUnitType.Star);

        if (isShowing)
        {
            _symbolColumnWidth = SymbolColumn.Width;
            SymbolColumn.Width = wholeSpace;
            DiagramColumn.Width = new GridLength(0);
            DiagramPanel.Visibility = Visibility.Collapsed;
            DiagramSplitter.Visibility = Visibility.Collapsed;
        }
        else
        {
            SymbolColumn.Width = _symbolColumnWidth;
            DiagramColumn.Width = wholeSpace;
            DiagramPanel.Visibility = Visibility.Visible;
            DiagramSplitter.Visibility = Visibility.Visible;
        }
    }

    /// <summary>Dois cliques na ficha de leitura abrem a edição, igual ao botão "Editar".</summary>
    private void OnDetailsMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            _viewModel?.EditCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>"Salvar": confirma o que ainda está pendente nas caixas, fica com as alterações e volta para a leitura.</summary>
    private void OnSaveEditingClick(object sender, RoutedEventArgs e)
    {
        CommitPendingEdits();
        _viewModel?.SaveEditingCommand.Execute(null);
    }

    /// <summary>
    /// "Cancelar": descarta as alterações do formulário. Antes, limpa o que está digitado e
    /// ainda não confirmado nas caixas Nome e sinônimo: as duas confirmam sozinhas ao perder
    /// o foco, e o formulário sumindo da tela conta como perder o foco.
    /// </summary>
    private void OnCancelEditingClick(object sender, RoutedEventArgs e)
    {
        BindingExpression? nameBinding = NameBox.GetBindingExpression(TextBox.TextProperty);
        nameBinding?.UpdateTarget();

        if (SynonymBox.DataContext is SymbolViewModel symbol)
        {
            symbol.NewSynonymText = "";
        }

        _viewModel?.CancelEditingCommand.Execute(null);
    }

    private void CommitPendingSynonym()
    {
        // O DataContext da caixa é o símbolo selecionado; caixa vazia não adiciona nada.
        var symbol = SynonymBox.DataContext as SymbolViewModel;
        symbol?.AddSynonymCommand.Execute(null);
    }

    /// <summary>Enter na caixa Nome confirma o nome (o normal seria só ao sair da caixa).</summary>
    private void OnNameBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        CommitPendingEdits();
        e.Handled = true;
    }

    /// <summary>
    /// Digitar na caixa Nome já marca o documento como modificado, mesmo antes de confirmar.
    /// Sem isso, digitar um nome e fechar a aba sem sair da caixa perderia a troca sem aviso.
    /// </summary>
    private void OnNameBoxTextChanged(object sender, TextChangedEventArgs e)
    {
        // Só conta a digitação do usuário; a troca de símbolo também muda o texto da caixa.
        if (NameBox.IsKeyboardFocusWithin)
        {
            _viewModel?.RaiseModified();
        }
    }

    /// <summary>
    /// Alt+← e Alt+→ trocam de símbolo sem tirar o foco da caixa Nome: confirma o nome antes,
    /// senão o texto pendente seria descartado na troca.
    /// </summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        // Com Alt pressionado, a tecla de verdade vem em SystemKey.
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        bool isHistoryShortcut = Keyboard.Modifiers == ModifierKeys.Alt && (key == Key.Left || key == Key.Right);

        if (isHistoryShortcut)
        {
            CommitPendingEdits();
        }

        base.OnPreviewKeyDown(e);
    }
}
