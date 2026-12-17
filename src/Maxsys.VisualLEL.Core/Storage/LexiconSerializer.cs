using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Maxsys.VisualLEL.Storage;

/// <summary>
/// Converte o léxico de e para o JSON do arquivo <c>.lel</c>. O JSON é montado à mão
/// (em vez de atributos) para a ordem das propriedades e as omissões ficarem explícitas:
/// é isso que mantém o diff do git legível.
/// </summary>
public static class LexiconSerializer
{
    private const string LINE_BREAK = "\r\n";
    private const string FIELD_NOTIONS = "notions";
    private const string FIELD_IMPACTS = "impacts";
    private const string INVALID_FILE_PREFIX = "O arquivo não é um léxico válido: ";

    public static string Serialize(Lexicon lexicon)
    {
        var symbols = new JArray();
        foreach (Symbol symbol in lexicon.GetSymbolsInOrder())
        {
            symbols.Add(WriteSymbol(symbol));
        }

        var root = new JObject
        {
            ["version"] = Lexicon.CURRENT_VERSION,
            ["name"] = lexicon.Name,
            ["description"] = lexicon.Description,
            ["symbols"] = symbols,
        };

        using var text = new StringWriter { NewLine = LINE_BREAK };
        using (var json = new JsonTextWriter(text) { Formatting = Formatting.Indented })
        {
            root.WriteTo(json);
        }

        return text + LINE_BREAK;
    }

    /// <exception cref="LexiconFormatException">O JSON não é um léxico que dá para abrir.</exception>
    public static Lexicon Deserialize(string json)
    {
        JToken rootToken;
        try
        {
            // DateParseHandling.None: sem isso o Newtonsoft transforma em data qualquer texto com
            // cara de data ("2026-12-15T10:00:00") e o nome ou a noção se perderia na leitura.
            using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
            rootToken = JToken.Load(reader);
        }
        catch (JsonException exception)
        {
            throw new LexiconFormatException(INVALID_FILE_PREFIX + exception.Message, exception);
        }

        if (rootToken is not JObject root || root["symbols"] is not JArray symbols)
        {
            throw new LexiconFormatException(INVALID_FILE_PREFIX + "falta a lista de símbolos.");
        }

        long version = ReadInteger(root["version"]) ?? Lexicon.CURRENT_VERSION;
        if (version > Lexicon.CURRENT_VERSION)
        {
            throw new LexiconFormatException(
                $"Este léxico foi gravado por uma versão mais nova do Visual LEL (formato {version}). " +
                "Atualize a extensão para abri-lo.");
        }

        var lexicon = new Lexicon
        {
            Name = ReadString(root["name"]),
            Description = ReadString(root["description"]),
        };

        var usedIds = new HashSet<Guid>();
        foreach (JObject symbolJson in symbols.OfType<JObject>())
        {
            Symbol symbol = ReadSymbol(symbolJson);

            // Id repetido (bloco copiado e colado no arquivo, ou conflito de merge): o segundo
            // ganha um Id novo. Dois símbolos com o mesmo Id seriam tratados como um só.
            bool isRepeatedId = !usedIds.Add(symbol.Id);
            if (isRepeatedId)
            {
                symbol.Id = Guid.NewGuid();
                usedIds.Add(symbol.Id);
            }

            lexicon.Symbols.Add(symbol);
        }

        return lexicon;
    }

    private static JObject WriteSymbol(Symbol symbol)
    {
        IEnumerable<string> synonyms = symbol.Synonyms.Where(synonym => !string.IsNullOrWhiteSpace(synonym));

        var json = new JObject
        {
            ["id"] = symbol.Id.ToString(),
            ["name"] = symbol.Name,
            ["type"] = symbol.Type.ToString(),
            ["synonyms"] = new JArray(synonyms),
            [FIELD_NOTIONS] = new JArray(symbol.Notions.Select(notion => notion.Text)),
            [FIELD_IMPACTS] = new JArray(symbol.Impacts.Select(impact => impact.Text)),
        };

        List<string> unlinked = UnlinkedTerms.InOrder(symbol);

        // Omitida quando vazia: o arquivo comum não carrega ruído.
        if (unlinked.Count > 0)
        {
            json["unlinked"] = new JArray(unlinked);
        }

        return json;
    }

