using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.PlatformUI;

namespace Maxsys.VisualLEL.Dialogs;

/// <summary>
/// Pergunta o nome do léxico novo. É montado em código (sem XAML) por ser pequeno:
/// um rótulo, uma caixa de texto e os botões OK e Cancelar.
/// </summary>
/// <remarks><c>DialogWindow</c> é a janela de diálogo do próprio VS: já vem com o tema certo.</remarks>
public sealed class NameDialog : DialogWindow
{
    private const string DEFAULT_NAME = "Dominio";

    private readonly TextBox _nameBox;
    private readonly Button _okButton;

    public NameDialog()
    {
        Title = "Adicionar léxico";
        Width = 380;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;

        _nameBox = new TextBox { Text = DEFAULT_NAME, Margin = new Thickness(0, 4, 0, 12) };
        _nameBox.TextChanged += (_, __) => UpdateOkButton();

        _okButton = new Button { Content = "OK", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
        _okButton.Click += (_, __) => DialogResult = true;

        var cancelButton = new Button { Content = "Cancelar", IsCancel = true, MinWidth = 80 };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(_okButton);
        buttons.Children.Add(cancelButton);

        var layout = new StackPanel { Margin = new Thickness(12) };
        layout.Children.Add(new TextBlock { Text = "Nome do léxico:" });
        layout.Children.Add(_nameBox);
        layout.Children.Add(buttons);

        Content = layout;

        Loaded += (_, __) =>
        {
            _nameBox.Focus();
            _nameBox.SelectAll();
        };
    }

    /// <summary>O nome digitado, sem espaços nas pontas.</summary>
    public string LexiconName => _nameBox.Text.Trim();

    /// <summary>OK só fica disponível com um nome que serve para nome de arquivo.</summary>
    private void UpdateOkButton()
    {
        string name = LexiconName;
        bool hasInvalidCharacter = name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0;

        _okButton.IsEnabled = name.Length > 0 && !hasInvalidCharacter;
    }
}
