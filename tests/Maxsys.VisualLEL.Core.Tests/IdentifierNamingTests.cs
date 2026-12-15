using Maxsys.VisualLEL.Naming;
using Xunit;

namespace Maxsys.VisualLEL.Tests;

public class IdentifierNamingTests
{
    [Theory]
    [InlineData(NamingConvention.PascalCase, "ParedeDeFogo")]
    [InlineData(NamingConvention.InterfacePascalCase, "IParedeDeFogo")]
    [InlineData(NamingConvention.CamelCase, "paredeDeFogo")]
    [InlineData(NamingConvention.UnderscoreCamelCase, "_paredeDeFogo")]
    [InlineData(NamingConvention.UpperSnakeCase, "PAREDE_DE_FOGO")]
    public void Each_convention_writes_the_term_its_own_way(NamingConvention convention, string expected)
    {
        Assert.Equal(expected, IdentifierNaming.ToIdentifier("Parede de fogo", convention));
    }

    [Theory]
    [InlineData("Combustão", "Combustao")]
    [InlineData("ação de emergência", "AcaoDeEmergencia")]
    [InlineData("Ponto de água", "PontoDeAgua")]
    public void Accents_are_removed(string term, string expected)
    {
        Assert.Equal(expected, IdentifierNaming.ToIdentifier(term, NamingConvention.PascalCase));
    }

    [Theory]
    [InlineData("guarda-chuva", "GuardaChuva")]
    [InlineData("entrada/saída", "EntradaSaida")]
    [InlineData("  nota   fiscal  ", "NotaFiscal")]
    [InlineData("Sr. João (titular)", "SrJoaoTitular")]
    public void Punctuation_and_spaces_split_words_and_disappear(string term, string expected)
    {
        Assert.Equal(expected, IdentifierNaming.ToIdentifier(term, NamingConvention.PascalCase));
    }

    [Fact]
    public void Only_the_first_letter_of_each_word_changes()
    {
        Assert.Equal("NotaFiscalNFe", IdentifierNaming.ToIdentifier("nota fiscal NFe", NamingConvention.PascalCase));
        Assert.Equal("notaFiscalNFe", IdentifierNaming.ToIdentifier("Nota fiscal NFe", NamingConvention.CamelCase));
        Assert.Equal("NOTA_FISCAL_NFE", IdentifierNaming.ToIdentifier("nota fiscal NFe", NamingConvention.UpperSnakeCase));
    }

    [Theory]
    [InlineData(NamingConvention.PascalCase, "_3Vias")]
    [InlineData(NamingConvention.CamelCase, "_3Vias")]
    [InlineData(NamingConvention.UpperSnakeCase, "_3_VIAS")]
    [InlineData(NamingConvention.UnderscoreCamelCase, "_3Vias")]
    [InlineData(NamingConvention.InterfacePascalCase, "I3Vias")]
    public void Leading_digit_gets_an_underscore_when_needed(NamingConvention convention, string expected)
    {
        Assert.Equal(expected, IdentifierNaming.ToIdentifier("3 vias", convention));
    }

    [Fact]
    public void Reserved_word_in_camel_case_gets_at_sign()
    {
        Assert.Equal("@base", IdentifierNaming.ToIdentifier("Base", NamingConvention.CamelCase));
        Assert.Equal("@event", IdentifierNaming.ToIdentifier("Event", NamingConvention.CamelCase));
    }

    [Fact]
    public void Reserved_word_is_fine_in_the_other_conventions()
    {
        Assert.Equal("Base", IdentifierNaming.ToIdentifier("Base", NamingConvention.PascalCase));
        Assert.Equal("_base", IdentifierNaming.ToIdentifier("Base", NamingConvention.UnderscoreCamelCase));
        Assert.Equal("baseDeDados", IdentifierNaming.ToIdentifier("Base de dados", NamingConvention.CamelCase));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("???")]
    [InlineData("-")]
    public void Term_without_letters_or_digits_gives_no_identifier(string term)
    {
        Assert.Null(IdentifierNaming.ToIdentifier(term, NamingConvention.PascalCase));
        Assert.Null(IdentifierNaming.ToIdentifier(term, NamingConvention.UnderscoreCamelCase));
    }
}
