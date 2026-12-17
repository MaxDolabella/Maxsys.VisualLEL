using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Maxsys.VisualLEL.Server.Tests;

public class RequestHandlerTests
{
    private const string FOGO_ID = "11111111-1111-4111-8111-111111111111";
    private const string PAREDE_ID = "22222222-2222-4222-8222-222222222222";
    private const string BRIGADISTA_ID = "33333333-3333-4333-8333-333333333333";

    /// <summary>Fogo e Parede se citam; Brigadista cita Fogo duas vezes.</summary>
    private static readonly string Sample = new JObject
    {
        ["version"] = 1,
        ["name"] = "Combate a incêndio",
        ["description"] = "",
        ["symbols"] = new JArray
        {
            Symbol(FOGO_ID, "Fogo", notion: "Consome a Parede.", impact: "Assusta."),
            Symbol(PAREDE_ID, "Parede", notion: "Segura o Fogo.", impact: "Rui."),
            Symbol(BRIGADISTA_ID, "Brigadista", notion: "Apaga o fogo.", impact: "Teme o Fogo."),
        },
    }.ToString();

    private static JObject Symbol(string id, string name, string notion, string impact)
    {
        return new JObject
        {
            ["id"] = id,
            ["name"] = name,
            ["type"] = "Object",
            ["synonyms"] = new JArray(),
            ["notions"] = new JArray(notion),
            ["impacts"] = new JArray(impact),
        };
    }

    private static JObject Open(string text)
    {
        return RequestHandler.Handle("open", new JObject { ["text"] = text });
    }

    private static JObject Edit(string text, JObject operation)
    {
        return RequestHandler.Handle("edit", new JObject { ["text"] = text, ["op"] = operation });
    }

    private static JObject SymbolOf(JObject response, string name)
    {
        return (JObject)response["analysis"]!["symbols"]!.Single(symbol => (string?)symbol["name"] == name);
    }

    [Fact]
    public void Open_returns_symbols_in_order_with_links_and_neighbors()
    {
        JObject response = Open(Sample);

        string[] names = response["analysis"]!["symbols"]!.Select(symbol => (string)symbol["name"]!).ToArray();
        Assert.Equal(new[] { "Brigadista", "Fogo", "Parede" }, names);

        JObject fogo = SymbolOf(response, "Fogo");
        JObject match = (JObject)fogo["notions"]![0]!["matches"]!.Single();
        Assert.Equal(10, (int)match["start"]!);
        Assert.Equal(6, (int)match["length"]!);
        Assert.Equal(PAREDE_ID, (string?)match["symbolId"]);
        Assert.Equal("Link", (string?)match["kind"]);

        // Parede cita Fogo e é citada por ele (mútua, fica à esquerda); Brigadista só cita.
        string[] citedBy = fogo["citedBy"]!.Select(neighbor => $"{neighbor["id"]}:{neighbor["mutual"]}").OrderBy(x => x).ToArray();
        Assert.Equal(new[] { $"{PAREDE_ID}:True", $"{BRIGADISTA_ID}:False" }, citedBy);
        Assert.Empty(fogo["cites"]!);
    }

    [Fact]
    public void Open_gives_every_symbol_an_id_that_survives_the_next_request()
    {
        string withoutIds = "{ \"symbols\": [ { \"name\": \"Fogo\", \"notions\": [\"Queima.\"], \"impacts\": [\"Assusta.\"] } ] }";

        JObject opened = Open(withoutIds);
        string id = (string)SymbolOf(opened, "Fogo")["id"]!;

        JObject reopened = Open((string)opened["text"]!);

        Assert.True(Guid.TryParse(id, out _));
        Assert.Equal(id, (string?)SymbolOf(reopened, "Fogo")["id"]);
    }

