namespace Maxsys.VisualLEL.Model;

/// <summary>Uma noção ou um impacto de um símbolo.</summary>
public sealed class Description
{
    public Description()
    {
    }

    public Description(string text)
    {
        Text = text;
    }

    public string Text { get; set; } = "";
}
