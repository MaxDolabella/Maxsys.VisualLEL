using System;
using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Naming;

namespace Maxsys.VisualLEL.Completion;

/// <summary>
/// Os termos de um conjunto de léxicos, prontos para virar sugestão de nome no código.
/// </summary>
public sealed class CompletionCatalog
{
    /// <summary>Catálogo sem nenhum termo (pasta sem <c>.lel</c>).</summary>
    public static readonly CompletionCatalog Empty = new(Array.Empty<Lexicon>());

    private readonly List<Term> _terms = new();

    public CompletionCatalog(IEnumerable<Lexicon> lexicons)
    {
        foreach (Lexicon lexicon in lexicons)
        {
            foreach (Symbol symbol in lexicon.GetSymbolsInOrder())
            {
                _terms.Add(new Term(symbol.Name, symbol, lexicon, isSynonym: false));

                foreach (string synonym in symbol.Synonyms)
                {
                    _terms.Add(new Term(synonym, symbol, lexicon, isSynonym: true));
                }
            }
        }
    }

    /// <summary>
    /// As sugestões para as convenções pedidas. Termos que dão o mesmo identificador viram
    /// um item só (fica o primeiro: o nome do símbolo vem antes dos sinônimos).
    /// </summary>
    public IReadOnlyList<CompletionEntry> GetEntries(IEnumerable<NamingConvention> conventions)
    {
        var entries = new List<CompletionEntry>();
        var usedIdentifiers = new HashSet<string>(StringComparer.Ordinal);

        foreach (NamingConvention convention in conventions)
        {
            foreach (Term term in _terms)
            {
                string? identifier = IdentifierNaming.ToIdentifier(term.Text, convention);

                if (identifier != null && usedIdentifiers.Add(identifier))
                {
                    entries.Add(new CompletionEntry(identifier, term.Lexicon.Name, Describe(term)));
                }
            }
        }

        return entries;
    }

    private static string Describe(Term term)
    {
        var lines = new List<string>();

        string typeLabel = TypeLabel(term.Symbol.Type);
        string title = typeLabel.Length == 0 ? term.Symbol.Name : $"{term.Symbol.Name} ({typeLabel})";

        lines.Add(term.IsSynonym ? $"{term.Text}: sinônimo de {title}" : title);

        string? firstNotion = term.Symbol.Notions
            .Select(notion => notion.Text.Trim())
            .FirstOrDefault(text => text.Length > 0);

        if (firstNotion != null)
        {
            lines.Add(firstNotion);
        }

        if (term.Lexicon.Name.Length > 0)
        {
            lines.Add($"Léxico: {term.Lexicon.Name}");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string TypeLabel(SymbolType type)
    {
        switch (type)
        {
            case SymbolType.Subject:
                return "sujeito";
            case SymbolType.Object:
                return "objeto";
            case SymbolType.Verb:
                return "verbo";
            case SymbolType.State:
                return "estado";
            default:
                return "";
        }
    }

    /// <summary>Um nome ou sinônimo, com o símbolo e o léxico de onde veio.</summary>
    private sealed class Term
    {
        public Term(string text, Symbol symbol, Lexicon lexicon, bool isSynonym)
        {
            Text = text;
            Symbol = symbol;
            Lexicon = lexicon;
            IsSynonym = isSynonym;
        }

        public string Text { get; }

        public Symbol Symbol { get; }

        public Lexicon Lexicon { get; }

        public bool IsSynonym { get; }
    }
}
