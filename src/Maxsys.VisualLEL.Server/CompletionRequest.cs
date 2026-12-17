using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.CodeAnalysis;
using Maxsys.VisualLEL.Completion;
using Maxsys.VisualLEL.Naming;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Newtonsoft.Json.Linq;

namespace Maxsys.VisualLEL.Server;

/// <summary>
/// Sugestões do léxico para o IntelliSense do C#: as mesmas do Visual Studio, calculadas com
/// as mesmas peças (o detector de "o que está sendo nomeado" e o catálogo dos <c>.lel</c>).
/// </summary>
public static class CompletionRequest
{
    /// <summary>
    /// Recebe o texto do arquivo <c>.cs</c> (<c>text</c>), a posição do cursor (<c>position</c>)
    /// e a pasta onde procurar os <c>.lel</c> (<c>folder</c>). Fora de um lugar onde se dá
    /// nome a algo, devolve a lista vazia.
    /// </summary>
    public static JObject Complete(JObject parameters)
    {
        string text = RequestHandler.ReadText(parameters, "text");
        string folder = RequestHandler.ReadText(parameters, "folder");
        int position = (int?)parameters["position"] ?? 0;

        var items = new JArray();

        SyntaxNode root = CSharpSyntaxTree.ParseText(text).GetRoot();
        IReadOnlyList<NamingConvention> conventions = DeclarationKindDetector.Detect(root, position);

        if (conventions.Count > 0 && folder.Length > 0)
        {
            // O programa atende um pedido por vez, então esperar aqui não trava mais ninguém.
            CompletionCatalog catalog = CompletionCatalogCache.GetAsync(folder).GetAwaiter().GetResult();

            foreach (CompletionEntry entry in catalog.GetEntries(conventions))
            {
                items.Add(new JObject
                {
                    ["identifier"] = entry.Identifier,
                    ["lexiconName"] = entry.LexiconName,
                    ["description"] = entry.Description,
                });
            }
        }

        return new JObject { ["items"] = items };
    }
}
