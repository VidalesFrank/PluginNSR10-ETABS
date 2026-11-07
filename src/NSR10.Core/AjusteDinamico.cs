using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Ajuste del cortante dinámico (NSR-10 A.5.4.5).
/// Compara V_din con p·Vs (p = 0.80 regular, 0.90 irregular) y calcula el factor requerido.
/// Idempotente: aplicado dos veces sobre un modelo ya ajustado, el factor da ≈ 1 y no hace nada.</summary>
public static class AjusteDinamico
{
    /// <summary>Tolerancia por defecto para compensar el redondeo del re-análisis (0.1 %).</summary>
    public const double ToleranciaPorDefecto = 0.001;

    public static double PorcentajeObjetivo(bool esIrregular) => esIrregular ? 0.90 : 0.80;

    /// <summary>Calcula el factor para una dirección. No modifica nada.</summary>
    public static ResultadoAjustePorDireccion CalcularPorDireccion(
        double vsKn,
        double vdinKn,
        bool esIrregular)
    {
        if (vsKn <= 0) throw new ArgumentOutOfRangeException(nameof(vsKn), "Vs debe ser positivo.");
        if (vdinKn <= 0) throw new ArgumentOutOfRangeException(nameof(vdinKn), "V_din debe ser positivo.");

        var p = PorcentajeObjetivo(esIrregular);
        var vObj = p * vsKn;
        var factor = vObj / vdinKn;
        var requiereIncremento = factor > 1.0;
        return new ResultadoAjustePorDireccion(
            VsKn: vsKn,
            VdinKn: vdinKn,
            PorcentajeObjetivo: p,
            VObjetivoKn: vObj,
            Factor: factor,
            RequiereIncremento: requiereIncremento,
            FactorReduccion: factor);  // < 1 si se podría reducir; = factor para trazabilidad.
    }

    public static ResultadoAjuste Calcular(
        double vsXkn, double vdinXkn,
        double vsYkn, double vdinYkn,
        bool esIrregular,
        double tolerancia = ToleranciaPorDefecto)
    {
        return new ResultadoAjuste(
            X: CalcularPorDireccion(vsXkn, vdinXkn, esIrregular),
            Y: CalcularPorDireccion(vsYkn, vdinYkn, esIrregular),
            EsIrregular: esIrregular,
            Tolerancia: tolerancia);
    }

    /// <summary>Factor efectivo que se le aplica al scale factor del caso RS: factor·(1 + tol).
    /// Solo cuando RequiereIncremento es true.</summary>
    public static double FactorAplicado(ResultadoAjustePorDireccion r, double tolerancia = ToleranciaPorDefecto)
        => r.RequiereIncremento ? r.Factor * (1.0 + tolerancia) : 1.0;
}
