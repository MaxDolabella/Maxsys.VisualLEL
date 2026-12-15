using System;
using System.Collections.Generic;
using System.IO;
using Maxsys.VisualLEL.Model;
using Maxsys.VisualLEL.Storage;

namespace Maxsys.VisualLEL.Completion;

/// <summary>Acha e lê os arquivos <c>.lel</c> de uma pasta (a da solution) e das subpastas.</summary>
public static class LexiconFolder
{
    // Pastas que nunca têm léxico de verdade e podem ser enormes: nem entra nelas.
    private static readonly HashSet<string> IgnoredFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", ".git", ".vs", "node_modules",
    };

    /// <summary>Caminhos dos <c>.lel</c>, em ordem alfabética (para o resultado ser sempre o mesmo).</summary>
    public static IReadOnlyList<string> FindFiles(string rootFolder)
    {
        var files = new List<string>();
        CollectFiles(rootFolder, files);

        files.Sort(StringComparer.OrdinalIgnoreCase);
        return files;
    }

    /// <summary>
    /// Lê todos os léxicos da pasta. Arquivo ilegível ou com formato inválido é pulado:
    /// quem acusa esse erro é o editor de léxico, não quem só quer as sugestões.
    /// </summary>
    public static IReadOnlyList<Lexicon> LoadAll(string rootFolder)
    {
        var lexicons = new List<Lexicon>();

        foreach (string file in FindFiles(rootFolder))
        {
            try
            {
                lexicons.Add(LexiconFile.Load(file));
            }
            catch (Exception exception) when (IsUnreadableFile(exception))
            {
            }
        }

        return lexicons;
    }

    /// <summary>
    /// Diz se o caminho (relativo à pasta da solution) passa por uma das pastas ignoradas,
    /// ex.: uma cópia do léxico em <c>bin</c>.
    /// </summary>
    public static bool IsInIgnoredFolder(string path)
    {
        string[] parts = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        foreach (string part in parts)
        {
            if (IgnoredFolders.Contains(part))
            {
                return true;
            }
        }

        return false;
    }

    private static void CollectFiles(string folder, List<string> files)
    {
        try
        {
            files.AddRange(Directory.GetFiles(folder, "*" + LexiconFile.EXTENSION));

            foreach (string subfolder in Directory.GetDirectories(folder))
            {
                if (!IgnoredFolders.Contains(Path.GetFileName(subfolder)))
                {
                    CollectFiles(subfolder, files);
                }
            }
        }
        catch (Exception exception) when (IsUnreadableFile(exception))
        {
            // Pasta sem permissão ou apagada no meio da busca: segue sem ela.
        }
    }

    private static bool IsUnreadableFile(Exception exception)
    {
        return exception is IOException
            || exception is UnauthorizedAccessException
            || exception is LexiconFormatException;
    }
}
