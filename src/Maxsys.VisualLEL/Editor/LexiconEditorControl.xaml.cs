using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace Maxsys.VisualLEL.Editor;

/// <summary>A tela do editor de léxico: lista de símbolos à esquerda, formulário à direita.</summary>
public partial class LexiconEditorControl : UserControl
{
    private LexiconEditorViewModel? _viewModel;

    /// <summary>Largura da coluna do diagrama antes de ser escondida.</summary>
    private GridLength _diagramWidth;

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
        // Força a tela a se arrumar já: se o formulário estava escondido (nenhum símbolo
        // selecionado), a caixa ainda não aceitaria o foco.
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
    /// Mostra ou esconde a coluna do diagrama. Ao esconder, guarda a largura que a pessoa
    /// tinha deixado, para devolver igual quando ela mostrar de novo.
    /// </summary>
    private void OnToggleDiagramClick(object sender, RoutedEventArgs e)
    {
        bool isShowing = DiagramPanel.Visibility == Visibility.Visible;

        if (isShowing)
        {
            _diagramWidth = DiagramColumn.Width;
            DiagramColumn.Width = new GridLength(0);
            DiagramPanel.Visibility = Visibility.Collapsed;
            DiagramSplitter.Visibility = Visibility.Collapsed;
        }
        else
        {
            DiagramColumn.Width = _diagramWidth;
            DiagramPanel.Visibility = Visibility.Visible;
            DiagramSplitter.Visibility = Visibility.Visible;
        }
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
