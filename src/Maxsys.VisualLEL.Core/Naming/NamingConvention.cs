namespace Maxsys.VisualLEL.Naming;

/// <summary>As formas de escrever um termo do léxico como identificador de C#.</summary>
public enum NamingConvention
{
    /// <summary><c>ParedeDeFogo</c>: classes, métodos, propriedades.</summary>
    PascalCase,

    /// <summary><c>IParedeDeFogo</c>: interfaces.</summary>
    InterfacePascalCase,

    /// <summary><c>paredeDeFogo</c>: variáveis locais e parâmetros.</summary>
    CamelCase,

    /// <summary><c>_paredeDeFogo</c>: campos privados.</summary>
    UnderscoreCamelCase,

    /// <summary><c>PAREDE_DE_FOGO</c>: constantes (estilo de casa).</summary>
    UpperSnakeCase,
}
