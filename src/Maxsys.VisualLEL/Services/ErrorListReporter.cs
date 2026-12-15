using System;
using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Validation;
using Microsoft.VisualStudio.Shell;

namespace Maxsys.VisualLEL.Services;

/// <summary>
/// Leva o resultado da validação para a Error List do Visual Studio (a mesma janela dos
/// erros de compilação). Cada problema vira um item; dois cliques nele abrem o léxico no
/// símbolo com problema.
/// </summary>
public sealed class ErrorListReporter : IDisposable
{
    private readonly ErrorListProvider _provider;
    private readonly Action<string, Guid> _navigateToSymbol;

    /// <param name="navigateToSymbol">O que fazer nos dois cliques: recebe o caminho do .lel e o Id do símbolo.</param>
    public ErrorListReporter(IServiceProvider services, Action<string, Guid> navigateToSymbol)
    {
        _navigateToSymbol = navigateToSymbol;
        _provider = new ErrorListProvider(services)
        {
            ProviderName = "Visual LEL",
            ProviderGuid = PackageGuids.ErrorListProvider,
        };
    }

    /// <summary>
    /// Troca os itens daquele arquivo pelos novos. Com <paramref name="showList"/>, traz a
    /// Error List para a frente se houver algum item.
    /// </summary>
    public void Report(string filePath, IReadOnlyList<ValidationIssue> issues, bool showList)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        Clear(filePath);

        foreach (ValidationIssue issue in issues)
        {
            _provider.Tasks.Add(CreateTask(filePath, issue));
        }

        if (showList && issues.Count > 0)
        {
            _provider.Show();
        }
    }

    /// <summary>Remove da Error List os itens daquele arquivo.</summary>
    public void Clear(string filePath)
    {
        List<ErrorTask> tasksOfFile = _provider.Tasks
            .OfType<ErrorTask>()
            .Where(task => string.Equals(task.Document, filePath, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (ErrorTask task in tasksOfFile)
        {
            _provider.Tasks.Remove(task);
        }
    }

    public void Dispose()
    {
        _provider.Dispose();
    }

    private ErrorTask CreateTask(string filePath, ValidationIssue issue)
    {
        var task = new ErrorTask
        {
            Category = TaskCategory.BuildCompile,
            ErrorCategory = ToErrorListCategory(issue.Severity),
            Text = issue.Message,
            Document = filePath,
        };

        task.Navigate += (_, __) => _navigateToSymbol(filePath, issue.SymbolId);
        return task;
    }

    /// <summary>Erro, aviso e informação do validador viram os três filtros da Error List (Erros, Avisos, Mensagens).</summary>
    private static TaskErrorCategory ToErrorListCategory(ValidationSeverity severity)
    {
        switch (severity)
        {
            case ValidationSeverity.Error:
                return TaskErrorCategory.Error;
            case ValidationSeverity.Warning:
                return TaskErrorCategory.Warning;
            default:
                return TaskErrorCategory.Message;
        }
    }
}
