using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Maxsys.VisualLEL.Completion;
using Maxsys.VisualLEL.Naming;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.Options;
using Microsoft.CodeAnalysis.Tags;
using Microsoft.CodeAnalysis.Text;

namespace Maxsys.VisualLEL.CodeAnalysis;

/// <summary>
/// A peça que o Visual Studio consulta ao montar a lista do IntelliSense no C#. Quando o
/// cursor está num lugar onde se dá nome a algo, acrescenta à lista os símbolos dos léxicos
/// (<c>.lel</c>) da solution, escritos na convenção daquele lugar.
/// </summary>
/// <remarks>
/// O VS encontra esta classe pelo atributo <c>ExportCompletionProvider</c>: a extensão declara
/// a DLL no manifesto como componente MEF (o mecanismo de plug-ins do VS) e o Roslyn passa a
/// chamá-la junto com as peças dele. As sugestões normais continuam lá; estas só se somam.
/// </remarks>
[ExportCompletionProvider(nameof(LexiconCompletionProvider), LanguageNames.CSharp)]
[Shared]
public sealed class LexiconCompletionProvider : CompletionProvider
{
    // Chave da descrição do símbolo, guardada dentro do próprio item da lista.
    private const string DESCRIPTION_PROPERTY = "Maxsys.VisualLEL.Description";

    // O ícone do item: o Roslyn só aceita os ícones dele; este é o de "rótulo".
    private static readonly ImmutableArray<string> ItemTags = ImmutableArray.Create(WellKnownTags.Label);

    /// <summary>Digitar uma letra ou "_" abre a lista (em lugar de dar nome, o VS sozinho não abriria).</summary>
    public override bool ShouldTriggerCompletion(SourceText text, int caretPosition, CompletionTrigger trigger, OptionSet options)
    {
        return trigger.Kind == CompletionTriggerKind.Insertion
            && (char.IsLetter(trigger.Character) || trigger.Character == '_');
    }

    public override async Task ProvideCompletionsAsync(CompletionContext context)
    {
        string? lexiconFolder = FindLexiconFolder(context.Document.Project);
        if (lexiconFolder == null)
        {
            return;
        }

        SyntaxNode? root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root == null)
        {
            return;
        }

        IReadOnlyList<NamingConvention> conventions = DeclarationKindDetector.Detect(root, context.Position);
        if (conventions.Count == 0)
        {
            return;
        }

        CompletionCatalog catalog = await WaitAsync(CompletionCatalogCache.GetAsync(lexiconFolder), context.CancellationToken)
            .ConfigureAwait(false);

        foreach (CompletionEntry entry in catalog.GetEntries(conventions))
        {
            ImmutableDictionary<string, string> properties =
                ImmutableDictionary<string, string>.Empty.Add(DESCRIPTION_PROPERTY, entry.Description);

            context.AddItem(CompletionItem.Create(
                displayText: entry.Identifier,
                properties: properties,
                tags: ItemTags,
                inlineDescription: entry.LexiconName));
        }
    }

    /// <summary>O texto do painel ao lado da lista, quando o item está selecionado.</summary>
    public override Task<CompletionDescription?> GetDescriptionAsync(
        Document document, CompletionItem item, CancellationToken cancellationToken)
    {
        string text = item.Properties.TryGetValue(DESCRIPTION_PROPERTY, out string? description) ? description : "";
        return Task.FromResult<CompletionDescription?>(CompletionDescription.FromText(text));
    }

    /// <summary>
    /// A pasta onde procurar os <c>.lel</c>: a da solution; sem solution (projeto aberto
    /// sozinho), a do projeto.
    /// </summary>
    private static string? FindLexiconFolder(Project project)
    {
        string? anchorFile = project.Solution.FilePath ?? project.FilePath;
        if (string.IsNullOrEmpty(anchorFile))
        {
            return null;
        }

        string? folder = Path.GetDirectoryName(anchorFile);
        return string.IsNullOrEmpty(folder) ? null : folder;
    }

    /// <summary>
    /// Espera a tarefa, mas desiste se o VS cancelar o pedido (o usuário continuou digitando):
    /// a leitura dos léxicos segue em segundo plano e fica pronta para a próxima tecla.
    /// </summary>
    private static async Task<CompletionCatalog> WaitAsync(Task<CompletionCatalog> task, CancellationToken cancellationToken)
    {
        if (!task.IsCompleted)
        {
            await Task.WhenAny(task, Task.Delay(Timeout.Infinite, cancellationToken)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }

        return await task.ConfigureAwait(false);
    }
}
