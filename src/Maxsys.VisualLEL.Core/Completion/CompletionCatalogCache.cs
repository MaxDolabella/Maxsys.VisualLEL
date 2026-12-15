using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Maxsys.VisualLEL.Storage;

namespace Maxsys.VisualLEL.Completion;

/// <summary>
/// Guarda em memória o catálogo de cada pasta de solution, para o IntelliSense não ler o
/// disco a cada tecla. Uma pasta só é relida quando algum <c>.lel</c> dentro dela muda.
/// </summary>
public static class CompletionCatalogCache
{
    private static readonly object Gate = new();

    private static readonly Dictionary<string, FolderEntry> Entries = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// O catálogo da pasta. A primeira chamada (e a primeira depois de uma mudança) dispara a
    /// leitura em segundo plano; as seguintes devolvem a mesma tarefa, já concluída.
    /// </summary>
    public static Task<CompletionCatalog> GetAsync(string rootFolder)
    {
        lock (Gate)
        {
            if (!Entries.TryGetValue(rootFolder, out FolderEntry? entry))
            {
                entry = new FolderEntry(rootFolder);
                Entries.Add(rootFolder, entry);
            }

            return entry.GetCatalogAsync();
        }
    }

    /// <summary>O catálogo de uma pasta e o vigia que avisa quando ele ficou velho.</summary>
    private sealed class FolderEntry
    {
        private readonly string _rootFolder;
        private readonly FileSystemWatcher? _watcher;

        private Task<CompletionCatalog>? _catalog;

        public FolderEntry(string rootFolder)
        {
            _rootFolder = rootFolder;
            _watcher = TryCreateWatcher(rootFolder);
        }

        /// <summary>Chamado sempre dentro do <c>lock</c> de <see cref="Gate"/>.</summary>
        public Task<CompletionCatalog> GetCatalogAsync()
        {
            // Sem vigia não há como saber se algo mudou: nesse caso relê toda vez.
            if (_catalog == null || _watcher == null)
            {
                string rootFolder = _rootFolder;
                _catalog = Task.Run(() => new CompletionCatalog(LexiconFolder.LoadAll(rootFolder)));
            }

            return _catalog;
        }

        private FileSystemWatcher? TryCreateWatcher(string rootFolder)
        {
            try
            {
                var watcher = new FileSystemWatcher(rootFolder, "*" + LexiconFile.EXTENSION)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                };

                watcher.Changed += OnLexiconFileChanged;
                watcher.Created += OnLexiconFileChanged;
                watcher.Deleted += OnLexiconFileChanged;
                watcher.Renamed += OnLexiconFileChanged;
                watcher.EnableRaisingEvents = true;

                return watcher;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException)
            {
                // Pasta inexistente ou que o sistema não deixa vigiar (alguns drives de rede).
                return null;
            }
        }

        private void OnLexiconFileChanged(object sender, FileSystemEventArgs e)
        {
            // Só a parte do caminho abaixo da pasta da solution conta: uma pasta "bin" ACIMA dela
            // não é motivo para ignorar o arquivo.
            string pathInsideRoot = e.FullPath.Length > _rootFolder.Length
                ? e.FullPath.Substring(_rootFolder.Length)
                : e.FullPath;

            if (LexiconFolder.IsInIgnoredFolder(pathInsideRoot))
            {
                return;
            }

            // Esquece o catálogo; a próxima consulta lê tudo de novo.
            lock (Gate)
            {
                _catalog = null;
            }
        }
    }
}
