using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Maxsys.VisualLEL.Editor;

/// <summary>De que lado do diagrama a linha está: define a cor.</summary>
public enum ConnectorSide
{
    /// <summary>De um símbolo que cita o selecionado até ele.</summary>
    CitedBy,

    /// <summary>Do selecionado até um símbolo que ele cita.</summary>
    Cites,
}

/// <summary>Uma linha do diagrama. Vai sempre da esquerda para a direita, de quem cita para quem é citado.</summary>
public readonly struct Connector
{
    public Connector(Point from, Point to, ConnectorSide side, bool isMutual)
    {
        From = from;
        To = to;
        Side = side;
        IsMutual = isMutual;
    }

    public Point From { get; }

    public Point To { get; }

    public ConnectorSide Side { get; }

    /// <summary>Citação nos dois sentidos: ganha ponta de seta também na origem.</summary>
    public bool IsMutual { get; }
}

/// <summary>
/// A camada do diagrama que desenha as linhas com seta entre as caixas. Não decide nada:
/// recebe os pontos já calculados (ver <see cref="NeighborhoodDiagram"/>) e desenha.
/// </summary>
public sealed class DiagramConnectors : FrameworkElement
{
    public static readonly DependencyProperty CitedByBrushProperty = DependencyProperty.Register(
        nameof(CitedByBrush), typeof(Brush), typeof(DiagramConnectors),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CitesBrushProperty = DependencyProperty.Register(
        nameof(CitesBrush), typeof(Brush), typeof(DiagramConnectors),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double LINE_THICKNESS = 1.5;
    private const double ARROW_LENGTH = 7;
    private const double ARROW_HALF_HEIGHT = 4;

    private IReadOnlyList<Connector> _connectors = new List<Connector>();

    public DiagramConnectors()
    {
        // As linhas passam por trás das caixas e não devem "roubar" o clique delas.
        IsHitTestVisible = false;
    }

    /// <summary>Cor das linhas de quem cita o símbolo selecionado.</summary>
    public Brush CitedByBrush
    {
        get => (Brush)GetValue(CitedByBrushProperty);
        set => SetValue(CitedByBrushProperty, value);
    }

    /// <summary>Cor das linhas para quem o símbolo selecionado cita.</summary>
    public Brush CitesBrush
    {
        get => (Brush)GetValue(CitesBrushProperty);
        set => SetValue(CitesBrushProperty, value);
    }

    /// <summary>Troca as linhas. Devolve <c>false</c> (e não redesenha) se nada mudou.</summary>
    public bool SetConnectors(IReadOnlyList<Connector> connectors)
    {
        if (_connectors.SequenceEqual(connectors))
        {
            return false;
        }

        _connectors = connectors;
        InvalidateVisual();
        return true;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        foreach (Connector connector in _connectors)
        {
            Brush brush = connector.Side == ConnectorSide.CitedBy ? CitedByBrush : CitesBrush;
            var pen = new Pen(brush, LINE_THICKNESS);

            // A linha termina onde a ponta da seta começa, para não aparecer por baixo dela.
            Point lineStart = connector.IsMutual ? Shift(connector.From, ARROW_LENGTH) : connector.From;
            Point lineEnd = Shift(connector.To, -ARROW_LENGTH);

            drawingContext.DrawGeometry(null, pen, CreateCurve(lineStart, lineEnd));
            drawingContext.DrawGeometry(brush, null, CreateArrowHead(connector.To, pointsRight: true));

            if (connector.IsMutual)
            {
                drawingContext.DrawGeometry(brush, null, CreateArrowHead(connector.From, pointsRight: false));
            }
        }
    }

    private static Point Shift(Point point, double horizontalOffset)
    {
        return new Point(point.X + horizontalOffset, point.Y);
    }

    /// <summary>Curva em "S" deitado: sai e chega na horizontal, como num diagrama de classes.</summary>
    private static Geometry CreateCurve(Point from, Point to)
    {
        double middleX = (from.X + to.X) / 2;

        var figure = new PathFigure { StartPoint = from, IsFilled = false };
        figure.Segments.Add(new BezierSegment(new Point(middleX, from.Y), new Point(middleX, to.Y), to, isStroked: true));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    /// <summary>Triângulo com o bico em <paramref name="tip"/>, apontando para a direita ou para a esquerda.</summary>
    private static Geometry CreateArrowHead(Point tip, bool pointsRight)
    {
        double baseX = pointsRight ? tip.X - ARROW_LENGTH : tip.X + ARROW_LENGTH;

        var figure = new PathFigure { StartPoint = tip, IsClosed = true, IsFilled = true };
        figure.Segments.Add(new LineSegment(new Point(baseX, tip.Y - ARROW_HALF_HEIGHT), isStroked: false));
        figure.Segments.Add(new LineSegment(new Point(baseX, tip.Y + ARROW_HALF_HEIGHT), isStroked: false));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }
}
