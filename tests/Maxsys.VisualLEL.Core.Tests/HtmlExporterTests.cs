using System;
using Maxsys.VisualLEL.Export;
using Maxsys.VisualLEL.Model;
using Xunit;
using static Maxsys.VisualLEL.Tests.TestLexicons;

namespace Maxsys.VisualLEL.Tests;

public class HtmlExporterTests
{
    private static string Anchor(Symbol symbol) => "s-" + symbol.Id.ToString("N");

    private static Lexicon Fire()
    {
        var lexicon = new Lexicon { Name = "Combate a incêndio", Description = "Vocabulário da brigada." };
        lexicon.Add("Parede", notion: "Estrutura.", impact: "Contém o Fogo.");
        lexicon.Add("Fogo", notion: "Consome a Parede.", impact: "Queima.");
        lexicon.Add("Parede de fogo", notion: "A parede de fogo é feita de Fogo.", impact: "Bloqueia.");
        return lexicon;
    }

    [Fact]
    public void Page_has_title_description_and_symbol_count()
    {
        string html = HtmlExporter.Export(Fire());

        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("<title>Combate a incêndio</title>", html);
        Assert.Contains("<h1>Combate a incêndio</h1>", html);
        Assert.Contains("<p>Vocabulário da brigada.</p>", html);
        Assert.Contains("<p>3 símbolos</p>", html);
    }

    [Fact]
    public void Lexicon_without_name_gets_a_default_title()
    {
        string html = HtmlExporter.Export(new Lexicon());

        Assert.Contains("<h1>Léxico</h1>", html);
        Assert.Contains("<p>0 símbolos</p>", html);
    }

    [Fact]
    public void Each_symbol_has_a_section_and_an_index_entry_in_alphabetical_order()
    {
        Lexicon lexicon = Fire();
        string html = HtmlExporter.Export(lexicon);

        foreach (Symbol symbol in lexicon.Symbols)
        {
            Assert.Contains($"<section id=\"{Anchor(symbol)}\">", html);
            Assert.Contains($"<a href=\"#{Anchor(symbol)}\">{symbol.Name}</a></li>", html);
        }

        int fire = html.IndexOf("<h2>Fogo</h2>", StringComparison.Ordinal);
        int wall = html.IndexOf("<h2>Parede</h2>", StringComparison.Ordinal);
        int fireWall = html.IndexOf("<h2>Parede de fogo</h2>", StringComparison.Ordinal);

        Assert.True(fire >= 0 && fire < wall && wall < fireWall);
    }

    [Fact]
    public void Cited_symbols_become_links_to_their_sections()
    {
        Lexicon lexicon = Fire();
        string html = HtmlExporter.Export(lexicon);

        Assert.Contains($"<li>Consome a <a href=\"#{Anchor(lexicon.Get("Parede"))}\">Parede</a>.</li>", html);
        Assert.Contains($"<li>Contém o <a href=\"#{Anchor(lexicon.Get("Fogo"))}\">Fogo</a>.</li>", html);
    }

    [Fact]
    public void Own_name_is_not_a_link_and_the_longest_term_wins()
    {
        Lexicon lexicon = Fire();
        string html = HtmlExporter.Export(lexicon);

        // "parede de fogo" dentro de "Parede de fogo" é o próprio símbolo; só o "Fogo" do fim vira link.
        Assert.Contains(
            $"<li>A parede de fogo é feita de <a href=\"#{Anchor(lexicon.Get("Fogo"))}\">Fogo</a>.</li>", html);
    }

    [Fact]
    public void Link_undone_by_hand_stays_plain_text()
    {
        Lexicon lexicon = Fire();
        Description notion = lexicon.Get("Fogo").Notions[0];
        notion.Unlinked.Add(new TextSpan(notion.Text.IndexOf("Parede", StringComparison.Ordinal), "Parede".Length));

        string html = HtmlExporter.Export(lexicon);

        Assert.Contains("<li>Consome a Parede.</li>", html);
    }

    [Fact]
    public void Cited_by_lists_who_cites_the_symbol()
    {
        Lexicon lexicon = Fire();
        string html = HtmlExporter.Export(lexicon);

        string fireSection = Section(html, lexicon.Get("Fogo"));

        Assert.Contains(
            $"<p class=\"cited-by\"><a href=\"#{Anchor(lexicon.Get("Parede"))}\">Parede</a> " +
            $"<a href=\"#{Anchor(lexicon.Get("Parede de fogo"))}\">Parede de fogo</a></p>",
            fireSection);

        Assert.Contains("<p class=\"empty\">Ninguém.</p>", Section(html, lexicon.Get("Parede de fogo")));
    }

    [Fact]
    public void Type_and_synonyms_appear_only_when_present()
    {
        var lexicon = new Lexicon();
        Symbol wall = lexicon.Add("Parede", notion: "Estrutura.", impact: "Separa.");
        wall.Type = SymbolType.Object;
        wall.Synonyms.Add("Paredes");
        wall.Synonyms.Add("Muro");
        Symbol fire = lexicon.Add("Fogo");

        string html = HtmlExporter.Export(lexicon);

        Assert.Contains("<span class=\"type\">Objeto</span>", Section(html, wall));
        Assert.Contains("<p class=\"synonyms\">Também: Paredes, Muro</p>", Section(html, wall));
        Assert.Contains("data-busca=\"parede paredes muro\"", html);

        Assert.DoesNotContain("class=\"type\"", Section(html, fire));
        Assert.DoesNotContain("class=\"synonyms\"", Section(html, fire));
        Assert.Contains("<p class=\"empty\">Nenhuma noção.</p>", Section(html, fire));
        Assert.Contains("<p class=\"empty\">Nenhum impacto.</p>", Section(html, fire));
    }

    [Fact]
    public void Text_from_the_lexicon_is_html_encoded()
    {
        var lexicon = new Lexicon { Name = "A & B" };
        Symbol symbol = lexicon.Add("<script>alert(1)</script>", notion: "Se x < y, então \"z\".", impact: "Nada.");
        symbol.Synonyms.Add("a\"b");

        string html = HtmlExporter.Export(lexicon);

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("<h2>&lt;script&gt;alert(1)&lt;/script&gt;</h2>", html);
        Assert.Contains("<h1>A &amp; B</h1>", html);
        Assert.Contains("Se x &lt; y, então &quot;z&quot;.", html);
        Assert.Contains("a&quot;b", html);
    }

    [Fact]
    public void Unnamed_symbol_gets_a_placeholder_name()
    {
        var lexicon = new Lexicon();
        lexicon.Add("  ");

        Assert.Contains("<h2>(sem nome)</h2>", HtmlExporter.Export(lexicon));
    }

    /// <summary>O trecho da página que é a seção de um símbolo.</summary>
    private static string Section(string html, Symbol symbol)
    {
        int start = html.IndexOf($"<section id=\"{Anchor(symbol)}\">", StringComparison.Ordinal);
        int end = html.IndexOf("</section>", start, StringComparison.Ordinal);
        return html.Substring(start, end - start);
    }
}
