using System;
using System.Collections.Generic;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Text;

namespace Maxsys.VisualLEL.Linking;

/// <summary>
/// Acha, num texto, os trechos que citam símbolos do léxico. É o coração do projeto:
/// as regras estão na seção "Localizador de símbolos" do documento de desenho.
/// </summary>
public static class SymbolLocator
{
    /// <summary>
    /// Devolve todos os termos casados, em ordem de posição e sem sobreposição.
    /// Quem quer só os links filtra <c>Kind == MatchKind.Link</c>.
    /// </summary>
    /// <param name="ownerSymbolId">Símbolo dono do texto (ele não linka para si mesmo).</param>
    /// <param name="unlinked">Trechos cujo link o usuário desfez à mão.</param>
    public static IReadOnlyList<TermMatch> Locate(
        string text, TermIndex index, Guid ownerSymbolId, IReadOnlyList<TextSpan> unlinked)
    {
        var matches = new List<TermMatch>();
        IReadOnlyList<WordToken> words = WordTokenizer.Tokenize(text ?? "");

        int position = 0;
        while (position < words.Count)
        {
            TermIndex.Term? term = FindLongestTermAt(words, position, index);

            if (term == null)
            {
                position++;
                continue;
            }

            WordToken firstWord = words[position];
            WordToken lastWord = words[position + term.Words.Length - 1];
            var span = new TextSpan(firstWord.Start, lastWord.End - firstWord.Start);

            MatchKind kind = DecideKind(term, span, ownerSymbolId, unlinked);
            matches.Add(new TermMatch(span.Start, span.Length, term.SymbolId, kind, term.IsName));

            // As palavras consumidas não participam de outro link (regra 3).
            position += term.Words.Length;
        }

        return matches;
    }

    /// <summary>O termo mais longo que casa a partir da palavra <paramref name="position"/>.</summary>
    private static TermIndex.Term? FindLongestTermAt(IReadOnlyList<WordToken> words, int position, TermIndex index)
    {
        // Os candidatos já vêm ordenados do mais longo para o mais curto.
        foreach (TermIndex.Term candidate in index.GetCandidates(words[position].Normalized))
        {
            if (MatchesAt(candidate, words, position))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool MatchesAt(TermIndex.Term term, IReadOnlyList<WordToken> words, int position)
    {
        if (position + term.Words.Length > words.Count)
        {
            return false;
        }

        for (int offset = 0; offset < term.Words.Length; offset++)
        {
            if (!string.Equals(term.Words[offset], words[position + offset].Normalized, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static MatchKind DecideKind(
        TermIndex.Term term, TextSpan span, Guid ownerSymbolId, IReadOnlyList<TextSpan> unlinked)
    {
        if (term.SymbolId == ownerSymbolId)
        {
            return MatchKind.Self;
        }

        // Só vale o registro que coincide exatamente com o termo casado (regra 7).
        foreach (TextSpan unlinkedSpan in unlinked)
        {
            if (unlinkedSpan == span)
            {
                return MatchKind.Unlinked;
            }
        }

        return MatchKind.Link;
    }
}
