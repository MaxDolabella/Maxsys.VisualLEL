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
    public static object Window => VsBrushes.WindowKey;

    public static object WindowText => VsBrushes.WindowTextKey;

    public static object GrayText => VsBrushes.GrayTextKey;

    public static object TextBoxStyle => VsResourceKeys.TextBoxStyleKey;

    public static object ButtonStyle => VsResourceKeys.ButtonStyleKey;

    public static object ComboBoxStyle => VsResourceKeys.ComboBoxStyleKey;

    /// <summary>Cor de link do tema: é a cor do sublinhado dos símbolos citados.</summary>
    public static object LinkBrush => EnvironmentColors.ControlLinkTextBrushKey;
}
