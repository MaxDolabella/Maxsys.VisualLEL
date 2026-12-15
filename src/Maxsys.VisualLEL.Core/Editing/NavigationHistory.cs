using System;
using System.Collections.Generic;

namespace Maxsys.VisualLEL.Editing;

/// <summary>
/// Histórico de símbolos visitados, como o voltar/avançar de um navegador.
/// </summary>
public sealed class NavigationHistory
{
    private readonly List<Guid> _visited = new();

    // Posição do símbolo atual em _visited; -1 enquanto nada foi visitado.
    private int _currentIndex = -1;

    public bool CanGoBack => _currentIndex > 0;

    public bool CanGoForward => _currentIndex >= 0 && _currentIndex < _visited.Count - 1;

    /// <summary>Registra a visita. Visitar de novo o símbolo atual não muda nada.</summary>
    public void Visit(Guid symbolId)
    {
        bool isCurrent = _currentIndex >= 0 && _visited[_currentIndex] == symbolId;
        if (isCurrent)
        {
            return;
        }

        // Uma visita nova descarta o caminho de "avançar", como num navegador.
        int forwardCount = _visited.Count - (_currentIndex + 1);
        _visited.RemoveRange(_currentIndex + 1, forwardCount);

        _visited.Add(symbolId);
        _currentIndex = _visited.Count - 1;
    }

    public Guid? GoBack()
    {
        if (!CanGoBack)
        {
            return null;
        }

        _currentIndex--;
        return _visited[_currentIndex];
    }

    public Guid? GoForward()
    {
        if (!CanGoForward)
        {
            return null;
        }

        _currentIndex++;
        return _visited[_currentIndex];
    }

    /// <summary>Tira do histórico um símbolo que foi apagado.</summary>
    public void Remove(Guid symbolId)
    {
        for (int i = _visited.Count - 1; i >= 0; i--)
        {
            if (_visited[i] != symbolId)
            {
                continue;
            }

            _visited.RemoveAt(i);

            if (i <= _currentIndex)
            {
                _currentIndex--;
            }
        }

        // Se o atual era o primeiro e foi removido, o próximo (se existir) vira o atual.
        if (_currentIndex < 0 && _visited.Count > 0)
        {
            _currentIndex = 0;
        }
    }
}
