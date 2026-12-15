using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Maxsys.VisualLEL.Completion;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Naming;
using Maxsys.VisualLEL.Storage;
using Xunit;

namespace Maxsys.VisualLEL.Tests;

public class CompletionCatalogTests
{
    private static readonly NamingConvention[] Pascal = { NamingConvention.PascalCase };

    private static Lexicon FireLexicon()
    {
        var lexicon = new Lexicon { Name = "Combate a incêndio" };

        var wall = new Symbol { Name = "Parede de fogo", Type = SymbolType.Object };
        wall.Synonyms.Add("Paredes de fogo");
        wall.Notions.Add(new Description("   "));
        wall.Notions.Add(new Description("Barreira formada por Fogo."));
        lexicon.Symbols.Add(wall);

        lexicon.Symbols.Add(new Symbol { Name = "Fogo" });
        return lexicon;
    }

    private static List<string> Identifiers(CompletionCatalog catalog, params NamingConvention[] conventions)
    {
        return catalog.GetEntries(conventions).Select(entry => entry.Identifier).ToList();
    }

    [Fact]
    public void Names_and_synonyms_become_entries()
    {
        var catalog = new CompletionCatalog(new[] { FireLexicon() });

        Assert.Equal(new[] { "Fogo", "ParedeDeFogo", "ParedesDeFogo" }, Identifiers(catalog, NamingConvention.PascalCase));
        Assert.Equal(new[] { "fogo", "paredeDeFogo", "paredesDeFogo" }, Identifiers(catalog, NamingConvention.CamelCase));
    }

    [Fact]
    public void Several_conventions_come_in_the_order_asked()
    {
        var catalog = new CompletionCatalog(new[] { FireLexicon() });

        Assert.Equal(
            new[] { "_fogo", "_paredeDeFogo", "_paredesDeFogo", "Fogo", "ParedeDeFogo", "ParedesDeFogo" },
            Identifiers(catalog, NamingConvention.UnderscoreCamelCase, NamingConvention.PascalCase));
    }

    [Fact]
    public void Description_has_symbol_type_first_non_empty_notion_and_lexicon()
    {
        var catalog = new CompletionCatalog(new[] { FireLexicon() });

        CompletionEntry entry = catalog.GetEntries(Pascal).Single(candidate => candidate.Identifier == "ParedeDeFogo");

        Assert.Equal("Combate a incêndio", entry.LexiconName);
        Assert.Equal(
            string.Join(Environment.NewLine, "Parede de fogo (objeto)", "Barreira formada por Fogo.", "Léxico: Combate a incêndio"),
            entry.Description);
    }

    [Fact]
    public void Synonym_description_points_to_the_symbol()
    {
        var catalog = new CompletionCatalog(new[] { FireLexicon() });

        CompletionEntry entry = catalog.GetEntries(Pascal).Single(candidate => candidate.Identifier == "ParedesDeFogo");

        Assert.StartsWith("Paredes de fogo: sinônimo de Parede de fogo (objeto)", entry.Description);
    }

    [Fact]
    public void Unclassified_symbol_without_notion_has_a_short_description()
    {
        var lexicon = new Lexicon();
        lexicon.Symbols.Add(new Symbol { Name = "Fogo" });

        CompletionEntry entry = Assert.Single(new CompletionCatalog(new[] { lexicon }).GetEntries(Pascal));

        Assert.Equal("Fogo", entry.Description);
    }

    [Fact]
    public void Terms_that_give_the_same_identifier_become_one_entry()
    {
        var first = new Lexicon { Name = "A" };
        first.Symbols.Add(new Symbol { Name = "Nota fiscal" });

        var second = new Lexicon { Name = "B" };
        second.Symbols.Add(new Symbol { Name = "nota-fiscal" });

        CompletionEntry entry = Assert.Single(new CompletionCatalog(new[] { first, second }).GetEntries(Pascal));

        Assert.Equal("NotaFiscal", entry.Identifier);
        Assert.Equal("A", entry.LexiconName);
    }

