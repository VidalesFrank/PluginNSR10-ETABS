using System.Globalization;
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
    private readonly DatabaseTablesHelper _db;

    public TablasIrregularidadReader(EtabsSession sesion)
        => _db = new DatabaseTablesHelper(sesion);

    public DatabaseTablesHelper Helper => _db;

    /// <summary>Tabla de deriva máxima sobre promedio por piso/caso/dirección.
    /// Nombres usuales: "Story Max Over Avg Drifts" (v22+). Si no existe, devuelve vacío.</summary>
    public IReadOnlyList<MaxOverAvgDrift> GetMaxOverAvgDrifts()
    {
        var clave = _db.ResolverClaveTabla(
            "Story Max Over Avg Drifts",
            "Story Drifts Max Over Average",
            "Max Over Avg Drifts");
        if (clave is null) return Array.Empty<MaxOverAvgDrift>();

        var filas = _db.LeerTabla(clave);
        var result = new List<MaxOverAvgDrift>(filas.Count);
        foreach (var f in filas)
        {
            string piso = f[DatabaseTablesHelper.ResolverColumna(f, "Story")];
            string caso = f[DatabaseTablesHelper.ResolverColumna(f, "Output Case", "Case")];
            string direccion = f[DatabaseTablesHelper.ResolverColumna(f, "Direction", "Dir")];
            string razonStr = f[DatabaseTablesHelper.ResolverColumna(f,
                "Max/Avg Drifts", "Max/Avg Drift", "Ratio", "Max Over Avg")];
            if (!TryParseInvariant(razonStr, out double razon)) continue;
            result.Add(new MaxOverAvgDrift(piso, caso, direccion, razon));
        }
        return result;
    }

    /// <summary>Tabla de rigidez de piso (cortante/deriva). Usual: "Story Stiffness".</summary>
    public IReadOnlyList<RigidezPiso> GetStoryStiffness()
    {
        var clave = _db.ResolverClaveTabla("Story Stiffness");
        if (clave is null) return Array.Empty<RigidezPiso>();

        var filas = _db.LeerTabla(clave);
        var result = new List<RigidezPiso>(filas.Count);
        foreach (var f in filas)
        {
            string piso = f[DatabaseTablesHelper.ResolverColumna(f, "Story")];
            string caso = f[DatabaseTablesHelper.ResolverColumna(f, "Output Case", "Case")];
            string direccion = f[DatabaseTablesHelper.ResolverColumna(f, "Direction", "Dir")];
            string rigidezStr = f[DatabaseTablesHelper.ResolverColumna(f,
                "Stiff X", "Stiff Y", "Stiffness", "Stiff")];
            if (!TryParseInvariant(rigidezStr, out double rigidez)) continue;
            result.Add(new RigidezPiso(piso, caso, direccion, rigidez));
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

        var filas = _db.LeerTabla(clave);
        var result = new List<MasaPorPiso>(filas.Count);
        foreach (var f in filas)
        {
            string piso = f[DatabaseTablesHelper.ResolverColumna(f, "Story")];
            string mxStr = f[DatabaseTablesHelper.ResolverColumna(f, "Mass X", "UX", "Mass UX")];
            string myStr = f[DatabaseTablesHelper.ResolverColumna(f, "Mass Y", "UY", "Mass UY")];
            string mzStr = f[DatabaseTablesHelper.ResolverColumna(f, "Mass Z", "UZ", "Mass UZ")];
            if (!TryParseInvariant(mxStr, out double mx)) continue;
            TryParseInvariant(myStr, out double my);
            TryParseInvariant(mzStr, out double mz);
            result.Add(new MasaPorPiso(piso, mx, my, mz));
        }
        return result;
    }

    private static bool TryParseInvariant(string s, out double v)
        => double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out v);
}