    [Fact]
    public void Open_treats_empty_text_as_empty_lexicon()
    {
        JObject response = RequestHandler.Handle("open", new JObject { ["text"] = "  ", ["name"] = "Vendas" });

        Assert.Equal("Vendas", (string?)response["analysis"]!["name"]);
        Assert.Empty(response["analysis"]!["symbols"]!);
    }

    [Fact]
    public void Open_reports_issues_per_symbol()
    {
        JObject response = Open(Sample);

        JObject issue = (JObject)SymbolOf(response, "Brigadista")["issues"]!.Single();

        Assert.Equal("Info", (string?)issue["severity"]);
        Assert.Equal("NotReferenced", (string?)issue["rule"]);
    }

    [Fact]
    public void Open_rejects_text_that_is_not_a_lexicon()
    {
        Assert.ThrowsAny<Exception>(() => Open("{ isso não é json"));
    }

    [Fact]
    public void AddSymbol_returns_the_new_id()
    {
        JObject response = Edit(Sample, new JObject { ["kind"] = "addSymbol" });

        string newId = (string)response["outcome"]!["symbolId"]!;

        Assert.Equal("Novo símbolo", (string?)response["analysis"]!["symbols"]!.Single(symbol => (string?)symbol["id"] == newId)["name"]);
        Assert.Contains("Novo símbolo", (string)response["text"]!);
    }

    [Fact]
    public void Rename_with_updateTexts_replaces_the_name_in_other_descriptions()
    {
        JObject response = Edit(Sample, new JObject
        {
            ["kind"] = "rename",
            ["symbolId"] = FOGO_ID,
            ["newName"] = "Chama",
            ["updateTexts"] = true,
        });

        Assert.Equal(3, (int)response["outcome"]!["replaced"]!);
        Assert.Equal("Apaga o Chama.", (string?)SymbolOf(response, "Brigadista")["notions"]![0]!["text"]);
    }

    [Fact]
    public void Description_operations_add_change_and_remove()
    {
        JObject added = Edit(Sample, new JObject { ["kind"] = "addDescription", ["symbolId"] = FOGO_ID, ["field"] = "notions" });
        Assert.Equal(1, (int)added["outcome"]!["index"]!);

        JObject changed = Edit((string)added["text"]!, new JObject
        {
            ["kind"] = "setDescription",
            ["symbolId"] = FOGO_ID,
            ["field"] = "notions",
            ["index"] = 1,
            ["text"] = "Enfrentado pelo Brigadista.",
        });
        JObject secondNotion = (JObject)SymbolOf(changed, "Fogo")["notions"]![1]!;
        Assert.Equal(BRIGADISTA_ID, (string?)secondNotion["matches"]!.Single()["symbolId"]);

        JObject removed = Edit((string)changed["text"]!, new JObject
        {
            ["kind"] = "removeDescription",
            ["symbolId"] = FOGO_ID,
            ["field"] = "notions",
            ["index"] = 0,
        });
        Assert.Equal("Enfrentado pelo Brigadista.", (string?)SymbolOf(removed, "Fogo")["notions"]!.Single()["text"]);
    }

    [Fact]
    public void Synonym_and_type_operations()
    {
        JObject withSynonym = Edit(Sample, new JObject { ["kind"] = "addSynonym", ["symbolId"] = FOGO_ID, ["text"] = " Chamas " });
        Assert.Equal(new[] { "Chamas" }, SymbolOf(withSynonym, "Fogo")["synonyms"]!.Select(synonym => (string)synonym!));

        JObject withType = Edit((string)withSynonym["text"]!, new JObject { ["kind"] = "setType", ["symbolId"] = FOGO_ID, ["type"] = "State" });
        Assert.Equal("State", (string?)SymbolOf(withType, "Fogo")["type"]);

        JObject withoutSynonym = Edit((string)withType["text"]!, new JObject { ["kind"] = "removeSynonym", ["symbolId"] = FOGO_ID, ["index"] = 0 });
        Assert.Empty(SymbolOf(withoutSynonym, "Fogo")["synonyms"]!);
    }

