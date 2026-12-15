using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Maxsys.VisualLEL.Editor;

/// <summary>
/// O diagrama da vizinhança do símbolo selecionado. As caixas são posicionadas pelo próprio
/// WPF (três colunas no XAML); este código só descobre onde elas foram parar e manda
/// desenhar as linhas entre elas.
/// </summary>
public partial class NeighborhoodDiagram : UserControl
{
    public NeighborhoodDiagram()
    {
        InitializeComponent();

        // Dispara sempre que algo na tela muda de lugar ou de tamanho (troca de símbolo,
        // redimensionamento, quebra de linha num nome): é a hora de reposicionar as linhas.
        LayoutUpdated += OnLayoutUpdated;
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        // Redesenhar provoca um novo LayoutUpdated; SetConnectors não faz nada quando as
        // linhas são as mesmas, e é isso que encerra o ciclo.
        Connectors.SetConnectors(IsVisible ? BuildConnectors() : new List<Connector>());
    }

    private List<Connector> BuildConnectors()
    {
        var connectors = new List<Connector>();

        Rect? center = BoundsInDiagram(CenterNode);
        if (center == null)
        {
            return connectors;
        }

        var centerLeft = new Point(center.Value.Left, MiddleY(center.Value));
        var centerRight = new Point(center.Value.Right, MiddleY(center.Value));

        foreach (object item in CitedByList.Items)
        {
            Rect? node = BoundsOfItem(CitedByList, item);
            if (node != null)
            {
                bool isMutual = item is NeighborViewModel neighbor && neighbor.IsMutual;
                var nodeRight = new Point(node.Value.Right, MiddleY(node.Value));

                connectors.Add(new Connector(nodeRight, centerLeft, ConnectorSide.CitedBy, isMutual));
            }
        }

        foreach (object item in CitesList.Items)
        {
            Rect? node = BoundsOfItem(CitesList, item);
            if (node != null)
            {
                var nodeLeft = new Point(node.Value.Left, MiddleY(node.Value));

                connectors.Add(new Connector(centerRight, nodeLeft, ConnectorSide.Cites, isMutual: false));
            }
        }

        return connectors;
    }

    private static double MiddleY(Rect rectangle)
    {
        return rectangle.Top + (rectangle.Height / 2);
    }

    /// <summary>O retângulo da caixa de um vizinho, ou <c>null</c> se ela ainda não foi criada na tela.</summary>
    private Rect? BoundsOfItem(ItemsControl list, object item)
    {
        if (!(list.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement container))
        {
            return null;
        }

        // O contêiner ocupa a largura toda da coluna; a caixa de verdade (o botão) é o filho dele.
        bool hasNode = VisualTreeHelper.GetChildrenCount(container) > 0;
        FrameworkElement node = hasNode && VisualTreeHelper.GetChild(container, 0) is FrameworkElement child
            ? child
            : container;

        return BoundsInDiagram(node);
    }

    /// <summary>O retângulo do elemento nas coordenadas da camada de linhas.</summary>
    private Rect? BoundsInDiagram(FrameworkElement element)
    {
        // Elemento escondido não tem posição, e pedir a transformação dele daria exceção.
        bool isOnScreen = element.IsVisible && Connectors.IsVisible && element.ActualWidth > 0;

        if (!isOnScreen)
        {
            return null;
        }

        var size = new Rect(0, 0, element.ActualWidth, element.ActualHeight);
        return element.TransformToVisual(Connectors).TransformBounds(size);
    }
}
