using System;
using System.IO;
using System.Linq;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Storage;
using Xunit;

namespace Maxsys.VisualLEL.Tests;

public class LexiconSerializerTests
{
    private const string SPEC_EXAMPLE_JSON =
        "{\r\n" +
        "  \"version\": 1,\r\n" +
        "  \"name\": \"Combate a incêndio\",\r\n" +
        "  \"description\": \"Vocabulário do domínio.\",\r\n" +
        "  \"symbols\": [\r\n" +
        "    {\r\n" +
        "      \"id\": \"3f2c9a1e-0000-4000-8000-000000000001\",\r\n" +
        "      \"name\": \"Parede de fogo\",\r\n" +
        "      \"type\": \"Object\",\r\n" +
        "      \"synonyms\": [\r\n" +
        "        \"Paredes de fogo\"\r\n" +
        "      ],\r\n" +
        "      \"notions\": [\r\n" +
        "        \"Barreira formada por Fogo ao longo de uma Parede.\"\r\n" +
        "      ],\r\n" +
        "      \"impacts\": [\r\n" +
        "        \"Impede a passagem do Brigadista.\"\r\n" +
        "      ],\r\n" +
        "      \"unlinked\": [\r\n" +
        "        \"Fogo\"\r\n" +
        "      ]\r\n" +
        "    }\r\n" +
        "  ]\r\n" +
        "}\r\n";

    private static Lexicon SpecExample()
    {
        var lexicon = new Lexicon { Name = "Combate a incêndio", Description = "Vocabulário do domínio." };

        var symbol = new Symbol
        {
            Id = new Guid("3f2c9a1e-0000-4000-8000-000000000001"),
            Name = "Parede de fogo",
            Type = SymbolType.Object,
        };
        symbol.Synonyms.Add("Paredes de fogo");
        symbol.Notions.Add(new Description("Barreira formada por Fogo ao longo de uma Parede."));
        symbol.Impacts.Add(new Description("Impede a passagem do Brigadista."));
        symbol.Unlinked.Add("Fogo");

        lexicon.Symbols.Add(symbol);
        return lexicon;
    }

    [Fact]
    public void Serialize_matches_spec_example_text()
    {
        Assert.Equal(SPEC_EXAMPLE_JSON, LexiconSerializer.Serialize(SpecExample()));
    }

    [Fact]
    public void Roundtrip_preserves_everything()
    {
        Lexicon read = LexiconSerializer.Deserialize(SPEC_EXAMPLE_JSON);

        Assert.Equal(1, read.Version);
        Assert.Equal("Combate a incêndio", read.Name);
        Assert.Equal("Vocabulário do domínio.", read.Description);

        Symbol symbol = Assert.Single(read.Symbols);
        Assert.Equal(new Guid("3f2c9a1e-0000-4000-8000-000000000001"), symbol.Id);
        Assert.Equal("Parede de fogo", symbol.Name);
        Assert.Equal(SymbolType.Object, symbol.Type);
        Assert.Equal(new[] { "Paredes de fogo" }, symbol.Synonyms);
        Assert.Equal("Barreira formada por Fogo ao longo de uma Parede.", Assert.Single(symbol.Notions).Text);
        Assert.Equal("Impede a passagem do Brigadista.", Assert.Single(symbol.Impacts).Text);
        Assert.Equal(new[] { "Fogo" }, symbol.Unlinked);
    }

    [Fact]
    public void Serialize_is_stable()
    {
        string first = LexiconSerializer.Serialize(SpecExample());
        string second = LexiconSerializer.Serialize(LexiconSerializer.Deserialize(first));

        Assert.Equal(first, second);
    }

    [Fact]
    public void Serialize_sorts_symbols_by_name_ignoring_case_and_accents()
    {
        var lexicon = new Lexicon();
        lexicon.Add("água");
        lexicon.Add("Brigadista");
        lexicon.Add("ação");

        Lexicon read = LexiconSerializer.Deserialize(LexiconSerializer.Serialize(lexicon));

        Assert.Equal(new[] { "ação", "água", "Brigadista" }, read.Symbols.Select(symbol => symbol.Name));
    }

    [Fact]
    public void Serialize_omits_unlinked_when_empty_and_drops_blank_synonyms()
    {
        var lexicon = new Lexicon();
        Symbol symbol = lexicon.Add("Fogo", notion: "Queima.");
        symbol.Synonyms.Add("  ");
        symbol.Synonyms.Add("Chama");

        string json = LexiconSerializer.Serialize(lexicon);

        Assert.DoesNotContain("unlinked", json);
        Assert.Equal(new[] { "Chama" }, LexiconSerializer.Deserialize(json).Symbols[0].Synonyms);
    }

