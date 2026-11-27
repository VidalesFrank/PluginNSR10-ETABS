using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Chequeo del coeficiente de estabilidad Qᵢ (NSR-10 A.6.5): mide los efectos P-Δ
/// en cada piso-dirección. La fórmula es Qᵢ = (Pᵢ · Δᵢ) / (Vᵢ · hᵢ), donde:
/// <list type="bullet">
/// <item>Pᵢ = peso sísmico acumulado sobre el piso i.</item>
/// <item>Δᵢ = deriva entrepiso absoluta (NO razón).</item>
/// <item>Vᵢ = cortante sísmico en el piso i, en la dirección del cálculo.</item>
/// <item>hᵢ = altura entrepiso.</item>
/// </list>
///
/// <b>Umbrales NSR-10 A.6.5.1:</b>
/// <list type="bullet">
/// <item>Qᵢ ≤ 0.10 → efectos despreciables.</item>
/// <item>0.10 &lt; Qᵢ ≤ 0.30 → amplificar fuerzas y deflexiones por 1/(1 − Qᵢ).</item>
/// <item>Qᵢ &gt; 0.30 → estructura potencialmente inestable, rediseñar.</item>
/// </list></summary>
public static class ChequeoPDelta
{
    public const double UmbralOk = 0.10;
    public const double UmbralRediseñar = 0.30;

    /// <summary>Calcula Q, el veredicto y el factor de amplificación por piso-dirección.</summary>
    public static IReadOnlyList<EvaluacionPDelta> Evaluar(IEnumerable<PDeltaInput> inputs)
    {
        var res = new List<EvaluacionPDelta>();
        foreach (var d in inputs)
        {
            double q = (d.V > 0 && d.Altura > 0)
                ? (d.P * d.Delta) / (d.V * d.Altura)
                : 0;
            VeredictoPDelta veredicto;
            double factor;
            if (q > UmbralRediseñar)
            {
                veredicto = VeredictoPDelta.Rediseñar;
                factor = double.PositiveInfinity;
            }
            else if (q > UmbralOk)
            {
                veredicto = VeredictoPDelta.Amplificar;
                factor = 1.0 / (1.0 - q);
            }
            else
            {
                veredicto = VeredictoPDelta.Ok;
                factor = 1.0;
            }
            res.Add(new EvaluacionPDelta(
                d.Piso, d.Direccion, d.P, d.Delta, d.V, d.Altura, q, veredicto, factor));
        }
        return res;
    }

    /// <summary>Peor Q por dirección — útil para resúmenes de UI.</summary>
    public static IReadOnlyList<(string Direccion, string PeorPiso, double PeorQ, VeredictoPDelta Veredicto)>
        Resumir(IEnumerable<EvaluacionPDelta> evaluaciones)
    {
        var res = new List<(string, string, double, VeredictoPDelta)>();
        foreach (var g in evaluaciones.GroupBy(e => e.Direccion))
        {
            var peor = g.MaxBy(e => e.Q);
            if (peor is null) continue;
            res.Add((g.Key, peor.Piso, peor.Q, peor.Veredicto));
        }
        return res;
    }
}
