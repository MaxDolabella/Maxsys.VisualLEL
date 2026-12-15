using System.Collections.Generic;

namespace Maxsys.VisualLEL.Model;

/// <summary>
/// Uma noção ou um impacto de um símbolo: o texto e os trechos cujo link o usuário
/// desfez à mão (regra 7 do localizador).
/// </summary>
public sealed class Description
{
    public Description()
    {
    }

    public Description(string text)
    {
        Text = text;
    }

    public string Text { get; set; } = "";

    /// <summary>Trechos que casam com um símbolo mas não devem virar link.</summary>
    public List<TextSpan> Unlinked { get; } = new();
}
