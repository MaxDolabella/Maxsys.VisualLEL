namespace Maxsys.VisualLEL.Text;

/// <summary>Uma palavra encontrada num texto, com a posição no texto original.</summary>
public readonly struct WordToken
{
    public WordToken(int start, int length, string normalized)
    {
        Start = start;
        Length = length;
        Normalized = normalized;
    }

    public int Start { get; }

    public int Length { get; }

    public int End => Start + Length;

    /// <summary>A palavra sem acentos e em maiúsculas, pronta para comparar.</summary>
    public string Normalized { get; }
}
