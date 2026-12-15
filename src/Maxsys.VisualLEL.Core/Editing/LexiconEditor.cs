using System;
using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Text;

namespace Maxsys.VisualLEL.Editing;

/// <summary>Operações que mexem no léxico inteiro: criar, apagar e renomear símbolo.</summary>
public static class LexiconEditor
{
    public const string NEW_SYMBOL_NAME = "Novo símbolo";

    /// <summary>Cria um símbolo com um nome ainda livre: "Novo símbolo", "Novo símbolo 2"...</summary>
    public static Symbol AddSymbol(Lexicon lexicon)
    {
        var usedNames = new HashSet<string>(
            lexicon.Symbols.Select(existing => TextNormalizer.Normalize(existing.Name)), StringComparer.Ordinal);

        string name = NEW_SYMBOL_NAME;
        int number = 1;
        while (usedNames.Contains(TextNormalizer.Normalize(name)))
        {
            number++;
            name = $"{NEW_SYMBOL_NAME} {number}";
        }

        var symbol = new Symbol { Name = name };
        lexicon.Symbols.Add(symbol);
        return symbol;
    }

    public static void DeleteSymbol(Lexicon lexicon, Guid symbolId)
    {
        lexicon.Symbols.RemoveAll(symbol => symbol.Id == symbolId);
    }

    /// <summary>
    /// Quantas noções/impactos de outros símbolos têm link para o <b>nome</b> atual do
    /// símbolo (citações por sinônimo não contam: renomear não mexe nelas).
    /// </summary>
    public static int CountTextsCitingName(Lexicon lexicon, Guid symbolId)
    {
        TermIndex index = TermIndex.Build(lexicon);
        int count = 0;

        foreach (Symbol symbol in lexicon.Symbols)
        {
            foreach (Description description in symbol.AllDescriptions)
            {
                bool citesName = SymbolLocator
                    .Locate(description.Text, index, symbol.Id, description.Unlinked)
                    .Any(match => match.Kind == MatchKind.Link && match.SymbolId == symbolId && match.MatchedName);

                if (citesName)
                {
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>
    /// Troca o nome do símbolo. Com <paramref name="updateTexts"/>, substitui também, nas
    /// descrições de todo o léxico, cada trecho que casava com o nome antigo (inclusive os
    /// links desfeitos e as menções do símbolo a si mesmo). Devolve quantos trechos trocou.
    /// </summary>
    public static int RenameSymbol(Lexicon lexicon, Guid symbolId, string newName, bool updateTexts)
    {
        Symbol? renamed = lexicon.FindSymbol(symbolId);
        if (renamed == null)
        {
            return 0;
        }

        int replacedCount = 0;

        if (updateTexts)
        {
            // O índice precisa ser o de ANTES da troca: é com o nome antigo que os textos casam.
            TermIndex oldIndex = TermIndex.Build(lexicon);

            foreach (Symbol symbol in lexicon.Symbols)
            {
                foreach (Description description in symbol.AllDescriptions)
                {
                    replacedCount += ReplaceNameInDescription(description, symbol.Id, symbolId, newName, oldIndex);
                }
            }
        }

        renamed.Name = newName;
        return replacedCount;
    }

    private static int ReplaceNameInDescription(
        Description description, Guid ownerId, Guid renamedId, string newName, TermIndex oldIndex)
    {
        List<TermMatch> nameMatches = SymbolLocator
            .Locate(description.Text, oldIndex, ownerId, description.Unlinked)
            .Where(match => match.SymbolId == renamedId && match.MatchedName)
            .ToList();

        // Da direita para a esquerda: trocar um trecho não desloca os que ainda faltam.
        for (int i = nameMatches.Count - 1; i >= 0; i--)
        {
            TermMatch match = nameMatches[i];

            description.Text = description.Text.Substring(0, match.Start) + newName + description.Text.Substring(match.End);
            MoveUnlinkedSpansAfterReplace(description.Unlinked, match, newName);
        }

        return nameMatches.Count;
    }

    /// <summary>
    /// Acompanha a troca nos registros de link desfeito: o que era o trecho trocado passa a
    /// apontar para o nome novo; os que vêm depois são deslocados.
    /// </summary>
    private static void MoveUnlinkedSpansAfterReplace(List<TextSpan> spans, TermMatch replaced, string newName)
    {
        int shift = newName.Length - replaced.Length;

        // Para o localizador, o termo vai da primeira à última PALAVRA: em "(Fogo: chama)" os
        // parênteses ficam de fora. O registro precisa apontar exatamente esse miolo.
        IReadOnlyList<WordToken> newNameWords = WordTokenizer.Tokenize(newName);

        for (int i = spans.Count - 1; i >= 0; i--)
        {
            TextSpan span = spans[i];

            if (span == replaced.Span && newNameWords.Count == 0)
            {
                // Nome novo sem nenhuma palavra não é termo: não há o que manter desfeito.
                spans.RemoveAt(i);
            }
            else if (span == replaced.Span)
            {
                WordToken firstWord = newNameWords[0];
                WordToken lastWord = newNameWords[newNameWords.Count - 1];

                spans[i] = new TextSpan(replaced.Start + firstWord.Start, lastWord.End - firstWord.Start);
            }
            else if (span.Start >= replaced.End)
            {
                spans[i] = new TextSpan(span.Start + shift, span.Length);
            }
        }
    }
}
