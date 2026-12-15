using System.Collections.Generic;
using Maxsys.VisualLEL.Naming;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Maxsys.VisualLEL.CodeAnalysis.Tests;

/// <summary>
/// Em cada trecho de código, a barra <c>|</c> marca onde está o cursor. O código fica
/// incompleto de propósito: é assim que ele está enquanto a pessoa digita.
/// </summary>
public class DeclarationKindDetectorTests
{
    private static IReadOnlyList<NamingConvention> Detect(string codeWithCaret)
    {
        int position = codeWithCaret.IndexOf('|');
        string code = codeWithCaret.Remove(position, 1);

        SyntaxNode root = CSharpSyntaxTree.ParseText(code).GetRoot();
        return DeclarationKindDetector.Detect(root, position);
    }

    private static void AssertConventions(string codeWithCaret, params NamingConvention[] expected)
    {
        Assert.Equal(expected, Detect(codeWithCaret));
    }

    // ----- Tipos -----

    [Theory]
    [InlineData("class Par|")]
    [InlineData("public sealed class Par|")]
    [InlineData("struct Par|")]
    [InlineData("record Par|")]
    [InlineData("record struct Par|")]
    [InlineData("enum Par|")]
    [InlineData("class Par| { }")]
    [InlineData("namespace N { class Par| }")]
    [InlineData("class Fora { class Par| }")]
    [InlineData("delegate void Par|")]
    public void Type_name_is_PascalCase(string code)
    {
        AssertConventions(code, NamingConvention.PascalCase);
    }

    [Theory]
    [InlineData("interface Par|")]
    [InlineData("public interface IPar|")]
    public void Interface_name_is_I_PascalCase(string code)
    {
        AssertConventions(code, NamingConvention.InterfacePascalCase);
    }

    [Theory]
    [InlineData("class |", NamingConvention.PascalCase)]
    [InlineData("public struct |", NamingConvention.PascalCase)]
    [InlineData("enum |", NamingConvention.PascalCase)]
    [InlineData("record |", NamingConvention.PascalCase)]
    [InlineData("interface |", NamingConvention.InterfacePascalCase)]
    [InlineData("namespace |", NamingConvention.PascalCase)]
    public void Right_after_the_keyword_nothing_typed_yet(string code, NamingConvention expected)
    {
        AssertConventions(code, expected);
    }

    [Theory]
    [InlineData("namespace Par|")]
    [InlineData("namespace Empresa.Par|")]
    [InlineData("namespace Empresa.Par|;")]
    [InlineData("namespace Empresa.Par| { }")]
    public void Namespace_name_is_PascalCase(string code)
    {
        AssertConventions(code, NamingConvention.PascalCase);
    }

    [Fact]
    public void Enum_member_is_PascalCase()
    {
        AssertConventions("enum E { Par| }", NamingConvention.PascalCase);
        AssertConventions("enum E { A, Par| }", NamingConvention.PascalCase);
    }

    // ----- Membros -----

    [Theory]
    [InlineData("class C { public void Par|() { } }")]
    [InlineData("class C { public void Par| }")]
    [InlineData("class C { void Par| }")]
    [InlineData("class C { private void Par| }")]
    [InlineData("class C { public string Par| { get; set; } }")]
    [InlineData("class C { public string Par| }")]
    [InlineData("class C { internal string Par| }")]
    [InlineData("class C { protected string Par|; }")]
    [InlineData("class C { public event System.EventHandler Par|; }")]
    [InlineData("class C { public event System.EventHandler Par| { add { } remove { } } }")]
    [InlineData("class C { private static readonly string Par| }")]
    [InlineData("class C { static readonly string Par| = \"x\"; }")]
    [InlineData("interface I { string Par| }")]
    public void Member_visible_outside_or_surely_not_a_field_is_PascalCase(string code)
    {
        AssertConventions(code, NamingConvention.PascalCase);
    }

