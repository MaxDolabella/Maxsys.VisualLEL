using System.Collections.Generic;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Maxsys.VisualLEL.Linking;

namespace Maxsys.VisualLEL.Editor;

/// <summary>
/// Desenha, por cima de um <see cref="LinkTextBox"/>, o sublinhado dos trechos que são link.
/// </summary>
/// <remarks>
/// Um "adorner" é uma camada de desenho que o WPF põe sobre um controle sem mexer nele.
/// É por isso que os links não atrapalham a digitação: o texto, o cursor, a seleção e o
/// Ctrl+Z continuam sendo os da caixa de texto comum; aqui só se risca por cima.
/// </remarks>
internal sealed class LinkUnderlineAdorner : Adorner
{
    private const double UNDERLINE_THICKNESS = 1.5;

    private readonly LinkTextBox _textBox;

    public LinkUnderlineAdorner(LinkTextBox textBox)
        : base(textBox)
    {
        _textBox = textBox;

        // A camada não pode "roubar" o clique nem o cursor do mouse da caixa de texto.
        IsHitTestVisible = false;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        Brush brush = _textBox.TryFindResource(ThemeKeys.LinkBrush) as Brush ?? Brushes.DodgerBlue;
        var pen = new Pen(brush, UNDERLINE_THICKNESS);
        string text = _textBox.Text;

        // Não desenha fora da caixa quando o texto está rolado.
        drawingContext.PushClip(new RectangleGeometry(new Rect(_textBox.RenderSize)));

        foreach (TermMatch match in _textBox.CurrentMatches)
        {
            // Entre a edição e a remarcação os trechos antigos podem apontar para fora do texto.
            bool fitsInText = match.End <= text.Length;

            if (match.Kind == MatchKind.Link && fitsInText)
            {
                DrawUnderline(drawingContext, pen, match);
            }
        }

        drawingContext.Pop();
    }

    /// <summary>Risca um segmento por linha de texto (um link pode quebrar de linha).</summary>
    private void DrawUnderline(DrawingContext drawingContext, Pen pen, TermMatch match)
    {
        // Chave: posição vertical da linha de texto. Valor: de onde até onde riscar nela.
        var segmentsByLine = new SortedDictionary<double, (double Left, double Right)>();

        for (int index = match.Start; index < match.End; index++)
        {
            Rect leadingEdge = _textBox.GetRectFromCharacterIndex(index, trailingEdge: false);
            Rect trailingEdge = _textBox.GetRectFromCharacterIndex(index, trailingEdge: true);

            if (leadingEdge.IsEmpty || trailingEdge.IsEmpty)
            {
                continue;
            }

            double lineBottom = leadingEdge.Bottom;

            if (segmentsByLine.TryGetValue(lineBottom, out (double Left, double Right) segment))
            {
                segmentsByLine[lineBottom] = (System.Math.Min(segment.Left, leadingEdge.Left), System.Math.Max(segment.Right, trailingEdge.Right));
            }
            else
            {
                segmentsByLine[lineBottom] = (leadingEdge.Left, trailingEdge.Right);
            }
        }

        foreach (KeyValuePair<double, (double Left, double Right)> line in segmentsByLine)
        {
            drawingContext.DrawLine(pen, new Point(line.Value.Left, line.Key), new Point(line.Value.Right, line.Key));
        }
    }
}
