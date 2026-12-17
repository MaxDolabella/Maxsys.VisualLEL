using System;
using System.Collections.Generic;
using Maxsys.VisualLEL.Editing;
using Maxsys.VisualLEL.Export;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Storage;
using Newtonsoft.Json.Linq;

namespace Maxsys.VisualLEL.Server;

/// <summary>
/// Atende os pedidos da extensão do VS Code. Não guarda nada entre um pedido e outro: todo
/// pedido traz o texto do léxico (<c>text</c>) e a resposta devolve o texto novo. Quem guarda
/// o documento é o VS Code; aqui só se aplicam as regras do Core.
/// </summary>
public static class RequestHandler
{
    public static JObject Handle(string method, JObject parameters)
    {
        return method switch
        {
            "open" => Open(parameters),
            "edit" => Edit(parameters),
            "countCitations" => CountCitations(parameters),
            "exportHtml" => ExportHtml(parameters),
            "createEmpty" => CreateEmpty(parameters),
            "complete" => CompletionRequest.Complete(parameters),
            _ => throw new InvalidOperationException($"Pedido desconhecido: \"{method}\"."),
        };
    }

    /// <summary>
    /// Lê o léxico e devolve o texto no formato do editor (com Id em todo símbolo) e a análise.
    /// O texto devolvido é o que a extensão passa a usar nos pedidos seguintes: como os Ids
    /// ficam gravados nele, o mesmo símbolo tem o mesmo Id de um pedido para o outro.
    /// </summary>
    private static JObject Open(JObject parameters)
    {
        Lexicon lexicon = ReadLexicon(parameters);

        return new JObject
        {
            ["text"] = LexiconSerializer.Serialize(lexicon),
            ["analysis"] = LexiconAnalysis.Build(lexicon),
        };
    }

    /// <summary>Aplica uma operação de edição (<c>op</c>) e devolve o texto novo e a análise.</summary>
    private static JObject Edit(JObject parameters)
    {
        Lexicon lexicon = ReadLexicon(parameters);
        JObject operation = parameters["op"] as JObject
            ?? throw new InvalidOperationException("Pedido de edição sem operação (\"op\").");

        JObject outcome = ApplyOperation(lexicon, operation);

        return new JObject
        {
            ["text"] = LexiconSerializer.Serialize(lexicon),
            ["analysis"] = LexiconAnalysis.Build(lexicon),
            ["outcome"] = outcome,
        };
    }

    /// <summary>
    /// Os números das duas perguntas que o editor faz antes de mexer num símbolo citado:
    /// renomear (citações pelo nome) e excluir (descrições com link para ele).
    /// </summary>
    private static JObject CountCitations(JObject parameters)
    {
        Lexicon lexicon = ReadLexicon(parameters);
        Guid symbolId = ReadSymbolId(parameters);

        return new JObject
        {
            ["textsCitingName"] = LexiconEditor.CountTextsCitingName(lexicon, symbolId),
            ["descriptionsCiting"] = ReferenceGraph.Build(lexicon).CountDescriptionsCiting(symbolId),
        };
    }

    private static JObject ExportHtml(JObject parameters)
    {
        return new JObject { ["html"] = HtmlExporter.Export(ReadLexicon(parameters)) };
    }

    /// <summary>O conteúdo de um arquivo <c>.lel</c> novo, ainda sem símbolos.</summary>
    private static JObject CreateEmpty(JObject parameters)
    {
        Lexicon lexicon = LexiconFile.CreateEmpty(ReadText(parameters, "name"));

        return new JObject { ["text"] = LexiconSerializer.Serialize(lexicon) };
    }

