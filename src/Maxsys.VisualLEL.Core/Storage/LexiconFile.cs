using System.IO;
using System.Text;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Storage;

/// <summary>Lê e grava o arquivo <c>.lel</c> no disco.</summary>
public static class LexiconFile
{
    public const string EXTENSION = ".lel";

    private const string TEMPORARY_SUFFIX = ".tmp";

    // UTF-8 sem BOM (a marca invisível no começo do arquivo): o git e os editores agradecem.
    private static readonly Encoding FileEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <exception cref="LexiconFormatException">O arquivo não é um léxico que dá para abrir.</exception>
    /// <exception cref="IOException">O arquivo não pôde ser lido.</exception>
    public static Lexicon Load(string path)
    {
        string json = File.ReadAllText(path, FileEncoding);

        // Arquivo vazio (ex.: criado como arquivo de texto e renomeado para .lel) é um léxico
        // ainda sem nada, não um arquivo corrompido.
        if (string.IsNullOrWhiteSpace(json))
        {
            return CreateEmpty(Path.GetFileNameWithoutExtension(path));
        }

        return LexiconSerializer.Deserialize(json);
    }

    public static void Save(string path, Lexicon lexicon)
    {
        string json = LexiconSerializer.Serialize(lexicon);

        // Grava num arquivo temporário e só então troca pelo de verdade. Gravar direto apaga o
        // conteúdo antigo antes de escrever o novo: uma queda no meio deixaria o léxico cortado.
        string temporaryPath = path + TEMPORARY_SUFFIX;
        File.WriteAllText(temporaryPath, json, FileEncoding);

        if (File.Exists(path))
        {
            File.Replace(temporaryPath, path, destinationBackupFileName: null);
        }
        else
        {
            File.Move(temporaryPath, path);
        }
    }

    public static Lexicon CreateEmpty(string name)
    {
        return new Lexicon { Name = name };
    }
}