    [Fact]
    public void Serialize_orders_unlinked_alphabetically_ignoring_case_and_accents()
    {
        var lexicon = new Lexicon();
        Symbol symbol = lexicon.Add("Brigadista", notion: "Apaga o fogo com água na parede.");
        symbol.Unlinked.Add("parede");
        symbol.Unlinked.Add("Fogo");
        symbol.Unlinked.Add("Água");

        Symbol read = LexiconSerializer.Deserialize(LexiconSerializer.Serialize(lexicon)).Symbols[0];

        Assert.Equal(new[] { "Água", "Fogo", "parede" }, read.Unlinked);
    }

    [Fact]
    public void Deserialize_reads_each_unlinked_term_once()
    {
        string json = "{ \"symbols\": [ { \"name\": \"Brigadista\", \"unlinked\": [\"Fogo\", \"FOGO\", \" fogo \", \"Parede\"] } ] }";

        Symbol symbol = LexiconSerializer.Deserialize(json).Symbols[0];

        Assert.Equal(new[] { "Fogo", "Parede" }, symbol.Unlinked);
    }

    [Fact]
    public void Deserialize_turns_old_position_record_into_term()
    {
        // Formato antigo: o link desfeito apontava um trecho do texto. Aqui, o "fogo" da noção.
        string json = "{ \"symbols\": [ { \"name\": \"Brigadista\", \"notions\": [\"Apaga o fogo.\"], \"unlinked\": ["
            + "{ \"field\": \"notions\", \"item\": 0, \"start\": 8, \"length\": 4 } ] } ] }";

        Lexicon lexicon = LexiconSerializer.Deserialize(json);

        Assert.Equal(new[] { "fogo" }, lexicon.Symbols[0].Unlinked);
        Assert.Contains("\"unlinked\": [\r\n        \"fogo\"\r\n      ]", LexiconSerializer.Serialize(lexicon));
    }

