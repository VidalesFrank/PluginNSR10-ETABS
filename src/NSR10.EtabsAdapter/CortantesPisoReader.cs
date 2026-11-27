using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Cortante sísmico por piso en una dirección. Útil para el chequeo P-Δ
/// (Qᵢ = P·Δ/(V·h)) donde V es el cortante acumulado en el piso.</summary>
/// <param name="Piso">Piso al que pertenece la lectura.</param>
/// <param name="Caso">Caso/combo del que proviene.</param>
/// <param name="Direccion">"X" o "Y".</param>
/// <param name="Cortante">Cortante |V| en kN.</param>
public sealed record CortantePiso(string Piso, string Caso, string Direccion, double Cortante);

/// <summary>Lee la tabla "Story Forces" (o equivalente) de ETABS para obtener el cortante
/// sísmico por piso y dirección. Para P-Δ se consulta en el nivel "Top" o "Bottom" del
/// piso — el reader toma el valor absoluto máximo encontrado en la fila.</summary>
public sealed class CortantesPisoReader
{
    private readonly EtabsSession _sesion;
    private readonly DatabaseTablesHelper _db;

    public CortantesPisoReader(EtabsSession sesion, DatabaseTablesHelper db)
    {
        _sesion = sesion;
        _db = db;
    }

    /// <summary>Lee los cortantes de piso para un caso o combinación y dirección. Cuando
    /// ETABS reporta dos filas por piso (Top y Bottom), devolvemos el |máximo|.
    /// <paramref name="esCombinacion"/> determina si usar <c>SetComboSelectedForOutput</c>
    /// vs <c>SetCaseSelectedForOutput</c> — llamar el equivocado puede crashear ETABS.</summary>
    public IReadOnlyList<CortantePiso> LeerCortantes(string caso, string dir, bool esCombinacion = false)
    {
        var clave = _db.ResolverClaveTabla("Story Forces", "Story Shears");
        if (clave is null) return Array.Empty<CortantePiso>();

        SeleccionarOutput(caso, esCombinacion);

        var filas = LeerSeguro(clave);
        var porPiso = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        string[] candV = dir == "X"
            ? new[] { "VX", "Vx", "V X", "FX", "P", "SV X" }   // último recurso: FX
            : new[] { "VY", "Vy", "V Y", "FY", "P", "SV Y" };
        foreach (var f in filas)
        {
            if (!TablaUtils.TryResolverColumna(f, out var kPiso, "Story")) continue;
            if (!TablaUtils.TryResolverColumna(f, out var kCaso, "Output Case", "Case")) continue;
            if (!CoincideCaso(f[kCaso], caso)) continue;

            if (!TablaUtils.TryResolverColumna(f, out var kV, candV)) continue;
            if (!TablaUtils.TryParseInvariant(f[kV], out double v)) continue;

            double vAbs = Math.Abs(v);
            if (!porPiso.TryGetValue(f[kPiso], out var prev) || vAbs > prev)
                porPiso[f[kPiso]] = vAbs;
        }

        return porPiso
            .Select(kv => new CortantePiso(kv.Key, caso, dir, kv.Value))
            .ToList();
    }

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
        catch { /* best-effort */ }

        // DatabaseTables.GetTableForDisplayArray requiere selección por API separado.
        _db.SeleccionarParaDisplay(nombre, esCombinacion);
    }

    private IReadOnlyList<IReadOnlyDictionary<string, string>> LeerSeguro(string clave)
    {
        try { return _db.LeerTabla(clave); }
        catch (ApiException) { return Array.Empty<IReadOnlyDictionary<string, string>>(); }
        catch (InvalidOperationException) { return Array.Empty<IReadOnlyDictionary<string, string>>(); }
    }

    /// <summary>Coincidencia tolerante a sufijos envelope ("MiCombo Max", "MiCombo(Env)").</summary>
    private static bool CoincideCaso(string valorTabla, string buscado)
    {
        var a = (valorTabla ?? "").Trim();
        var b = (buscado ?? "").Trim();
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
        if (a.StartsWith(b + " ", StringComparison.OrdinalIgnoreCase)) return true;
        int paren = a.IndexOf('(');
        if (paren > 0 && string.Equals(a.Substring(0, paren).Trim(), b, StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }
}
