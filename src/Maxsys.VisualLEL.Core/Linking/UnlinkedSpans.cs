using System.Collections.Generic;
using System.Linq;
using Maxsys.VisualLEL.Model;

namespace Maxsys.VisualLEL.Linking;

/// <summary>
/// Mantém em dia os registros de "link desfeito à mão" (regra 7) enquanto o texto muda.
/// </summary>
public static class UnlinkedSpans
{
    /// <summary>
    /// Ajusta os registros depois de uma edição: em <paramref name="offset"/> saíram
    /// <paramref name="removedLength"/> caracteres e entraram <paramref name="addedLength"/>.
    /// Altera a lista recebida.
    /// </summary>
    public static void ApplyEdit(List<TextSpan> spans, int offset, int removedLength, int addedLength)
    {
        int editEnd = offset + removedLength;
        int shift = addedLength - removedLength;

        for (int i = spans.Count - 1; i >= 0; i--)
        {
            TextSpan span = spans[i];

            bool editIsBeforeSpan = editEnd <= span.Start;
            bool editIsAfterSpan = offset >= span.End;

            if (editIsBeforeSpan)
            {
                // O trecho continua o mesmo, só mudou de lugar.
                spans[i] = new TextSpan(span.Start + shift, span.Length);
            }
            else if (!editIsAfterSpan)
            {
                // A edição tocou o trecho: ele foi reescrito, o registro perde o sentido.
                spans.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Remove os registros que não coincidem com nenhum termo desfeito do texto (o símbolo
    /// foi apagado, a palavra mudou...). Devolve <c>true</c> se removeu algum.
    /// </summary>
    public static bool Prune(List<TextSpan> spans, IReadOnlyList<TermMatch> matches)
    {
        var liveSpans = new HashSet<TextSpan>(
            matches.Where(match => match.Kind == MatchKind.Unlinked).Select(match => match.Span));

        int removedCount = spans.RemoveAll(span => !liveSpans.Contains(span));
        return removedCount > 0;
    }
}
