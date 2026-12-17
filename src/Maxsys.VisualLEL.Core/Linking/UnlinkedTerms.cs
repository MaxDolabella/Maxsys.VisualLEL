using System;
using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Linking;

/// <summary>
/// Cuida da lista de "links desfeitos à mão" de um símbolo (regra 7): os termos que, nas
/// descrições daquele símbolo, ficam como texto comum em vez de virar link.
/// A comparação é sempre pela chave do termo (sem maiúsculas e sem acentos).
/// </summary>
public static class UnlinkedTerms
{
    /// <summary>As chaves dos termos desfeitos do símbolo, no formato que o localizador recebe.</summary>
    public static HashSet<string> GetKeys(Symbol symbol)
    {
        IEnumerable<string> keys = symbol.Unlinked
            .Select(TermIndex.GetTermKey)
            .Where(key => key.Length > 0);

        return new HashSet<string>(keys, StringComparer.Ordinal);
    }

    /// <summary>Os termos desfeitos em ordem alfabética: a ordem do arquivo e da tela.</summary>
    public static List<string> InOrder(Symbol symbol)
    {
        return symbol.Unlinked
            .OrderBy(TermIndex.GetTermKey, StringComparer.Ordinal)
            .ThenBy(term => term, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Registra o termo como desfeito. Devolve <c>false</c> se não havia o que registrar
    /// (texto sem nenhuma palavra, ou termo que já estava na lista).
    /// </summary>
    public static bool Add(Symbol symbol, string term)
    {
        string key = TermIndex.GetTermKey(term);
        if (key.Length == 0 || GetKeys(symbol).Contains(key))
        {
            return false;
        }

        symbol.Unlinked.Add(term.Trim());
        return true;
    }

    /// <summary>Tira o termo da lista (o link volta). Devolve <c>true</c> se tirou algum.</summary>
    public static bool Remove(Symbol symbol, string term)
    {
        string key = TermIndex.GetTermKey(term);
        int removedCount = symbol.Unlinked.RemoveAll(existing => TermIndex.GetTermKey(existing) == key);

        return removedCount > 0;
    }

    /// <summary>
    /// Remove os termos que deixaram de ser nome ou sinônimo de outro símbolo (o símbolo foi
    /// apagado, renomeado...): sem símbolo do outro lado não há link para manter desfeito.
    /// Devolve <c>true</c> se removeu algum.
    /// </summary>
    public static bool Prune(Symbol symbol, TermIndex index)
    {
        int removedCount = symbol.Unlinked.RemoveAll(term =>
        {
            Guid? termOwner = index.FindOwner(TermIndex.GetTermKey(term));
            return termOwner == null || termOwner == symbol.Id;
        });

        return removedCount > 0;
    }
}
