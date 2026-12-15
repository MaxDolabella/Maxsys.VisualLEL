using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Storage;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace Maxsys.VisualLEL.CodeAnalysis.Tests;

/// <summary>
/// Testa a peça de ponta a ponta, do jeito que o Visual Studio a usa: monta uma solution de
/// mentira numa pasta temporária com um <c>.lel</c>, pede ao serviço de sugestões do Roslyn a
/// lista para uma posição do código e confere o que veio.
/// </summary>
public sealed class LexiconCompletionProviderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "lel-completion-" + Guid.NewGuid().ToString("N"));

    public LexiconCompletionProviderTests()
    {
        Directory.CreateDirectory(_root);

        var lexicon = new Lexicon { Name = "Combate a incêndio" };

        var wall = new Symbol { Name = "Parede de fogo", Type = SymbolType.Object };
        wall.Synonyms.Add("Paredes de fogo");
        wall.Notions.Add(new Description("Barreira formada por Fogo."));
        lexicon.Symbols.Add(wall);

        LexiconFile.Save(Path.Combine(_root, "Dominio.lel"), lexicon);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    /// <summary>A lista de sugestões na posição da barra <c>|</c>, já com a nossa peça registrada.</summary>
    private async Task<(Document document, CompletionService service, IReadOnlyList<CompletionItem> lexiconItems)> CompleteAsync(
        string codeWithCaret, bool withSolutionFile = true)
    {
        int position = codeWithCaret.IndexOf('|');
        string code = codeWithCaret.Remove(position, 1);

        // O conjunto padrão de peças do Roslyn mais a DLL da extensão: é o que o VS monta.
        MefHostServices host = MefHostServices.Create(
            MefHostServices.DefaultAssemblies.Add(typeof(LexiconCompletionProvider).Assembly));

        var workspace = new AdhocWorkspace(host);

        var solutionInfo = SolutionInfo.Create(
            SolutionId.CreateNewId(), VersionStamp.Default, withSolutionFile ? Path.Combine(_root, "Teste.slnx") : null);
        workspace.AddSolution(solutionInfo);

        Project project = workspace.AddProject("Teste", LanguageNames.CSharp);
        Document document = workspace.AddDocument(project.Id, "Arquivo.cs", SourceText.From(code));

        CompletionService service = CompletionService.GetService(document)!;
        CompletionList list = await service.GetCompletionsAsync(document, position);

        List<CompletionItem> lexiconItems = list.ItemsList
            .Where(item => item.InlineDescription == "Combate a incêndio")
            .ToList();

        return (document, service, lexiconItems);
    }

    [Fact]
    public async Task Class_name_gets_the_lexicon_in_PascalCase()
    {
        var (_, _, items) = await CompleteAsync("class Par|");

        Assert.Equal(new[] { "ParedeDeFogo", "ParedesDeFogo" }, items.Select(item => item.DisplayText).OrderBy(text => text));
    }

    [Fact]
    public async Task Local_variable_gets_the_lexicon_in_camelCase()
    {
        var (_, _, items) = await CompleteAsync("class C { void M() { var par| } }");

        Assert.Equal(new[] { "paredeDeFogo", "paredesDeFogo" }, items.Select(item => item.DisplayText).OrderBy(text => text));
    }

    [Fact]
    public async Task Expression_gets_nothing_from_the_lexicon()
    {
        var (_, _, items) = await CompleteAsync("class C { void M() { int x = par| } }");

        Assert.Empty(items);
    }

    [Fact]
    public async Task Description_shows_the_symbol_and_its_notion()
    {
        var (document, service, items) = await CompleteAsync("class Par|");
        CompletionItem item = items.Single(candidate => candidate.DisplayText == "ParedeDeFogo");

        CompletionDescription? description = await service.GetDescriptionAsync(document, item);

        Assert.Equal(
            string.Join(Environment.NewLine, "Parede de fogo (objeto)", "Barreira formada por Fogo.", "Léxico: Combate a incêndio"),
            description!.Text);
    }

    [Fact]
    public async Task Choosing_the_item_replaces_what_was_typed()
    {
        var (document, service, items) = await CompleteAsync("class C { void M() { var par| } }");
        CompletionItem item = items.Single(candidate => candidate.DisplayText == "paredeDeFogo");

        CompletionChange change = await service.GetChangeAsync(document, item);
        SourceText text = (await document.GetTextAsync()).WithChanges(change.TextChange);

        Assert.Equal("class C { void M() { var paredeDeFogo } }", text.ToString());
    }

    [Fact]
    public async Task Without_solution_or_project_file_nothing_is_suggested_and_nothing_breaks()
    {
        var (_, _, items) = await CompleteAsync("class Par|", withSolutionFile: false);

        Assert.Empty(items);
    }
}
