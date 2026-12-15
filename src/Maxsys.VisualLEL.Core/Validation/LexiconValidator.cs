using System;
using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Validation;

/// <summary>Roda todas as regras de validação do léxico.</summary>
public static class LexiconValidator
{
    private const string UNNAMED = "(sem nome)";

    /// <summary>
    /// Problemas do léxico, com os símbolos em ordem alfabética e, dentro de cada símbolo,
    /// na ordem do enum <see cref="ValidationRule"/>.
    /// </summary>
    public static IReadOnlyList<ValidationIssue> Validate(Lexicon lexicon)
    {
        var issues = new List<ValidationIssue>();
        ReferenceGraph graph = ReferenceGraph.Build(lexicon);
        Dictionary<string, List<Symbol>> ownersByTerm = GroupTermOwners(lexicon);

        foreach (Symbol symbol in lexicon.GetSymbolsInOrder())
        {
            string name = DisplayName(symbol);

            if (string.IsNullOrWhiteSpace(symbol.Name))
            {
                issues.Add(Error(ValidationRule.EmptyName, symbol, "Símbolo sem nome."));
            }

            AddDuplicateTermIssues(issues, symbol, ownersByTerm);

            if (symbol.Notions.Count == 0)
            {
                issues.Add(Error(ValidationRule.NoNotion, symbol, $"\"{name}\" não tem nenhuma noção."));
            }

            if (symbol.Impacts.Count == 0)
            {
                issues.Add(Error(ValidationRule.NoImpact, symbol, $"\"{name}\" não tem nenhum impacto."));
            }

            if (symbol.AllDescriptions.Any(description => string.IsNullOrWhiteSpace(description.Text)))
            {
                issues.Add(Error(ValidationRule.EmptyDescription, symbol, $"\"{name}\" tem noção ou impacto vazio."));
            }

            if (HasRepeatedText(symbol.Notions) || HasRepeatedText(symbol.Impacts))
            {
                issues.Add(Error(ValidationRule.DuplicateDescription, symbol, $"\"{name}\" tem noção ou impacto repetido."));
            }

            AddCircularityIssue(issues, symbol, graph);
        }

        return issues;
    }

    /// <summary>
    /// Princípio da circularidade: usar ao máximo os símbolos do léxico nas descrições dos outros.
    /// Nenhum dos três casos é erro. Na literatura do LEL (Kaplan, Hadad, Doorn e Leite, WER 2000)
    /// eles são indícios para revisão:
    /// quem não cita ninguém provavelmente descreveu por extenso algo que já é símbolo (aviso);
    /// quem não é citado pode ser legítimo, e o problema, se houver, está nos outros símbolos (informação).
    /// </summary>
    private static void AddCircularityIssue(List<ValidationIssue> issues, Symbol symbol, ReferenceGraph graph)
    {
        string name = DisplayName(symbol);
        bool citesNobody = graph.GetReferences(symbol.Id).Count == 0;
        bool nobodyCitesIt = graph.GetReferencedBy(symbol.Id).Count == 0;

        // O símbolo isolado recebe só um aviso; somar a ele os outros dois seria ruído.
        if (citesNobody && nobodyCitesIt)
        {
            issues.Add(Warning(ValidationRule.Isolated, symbol,
                $"\"{name}\" está isolado: não cita nenhum símbolo e nenhum símbolo o cita."));
        }
        else if (citesNobody)
        {
            issues.Add(Warning(ValidationRule.NoReferences, symbol, $"\"{name}\" não cita nenhum outro símbolo."));
        }
        else if (nobodyCitesIt)
        {
            issues.Add(Info(ValidationRule.NotReferenced, symbol,
                $"Nenhum símbolo cita \"{name}\". Veja se outro símbolo descreve esse conceito sem usar o nome."));
        }
    }

    private static void AddDuplicateTermIssues(
        List<ValidationIssue> issues, Symbol symbol, Dictionary<string, List<Symbol>> ownersByTerm)
    {
        var reportedKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (string term in GetTerms(symbol))
        {
            string key = TermIndex.GetTermKey(term);
            if (key.Length == 0 || !ownersByTerm.TryGetValue(key, out List<Symbol>? owners) || owners.Count < 2)
            {
                continue;
            }

            // Um problema por termo repetido, mesmo que o símbolo o tenha duas vezes.
            if (!reportedKeys.Add(key))
            {
                continue;
            }

            // Se a repetição é dentro do próprio símbolo (nome igual a um sinônimo), o "outro" é ele mesmo.
            Symbol other = owners.FirstOrDefault(owner => owner != symbol) ?? owners[0];

            issues.Add(Error(ValidationRule.DuplicateTerm, symbol,
                $"O termo \"{term}\" de \"{DisplayName(symbol)}\" também é usado por \"{DisplayName(other)}\"."));
        }
    }

    /// <summary>Para cada termo (comparado como o localizador compara), quem o usa (o mesmo símbolo aparece duas vezes se repetir o termo).</summary>
    private static Dictionary<string, List<Symbol>> GroupTermOwners(Lexicon lexicon)
    {
        var ownersByTerm = new Dictionary<string, List<Symbol>>(StringComparer.Ordinal);

        foreach (Symbol symbol in lexicon.GetSymbolsInOrder())
        {
            foreach (string term in GetTerms(symbol))
            {
                string key = TermIndex.GetTermKey(term);
                if (key.Length == 0)
                {
                    continue;
                }

                if (!ownersByTerm.TryGetValue(key, out List<Symbol>? owners))
                {
                    owners = new List<Symbol>();
                    ownersByTerm[key] = owners;
                }

                owners.Add(symbol);
            }
        }

        return ownersByTerm;
    }

    private static IEnumerable<string> GetTerms(Symbol symbol)
    {
        yield return symbol.Name;

        foreach (string synonym in symbol.Synonyms)
        {
            yield return synonym;
        }
    }

    private static bool HasRepeatedText(List<Description> descriptions)
    {
        List<string> texts = descriptions
            .Select(description => description.Text.Trim())
            .Where(text => text.Length > 0)
            .ToList();

        return texts.Distinct(StringComparer.Ordinal).Count() < texts.Count;
    }

    private static string DisplayName(Symbol symbol)
    {
        return string.IsNullOrWhiteSpace(symbol.Name) ? UNNAMED : symbol.Name;
    }

    private static ValidationIssue Error(ValidationRule rule, Symbol symbol, string message)
    {
        return new ValidationIssue(rule, ValidationSeverity.Error, symbol.Id, message);
    }

    private static ValidationIssue Warning(ValidationRule rule, Symbol symbol, string message)
    {
        return new ValidationIssue(rule, ValidationSeverity.Warning, symbol.Id, message);
    }

    private static ValidationIssue Info(ValidationRule rule, Symbol symbol, string message)
    {
        return new ValidationIssue(rule, ValidationSeverity.Info, symbol.Id, message);
    }
}