    [Fact]
    public void Symbol_whose_name_has_no_letters_is_skipped()
    {
        var lexicon = new Lexicon();
        lexicon.Symbols.Add(new Symbol { Name = "???" });
        lexicon.Symbols.Add(new Symbol { Name = "" });

        Assert.Empty(new CompletionCatalog(new[] { lexicon }).GetEntries(Pascal));
    }

    [Fact]
    public void Empty_catalog_has_no_entries()
    {
        Assert.Empty(CompletionCatalog.Empty.GetEntries(Pascal));
    }
}

/// <summary>Testes que mexem em disco: cada um usa uma pasta temporária própria.</summary>
public sealed class LexiconFolderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "lel-tests-" + Guid.NewGuid().ToString("N"));

    public LexiconFolderTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private string Write(string relativePath, params string[] symbolNames)
    {
        string path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var lexicon = new Lexicon { Name = Path.GetFileNameWithoutExtension(path) };
        foreach (string name in symbolNames)
        {
            lexicon.Symbols.Add(new Symbol { Name = name });
        }

        LexiconFile.Save(path, lexicon);
        return path;
    }

    [Fact]
    public void Finds_lel_files_in_the_folder_and_below()
    {
        string a = Write("a.lel");
        string b = Write(Path.Combine("src", "Dominio", "b.lel"));
        File.WriteAllText(Path.Combine(_root, "outro.txt"), "x");

        Assert.Equal(new[] { a, b }, LexiconFolder.FindFiles(_root));
    }

    [Theory]
    [InlineData("bin")]
    [InlineData("obj")]
    [InlineData(".git")]
    [InlineData(".vs")]
    [InlineData("node_modules")]
    public void Skips_build_and_tool_folders(string ignoredFolder)
    {
        string kept = Write("a.lel");
        Write(Path.Combine("src", ignoredFolder, "Debug", "copia.lel"));

        Assert.Equal(new[] { kept }, LexiconFolder.FindFiles(_root));
    }

    [Fact]
    public void Missing_folder_gives_no_files()
    {
        Assert.Empty(LexiconFolder.FindFiles(Path.Combine(_root, "nao-existe")));
    }

    [Fact]
    public void Broken_file_is_skipped_and_the_others_still_load()
    {
        Write("bom.lel", "Fogo");
        File.WriteAllText(Path.Combine(_root, "quebrado.lel"), "{ quebrado");

        Lexicon lexicon = Assert.Single(LexiconFolder.LoadAll(_root));

        Assert.Equal("bom", lexicon.Name);
    }

    [Theory]
    [InlineData(@"\src\bin\Debug\a.lel", true)]
    [InlineData(@"\src\Dominio\a.lel", false)]
    [InlineData(@"\src\Cabine\a.lel", false)]
    public void Ignored_folder_is_matched_by_whole_folder_name(string path, bool expected)
    {
        Assert.Equal(expected, LexiconFolder.IsInIgnoredFolder(path));
    }

    [Fact]
    public async Task Cache_returns_the_catalog_and_reloads_after_a_file_changes()
    {
        string path = Write("a.lel", "Fogo");

        CompletionCatalog first = await CompletionCatalogCache.GetAsync(_root);
        Assert.Equal("Fogo", Assert.Single(first.GetEntries(new[] { NamingConvention.PascalCase })).Identifier);

        // Sem mudança no disco, é o mesmo catálogo: nada foi relido.
        Assert.Same(first, await CompletionCatalogCache.GetAsync(_root));

        var changed = new Lexicon { Name = "a" };
        changed.Symbols.Add(new Symbol { Name = "Fogo" });
        changed.Symbols.Add(new Symbol { Name = "Parede" });
        LexiconFile.Save(path, changed);

        // O aviso de mudança do sistema de arquivos chega com algum atraso.
        List<string> identifiers = new();
        for (int attempt = 0; attempt < 50 && identifiers.Count < 2; attempt++)
        {
            await Task.Delay(100);
            CompletionCatalog current = await CompletionCatalogCache.GetAsync(_root);
            identifiers = current.GetEntries(new[] { NamingConvention.PascalCase }).Select(entry => entry.Identifier).ToList();
        }

        Assert.Equal(new[] { "Fogo", "Parede" }, identifiers);
    }
}
