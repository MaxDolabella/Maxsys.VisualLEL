using System;

namespace Maxsys.VisualLEL.Model;

/// <summary>
/// Um trecho de um texto: onde começa (contando do zero) e quantos caracteres tem.
/// As posições são sempre do texto original, como o usuário digitou.
/// </summary>
public readonly struct TextSpan : IEquatable<TextSpan>
{
    public TextSpan(int start, int length)
    {
        Start = start;
        Length = length;
    }

    public int Start { get; }

    public int Length { get; }

    /// <summary>Posição logo depois do último caractere do trecho.</summary>
    public int End => Start + Length;

    public bool Equals(TextSpan other) => Start == other.Start && Length == other.Length;

    public override bool Equals(object? obj) => obj is TextSpan other && Equals(other);

    public override int GetHashCode() => (Start * 397) ^ Length;

    public static bool operator ==(TextSpan left, TextSpan right) => left.Equals(right);

    public static bool operator !=(TextSpan left, TextSpan right) => !left.Equals(right);

    public override string ToString() => $"({Start},{Length})";
}