    private static JObject ApplyOperation(Lexicon lexicon, JObject operation)
    {
        string kind = ReadText(operation, "kind");
        var outcome = new JObject();

        switch (kind)
        {
            case "addSymbol":
                outcome["symbolId"] = LexiconEditor.AddSymbol(lexicon).Id.ToString();
                break;

            case "deleteSymbol":
                LexiconEditor.DeleteSymbol(lexicon, ReadSymbolId(operation));
                break;

            case "rename":
                outcome["replaced"] = LexiconEditor.RenameSymbol(
                    lexicon, ReadSymbolId(operation), ReadText(operation, "newName").Trim(),
                    updateTexts: (bool?)operation["updateTexts"] ?? false);
                break;

            case "setType":
                FindSymbol(lexicon, operation).Type = ReadSymbolType(operation);
                break;

            case "addSynonym":
                AddSynonym(FindSymbol(lexicon, operation), ReadText(operation, "text"));
                break;

            case "removeSynonym":
                RemoveAt(FindSymbol(lexicon, operation).Synonyms, operation);
                break;

            case "addDescription":
                List<Description> target = FindDescriptions(lexicon, operation);
                target.Add(new Description());
                outcome["index"] = target.Count - 1;
                break;

            case "removeDescription":
                RemoveAt(FindDescriptions(lexicon, operation), operation);
                break;

            case "setDescription":
                SetDescription(FindDescriptions(lexicon, operation), operation);
                break;

            case "unlink":
                UnlinkedTerms.Add(FindSymbol(lexicon, operation), ReadText(operation, "term"));
                break;

            case "relink":
                UnlinkedTerms.Remove(FindSymbol(lexicon, operation), ReadText(operation, "term"));
                break;

            case "prune":
                PruneUnlinkedTerms(lexicon);
                break;

            default:
                throw new InvalidOperationException($"Operação desconhecida: \"{kind}\".");
        }

        return outcome;
    }

    private static void AddSynonym(Symbol symbol, string text)
    {
        string synonym = text.Trim();
        if (synonym.Length > 0)
        {
            symbol.Synonyms.Add(synonym);
        }
    }

    private static void SetDescription(List<Description> descriptions, JObject operation)
    {
        int index = ReadIndex(operation);
        if (index >= 0 && index < descriptions.Count)
        {
            descriptions[index].Text = ReadText(operation, "text");
        }
    }

    /// <summary>Tira o item da posição <c>index</c>. Posição que não existe mais é ignorada.</summary>
    private static void RemoveAt<T>(List<T> list, JObject operation)
    {
        int index = ReadIndex(operation);
        if (index >= 0 && index < list.Count)
        {
            list.RemoveAt(index);
        }
    }

    /// <summary>O mesmo que o editor do Visual Studio faz antes de gravar: descarta termo desfeito que ficou órfão.</summary>
    private static void PruneUnlinkedTerms(Lexicon lexicon)
    {
        TermIndex index = TermIndex.Build(lexicon);

        foreach (Symbol symbol in lexicon.Symbols)
        {
            UnlinkedTerms.Prune(symbol, index);
        }
    }

    private static Lexicon ReadLexicon(JObject parameters)
    {
        string text = ReadText(parameters, "text");

        // Arquivo vazio (recém-criado pelo explorador de arquivos) é um léxico ainda sem nada.
        if (string.IsNullOrWhiteSpace(text))
        {
            return LexiconFile.CreateEmpty(ReadText(parameters, "name"));
        }

        return LexiconSerializer.Deserialize(text);
    }

    private static Symbol FindSymbol(Lexicon lexicon, JObject operation)
    {
        return lexicon.FindSymbol(ReadSymbolId(operation))
            ?? throw new InvalidOperationException("O símbolo não existe mais no léxico.");
    }

    /// <summary>A lista de noções ou a de impactos do símbolo, conforme o campo <c>field</c>.</summary>
    private static List<Description> FindDescriptions(Lexicon lexicon, JObject operation)
    {
        Symbol symbol = FindSymbol(lexicon, operation);
        string field = ReadText(operation, "field");

        return field switch
        {
            "notions" => symbol.Notions,
            "impacts" => symbol.Impacts,
            _ => throw new InvalidOperationException($"Lista desconhecida: \"{field}\"."),
        };
    }

    private static Guid ReadSymbolId(JObject source)
    {
        return Guid.TryParse(ReadText(source, "symbolId"), out Guid id)
            ? id
            : throw new InvalidOperationException("Pedido sem o Id do símbolo (\"symbolId\").");
    }

    private static SymbolType ReadSymbolType(JObject operation)
    {
        string typeName = ReadText(operation, "type");

        bool isKnownType = Enum.TryParse(typeName, ignoreCase: true, out SymbolType type)
            && Enum.IsDefined(typeof(SymbolType), type);

        return isKnownType ? type : throw new InvalidOperationException($"Tipo desconhecido: \"{typeName}\".");
    }

    private static int ReadIndex(JObject operation)
    {
        JToken? token = operation["index"];
        return token != null && token.Type == JTokenType.Integer ? (int)token : -1;
    }

    internal static string ReadText(JObject source, string property)
    {
        JToken? token = source[property];
        return token != null && token.Type == JTokenType.String ? (string)token! : "";
    }
}
