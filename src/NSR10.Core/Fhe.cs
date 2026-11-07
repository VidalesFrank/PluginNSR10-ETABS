using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Fuerza Horizontal Equivalente (NSR-10 A.4.3): cortante basal estático
/// Vs = Sa(T)·g·M.</summary>
public static class Fhe
{
    /// <summary>Aceleración de la gravedad en m/s². Se usa para pasar de masa (kg) a peso (kN).</summary>
    public const double GravedadMs2 = 9.81;

    /// <summary>Vs en kN a partir de Sa(T) en g y la masa en kg por encima del nivel base.</summary>
    public static double VsKn(double saG, double masaKg)
    {
        if (masaKg < 0) throw new ArgumentOutOfRangeException(nameof(masaKg));
        // Sa·g·M → N; dividimos por 1000 para kN.
        return saG * GravedadMs2 * masaKg / 1000.0;
    }

    /// <summary>Resultado FHE por dirección: usa Sa(T) y k(T) del período elegido por OpcionT.
    /// Reporta ambos siempre vía <see cref="CalcularAmbos"/>.</summary>
    public static ResultadoFhePorDireccion CalcularPorDireccion(
        double tParaCyK,
        ResultadoEspectro espectro,
        double masaKg)
    {
        var sa = Espectro.Sa(tParaCyK, espectro);
        var vs = VsKn(sa, masaKg);
        var k = PeriodoAproximado.K(tParaCyK);
        return new ResultadoFhePorDireccion(tParaCyK, sa, masaKg, vs, k);
    }

    /// <summary>Calcula FHE para X e Y usando la opción de T solicitada.</summary>
    public static ResultadoFhe Calcular(
        ResultadoEspectro espectro,
        ResultadoPeriodo periodo,
        double masaKg,
        OpcionTParaCyK opcion)
    {
        double tX, tY;
        switch (opcion)
        {
            case OpcionTParaCyK.TDef:
                tX = periodo.TDefX; tY = periodo.TDefY; break;
            case OpcionTParaCyK.TModal:
                tX = periodo.TModalX; tY = periodo.TModalY; break;
            default:
                throw new ArgumentOutOfRangeException(nameof(opcion));
        }
        return new ResultadoFhe(
            X: CalcularPorDireccion(tX, espectro, masaKg),
            Y: CalcularPorDireccion(tY, espectro, masaKg),
            OpcionT: opcion);
    }
}
