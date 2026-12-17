using System;
using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Text;

namespace Maxsys.VisualLEL.Linking;

/// <summary>
/// Todos os termos do léxico (nome e sinônimos de cada símbolo) organizados pela primeira
/// palavra, para o localizador achar rápido quem pode começar numa dada posição do texto.
/// </summary>
public sealed class TermIndex
{
    private static readonly IReadOnlyList<Term> NoTerms = new List<Term>();

    // Chave: primeira palavra normalizada. Valor: termos que começam com ela, do mais longo para o mais curto.
    private readonly Dictionary<string, List<Term>> _termsByFirstWord = new(StringComparer.Ordinal);

    // Chave: o termo inteiro normalizado. Valor: o símbolo que ficou com ele.
    private readonly Dictionary<string, Guid> _ownerByKey = new(StringComparer.Ordinal);

    private TermIndex()
    {
    }

    public static TermIndex Build(Lexicon lexicon)
    {
        var index = new TermIndex();

        // A ordem fixa garante que um termo repetido em dois símbolos caia sempre no mesmo.
        foreach (Symbol symbol in lexicon.GetSymbolsInOrder())
        {
            index.Add(symbol.Name, symbol.Id, isName: true);

            foreach (string synonym in symbol.Synonyms)
            {
                index.Add(synonym, symbol.Id, isName: false);
            }
        }

        foreach (List<Term> terms in index._termsByFirstWord.Values)
        {
            terms.Sort((left, right) => right.Words.Length.CompareTo(left.Words.Length));
        }

        return index;
    }

    /// <summary>
    /// As palavras normalizadas do termo, unidas por espaço. Dois termos com a mesma chave
    /// são "o mesmo termo" para o localizador. Termo sem nenhuma palavra devolve "".
    /// </summary>
    public static string GetTermKey(string term)
    {
        IEnumerable<string> words = WordTokenizer.Tokenize(term ?? "").Select(token => token.Normalized);
        return string.Join(" ", words);
    }

    /// <summary>
    /// O símbolo dono do termo com a chave <paramref name="termKey"/> (ver <see cref="GetTermKey"/>),
    /// ou <c>null</c> se nenhum símbolo tem esse nome ou sinônimo.
    /// </summary>
    public Guid? FindOwner(string termKey)
    {
        return _ownerByKey.TryGetValue(termKey, out Guid owner) ? owner : null;
    }

    internal IReadOnlyList<Term> GetCandidates(string firstWord)
    {
        return _termsByFirstWord.TryGetValue(firstWord, out List<Term>? terms) ? terms : NoTerms;
    }

    private void Add(string termText, Guid symbolId, bool isName)
    {
        string[] words = WordTokenizer.Tokenize(termText ?? "").Select(token => token.Normalized).ToArray();

        // Vazio ou só pontuação: não é termo. Sem isso, um nome em branco casaria com qualquer coisa.
        if (words.Length == 0)
        {
            return;
        }

        string key = string.Join(" ", words);
        bool isRepeated = _ownerByKey.ContainsKey(key);
        if (isRepeated)
        {
            return;
        }

        _ownerByKey[key] = symbolId;

        if (!_termsByFirstWord.TryGetValue(words[0], out List<Term>? terms))
        {
            terms = new List<Term>();
            _termsByFirstWord[words[0]] = terms;
        }

        terms.Add(new Term(words, key, symbolId, isName));
    }

    internal sealed class Term
    {
        public Term(string[] words, string key, Guid symbolId, bool isName)
        {
            Words = words;
            Key = key;
            SymbolId = symbolId;
            IsName = isName;
        }

        public string[] Words { get; }

        /// <summary>As palavras juntas, separadas por espaço: a identidade do termo.</summary>
        public string Key { get; }

        public Guid SymbolId { get; }

        public bool IsName { get; }
    }
}
