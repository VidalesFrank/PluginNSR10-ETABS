using NSR10.Core.Modelos;
using AdaMaxDrift = NSR10.EtabsAdapter.Modelos.MaxOverAvgDrift;
using AdaRigidez = NSR10.EtabsAdapter.Modelos.RigidezPiso;
using AdaMasa = NSR10.EtabsAdapter.Modelos.MasaPorPiso;

namespace NSR10.EtabsAdapter;

/// <summary>Puente entre los modelos del Adapter (filas crudas de las tablas de ETABS) y los
/// inputs tipados que espera <see cref="NSR10.Core.DetectorAutomatico"/>.
///
/// El filtrado por caso y el orden de los pisos (abajo→arriba) son responsabilidad del
/// llamador (UI o DevHarness): este adaptador solo convierte.</summary>
public static class AdaptadorIrregularidades
{
    public static IEnumerable<DriftInput> ADriftInputs(IEnumerable<AdaMaxDrift> filas)
        => filas.Select(f => new DriftInput(f.Piso, NormalizarDireccion(f.Direccion), f.Razon));

    public static IEnumerable<RigidezInput> ARigidezInputs(IEnumerable<AdaRigidez> filas)
        => filas.Select(f => new RigidezInput(f.Piso, NormalizarDireccion(f.Direccion), f.RigidezKnPorM));

    /// <summary>Usa MasaX como representante del piso (en diafragma rígido MasaX ≈ MasaY).
    /// Si un modelo tiene masas muy distintas en X e Y, el llamador puede preferir
    /// pasar <see cref="AMasaInputsPromedio"/>.</summary>
    public static IEnumerable<MasaInput> AMasaInputsX(IEnumerable<AdaMasa> filas)
        => filas.Select(f => new MasaInput(f.Piso, f.MasaXKg));

    public static IEnumerable<MasaInput> AMasaInputsPromedio(IEnumerable<AdaMasa> filas)
        => filas.Select(f => new MasaInput(f.Piso, (f.MasaXKg + f.MasaYKg) * 0.5));

    private static string NormalizarDireccion(string direccion)
    {
        var d = (direccion ?? string.Empty).Trim();
        if (d.Equals("X", StringComparison.OrdinalIgnoreCase)) return "X";
        if (d.Equals("Y", StringComparison.OrdinalIgnoreCase)) return "Y";
        if (d.StartsWith("U1", StringComparison.OrdinalIgnoreCase)) return "X";
        if (d.StartsWith("U2", StringComparison.OrdinalIgnoreCase)) return "Y";
        return d;
    }
}
