using System.Globalization;
using System.Resources;

namespace IncidentTracker.Web;

/// <summary>
/// Interface texts in Spanish (default) and English. The Spanish wording is the key, so the markup reads as
/// the page does; Resources/Textos.en.resx holds the English text of each one.
/// </summary>
public static partial class Textos
{
    public static readonly string[] Idiomas = ["es", "en"];

    private static readonly ResourceManager Recursos = new("IncidentTracker.Web.Resources.Textos", typeof(Textos).Assembly);

    /// <summary>The text in the language of the current request or circuit.</summary>
    public static string T(string texto) => Recursos.GetString(texto) ?? texto;

    /// <summary>Same, for a text with {0}, {1}… placeholders.</summary>
    public static string T(string formato, params object?[] valores) =>
        string.Format(CultureInfo.CurrentCulture, T(formato), valores);
}
