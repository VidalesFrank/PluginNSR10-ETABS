using System.Globalization;

namespace NSR10.EtabsAdapter;

/// <summary>Helpers compartidos para leer tablas de ETABS sin acoplarse al orden ni al nombre
/// exacto de las columnas (que varía entre versiones). Los readers del adapter usan estos
/// métodos para resolver columnas por substring y parsear invariante.</summary>
internal static class TablaUtils
{
    /// <summary>Intenta resolver una columna por nombre exacto o substring (insensible a
    /// mayúsculas). Devuelve true y la clave real por ref si la encuentra; false en caso
    /// contrario (y <paramref name="clave"/> queda en string.Empty).</summary>
    public static bool TryResolverColumna(
        IReadOnlyDictionary<string, string> fila, out string clave, params string[] candidatos)
    {
        foreach (var c in candidatos)
        {
            var exact = fila.Keys.FirstOrDefault(
                k => string.Equals(k, c, StringComparison.OrdinalIgnoreCase));
            if (exact is not null) { clave = exact; return true; }
        }
        foreach (var c in candidatos)
        {
            var partial = fila.Keys.FirstOrDefault(
                k => k.Contains(c, StringComparison.OrdinalIgnoreCase));
            if (partial is not null) { clave = partial; return true; }
        }
        clave = string.Empty;
        return false;
    }

    /// <summary>Parsea double con cultura invariante (los valores vienen con punto decimal
    /// desde la API).</summary>
    public static bool TryParseInvariant(string? s, out double v)
    {
        if (s is null) { v = 0; return false; }
        return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out v);
    }
}
