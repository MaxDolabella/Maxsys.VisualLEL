using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Maxsys.VisualLEL.Text;

namespace Maxsys.VisualLEL.Naming;

/// <summary>
/// Transforma um termo do léxico ("Parede de fogo") num identificador de C#
/// (<c>ParedeDeFogo</c>, <c>paredeDeFogo</c>, <c>PAREDE_DE_FOGO</c>…).
/// </summary>
public static class IdentifierNaming
{
    // Palavras reservadas do C#: não podem ser usadas como nome sem o "@" na frente.
    // Só importam para o camelCase, a única convenção que produz uma palavra toda minúscula.
    private static readonly HashSet<string> ReservedWords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
        "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true",
        "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual",
        "void", "volatile", "while",
    };

    /// <summary>
    /// O termo escrito na convenção pedida, ou <c>null</c> se o termo não tem nenhuma letra
    /// nem dígito (não dá para fazer um identificador de "???").
    /// </summary>
    public static string? ToIdentifier(string term, NamingConvention convention)
    {
        List<string> words = SplitWords(term);
        if (words.Count == 0)
        {
            return null;
        }

        switch (convention)
        {
            case NamingConvention.PascalCase:
                return ProtectLeadingDigit(JoinPascal(words));

            case NamingConvention.InterfacePascalCase:
                return "I" + JoinPascal(words);

            case NamingConvention.CamelCase:
                return ProtectReservedWord(ProtectLeadingDigit(JoinCamel(words)));

            case NamingConvention.UnderscoreCamelCase:
                return "_" + JoinCamel(words);

            case NamingConvention.UpperSnakeCase:
                return ProtectLeadingDigit(string.Join("_", words.Select(word => word.ToUpperInvariant())));

            default:
                throw new ArgumentOutOfRangeException(nameof(convention), convention, null);
        }
    }

    /// <summary>
    /// Tira os acentos e separa o termo em palavras. Tudo que não é letra nem dígito
    /// (espaço, hífen, pontuação) separa palavras e é descartado.
    /// </summary>
    private static List<string> SplitWords(string term)
    {
        // FormD separa a letra do acento ("ã" vira "a" + til); o acento é descartado no laço.
        string decomposed = term.Normalize(NormalizationForm.FormD);

        var words = new List<string>();
        var currentWord = new StringBuilder();

        foreach (char character in decomposed)
        {
            if (TextNormalizer.IsCombiningMark(character))
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                currentWord.Append(character);
                continue;
            }

            FinishWord(words, currentWord);
        }

        FinishWord(words, currentWord);
        return words;
    }

    private static void FinishWord(List<string> words, StringBuilder currentWord)
    {
        if (currentWord.Length > 0)
        {
            words.Add(currentWord.ToString());
            currentWord.Clear();
        }
    }

    private static string JoinPascal(List<string> words)
    {
        return string.Concat(words.Select(CapitalizeFirstLetter));
    }

    private static string JoinCamel(List<string> words)
    {
        string firstWord = char.ToLowerInvariant(words[0][0]) + words[0].Substring(1);
        return firstWord + string.Concat(words.Skip(1).Select(CapitalizeFirstLetter));
    }

    /// <summary>Só a primeira letra muda; o resto fica como foi escrito ("NFe" continua "NFe").</summary>
    private static string CapitalizeFirstLetter(string word)
    {
        return char.ToUpperInvariant(word[0]) + word.Substring(1);
    }

    /// <summary>Identificador não pode começar por dígito: "3 vias" vira <c>_3Vias</c>.</summary>
    private static string ProtectLeadingDigit(string identifier)
    {
        return char.IsDigit(identifier[0]) ? "_" + identifier : identifier;
    }

    /// <summary>"Base" em camelCase daria <c>base</c>, palavra reservada: sai <c>@base</c>.</summary>
    private static string ProtectReservedWord(string identifier)
    {
        return ReservedWords.Contains(identifier) ? "@" + identifier : identifier;
    }
}
