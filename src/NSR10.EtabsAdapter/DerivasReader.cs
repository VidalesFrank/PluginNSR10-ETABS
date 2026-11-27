using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Lee de ETABS los tres modos de deriva que soporta el plugin:
/// <list type="bullet">
/// <item><b>Entrepiso:</b> tabla "Story Drifts" — envolvente que calcula ETABS.</item>
/// <item><b>Centro de masa:</b> tabla "Story Center of Mass Displacement" + alturas de piso
/// → Δ = U_i − U_{i-1}.</item>
/// <item><b>Verticales:</b> JointDrifts filtradas al cache de joints de columnas/pieres.</item>
/// </list>
/// Las tablas se resuelven con <see cref="DatabaseTablesHelper"/> (resistente a cambios de
/// nombre entre versiones). Devuelve <see cref="DerivaInput"/> listo para el chequeo del Core.</summary>
public sealed class DerivasReader
{
    private readonly EtabsSession _sesion;
    private readonly DatabaseTablesHelper _db;
    private readonly DesplazamientosJointReader _joints;

    public DerivasReader(EtabsSession sesion, DatabaseTablesHelper db, DesplazamientosJointReader joints)
    {
        _sesion = sesion;
        _db = db;
        _joints = joints;
    }

    /// <summary>Modo Entrepiso: lee "Story Drifts" o equivalente. ETABS reporta la razón
    /// Δ/h directamente ("Drift" en la tabla). Se filtra por caso y dirección.</summary>
    /// <param name="esCombinacion">true si <paramref name="caso"/> es una combinación de
    /// respuesta; false si es un Load Case (Quake/RS). Determina si usar
    /// <c>SetComboSelectedForOutput</c> (combo) o <c>SetCaseSelectedForOutput</c> (caso).
    /// Llamar el método equivocado puede crashear ETABS nativamente.</param>
    public IReadOnlyList<DerivaInput> GetDerivasEntrepiso(string caso, string dir, bool esCombinacion = false)
    {
        var clave = _db.ResolverClaveTabla(
            "Story Drifts",
            "Diaphragm Drifts",
            "Diaphragm Max Over Avg Drifts");
        if (clave is null) return Array.Empty<DerivaInput>();

        SeleccionarOutput(caso, esCombinacion);

        var filas = LeerSeguro(clave);
        var result = new List<DerivaInput>(filas.Count);

        // v23 varía: algunas tablas tienen una columna Direction con filas separadas (X/Y)
        // y otras tienen columnas separadas Drift X y Drift Y por fila. Probamos ambos.
        foreach (var f in filas)
        {
            if (!TablaUtils.TryResolverColumna(f, out var kPiso, "Story")) continue;
            if (!TablaUtils.TryResolverColumna(f, out var kCaso, "Output Case", "Case")) continue;
            if (!CoincideCaso(f[kCaso], caso)) continue;

            double? razon = null;

            // Esquema A: hay columna Direction + columna Drift.
            if (TablaUtils.TryResolverColumna(f, out var kDir, "Direction", "Dir") &&
                TablaUtils.TryResolverColumna(f, out var kRazon, "Drift", "Max Drift", "Drift Ratio"))
            {
                if (string.Equals(NormalizarDir(f[kDir]), dir, StringComparison.OrdinalIgnoreCase) &&
                    TablaUtils.TryParseInvariant(f[kRazon], out double rA))
                    razon = rA;
            }

            // Esquema B: columnas separadas Drift X / Drift Y en la misma fila (sin Direction).
            if (razon is null)
            {
                string colDir = dir == "X" ? "Drift X" : "Drift Y";
                if (TablaUtils.TryResolverColumna(f, out var kDirCol, colDir, "Drift" + dir) &&
                    TablaUtils.TryParseInvariant(f[kDirCol], out double rB))
                    razon = rB;
            }

            if (razon is double r)
                result.Add(new DerivaInput(f[kPiso], dir, Math.Abs(r), Modo: ModoDeriva.Entrepiso));
        }
        return result;
    }

    /// <summary>Modo Centro de Masa: lee desplazamientos absolutos del CM por piso y calcula
    /// Δ = U_i − U_{i-1}, luego razón = Δ / altura entrepiso. La lista <paramref name="pisos"/>
    /// debe venir ascendente con las alturas correctas.</summary>
    public IReadOnlyList<DerivaInput> GetDerivasCentroMasa(
        string caso, string dir, IReadOnlyList<Piso> pisos, bool esCombinacion = false)
    {
        // Prioridad de nombres de tabla; varían entre versiones.
        // Nombres reales en v23.2 (confirmado por usuario 2026-11-26):
        // "Diaphragm CM Displacements" (plural, abreviado "CM"). Dejamos variantes de otras
        // versiones por compatibilidad.
        var clave = _db.ResolverClaveTabla(
            "Diaphragm CM Displacements",
            "Diaphragm CM Displacement",
            "Diaphragm Center Of Mass Displacement",
            "Diaphragm Center Of Mass Displacements",
            "Story Center Of Mass Displacement",
            "Diaphragm CoM Displacements",
            "Diaphragm Max Displacements",
            "Story Max/Avg Displacements");
        if (clave is null) return Array.Empty<DerivaInput>();

        SeleccionarOutput(caso, esCombinacion);

        var filas = LeerSeguro(clave);
        // Mapa Piso -> U absoluto en la dirección pedida.
        var uPorPiso = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in filas)
        {
            if (!TablaUtils.TryResolverColumna(f, out var kPiso, "Story")) continue;
            if (!TablaUtils.TryResolverColumna(f, out var kCaso, "Output Case", "Case")) continue;
            if (!CoincideCaso(f[kCaso], caso)) continue;

            // Probamos varios nombres de columna según versión de ETABS.
            string[] candU = dir == "X"
                ? new[] { "UX", "Ux", "UCMX", "CM UX", "U X", "Max UX", "Avg UX" }
                : new[] { "UY", "Uy", "UCMY", "CM UY", "U Y", "Max UY", "Avg UY" };
            if (!TablaUtils.TryResolverColumna(f, out var kU, candU)) continue;
            if (!TablaUtils.TryParseInvariant(f[kU], out double u)) continue;

            // Si hay varias filas por piso (Step envolventes), nos quedamos con |máx|.
            if (!uPorPiso.TryGetValue(f[kPiso], out var prev) || Math.Abs(u) > Math.Abs(prev))
                uPorPiso[f[kPiso]] = u;
        }

