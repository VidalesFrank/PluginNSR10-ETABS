using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Escalado de los SF de un caso RS. Extraído como función pura para que los
/// tests no dependan de ETABS.</summary>
public static class EscaladoSf
{
    /// <summary>Multiplica el SF de cada carga por <paramref name="factor"/>. Reporta además
    /// si el caso tiene cargas en U1 y U2 simultáneamente (regla PROMPT 5.6: "se escalan
    /// todas con el mismo factor y se avisa").</summary>
    public static (IReadOnlyList<CargaEspectralEscalada> cargas, bool tieneAmbas)
        Escalar(IReadOnlyList<CargaEspectral> actuales, double factor)
    {
        if (factor <= 0) throw new ArgumentOutOfRangeException(nameof(factor));
        var escaladas = new List<CargaEspectralEscalada>(actuales.Count);
        foreach (var c in actuales)
        {
            escaladas.Add(new CargaEspectralEscalada(
                Direccion: c.Direccion,
                Funcion: c.FuncionEspectral,
                SFAntes: c.FactorEscala,
                SFDespues: c.FactorEscala * factor,
                Csys: c.SistemaCoord,
                Angulo: c.AnguloGrados));
        }
        bool u1 = actuales.Any(c => string.Equals(c.Direccion, "U1", StringComparison.OrdinalIgnoreCase));
        bool u2 = actuales.Any(c => string.Equals(c.Direccion, "U2", StringComparison.OrdinalIgnoreCase));
        return (escaladas, u1 && u2);
    }

    /// <summary>Dadas las asignaciones de casos a direcciones X e Y, y los factores por
    /// dirección, construye el mapa caso→factor. Si un caso está en ambas direcciones,
    /// se usa el mayor factor (ser conservador: si una dirección necesita escalar más, la
    /// otra queda ligeramente sobredimensionada, nunca por debajo).</summary>
    public static IReadOnlyDictionary<string, double> ConstruirFactoresPorCaso(
        string casoX, double factorX,
        string casoY, double factorY)
    {
        var map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (string.Equals(casoX, casoY, StringComparison.OrdinalIgnoreCase))
            map[casoX] = Math.Max(factorX, factorY);
        else
        {
            map[casoX] = factorX;
            map[casoY] = factorY;
        }
        return map;
    }
}
