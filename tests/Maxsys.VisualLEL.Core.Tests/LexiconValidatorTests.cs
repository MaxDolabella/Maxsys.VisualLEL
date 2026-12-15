using System.Linq;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Validation;
using Xunit;

namespace Maxsys.VisualLEL.Tests;

public class ReferenceGraphTests
{
    /// <summary>Fogo e Parede se citam; Brigadista tem o único "fogo" desfeito; Rescaldo é solto.</summary>
    private static Lexicon Sample()
    {
        var lexicon = new Lexicon();
        lexicon.Add("Fogo", notion: "Queima a Parede. O fogo é quente.");
        lexicon.Add("Parede", notion: "Segura o fogo e o Fogo.");
        Symbol brigadista = lexicon.Add("Brigadista", notion: "Apaga o fogo.");
        brigadista.Notions[0].Unlinked.Add(new TextSpan(8, 4));
        lexicon.Add("Rescaldo", notion: "Fim.");
        return lexicon;
    }

    [Fact]
    public void References_and_referenced_by()
    {
        Lexicon lexicon = Sample();
        ReferenceGraph graph = ReferenceGraph.Build(lexicon);
        Symbol fogo = lexicon.Get("Fogo");
        Symbol parede = lexicon.Get("Parede");

        Assert.Equal(new[] { parede.Id }, graph.GetReferences(fogo.Id));
        Assert.Equal(new[] { parede.Id }, graph.GetReferencedBy(fogo.Id));
        Assert.Equal(new[] { fogo.Id }, graph.GetReferences(parede.Id));
        Assert.Empty(graph.GetReferences(lexicon.Get("Rescaldo").Id));
        Assert.Empty(graph.GetReferencedBy(lexicon.Get("Rescaldo").Id));
    }

    [Fact]
    public void CountDescriptionsCiting_counts_descriptions_not_occurrences()
    {
        Lexicon lexicon = Sample();
        ReferenceGraph graph = ReferenceGraph.Build(lexicon);

        // A noção de Parede cita Fogo duas vezes, mas é uma descrição só.
        Assert.Equal(1, graph.CountDescriptionsCiting(lexicon.Get("Fogo").Id));
        Assert.Equal(0, graph.CountDescriptionsCiting(lexicon.Get("Rescaldo").Id));
    }

    [Fact]
    public void Unlinked_and_self_do_not_count()
    {
        Lexicon lexicon = Sample();
        ReferenceGraph graph = ReferenceGraph.Build(lexicon);
        Symbol fogo = lexicon.Get("Fogo");

        Assert.Empty(graph.GetReferences(lexicon.Get("Brigadista").Id)); // link desfeito
        Assert.DoesNotContain(fogo.Id, graph.GetReferences(fogo.Id)); // "O fogo é quente" na própria noção
    }
}

public class LexiconValidatorTests
{
    private static ValidationRule[] Rules(Lexicon lexicon, string symbolName)
    {
        Symbol symbol = lexicon.Get(symbolName);

        return LexiconValidator.Validate(lexicon)
            .Where(issue => issue.SymbolId == symbol.Id)
            .Select(issue => issue.Rule)
            .ToArray();
    }

    /// <summary>Dois símbolos completos que se citam: nenhum problema.</summary>
    private static Lexicon Circular()
    {
        var lexicon = new Lexicon();
        lexicon.Add("Fogo", notion: "Queima a Parede.", impact: "Destrói.");
        lexicon.Add("Parede", notion: "Segura o Fogo.", impact: "Protege.");
        return lexicon;
    }

    [Fact]
    public void Valid_circular_lexicon_has_no_issues()
    {
        Assert.Empty(LexiconValidator.Validate(Circular()));
    }

    [Fact]
    public void Empty_lexicon_has_no_issues()
    {
        Assert.Empty(LexiconValidator.Validate(new Lexicon()));
    }

    [Fact]
    public void Empty_name_is_error()
    {
        Lexicon lexicon = Circular();
        Symbol unnamed = lexicon.Add("  ", notion: "Cita o Fogo.", impact: "Nada.");

        ValidationIssue issue = LexiconValidator.Validate(lexicon)
            .First(candidate => candidate.SymbolId == unnamed.Id && candidate.Rule == ValidationRule.EmptyName);

        Assert.Equal(ValidationSeverity.Error, issue.Severity);
        Assert.Equal("Símbolo sem nome.", issue.Message);
    }

    [Fact]
    public void Duplicate_term_between_name_and_other_synonym_ignores_case_and_accents()
    {
        Lexicon lexicon = Circular();
        lexicon.Get("Parede").Synonyms.Add("FÓGO");

        Assert.Contains(ValidationRule.DuplicateTerm, Rules(lexicon, "Fogo"));
        Assert.Contains(ValidationRule.DuplicateTerm, Rules(lexicon, "Parede"));

        ValidationIssue issue = LexiconValidator.Validate(lexicon)
            .First(candidate => candidate.SymbolId == lexicon.Get("Parede").Id && candidate.Rule == ValidationRule.DuplicateTerm);
        Assert.Equal("O termo \"FÓGO\" de \"Parede\" também é usado por \"Fogo\".", issue.Message);
        Assert.Equal(ValidationSeverity.Error, issue.Severity);
    }

