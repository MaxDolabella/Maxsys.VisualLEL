using System.Globalization;
using System.Text;

namespace Maxsys.VisualLEL.Text;

/// <summary>Deixa um texto comparável ignorando maiúsculas e acentos.</summary>
public static class TextNormalizer
{
    /// <summary>"Ação" e "ACAO" viram a mesma coisa: "ACAO".</summary>
    public static string Normalize(string word)
    {
        // FormD separa a letra do acento ("ã" vira "a" + til); aí basta descartar o acento.
        string decomposed = word.Normalize(NormalizationForm.FormD);

        var builder = new StringBuilder(decomposed.Length);
        foreach (char character in decomposed)
        {
            if (!IsCombiningMark(character))
            {
                builder.Append(character);
            }
        }

        return builder.ToString().ToUpperInvariant();
    }

    /// <summary>Acento "solto" que se junta à letra anterior (til, cedilha, agudo...).</summary>
    internal static bool IsCombiningMark(char character)
    {
        UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(character);

        return category == UnicodeCategory.NonSpacingMark
            || category == UnicodeCategory.SpacingCombiningMark
            || category == UnicodeCategory.EnclosingMark;
    }
}