    private static Symbol ReadSymbol(JObject json)
    {
        var symbol = new Symbol { Name = ReadString(json["name"]) };

        // Id ausente ou inválido: o símbolo fica com o Guid novo que o construtor já criou.
        if (Guid.TryParse(ReadString(json["id"]), out Guid id))
        {
            symbol.Id = id;
        }

        if (Enum.TryParse(ReadString(json["type"]), ignoreCase: true, out SymbolType type)
            && Enum.IsDefined(typeof(SymbolType), type))
        {
            symbol.Type = type;
        }

        symbol.Synonyms.AddRange(ReadStrings(json["synonyms"]).Where(synonym => !string.IsNullOrWhiteSpace(synonym)));
        symbol.Notions.AddRange(ReadStrings(json[FIELD_NOTIONS]).Select(text => new Description(text)));
        symbol.Impacts.AddRange(ReadStrings(json[FIELD_IMPACTS]).Select(text => new Description(text)));

        if (json["unlinked"] is JArray unlinked)
        {
            foreach (JToken entry in unlinked)
            {
                ReadUnlinked(entry, symbol);
            }
        }

        return symbol;
    }

    /// <summary>
    /// Lê um item de <c>unlinked</c>. O formato atual é o termo em texto ("Parede"). Arquivo
    /// gravado por versão antiga traz um registro por posição (<c>field</c>, <c>item</c>,
    /// <c>start</c>, <c>length</c>): dele se aproveita o texto do trecho apontado, e o próximo
    /// salvamento já grava o termo. Item inválido é descartado em silêncio (edição manual do
    /// arquivo, conflito de merge): o pior resultado é um link desfeito voltar; nunca um erro ao abrir.
    /// </summary>
    private static void ReadUnlinked(JToken entry, Symbol symbol)
    {
        if (entry.Type == JTokenType.String)
        {
            UnlinkedTerms.Add(symbol, ReadString(entry));
        }
        else if (entry is JObject positionRecord)
        {
            string? term = ReadTermAtPosition(positionRecord, symbol);
            if (term != null)
            {
                UnlinkedTerms.Add(symbol, term);
            }
        }
    }

    /// <summary>O texto apontado por um registro antigo de link desfeito, ou <c>null</c> se ele não aponta para nada.</summary>
    private static string? ReadTermAtPosition(JObject record, Symbol symbol)
    {
        List<Description>? descriptions = ReadString(record["field"]) switch
        {
            FIELD_NOTIONS => symbol.Notions,
            FIELD_IMPACTS => symbol.Impacts,
            _ => null,
        };

        long? item = ReadInteger(record["item"]);
        long? start = ReadInteger(record["start"]);
        long? length = ReadInteger(record["length"]);

        if (descriptions == null || item == null || start == null || length == null)
        {
            return null;
        }

        if (item < 0 || item >= descriptions.Count)
        {
            return null;
        }

        string text = descriptions[(int)item.Value].Text;

        // A conta é feita em long de propósito: um número absurdo no arquivo não pode estourar.
        bool isInsideText = start >= 0 && length > 0 && start <= text.Length && length <= text.Length - start;

        return isInsideText ? text.Substring((int)start.Value, (int)length.Value) : null;
    }

    private static string ReadString(JToken? token)
    {
        return token != null && token.Type == JTokenType.String ? (string)token! : "";
    }

    /// <summary>
    /// Lê um número inteiro como long. Número grande demais até para long (o Newtonsoft o
    /// guarda como BigInteger) é devolvido como o maior long: para quem chama, "enorme" basta.
    /// </summary>
    private static long? ReadInteger(JToken? token)
    {
        if (token is not JValue value || value.Type != JTokenType.Integer)
        {
            return null;
        }

        return value.Value is long number ? number : long.MaxValue;
    }

    private static IEnumerable<string> ReadStrings(JToken? token)
    {
        if (token is not JArray array)
        {
            return Enumerable.Empty<string>();
        }

        return array.Where(item => item.Type == JTokenType.String).Select(item => (string)item!);
    }
}
