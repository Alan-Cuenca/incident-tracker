using System.Globalization;
using System.Resources;
using System.Text;
using System.Text.RegularExpressions;
using IncidentTracker.Web;

namespace IncidentTracker.E2E.Tests;

/// <summary>
/// Checks on the source code that no text was left without English. They need neither a browser nor a database.
/// </summary>
public class TranslationTests
{
    private static readonly ResourceManager Recursos =
        new("IncidentTracker.Web.Resources.Textos", typeof(Textos).Assembly);

    [Fact]
    public void EveryTextOfTheInterfaceHasItsEnglishVersion()
    {
        var pedidos = Fuentes("IncidentTracker.Web", "*.razor")
            .Concat(Fuentes("IncidentTracker.Web", "*.cs"))
            .SelectMany(TextosPedidos)
            .Concat(Textos.PlantillasDeMensajes)
            .Distinct()
            .ToList();

        var ingles = Ingles();
        Assert.True(pedidos.Count > 400, "The scan of the sources found too little: " + pedidos.Count);
        Assert.Empty(pedidos.Where(t => !ingles.ContainsKey(t)));
    }

    [Fact]
    public void TranslationsKeepThePlaceholdersOfTheSpanishText()
    {
        static string Huecos(string s) => string.Join(",", Regex.Matches(s, @"\{\d\}").Select(m => m.Value).Distinct().Order());

        Assert.Empty(Ingles().Where(p => Huecos(p.Key) != Huecos(p.Value)).Select(p => p.Key));
    }

    /// <summary>
    /// Messages written by the lower layers (validation, rules, history, notifications). Notification e-mails
    /// are not included: they are sent in Spanish, as the language of the recipient is not stored.
    /// </summary>
    [Fact]
    public void EveryMessageOfTheDomainAndTheApplicationIsTranslatedWhenShown()
    {
        var mensajes = Fuentes("IncidentTracker.Domain", "*.cs")
            .Concat(Fuentes("IncidentTracker.Application", "*.cs"))
            .SelectMany(MensajesEscritos)
            .Distinct()
            .ToList();
        Assert.True(mensajes.Count > 60, "The scan of the sources found too little: " + mensajes.Count);

        var anterior = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        try
        {
            var sinTraducir = mensajes.Where(m => Textos.Mensaje(m) == m).ToList();
            Assert.True(sinTraducir.Count == 0, "Without English:\n" + string.Join("\n", sinTraducir));
        }
        finally
        {
            CultureInfo.CurrentUICulture = anterior;
        }
    }

    private static Dictionary<string, string> Ingles()
    {
        // The set belongs to the ResourceManager: it is not disposed here.
        var conjunto = Recursos.GetResourceSet(new CultureInfo("en"), createIfNotExists: true, tryParents: false)!;
        return conjunto.Cast<System.Collections.DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
    }

    private static IEnumerable<string> Fuentes(string proyecto, string patron)
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz is not null && !File.Exists(Path.Combine(raiz.FullName, "IncidentTracker.sln")))
            raiz = raiz.Parent;

        var carpeta = Path.Combine(raiz!.FullName, proyecto);
        return Directory.EnumerateFiles(carpeta, patron, SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(carpeta, f).Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj"))
            .Select(File.ReadAllText);
    }

    /// <summary>The literal texts passed to T(...), including both sides of a conditional.</summary>
    private static IEnumerable<string> TextosPedidos(string codigo)
    {
        foreach (Match llamada in Regex.Matches(codigo, @"(?<![\w.])(?:Textos\.)?T\("))
        {
            var nivel = 0;
            for (var i = llamada.Index + llamada.Length; i < codigo.Length; i++)
            {
                var c = codigo[i];
                if (c == '"')
                {
                    yield return Literal(codigo, ref i);
                    continue;
                }
                if (c is '(' or '[' or '{') nivel++;
                else if (c is ')' or ']' or '}')
                {
                    if (nivel == 0) break;
                    nivel--;
                }
                else if (c == ',' && nivel == 0) break;
            }
        }
    }

    /// <summary>
    /// Every text with words written by a lower layer, with a sample value in each interpolated part.
    /// Log lines and programming errors are not shown to people; e-mail subjects and bodies are left out.
    /// </summary>
    private static IEnumerable<string> MensajesEscritos(string codigo)
    {
        var lineas = codigo.Split('\n').Where(l =>
            !l.TrimStart().StartsWith("//") &&
            !Regex.IsMatch(l, @"logger\.|\.Log\w+\(|ArgumentException|InvalidOperationException|<p>|<hr />|\[Incident Tracker\]"));

        foreach (var linea in lineas)
        {
            for (var i = 0; i < linea.Length; i++)
            {
                if (linea[i] != '"')
                    continue;
                var interpolado = i > 0 && linea[i - 1] == '$';
                var texto = Literal(linea, ref i);
                if (interpolado)
                    texto = Regex.Replace(texto, @"\{(?>[^{}]+|\{(?<n>)|\}(?<-n>))*\}", "7");
                if (Regex.IsMatch(texto, @"\p{L}{2,}.* .*\p{L}{2,}"))
                    yield return texto;
            }
        }
    }

    /// <summary>Reads the C# string that starts at <paramref name="i"/> and leaves it on the closing quote.</summary>
    private static string Literal(string codigo, ref int i)
    {
        var interpolado = i > 0 && codigo[i - 1] == '$';
        var texto = new StringBuilder();
        var llaves = 0;
        for (i++; i < codigo.Length; i++)
        {
            var c = codigo[i];
            if (c == '\\')
            {
                texto.Append(codigo[++i]);
                continue;
            }
            if (c == '"')
            {
                if (llaves == 0) break;
                // A string inside an interpolated part, such as {(x ? "a" : y)}.
                texto.Append('"').Append(Literal(codigo, ref i)).Append('"');
                continue;
            }
            if (interpolado && c == '{') llaves++;
            if (interpolado && c == '}') llaves--;
            texto.Append(c);
        }
        return texto.ToString();
    }
}
