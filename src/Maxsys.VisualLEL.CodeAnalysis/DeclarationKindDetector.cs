using System;
using System.Collections.Generic;
using Maxsys.VisualLEL.Naming;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Maxsys.VisualLEL.CodeAnalysis;

/// <summary>
/// Olha o código em volta do cursor e responde: "aqui está sendo dado nome a quê?".
/// A resposta vem como a lista de convenções em que o léxico deve ser sugerido; lista vazia
/// quer dizer "aqui não se está dando nome a nada".
/// </summary>
/// <remarks>
/// O código é analisado enquanto está sendo digitado, portanto quase sempre incompleto. O
/// Roslyn monta a árvore mesmo assim (ex.: <c>var par</c> sem ponto e vírgula já é uma
/// declaração de variável), e é dessa árvore que as respostas saem.
/// </remarks>
public static class DeclarationKindDetector
{
    private static readonly IReadOnlyList<NamingConvention> None = Array.Empty<NamingConvention>();

    private static readonly IReadOnlyList<NamingConvention> Pascal = new[] { NamingConvention.PascalCase };

    private static readonly IReadOnlyList<NamingConvention> Interface = new[] { NamingConvention.InterfacePascalCase };

    private static readonly IReadOnlyList<NamingConvention> Camel = new[] { NamingConvention.CamelCase };

    private static readonly IReadOnlyList<NamingConvention> UnderscoreCamel = new[] { NamingConvention.UnderscoreCamelCase };

    private static readonly IReadOnlyList<NamingConvention> UpperSnake = new[] { NamingConvention.UpperSnakeCase };

    // "private string Par" ainda pode virar campo (_paredeDeFogo) ou método/propriedade (ParedeDeFogo).
    private static readonly IReadOnlyList<NamingConvention> PrivateMember = new[]
    {
        NamingConvention.UnderscoreCamelCase,
        NamingConvention.PascalCase,
    };

    /// <param name="root">Raiz da árvore de sintaxe do arquivo.</param>
    /// <param name="position">Posição do cursor no texto.</param>
    public static IReadOnlyList<NamingConvention> Detect(SyntaxNode root, int position)
    {
        if (position <= 0 || position > root.FullSpan.End)
        {
            return None;
        }

        int lastTypedPosition = position - 1;
        SyntaxToken token = root.FindToken(lastTypedPosition);

        // Caso 1: o cursor está encostado num nome que já começou a ser digitado ("class Par|").
        if (token.Span.Contains(lastTypedPosition))
        {
            return token.IsKind(SyntaxKind.IdentifierToken) ? FromIdentifier(token) : None;
        }

        // Caso 2: nada digitado ainda, só espaço depois de uma palavra-chave ("class |").
        // Comentário entre a palavra-chave e o cursor não conta como "só espaço".
        SyntaxTrivia trivia = root.FindTrivia(lastTypedPosition);
        bool isBlank = trivia.IsKind(SyntaxKind.WhitespaceTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia);
        if (!isBlank)
        {
            return None;
        }

        // O espaço pode pertencer ao token seguinte; nesse caso o que interessa é o anterior.
        SyntaxToken previousToken = token.SpanStart >= position ? token.GetPreviousToken() : token;
        return FromKeyword(previousToken);
    }

    /// <summary>O cursor está logo depois de uma palavra-chave que pede um nome.</summary>
    private static IReadOnlyList<NamingConvention> FromKeyword(SyntaxToken keyword)
    {
        switch (keyword.Kind())
        {
            case SyntaxKind.InterfaceKeyword:
                return keyword.Parent is InterfaceDeclarationSyntax ? Interface : None;

            // "where T : class" também tem a palavra "class", mas não declara nada: daí o teste do pai.
            case SyntaxKind.ClassKeyword:
            case SyntaxKind.StructKeyword:
            case SyntaxKind.RecordKeyword:
            case SyntaxKind.EnumKeyword:
                return keyword.Parent is BaseTypeDeclarationSyntax ? Pascal : None;

            case SyntaxKind.NamespaceKeyword:
                return keyword.Parent is BaseNamespaceDeclarationSyntax ? Pascal : None;

            default:
                return None;
        }
    }