    [Theory]
    [InlineData("class C { private readonly string _par| }")]
    [InlineData("class C { readonly string par|; }")]
    public void Readonly_private_field_is_underscore_camelCase(string code)
    {
        AssertConventions(code, NamingConvention.UnderscoreCamelCase);
    }

    [Theory]
    [InlineData("class C { private string Par| }")]
    [InlineData("class C { string par| }")]
    [InlineData("class C { private string _par|; }")]
    [InlineData("class C { private static string par| }")]
    public void Private_member_that_may_be_field_or_method_offers_both(string code)
    {
        AssertConventions(code, NamingConvention.UnderscoreCamelCase, NamingConvention.PascalCase);
    }

    [Theory]
    [InlineData("class C { private const int PAR| }")]
    [InlineData("class C { public const string PAR| = \"x\"; }")]
    [InlineData("class C { void M() { const int PAR| } }")]
    public void Const_is_UPPER_SNAKE_CASE(string code)
    {
        AssertConventions(code, NamingConvention.UpperSnakeCase);
    }

    // ----- Variáveis e parâmetros -----

    [Theory]
    [InlineData("class C { void M() { var par| } }")]
    [InlineData("class C { void M() { int par| } }")]
    [InlineData("class C { void M() { Foo par|; } }")]
    [InlineData("class C { void M() { var par| = 1; } }")]
    [InlineData("class C { void M() { int a, par| } }")]
    [InlineData("class C { void M() { foreach (var par| in itens) { } } }")]
    [InlineData("class C { void M() { for (int par| = 0; ; ) { } } }")]
    [InlineData("class C { void M() { using (var par| = Abrir()) { } } }")]
    [InlineData("class C { void M() { try { } catch (System.Exception par|) { } } }")]
    [InlineData("class C { void M() { if (x is Foo par|) { } } }")]
    [InlineData("class C { void M() { F(out var par|); } }")]
    [InlineData("class C { void M() { var q = from par| in itens select 1; } }")]
    [InlineData("class C { void M(string par|) { } }")]
    [InlineData("class C { void M(string a, int par|) { } }")]
    [InlineData("class C { C(string par|) { } }")]
    [InlineData("class C(string par|) { }")]
    [InlineData("class C { void M() { void Local(int par|) { } } }")]
    public void Local_and_parameter_are_camelCase(string code)
    {
        AssertConventions(code, NamingConvention.CamelCase);
    }

    [Theory]
    [InlineData("record Pessoa(string Par|);")]
    [InlineData("record Pessoa(string Nome, int Par|)")]
    public void Positional_record_parameter_is_PascalCase(string code)
    {
        AssertConventions(code, NamingConvention.PascalCase);
    }

    [Fact]
    public void Local_function_is_PascalCase()
    {
        AssertConventions("class C { void M() { void Par|() { } } }", NamingConvention.PascalCase);
    }

    // ----- Onde NÃO se dá nome a nada -----

    [Theory]
    [InlineData("class C { void M() { par| } }")]
    [InlineData("class C { void M() { x = par|; } }")]
    [InlineData("class C { void M() { F(par|); } }")]
    [InlineData("class C { void M() { obj.Par| } }")]
    [InlineData("class C { void M() { new Par| } }")]
    [InlineData("class C { void M() { var x = \"par|\"; } }")]
    [InlineData("class C { void M() { // par|\n } }")]
    [InlineData("class C { void M() { /* class | */ } }")]
    [InlineData("class C : Par|")]
    [InlineData("class C<T> where T : class |")]
    [InlineData("class C { Par| }")]
    [InlineData("class C { public Par| }")]
    [InlineData("class C { List<Par|> x; }")]
    [InlineData("class C { void M() { var | } }")]
    [InlineData("using Sys|")]
    [InlineData("|class C { }")]
    [InlineData("class C { void M() { return | } }")]
    public void Not_a_naming_position(string code)
    {
        Assert.Empty(Detect(code));
    }

    [Fact]
    public void Caret_in_the_middle_of_the_name_still_counts()
    {
        AssertConventions("class Pa|rede { }", NamingConvention.PascalCase);
    }
}