        // Pisos ordenados ascendente (base → cima). Calculamos Δ_i = U_i − U_{i-1}.
        var asc = pisos.OrderBy(p => p.Elevacion).ToList();
        var result = new List<DerivaInput>();
        for (int i = 1; i < asc.Count; i++)
        {
            var piso = asc[i];
            if (!uPorPiso.TryGetValue(piso.Nombre, out var uActual)) continue;
            uPorPiso.TryGetValue(asc[i - 1].Nombre, out var uAbajo);  // 0 si no está
            double delta = Math.Abs(uActual - uAbajo);
            double h = piso.Altura > 0 ? piso.Altura : (piso.Elevacion - asc[i - 1].Elevacion);
            if (h <= 0) continue;
            double razon = delta / h;
            result.Add(new DerivaInput(piso.Nombre, dir, razon, delta, h, ModoDeriva.CentroMasa));
        }
        return result;
    }

    /// <summary>Modo Verticales: usa <see cref="DesplazamientosJointReader.LeerDerivasPorJoint"/>
    /// para obtener las razones Δ/h por joint, y toma el máximo por (piso, dir). Ignora
    /// cualquier joint que no esté en el cache (típicamente nodos de losa/voladizo).</summary>
    public IReadOnlyList<DerivaInput> GetDerivasVerticales(
        string caso, string dir,
        IReadOnlyDictionary<string, JointVertical> jointsVerticales,
        bool esCombinacion = false)
    {
        if (jointsVerticales.Count == 0) return Array.Empty<DerivaInput>();
        var derivas = _joints.LeerDerivasPorJoint(caso, dir, jointsVerticales, esCombinacion);

        var result = new List<DerivaInput>();
        foreach (var g in derivas.GroupBy(d => d.Piso))
        {
            double razonMax = g.Max(d => Math.Abs(d.Desplazamiento));
            result.Add(new DerivaInput(g.Key, dir, razonMax, Modo: ModoDeriva.Verticales));
        }
        return result;
    }

    /// <summary>Selecciona para output un caso o una combinación. CRÍTICO: llamar
    /// <c>SetCaseSelectedForOutput</c> con una combo (o viceversa) puede crashear ETABS
    /// nativamente. Además selecciona el mismo nombre para <c>DatabaseTables</c> display
    /// — flujo SEPARADO que determina qué devuelven las tablas de display.</summary>
    private void SeleccionarOutput(string nombre, bool esCombinacion)
    {
        if (string.IsNullOrEmpty(nombre)) return;
        try
        {
            _sesion.Modelo.Results.Setup.DeselectAllCasesAndCombosForOutput();
            if (esCombinacion)
                _sesion.Modelo.Results.Setup.SetComboSelectedForOutput(nombre, true);
            else
                _sesion.Modelo.Results.Setup.SetCaseSelectedForOutput(nombre, true);
        }
        catch { /* best-effort: no interrumpir */ }

        // Para las tablas DatabaseTables (GetTableForDisplayArray), hay que seleccionar
        // los casos/combos por un API SEPARADO. Sin esto la tabla sale vacía para combos
        // recién seleccionados.
        _db.SeleccionarParaDisplay(nombre, esCombinacion);
    }

    private IReadOnlyList<IReadOnlyDictionary<string, string>> LeerSeguro(string clave)
    {
        try { return _db.LeerTabla(clave); }
        catch (ApiException) { return Array.Empty<IReadOnlyDictionary<string, string>>(); }
        catch (InvalidOperationException) { return Array.Empty<IReadOnlyDictionary<string, string>>(); }
    }

    /// <summary>Compara el nombre de caso reportado por la tabla contra el solicitado,
    /// tolerando sufijos que ETABS agrega para combinaciones envelope (p. ej. "MiCombo Max",
    /// "MiCombo Envelope"). Coincidencia exacta, prefix, o match tras quitar sufijos
    /// en paréntesis.</summary>
    private static bool CoincideCaso(string valorTabla, string buscado)
    {
        var a = (valorTabla ?? "").Trim();
        var b = (buscado ?? "").Trim();
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
        // "MiCombo Max" vs "MiCombo"
        if (a.StartsWith(b + " ", StringComparison.OrdinalIgnoreCase)) return true;
        // "MiCombo(Env)" vs "MiCombo"
        int paren = a.IndexOf('(');
        if (paren > 0 && string.Equals(a.Substring(0, paren).Trim(), b, StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    private static string NormalizarDir(string d)
    {
        var t = (d ?? "").Trim();
        if (t.StartsWith("X", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("U1", StringComparison.OrdinalIgnoreCase)) return "X";
        if (t.StartsWith("Y", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("U2", StringComparison.OrdinalIgnoreCase)) return "Y";
        return t;
    }
}