    [Fact]
    public void Unlink_affects_every_occurrence_in_the_symbol_and_relink_undoes_it()
    {
        JObject unlinked = Edit(Sample, new JObject { ["kind"] = "unlink", ["symbolId"] = BRIGADISTA_ID, ["term"] = "fogo" });
        JObject brigadista = SymbolOf(unlinked, "Brigadista");

        Assert.Equal(new[] { "fogo" }, brigadista["unlinked"]!.Select(term => (string)term!));
        Assert.Equal("Unlinked", (string?)brigadista["notions"]![0]!["matches"]!.Single()["kind"]);
        Assert.Equal("Unlinked", (string?)brigadista["impacts"]![0]!["matches"]!.Single()["kind"]);
        Assert.Contains("\"unlinked\"", (string)unlinked["text"]!);

        JObject relinked = Edit((string)unlinked["text"]!, new JObject { ["kind"] = "relink", ["symbolId"] = BRIGADISTA_ID, ["term"] = "FOGO" });

        Assert.Empty(SymbolOf(relinked, "Brigadista")["unlinked"]!);
        Assert.DoesNotContain("\"unlinked\"", (string)relinked["text"]!);
    }

    [Fact]
    public void Prune_drops_unlinked_terms_of_deleted_symbols()
    {
        JObject unlinked = Edit(Sample, new JObject { ["kind"] = "unlink", ["symbolId"] = BRIGADISTA_ID, ["term"] = "Fogo" });
        JObject deleted = Edit((string)unlinked["text"]!, new JObject { ["kind"] = "deleteSymbol", ["symbolId"] = FOGO_ID });

        JObject pruned = Edit((string)deleted["text"]!, new JObject { ["kind"] = "prune" });

        Assert.Empty(SymbolOf(pruned, "Brigadista")["unlinked"]!);
    }

    [Fact]
    public void CountCitations_feeds_the_rename_and_delete_questions()
    {
        JObject response = RequestHandler.Handle("countCitations", new JObject { ["text"] = Sample, ["symbolId"] = FOGO_ID });

        Assert.Equal(3, (int)response["textsCitingName"]!);
        Assert.Equal(3, (int)response["descriptionsCiting"]!);
    }

    [Fact]
    public void Edit_fails_when_the_symbol_is_gone()
    {
        var operation = new JObject { ["kind"] = "setType", ["symbolId"] = Guid.NewGuid().ToString(), ["type"] = "Verb" };

        Assert.Throws<InvalidOperationException>(() => Edit(Sample, operation));
    }

    [Fact]
    public void CreateEmpty_and_ExportHtml()
    {
        JObject created = RequestHandler.Handle("createEmpty", new JObject { ["name"] = "Vendas" });
        Assert.Contains("\"name\": \"Vendas\"", (string)created["text"]!);

        JObject exported = RequestHandler.Handle("exportHtml", new JObject { ["text"] = Sample });
        Assert.Contains("<html", (string)exported["html"]!);
        Assert.Contains("Brigadista", (string)exported["html"]!);
    }

    [Fact]
    public void Complete_suggests_lexicon_symbols_where_a_name_is_being_given()
    {
        string folder = Path.Combine(Path.GetTempPath(), "visual-lel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            File.WriteAllText(Path.Combine(folder, "Incendio.lel"), Sample);
            const string CODE = "class Par";

            JObject naming = RequestHandler.Handle("complete", new JObject
            {
                ["text"] = CODE,
                ["position"] = CODE.Length,
                ["folder"] = folder,
            });
            Assert.Contains("Parede", naming["items"]!.Select(item => (string)item["identifier"]!));

            const string EXPRESSION = "class A { void M() { x = par";
            JObject notNaming = RequestHandler.Handle("complete", new JObject
            {
                ["text"] = EXPRESSION,
                ["position"] = EXPRESSION.Length,
                ["folder"] = folder,
            });
            Assert.Empty(notNaming["items"]!);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
