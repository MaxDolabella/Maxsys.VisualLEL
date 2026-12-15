using System.Linq;
using Maxsys.VisualLEL.Text;
using Xunit;

namespace Maxsys.VisualLEL.Tests;

public class TextNormalizerTests
{
    [Theory]
    [InlineData("Ação", "ACAO")]
    [InlineData("PAREDE", "PAREDE")]
    [InlineData("Ão", "AO")] // letra + til combinante
    [InlineData("", "")]
    public void Normalize_ignores_case_and_accents(string input, string expected)
    {
        Assert.Equal(expected, TextNormalizer.Normalize(input));
    }
}

public class WordTokenizerTests
{
    [Theory]
    [InlineData("a parede de fogo", new[] { "a", "parede", "de", "fogo" })]
    [InlineData("guarda-chuva aberto", new[] { "guarda-chuva", "aberto" })]
    [InlineData("fogo - amigo", new[] { "fogo", "amigo" })]
    [InlineData("-fogo-", new[] { "fogo" })]
    [InlineData("fogo--amigo", new[] { "fogo", "amigo" })]
    [InlineData("Fogo, parede; (brigadista).", new[] { "Fogo", "parede", "brigadista" })]
    [InlineData("parede\r\nde fogo", new[] { "parede", "de", "fogo" })]
    [InlineData("fogo 🔥 alto", new[] { "fogo", "alto" })]
    [InlineData("sala 101", new[] { "sala", "101" })]
    [InlineData("", new string[0])]
    [InlineData("  ... ", new string[0])]
    public void Tokenize_splits_words(string text, string[] expected)
    {
        var words = WordTokenizer.Tokenize(text).Select(token => text.Substring(token.Start, token.Length));

        Assert.Equal(expected, words);
    }

    [Fact]
    public void Tokenize_keeps_original_positions_with_decomposed_accents()
    {
        string text = "ação forte"; // "ação" com os acentos soltos + " forte"

        var tokens = WordTokenizer.Tokenize(text);

        Assert.Equal(2, tokens.Count);
        Assert.Equal(0, tokens[0].Start);
        Assert.Equal(6, tokens[0].Length);
        Assert.Equal("ACAO", tokens[0].Normalized);
        Assert.Equal(7, tokens[1].Start);
    }

    [Fact]
    public void Tokenize_keeps_hyphen_in_normalized_word()
    {
        var tokens = WordTokenizer.Tokenize("Guarda-Chuva");

        Assert.Equal("GUARDA-CHUVA", Assert.Single(tokens).Normalized);
    }
}