    [Fact]
    public void Name_repeated_as_own_synonym_is_duplicate_term()
    {
        Lexicon lexicon = Circular();
        lexicon.Get("Fogo").Synonyms.Add("fogo");

        Assert.Equal(1, Rules(lexicon, "Fogo").Count(rule => rule == ValidationRule.DuplicateTerm));
        Assert.DoesNotContain(ValidationRule.DuplicateTerm, Rules(lexicon, "Parede"));
    }

    [Fact]
    public void Blank_synonym_is_not_a_duplicate()
    {
        Lexicon lexicon = Circular();
        lexicon.Get("Fogo").Synonyms.Add("");
        lexicon.Get("Parede").Synonyms.Add(" ");

        Assert.Empty(LexiconValidator.Validate(lexicon));
    }

    [Fact]
    public void No_notion_and_no_impact_are_errors()
    {
        Lexicon lexicon = Circular();
        lexicon.Get("Fogo").Notions.Clear();
        lexicon.Get("Parede").Impacts.Clear();

        Assert.Contains(ValidationRule.NoNotion, Rules(lexicon, "Fogo"));
        Assert.Contains(ValidationRule.NoImpact, Rules(lexicon, "Parede"));
        Assert.All(LexiconValidator.Validate(lexicon).Where(issue => issue.Rule <= ValidationRule.NoImpact),
            issue => Assert.Equal(ValidationSeverity.Error, issue.Severity));
    }

    [Fact]
    public void Blank_and_repeated_descriptions_are_errors()
    {
        Lexicon lexicon = Circular();
        lexicon.Get("Fogo").Impacts.Add(new Description("   "));
        lexicon.Get("Parede").Notions.Add(new Description(" Segura o Fogo. "));

        Assert.Equal(new[] { ValidationRule.EmptyDescription }, Rules(lexicon, "Fogo"));
        Assert.Equal(new[] { ValidationRule.DuplicateDescription }, Rules(lexicon, "Parede"));
    }

    [Fact]
    public void Same_text_as_notion_and_impact_is_not_a_repetition()
    {
        Lexicon lexicon = Circular();
        lexicon.Get("Fogo").Impacts.Add(new Description("Queima a Parede."));

        Assert.Empty(Rules(lexicon, "Fogo"));
    }

    [Fact]
    public void Isolated_symbol_gets_only_the_Isolated_warning()
    {
        Lexicon lexicon = Circular();
        lexicon.Add("Rescaldo", notion: "Fim.", impact: "Nada.");

        ValidationIssue issue = Assert.Single(
            LexiconValidator.Validate(lexicon), candidate => candidate.SymbolId == lexicon.Get("Rescaldo").Id);

        Assert.Equal(ValidationRule.Isolated, issue.Rule);
        Assert.Equal(ValidationSeverity.Warning, issue.Severity);
        Assert.Equal("\"Rescaldo\" está isolado: não cita nenhum símbolo e nenhum símbolo o cita.", issue.Message);
    }

    [Fact]
    public void Symbol_that_cites_nobody_is_warning()
    {
        Lexicon lexicon = Circular();
        lexicon.Add("Rescaldo", notion: "Fim.", impact: "Nada.");
        lexicon.Get("Fogo").Impacts.Add(new Description("Leva ao Rescaldo."));

        ValidationIssue issue = Assert.Single(
            LexiconValidator.Validate(lexicon), candidate => candidate.SymbolId == lexicon.Get("Rescaldo").Id);

        Assert.Equal(ValidationRule.NoReferences, issue.Rule);
        Assert.Equal(ValidationSeverity.Warning, issue.Severity);
        Assert.Equal("\"Rescaldo\" não cita nenhum outro símbolo.", issue.Message);
    }

    [Fact]
    public void Symbol_nobody_cites_is_info()
    {
        Lexicon lexicon = Circular();
        lexicon.Add("Rescaldo", notion: "Depois do Fogo.", impact: "Nada.");

        ValidationIssue issue = Assert.Single(
            LexiconValidator.Validate(lexicon), candidate => candidate.SymbolId == lexicon.Get("Rescaldo").Id);

        Assert.Equal(ValidationRule.NotReferenced, issue.Rule);
        Assert.Equal(ValidationSeverity.Info, issue.Severity);
        Assert.Equal(
            "Nenhum símbolo cita \"Rescaldo\". Veja se outro símbolo descreve esse conceito sem usar o nome.",
            issue.Message);
    }

    [Fact]
    public void Issues_come_in_symbol_order_then_rule_order()
    {
        var lexicon = new Lexicon();
        lexicon.Add("Zebra");
        lexicon.Add("abelha");

        var issues = LexiconValidator.Validate(lexicon);

        Assert.Equal(
            new[] { ValidationRule.NoNotion, ValidationRule.NoImpact, ValidationRule.Isolated },
            issues.Where(issue => issue.SymbolId == lexicon.Get("abelha").Id).Select(issue => issue.Rule));
        Assert.Equal(lexicon.Get("abelha").Id, issues[0].SymbolId);
        Assert.Equal(lexicon.Get("Zebra").Id, issues[issues.Count - 1].SymbolId);
    }
}
