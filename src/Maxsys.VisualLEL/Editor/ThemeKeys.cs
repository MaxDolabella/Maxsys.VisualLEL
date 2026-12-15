using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell;

namespace Maxsys.VisualLEL.Editor;

/// <summary>
/// Chaves dos recursos de tema do Visual Studio usados na tela. Ficam aqui, em C#, para o
/// compilador conferir que existem; o XAML as usa com <c>{DynamicResource {x:Static ...}}</c>
/// e por isso as cores acompanham a troca entre tema claro e escuro.
/// </summary>
public static class ThemeKeys
{
    // ----- Fundo e texto da tela -----

    public static object Window => VsBrushes.WindowKey;

    public static object WindowText => VsBrushes.WindowTextKey;

    /// <summary>Texto secundário: rótulos de seção, dicas, textos de "nada aqui".</summary>
    public static object GrayText => VsBrushes.GrayTextKey;

    /// <summary>Fundo do painel da esquerda (a lista), um tom diferente do fundo do formulário.</summary>
    public static object PanelBackground => EnvironmentColors.ToolWindowBackgroundBrushKey;

    /// <summary>Linhas que separam as áreas da tela.</summary>
    public static object Separator => EnvironmentColors.ToolWindowBorderBrushKey;

    // ----- Caixas de texto e cartões -----

    public static object InputBackground => CommonControlsColors.TextBoxBackgroundBrushKey;

    public static object InputBorder => CommonControlsColors.TextBoxBorderBrushKey;

    public static object InputText => CommonControlsColors.TextBoxTextBrushKey;

    /// <summary>Borda da caixa que está com o cursor.</summary>
    public static object FocusBorder => CommonControlsColors.TextBoxBorderFocusedBrushKey;

    // ----- Realces -----

    /// <summary>Fundo de botão ou item da lista com o mouse em cima.</summary>
    public static object HoverBackground => EnvironmentColors.CommandBarMouseOverBackgroundBeginBrushKey;

    /// <summary>Fundo e texto do símbolo selecionado na lista (as mesmas cores do Solution Explorer).</summary>
    public static object SelectionBackground => TreeViewColors.SelectedItemActiveBrushKey;

    public static object SelectionText => TreeViewColors.SelectedItemActiveTextBrushKey;

    /// <summary>Cor de link do tema: sublinhado dos símbolos citados e etiquetas de "Referenciado por".</summary>
    public static object LinkBrush => EnvironmentColors.ControlLinkTextBrushKey;

    // ----- Diagrama -----

    /// <summary>Cor de quem cita o símbolo selecionado (lado esquerdo do diagrama).</summary>
    public static object DiagramCitedBy => EnvironmentColors.VizSurfaceGreenMediumBrushKey;

    /// <summary>Cor de quem o símbolo selecionado cita (lado direito do diagrama).</summary>
    public static object DiagramCites => EnvironmentColors.VizSurfaceGoldMediumBrushKey;

    // ----- Estilos e fonte prontos do VS -----

    public static object ComboBoxStyle => VsResourceKeys.ComboBoxStyleKey;

    /// <summary>Barras de rolagem no visual do VS (as do WPF puro ficam claras no tema escuro).</summary>
    public static object ScrollViewerStyle => VsResourceKeys.ScrollViewerStyleKey;

    /// <summary>A fonte que o usuário configurou para o ambiente do VS.</summary>
    public static object EnvironmentFontFamily => VsFonts.EnvironmentFontFamilyKey;

    public static object EnvironmentFontSize => VsFonts.EnvironmentFontSizeKey;
}
