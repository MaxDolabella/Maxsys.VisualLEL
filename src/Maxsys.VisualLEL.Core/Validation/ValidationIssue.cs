using System;

namespace Maxsys.VisualLEL.Validation;

public enum ValidationSeverity
{
    Error,
    Warning,
}

/// <summary>As regras de validação, na ordem em que aparecem para um mesmo símbolo.</summary>
public enum ValidationRule
{
    EmptyName,
    DuplicateTerm,
    NoNotion,
    NoImpact,
    EmptyDescription,
    DuplicateDescription,

    /// <summary>Não cita ninguém e ninguém o cita.</summary>
    Isolated,

    /// <summary>Não cita nenhum outro símbolo.</summary>
    NoReferences,

    /// <summary>Nenhum outro símbolo o cita.</summary>
    NotReferenced,
}

/// <summary>Um problema encontrado num símbolo do léxico.</summary>
public sealed class ValidationIssue
{
    public ValidationIssue(ValidationRule rule, ValidationSeverity severity, Guid symbolId, string message)
    {
        Rule = rule;
        Severity = severity;
        SymbolId = symbolId;
        Message = message;
    }

    public ValidationRule Rule { get; }

    public ValidationSeverity Severity { get; }

    public Guid SymbolId { get; }

    /// <summary>Texto em pt-BR, pronto para a Error List.</summary>
    public string Message { get; }
}
