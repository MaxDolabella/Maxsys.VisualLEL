using System;
using System.IO;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;

namespace Maxsys.VisualLEL.Services;

/// <summary>Onde um arquivo novo deve nascer e como incluí-lo na solution.</summary>
public sealed class AddTarget
{
    private readonly Action<string> _include;

    public AddTarget(string directory, Action<string> include)
    {
        Directory = directory;
        _include = include;
    }

    /// <summary>Pasta do disco onde o arquivo é criado.</summary>
    public string Directory { get; }

    /// <summary>Faz o arquivo aparecer no Solution Explorer, no lugar clicado.</summary>
    public void Include(string filePath) => _include(filePath);
}

/// <summary>
/// Lê o que está selecionado no Solution Explorer usando o DTE (a API de automação do
/// Visual Studio, a mesma das macros).
/// </summary>
public static class SolutionExplorerSelection
{
    // "Kinds" do DTE: GUIDs que dizem que tipo de nó é.
    private const string SOLUTION_FOLDER_KIND = "{66A26720-8FB5-11D2-AA7E-00C04F688DDE}";
    private const string PHYSICAL_FOLDER_KIND = "{6BB5F8EF-4483-11D3-8BCF-00C04F8EC28C}";
    private const string SOLUTION_ITEMS_FOLDER_NAME = "Solution Items";

    /// <summary>
    /// O destino correspondente ao nó selecionado (solution, solution folder, projeto ou
    /// pasta de projeto), ou <c>null</c> se a seleção não serve para criar arquivo.
    /// </summary>
    public static AddTarget? GetAddTarget(IServiceProvider services)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        if (services.GetService(typeof(DTE)) is not DTE2 dte || string.IsNullOrEmpty(dte.Solution?.FullName))
        {
            return null;
        }

        string solutionDirectory = Path.GetDirectoryName(dte.Solution!.FullName)!;
        SelectedItems selection = dte.SelectedItems;

        if (selection.Count != 1)
        {
            return null;
        }

        SelectedItem selected = selection.Item(1);

        if (selected.Project != null)
        {
            return GetTargetForProject(selected.Project, solutionDirectory);
        }

        if (selected.ProjectItem != null)
        {
            return GetTargetForProjectFolder(selected.ProjectItem);
        }

        // Nem projeto nem item: é o nó da solution.
        return new AddTarget(solutionDirectory, filePath =>
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            Project solutionItems = FindOrCreateSolutionItemsFolder(dte);
            solutionItems.ProjectItems.AddFromFile(filePath);
        });
    }

    /// <summary>O caminho completo do arquivo selecionado, ou <c>null</c> se não for um arquivo só.</summary>
    public static string? GetSelectedFilePath(IServiceProvider services)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        if (services.GetService(typeof(DTE)) is not DTE2 dte || dte.SelectedItems.Count != 1)
        {
            return null;
        }

        ProjectItem? item = dte.SelectedItems.Item(1).ProjectItem;

        // No DTE os índices começam em 1.
        return item != null && item.FileCount > 0 ? item.FileNames[1] : null;
    }

    private static AddTarget GetTargetForProject(Project project, string solutionDirectory)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        // Solution folder não existe no disco: o arquivo fica na pasta da solution.
        bool isSolutionFolder = string.Equals(project.Kind, SOLUTION_FOLDER_KIND, StringComparison.OrdinalIgnoreCase);

        string directory = isSolutionFolder
            ? solutionDirectory
            : Path.GetDirectoryName(project.FullName)!;

        return new AddTarget(directory, filePath =>
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            project.ProjectItems.AddFromFile(filePath);
        });
    }

    private static AddTarget? GetTargetForProjectFolder(ProjectItem item)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        bool isFolder = string.Equals(item.Kind, PHYSICAL_FOLDER_KIND, StringComparison.OrdinalIgnoreCase);
        if (!isFolder || item.FileCount == 0)
        {
            return null;
        }

        string directory = item.FileNames[1];

        return new AddTarget(directory, filePath =>
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            item.ProjectItems.AddFromFile(filePath);
        });
    }

    private static Project FindOrCreateSolutionItemsFolder(DTE2 dte)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        foreach (Project project in dte.Solution.Projects)
        {
            bool isSolutionFolder = string.Equals(project.Kind, SOLUTION_FOLDER_KIND, StringComparison.OrdinalIgnoreCase);

            if (isSolutionFolder && project.Name == SOLUTION_ITEMS_FOLDER_NAME)
            {
                return project;
            }
        }

        return ((Solution2)dte.Solution).AddSolutionFolder(SOLUTION_ITEMS_FOLDER_NAME);
    }
}
