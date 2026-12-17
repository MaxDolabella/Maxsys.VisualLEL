using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Maxsys.VisualLEL.Linking;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Export;

/// <summary>
/// Gera o léxico como uma página HTML única, para quem não tem o Visual Studio. A página não
/// depende de nada externo (o estilo vai dentro dela) e os links entre símbolos são âncoras
/// da própria página, calculados pelas mesmas regras do editor.
/// </summary>
public static class HtmlExporter
{
    private const string UNNAMED = "(sem nome)";
    private const string DEFAULT_TITLE = "Léxico";

    // O estilo acompanha o tema claro/escuro de quem abre a página.
    private const string STYLE = @"
:root { color-scheme: light dark; --text: #1e1e1e; --muted: #6d6d6d; --line: #d6d6d6; --panel: #f5f5f5; --link: #0e70c0; --bg: #ffffff; }
@media (prefers-color-scheme: dark) {
  :root { --text: #f1f1f1; --muted: #9d9d9d; --line: #3d3d3d; --panel: #181818; --link: #9cb8f5; --bg: #1f1f1f; }
}
* { box-sizing: border-box; }
body { margin: 0; font: 14px/1.5 'Segoe UI', system-ui, sans-serif; color: var(--text); background: var(--bg); }
a { color: var(--link); }
nav { position: fixed; top: 0; bottom: 0; left: 0; width: 260px; overflow-y: auto; padding: 16px; background: var(--panel); border-right: 1px solid var(--line); }
nav input { width: 100%; padding: 7px 10px; margin-bottom: 10px; border: 1px solid var(--line); border-radius: 4px; background: var(--bg); color: var(--text); font: inherit; }
nav ul { list-style: none; margin: 0; padding: 0; }
nav a { display: block; padding: 4px 8px; border-radius: 4px; text-decoration: none; color: var(--text); }
nav a:hover { background: var(--line); }
main { margin-left: 260px; padding: 24px 32px 80vh; max-width: 760px; }
header h1 { margin: 0 0 4px; font-size: 26px; }
header p { margin: 0 0 8px; color: var(--muted); }
section { padding: 22px 0; border-top: 1px solid var(--line); }
section:target h2 { text-decoration: underline; text-decoration-color: var(--link); }
h2 { margin: 0 0 6px; font-size: 20px; }
h3 { margin: 16px 0 4px; font-size: 11px; letter-spacing: .04em; text-transform: uppercase; color: var(--muted); }
.type { display: inline-block; padding: 1px 10px; border: 1px solid var(--line); border-radius: 10px; font-size: 11px; }
.synonyms, .empty { color: var(--muted); margin: 6px 0 0; }
section ul { margin: 0; padding-left: 20px; }
section li { margin-bottom: 4px; white-space: pre-line; }
.cited-by a { margin-right: 10px; }
@media (max-width: 700px), print {
  nav { display: none; }
  main { margin-left: 0; padding-bottom: 24px; }
}
";

    // Filtro do índice: esconde os itens que não contêm o que foi digitado.
    private const string SCRIPT = @"
document.getElementById('filtro').addEventListener('input', function () {
  var termo = this.value.toLowerCase();
  document.querySelectorAll('nav li').forEach(function (item) {
    item.hidden = item.dataset.busca.indexOf(termo) < 0;
  });
});
";

    public static string Export(Lexicon lexicon)
    {
        List<Symbol> symbols = lexicon.GetSymbolsInOrder();
        TermIndex index = TermIndex.Build(lexicon);
        ReferenceGraph graph = ReferenceGraph.Build(lexicon);

        string title = string.IsNullOrWhiteSpace(lexicon.Name) ? DEFAULT_TITLE : lexicon.Name.Trim();

        var html = new StringBuilder();
        html.AppendLine("<!DOCTYPE html>");
        html.AppendLine("<html lang=\"pt-BR\">");
        html.AppendLine("<head>");
        html.AppendLine("<meta charset=\"utf-8\">");
        html.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        html.AppendLine($"<title>{Encode(title)}</title>");
        html.AppendLine($"<style>{STYLE}</style>");
        html.AppendLine("</head>");
        html.AppendLine("<body>");

        AppendIndex(html, symbols);

        html.AppendLine("<main>");
        html.AppendLine("<header>");
        html.AppendLine($"<h1>{Encode(title)}</h1>");

        if (!string.IsNullOrWhiteSpace(lexicon.Description))
        {
            html.AppendLine($"<p>{Encode(lexicon.Description.Trim())}</p>");
        }

        html.AppendLine($"<p>{CountLabel(symbols.Count)}</p>");
        html.AppendLine("</header>");

        foreach (Symbol symbol in symbols)
        {
            AppendSymbol(html, symbol, lexicon, index, graph);
        }

        html.AppendLine("</main>");
        html.AppendLine($"<script>{SCRIPT}</script>");
        html.AppendLine("</body>");
        html.AppendLine("</html>");

        return html.ToString();
    }

    private static string CountLabel(int count)
    {
        return count == 1 ? "1 símbolo" : count + " símbolos";
    }

    /// <summary>A coluna da esquerda: caixa de filtro e um link para cada símbolo.</summary>
    private static void AppendIndex(StringBuilder html, List<Symbol> symbols)
    {
        html.AppendLine("<nav>");
        html.AppendLine("<input id=\"filtro\" type=\"search\" placeholder=\"Buscar símbolo…\" aria-label=\"Buscar símbolo\">");
        html.AppendLine("<ul>");

        foreach (Symbol symbol in symbols)
        {
            // O filtro procura no nome e nos sinônimos.
            string searchText = string.Join(" ", new[] { symbol.Name }.Concat(symbol.Synonyms)).ToLowerInvariant();

            html.AppendLine(
                $"<li data-busca=\"{Encode(searchText)}\"><a href=\"#{Anchor(symbol.Id)}\">{Encode(DisplayName(symbol))}</a></li>");
        }

        html.AppendLine("</ul>");
        html.AppendLine("</nav>");
    }

    private static void AppendSymbol(StringBuilder html, Symbol symbol, Lexicon lexicon, TermIndex index, ReferenceGraph graph)
    {
        html.AppendLine($"<section id=\"{Anchor(symbol.Id)}\">");
        html.AppendLine($"<h2>{Encode(DisplayName(symbol))}</h2>");

        if (symbol.Type != SymbolType.Unclassified)
        {
            html.AppendLine($"<span class=\"type\">{Encode(TypeLabel(symbol.Type))}</span>");
        }

        if (symbol.Synonyms.Count > 0)
        {
            html.AppendLine($"<p class=\"synonyms\">Também: {Encode(string.Join(", ", symbol.Synonyms))}</p>");
        }

        AppendDescriptions(html, "Noções", "Nenhuma noção.", symbol.Notions, symbol, index);
        AppendDescriptions(html, "Impactos", "Nenhum impacto.", symbol.Impacts, symbol, index);
        AppendCitedBy(html, symbol, lexicon, graph);

        html.AppendLine("</section>");
    }

    private static void AppendDescriptions(
        StringBuilder html, string heading, string emptyText, List<Description> descriptions, Symbol owner, TermIndex index)
    {
        html.AppendLine($"<h3>{heading}</h3>");

        if (descriptions.Count == 0)
        {
            html.AppendLine($"<p class=\"empty\">{emptyText}</p>");
            return;
        }

        html.AppendLine("<ul>");

        foreach (Description description in descriptions)
        {
            html.AppendLine($"<li>{LinkedText(description, owner, index)}</li>");
        }

        html.AppendLine("</ul>");
    }

    /// <summary>O texto com os trechos que citam outros símbolos trocados por links.</summary>
    private static string LinkedText(Description description, Symbol owner, TermIndex index)
    {
        string text = description.Text ?? "";
        var html = new StringBuilder();
        int position = 0;

        // Só "Link" vira link: o próprio símbolo e os links desfeitos à mão ficam como texto comum.
        IEnumerable<TermMatch> links = SymbolLocator.Locate(text, index, owner.Id, UnlinkedTerms.GetKeys(owner))
            .Where(match => match.Kind == MatchKind.Link);

        foreach (TermMatch link in links)
        {
            html.Append(Encode(text.Substring(position, link.Start - position)));
            html.Append($"<a href=\"#{Anchor(link.SymbolId)}\">{Encode(text.Substring(link.Start, link.Length))}</a>");
            position = link.End;
        }

        html.Append(Encode(text.Substring(position)));
        return html.ToString();
    }

    private static void AppendCitedBy(StringBuilder html, Symbol symbol, Lexicon lexicon, ReferenceGraph graph)
    {
        IReadOnlyCollection<Guid> citingIds = graph.GetReferencedBy(symbol.Id);

        List<Symbol> citing = lexicon.GetSymbolsInOrder()
            .Where(candidate => citingIds.Contains(candidate.Id))
            .ToList();

        html.AppendLine("<h3>Referenciado por</h3>");

        if (citing.Count == 0)
        {
            html.AppendLine("<p class=\"empty\">Ninguém.</p>");
            return;
        }

        IEnumerable<string> links = citing.Select(candidate =>
            $"<a href=\"#{Anchor(candidate.Id)}\">{Encode(DisplayName(candidate))}</a>");

        html.AppendLine($"<p class=\"cited-by\">{string.Join(" ", links)}</p>");
    }

    private static string DisplayName(Symbol symbol)
    {
        return string.IsNullOrWhiteSpace(symbol.Name) ? UNNAMED : symbol.Name;
    }

    private static string TypeLabel(SymbolType type)
    {
        switch (type)
        {
            case SymbolType.Subject: return "Sujeito";
            case SymbolType.Object: return "Objeto";
            case SymbolType.Verb: return "Verbo";
            case SymbolType.State: return "Estado";
            default: return "Não classificado";
        }
    }

    /// <summary>O id da âncora de um símbolo. Começa por letra porque o Guid pode começar por dígito.</summary>
    private static string Anchor(Guid symbolId)
    {
        return "s-" + symbolId.ToString("N");
    }

    /// <summary>
    /// Troca os caracteres especiais do HTML: todo texto do léxico passa por aqui. Os acentos
    /// ficam como estão, porque a página é gravada em UTF-8.
    /// </summary>
    private static string Encode(string text)
    {
        // O "&" precisa ser o primeiro, senão os "&" das outras trocas seriam trocados de novo.
        return text
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;");
    }
}
