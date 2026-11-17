using System.Globalization;
using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Lee las tablas de ETABS que alimentan la detección automática de irregularidades
/// NSR-10 A.3.3: torsional (1aP/1bP), piso flexible (1aA/1bA) y distribución de masa (2A).
///
/// Los nombres de tabla y de columna varían entre versiones; este reader usa
/// <see cref="DatabaseTablesHelper"/> para resolver claves y columnas por substring y jamás
/// por índice. Si una tabla no existe en el modelo, el método devuelve una lista vacía.</summary>
public sealed class TablasIrregularidadReader
{
    private readonly EtabsSession _sesion;
    private readonly DatabaseTablesHelper _db;

    public TablasIrregularidadReader(EtabsSession sesion)
    {
        _sesion = sesion;
        _db = new DatabaseTablesHelper(sesion);
    }

    public DatabaseTablesHelper Helper => _db;

    /// <summary>Tabla de deriva máxima sobre promedio por piso/caso/dirección.
    /// Nombres usuales: "Story Max Over Avg Drifts" (v22+). Si no existe, devuelve vacío.
    /// Si <paramref name="casoRequerido"/> no es nulo, lo selecciona para output antes de leer.</summary>
    public IReadOnlyList<MaxOverAvgDrift> GetMaxOverAvgDrifts(string? casoRequerido = null)
    {
        var clave = _db.ResolverClaveTabla(
            "Story Max Over Avg Drifts",
            "Story Drifts Max Over Average",
            "Max Over Avg Drifts");
        if (clave is null) return Array.Empty<MaxOverAvgDrift>();

        SeleccionarOutputSiCorresponde(casoRequerido);

        var filas = LeerSeguro(clave);
        var result = new List<MaxOverAvgDrift>(filas.Count);
        foreach (var f in filas)
        {
            if (!TryResolverColumna(f, out var kPiso, "Story")) continue;
            if (!TryResolverColumna(f, out var kCaso, "Output Case", "Case")) continue;
            if (!TryResolverColumna(f, out var kDir, "Direction", "Dir")) continue;
            if (!TryResolverColumna(f, out var kRazon,
                "Max/Avg Drifts", "Max/Avg Drift", "Ratio", "Max Over Avg")) continue;
            if (!TryParseInvariant(f[kRazon], out double razon)) continue;
            result.Add(new MaxOverAvgDrift(f[kPiso], f[kCaso], f[kDir], razon));
        }
        return result;
    }

    /// <summary>Tabla de rigidez de piso (cortante/deriva). Usual: "Story Stiffness".</summary>
    public IReadOnlyList<RigidezPiso> GetStoryStiffness(string? casoRequerido = null)
    {
        var clave = _db.ResolverClaveTabla("Story Stiffness");
        if (clave is null) return Array.Empty<RigidezPiso>();

        SeleccionarOutputSiCorresponde(casoRequerido);

        var filas = LeerSeguro(clave);
        var result = new List<RigidezPiso>(filas.Count);
        foreach (var f in filas)
        {
            if (!TryResolverColumna(f, out var kPiso, "Story")) continue;
            if (!TryResolverColumna(f, out var kCaso, "Output Case", "Case")) continue;
            if (!TryResolverColumna(f, out var kDir, "Direction", "Dir")) continue;
            if (!TryResolverColumna(f, out var kRigidez,
                "Stiff X", "Stiff Y", "Stiffness", "Stiff")) continue;
            if (!TryParseInvariant(f[kRigidez], out double rigidez)) continue;
            result.Add(new RigidezPiso(f[kPiso], f[kCaso], f[kDir], rigidez));
        }
        return result;
    }

    /// <summary>Tabla de masa por piso ("Mass Summary by Story").</summary>
    public IReadOnlyList<MasaPorPiso> GetMassSummaryByStory()
    {
        var clave = _db.ResolverClaveTabla(
            "Mass Summary by Story",
            "Story Mass Summary",
            "Centers of Mass and Rigidity");  // última es fallback con misma info
        if (clave is null) return Array.Empty<MasaPorPiso>();

        var filas = LeerSeguro(clave);
        var result = new List<MasaPorPiso>(filas.Count);
        foreach (var f in filas)
        {
            if (!TryResolverColumna(f, out var kPiso, "Story")) continue;
            if (!TryResolverColumna(f, out var kMx, "Mass X", "UX", "Mass UX")) continue;
            if (!TryParseInvariant(f[kMx], out double mx)) continue;
            double my = 0, mz = 0;
            if (TryResolverColumna(f, out var kMy, "Mass Y", "UY", "Mass UY"))
                TryParseInvariant(f[kMy], out my);
            if (TryResolverColumna(f, out var kMz, "Mass Z", "UZ", "Mass UZ"))
                TryParseInvariant(f[kMz], out mz);
            result.Add(new MasaPorPiso(f[kPiso], mx, my, mz));
        }
        return result;
    }

    /// <summary>Lee una tabla envolviendo cualquier fallo de ETABS en una lista vacía.
    /// Garantiza que un formato de tabla inesperado no llegue a reventar la UI.</summary>
    private IReadOnlyList<IReadOnlyDictionary<string, string>> LeerSeguro(string clave)
    {
        try { return _db.LeerTabla(clave); }
        catch (ApiException) { return Array.Empty<IReadOnlyDictionary<string, string>>(); }
        catch (InvalidOperationException) { return Array.Empty<IReadOnlyDictionary<string, string>>(); }
    }

    /// <summary>Selecciona el caso para output antes de leer tablas que dependen de resultados.
    /// Si el caso no se puede seleccionar, silencia el error: la tabla saldrá vacía o con
    /// filas que el llamador filtrará por caso.</summary>
    private void SeleccionarOutputSiCorresponde(string? caso)
    {
        if (string.IsNullOrEmpty(caso)) return;
        try
        {
            _sesion.Modelo.Results.Setup.DeselectAllCasesAndCombosForOutput();
            _sesion.Modelo.Results.Setup.SetCaseSelectedForOutput(caso, true);
        }
        catch { /* best-effort: no interrumpir por errores de selección */ }
    }

    private static bool TryResolverColumna(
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

    private static bool TryParseInvariant(string s, out double v)
        => double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out v);
}