    /// <summary>O cursor está num identificador; decide pelo papel dele na árvore.</summary>
    private static IReadOnlyList<NamingConvention> FromIdentifier(SyntaxToken identifier)
    {
        switch (identifier.Parent)
        {
            case InterfaceDeclarationSyntax declaration when declaration.Identifier == identifier:
                return Interface;

            // Classe, struct, record e enum.
            case BaseTypeDeclarationSyntax declaration when declaration.Identifier == identifier:
                return Pascal;

            case DelegateDeclarationSyntax declaration when declaration.Identifier == identifier:
                return Pascal;

            case EnumMemberDeclarationSyntax declaration when declaration.Identifier == identifier:
                return Pascal;

            case MethodDeclarationSyntax declaration when declaration.Identifier == identifier:
                return Pascal;

            case PropertyDeclarationSyntax declaration when declaration.Identifier == identifier:
                return Pascal;

            case EventDeclarationSyntax declaration when declaration.Identifier == identifier:
                return Pascal;

            case LocalFunctionStatementSyntax declaration when declaration.Identifier == identifier:
                return Pascal;

            case VariableDeclaratorSyntax declarator when declarator.Identifier == identifier:
                return FromVariable(declarator);

            case ParameterSyntax parameter when parameter.Identifier == identifier:
                return FromParameter(parameter);

            // Variáveis declaradas "no meio" de outra construção: out var x, padrões, foreach, catch, LINQ.
            case SingleVariableDesignationSyntax _:
                return Camel;

            case ForEachStatementSyntax statement when statement.Identifier == identifier:
                return Camel;

            case CatchDeclarationSyntax declaration when declaration.Identifier == identifier:
                return Camel;

            case FromClauseSyntax clause when clause.Identifier == identifier:
                return Camel;

            case LetClauseSyntax clause when clause.Identifier == identifier:
                return Camel;

            case JoinClauseSyntax clause when clause.Identifier == identifier:
                return Camel;

            case QueryContinuationSyntax continuation when continuation.Identifier == identifier:
                return Camel;

            case IdentifierNameSyntax name:
                return IsNamespaceName(name) ? Pascal : None;

            default:
                return None;
        }
    }

    /// <summary>Variável local, campo ou evento declarado como campo.</summary>
    private static IReadOnlyList<NamingConvention> FromVariable(VariableDeclaratorSyntax declarator)
    {
        if (!(declarator.Parent is VariableDeclarationSyntax declaration))
        {
            return None;
        }

        switch (declaration.Parent)
        {
            case LocalDeclarationStatementSyntax local:
                return local.IsConst ? UpperSnake : Camel;

            case FieldDeclarationSyntax field:
                return FromField(field, declaration);

            case EventFieldDeclarationSyntax _:
                return Pascal;

            // Variável de "for", "using" e "fixed".
            default:
                return Camel;
        }
    }

    /// <summary>
    /// Um membro de classe em forma de campo. Enquanto a linha não termina, o Roslyn também
    /// lê como campo o começo de um método ou de uma propriedade ("public string Par").
    /// </summary>
    private static IReadOnlyList<NamingConvention> FromField(FieldDeclarationSyntax field, VariableDeclarationSyntax declaration)
    {
        SyntaxTokenList modifiers = field.Modifiers;

        if (modifiers.Any(SyntaxKind.ConstKeyword))
        {
            return UpperSnake;
        }

        // Estilo de casa: "static readonly" segue PascalCase, como as constantes do .NET.
        if (modifiers.Any(SyntaxKind.StaticKeyword) && modifiers.Any(SyntaxKind.ReadOnlyKeyword))
        {
            return Pascal;
        }

        // Interface não tem campo: o que está sendo digitado é propriedade ou método, e é público.
        if (field.Parent is InterfaceDeclarationSyntax)
        {
            return Pascal;
        }

        // Campo não pode ser "void": isso é o começo de um método.
        bool isVoid = declaration.Type is PredefinedTypeSyntax predefined && predefined.Keyword.IsKind(SyntaxKind.VoidKeyword);
        if (isVoid)
        {
            return Pascal;
        }

        // Sem modificador de acesso, o membro de uma classe é privado.
        bool isVisibleOutside = modifiers.Any(SyntaxKind.PublicKeyword)
            || modifiers.Any(SyntaxKind.ProtectedKeyword)
            || modifiers.Any(SyntaxKind.InternalKeyword);

        if (isVisibleOutside)
        {
            return Pascal;
        }

        // "readonly" só existe em campo: aí não há dúvida entre campo e método.
        return modifiers.Any(SyntaxKind.ReadOnlyKeyword) ? UnderscoreCamel : PrivateMember;
    }

    /// <summary>
    /// Parâmetro é camelCase, menos os de um record posicional
    /// (<c>record Pessoa(string Nome)</c>), que viram propriedades e por isso são PascalCase.
    /// </summary>
    private static IReadOnlyList<NamingConvention> FromParameter(ParameterSyntax parameter)
    {
        bool isRecordProperty = parameter.Parent is ParameterListSyntax list && list.Parent is RecordDeclarationSyntax;
        return isRecordProperty ? Pascal : Camel;
    }

    /// <summary>O identificador faz parte do nome de um namespace que está sendo declarado ("namespace A.B|").</summary>
    private static bool IsNamespaceName(IdentifierNameSyntax name)
    {
        SyntaxNode current = name;

        // Em "A.B", cada parte fica dentro de um QualifiedName; sobe até o nome inteiro.
        while (current.Parent is QualifiedNameSyntax qualifiedName)
        {
            current = qualifiedName;
        }

        return current.Parent is BaseNamespaceDeclarationSyntax declaration && declaration.Name == current;
    }
}
