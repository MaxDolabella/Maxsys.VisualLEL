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

    private static readonly HashSet<string> NoUnlinkedKeys = new();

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
            HashSet<string> unlinkedKeys = UnlinkedTerms.GetKeys(symbol);

            foreach (Description description in symbol.AllDescriptions)
            {
                bool citesName = SymbolLocator
                    .Locate(description.Text, index, symbol.Id, unlinkedKeys)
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
    /// links desfeitos e as menções do símbolo a si mesmo), e o nome antigo nas listas de
    /// links desfeitos. Devolve quantos trechos de texto trocou.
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
            string oldName = renamed.Name;

            foreach (Symbol symbol in lexicon.Symbols)
            {
                foreach (Description description in symbol.AllDescriptions)
                {
                    replacedCount += ReplaceNameInDescription(description, symbol.Id, symbolId, newName, oldIndex);
                }

                // O link desfeito acompanha o nome: quem tinha desfeito "Fogo" passa a ter "Chama".
                if (UnlinkedTerms.Remove(symbol, oldName))
                {
                    UnlinkedTerms.Add(symbol, newName);
                }
            }
        }

        renamed.Name = newName;
        return replacedCount;
    }

    private static int ReplaceNameInDescription(
        Description description, Guid ownerId, Guid renamedId, string newName, TermIndex oldIndex)
    {
        // O nome é trocado em todo trecho que casa, seja link, link desfeito ou o símbolo citando
        // a si mesmo. Por isso a lista de links desfeitos não faz diferença aqui.
        List<TermMatch> nameMatches = SymbolLocator
            .Locate(description.Text, oldIndex, ownerId, NoUnlinkedKeys)
            .Where(match => match.SymbolId == renamedId && match.MatchedName)
            .ToList();

        // Da direita para a esquerda: trocar um trecho não desloca os que ainda faltam.
        for (int i = nameMatches.Count - 1; i >= 0; i--)
        {
            TermMatch match = nameMatches[i];

            description.Text = description.Text.Substring(0, match.Start) + newName + description.Text.Substring(match.End);
        }

        return nameMatches.Count;
    }
}