    [Fact]
    public void Save_writes_utf8_without_bom()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + LexiconFile.EXTENSION);
        try
        {
            LexiconFile.Save(path, SpecExample());

            byte[] bytes = File.ReadAllBytes(path);
            Assert.False(bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
            Assert.Equal("Combate a incêndio", LexiconFile.Load(path).Name);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("{ \"field\": \"notions\", \"item\": 5, \"start\": 0, \"length\": 4 }")] // item inexistente
    [InlineData("{ \"field\": \"notions\", \"item\": 0, \"start\": 999, \"length\": 4 }")] // fora do texto
    [InlineData("{ \"field\": \"notions\", \"item\": 0, \"start\": 0, \"length\": 0 }")] // trecho vazio
    [InlineData("{ \"field\": \"notions\", \"item\": 0, \"start\": -1, \"length\": 2 }")]
    [InlineData("{ \"field\": \"x\", \"item\": 0, \"start\": 0, \"length\": 4 }")] // lista desconhecida
    [InlineData("{ \"field\": \"notions\", \"item\": \"zero\", \"start\": 0, \"length\": 4 }")]
    [InlineData("\"\"")] // texto vazio
    [InlineData("\"...\"")] // texto sem nenhuma palavra
    [InlineData("42")]
    public void Deserialize_drops_invalid_unlinked(string record)
    {
        string json = "{ \"symbols\": [ { \"name\": \"Fogo\", \"notions\": [\"Queima.\"], \"unlinked\": [" + record + "] } ] }";

        Symbol symbol = LexiconSerializer.Deserialize(json).Symbols[0];

        Assert.Empty(symbol.Unlinked);
    }

    [Fact]
    public void Deserialize_tolerates_missing_and_unknown_values()
    {
        string json = "{ \"symbols\": [ { \"name\": \"Fogo\", \"type\": \"Bicho\" }, { \"id\": \"não é guid\" }, 42 ] }";

        Lexicon lexicon = LexiconSerializer.Deserialize(json);

        Assert.Equal(2, lexicon.Symbols.Count);
        Assert.Equal(SymbolType.Unclassified, lexicon.Symbols[0].Type);
        Assert.NotEqual(Guid.Empty, lexicon.Symbols[0].Id);
        Assert.NotEqual(Guid.Empty, lexicon.Symbols[1].Id);
        Assert.Equal("", lexicon.Symbols[1].Name);
        Assert.Empty(lexicon.Symbols[1].Notions);
    }

    [Theory]
    [InlineData("{ isso não é json", "O arquivo não é um léxico válido")]
    [InlineData("", "O arquivo não é um léxico válido")]
    [InlineData("[]", "falta a lista de símbolos")]
    [InlineData("{\"version\":1}", "falta a lista de símbolos")]
    [InlineData("{\"symbols\":\"nenhum\"}", "falta a lista de símbolos")]
    [InlineData("{\"version\":2,\"symbols\":[]}", "versão mais nova")]
    public void Deserialize_rejects_bad_files(string json, string expectedInMessage)
    {
        var exception = Assert.Throws<LexiconFormatException>(() => LexiconSerializer.Deserialize(json));

        Assert.Contains(expectedInMessage, exception.Message);
    }

    [Fact]
    public void Deserialize_handles_numbers_too_big_for_int()
    {
        var exception = Assert.Throws<LexiconFormatException>(
            () => LexiconSerializer.Deserialize("{\"version\":99999999999,\"symbols\":[]}"));
        Assert.Contains("versão mais nova", exception.Message);

        string json = "{ \"symbols\": [ { \"name\": \"Fogo\", \"notions\": [\"Queima.\"], \"unlinked\": ["
            + "{ \"field\": \"notions\", \"item\": 0, \"start\": 99999999999, \"length\": 4 },"
            + "{ \"field\": \"notions\", \"item\": 0, \"start\": 2147483647, \"length\": 4 } ] } ] }";

        Assert.Empty(LexiconSerializer.Deserialize(json).Symbols[0].Unlinked);
    }

    [Fact]
    public void Deserialize_keeps_text_that_looks_like_a_date()
    {
        string json = "{ \"symbols\": [ { \"name\": \"2026-12-15T10:00:00\", \"synonyms\": [\"2026-12-15T10:00:00Z\"], \"notions\": [\"2026-12-15T10:00:00\"] } ] }";

        Symbol symbol = LexiconSerializer.Deserialize(json).Symbols[0];

        Assert.Equal("2026-12-15T10:00:00", symbol.Name);
        Assert.Equal(new[] { "2026-12-15T10:00:00Z" }, symbol.Synonyms);
        Assert.Equal("2026-12-15T10:00:00", Assert.Single(symbol.Notions).Text);
    }

    [Fact]
    public void Deserialize_gives_new_id_to_symbol_with_repeated_id()
    {
        string id = "3f2c9a1e-0000-4000-8000-000000000001";
        string json = "{ \"symbols\": [ { \"id\": \"" + id + "\", \"name\": \"Fogo\" }, { \"id\": \"" + id + "\", \"name\": \"Parede\" } ] }";

        Lexicon lexicon = LexiconSerializer.Deserialize(json);

        Assert.Equal(new Guid(id), lexicon.Symbols[0].Id);
        Assert.NotEqual(lexicon.Symbols[0].Id, lexicon.Symbols[1].Id);
    }

    [Fact]
    public void Load_treats_zero_byte_file_as_empty_lexicon_named_after_the_file()
    {
        string path = Path.Combine(Path.GetTempPath(), "Dominio-" + Guid.NewGuid() + LexiconFile.EXTENSION);
        try
        {
            File.WriteAllBytes(path, new byte[0]);

            Lexicon lexicon = LexiconFile.Load(path);

            Assert.Empty(lexicon.Symbols);
            Assert.Equal(Path.GetFileNameWithoutExtension(path), lexicon.Name);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_replaces_existing_file_and_leaves_no_temporary_file()
    {
        string directory = Path.Combine(Path.GetTempPath(), "lel-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "Dominio" + LexiconFile.EXTENSION);
        try
        {
            LexiconFile.Save(path, LexiconFile.CreateEmpty("Primeiro"));
            LexiconFile.Save(path, LexiconFile.CreateEmpty("Segundo"));

            Assert.Equal("Segundo", LexiconFile.Load(path).Name);
            Assert.Equal(new[] { path }, Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CreateEmpty_has_name_and_no_symbols()
    {
        Lexicon lexicon = LexiconFile.CreateEmpty("Dominio");

        Assert.Equal("Dominio", lexicon.Name);
        Assert.Empty(lexicon.Symbols);
        Assert.Equal(Lexicon.CURRENT_VERSION, lexicon.Version);
    }
}
