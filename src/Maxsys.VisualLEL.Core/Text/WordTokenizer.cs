using System.Collections.Generic;

namespace Maxsys.VisualLEL.Text;

/// <summary>
/// Quebra um texto em palavras (regra 1 do localizador). Uma palavra é uma sequência de
/// letras e dígitos; o hífen faz parte dela só quando está entre duas letras/dígitos
/// ("guarda-chuva" é uma palavra; "fogo - amigo" são duas). O resto separa.
/// </summary>
public static class WordTokenizer
{
    private const char HYPHEN = '-';

    public static IReadOnlyList<WordToken> Tokenize(string text)
    {
        var tokens = new List<WordToken>();
        int position = 0;

        while (position < text.Length)
        {
            if (!char.IsLetterOrDigit(text[position]))
            {
                position++;
                continue;
            }

            int start = position;
            position++;

            while (position < text.Length && ContinuesWord(text, position))
            {
                position++;
            }

            int length = position - start;
            string normalized = TextNormalizer.Normalize(text.Substring(start, length));
            tokens.Add(new WordToken(start, length, normalized));
        }

        return tokens;
    }

    /// <summary>Diz se o caractere em <paramref name="position"/> continua a palavra já iniciada.</summary>
    private static bool ContinuesWord(string text, int position)
    {
        char character = text[position];

        // O acento combinante pertence à letra anterior ("a" + til é uma letra só).
        if (char.IsLetterOrDigit(character) || TextNormalizer.IsCombiningMark(character))
        {
            return true;
        }

        // Antes do hífen já há uma letra (estamos dentro de uma palavra); falta conferir o depois.
        bool hasLetterAfter = position + 1 < text.Length && char.IsLetterOrDigit(text[position + 1]);
        return character == HYPHEN && hasLetterAfter;
    }
}
