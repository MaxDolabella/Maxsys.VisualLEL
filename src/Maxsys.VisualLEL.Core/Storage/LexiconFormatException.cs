using System;

namespace Maxsys.VisualLEL.Storage;

/// <summary>
/// O conteúdo lido não é um léxico que esta versão consegue abrir. A mensagem já vem em
/// pt-BR, pronta para ser mostrada ao usuário.
/// </summary>
public sealed class LexiconFormatException : Exception
{
    public LexiconFormatException(string message)
        : base(message)
    {
    }

    public LexiconFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
