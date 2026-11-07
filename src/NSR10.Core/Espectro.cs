using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Espectro elástico de aceleraciones NSR-10 A.2.6, en g. Sin R: R se aplica en las
/// combinaciones del modelo, no en el espectro.</summary>
public static class Espectro
{
    /// <summary>Calcula los parámetros del espectro para un sitio dado.</summary>
    public static ResultadoEspectro Calcular(DatosSitio sitio)
    {
        var Aa = sitio.Municipio.Aa;
        var Av = sitio.Municipio.Av;
        var Fa = TablasFaFv.Fa(Aa, sitio.Suelo);
        var Fv = TablasFaFv.Fv(Av, sitio.Suelo);
        var I = sitio.I;

        // A.2.6: Tc = 0.48·Av·Fv / (Aa·Fa);  TL = 2.4·Fv.
        var Tc = 0.48 * Av * Fv / (Aa * Fa);
        var TL = 2.4 * Fv;
        var meseta = 2.5 * Aa * Fa * I;

        return new ResultadoEspectro(Aa, Av, Fa, Fv, I, Tc, TL, meseta);
    }

    /// <summary>Sa(T) en g según los tres tramos de A.2.6.</summary>
    public static double Sa(double T, ResultadoEspectro r)
    {
        if (T < 0.0) throw new ArgumentOutOfRangeException(nameof(T), "T no puede ser negativo.");
        if (T < r.Tc) return r.MesetaSa;                                 // meseta corta
        if (T <= r.TL) return 1.2 * r.Av * r.Fv * r.I / T;                // rama 1/T
        return 1.2 * r.Av * r.Fv * r.TL * r.I / (T * T);                  // rama larga 1/T²
    }

    /// <summary>Genera puntos del espectro para graficar o cargar la función en ETABS.
    /// Densifica la transición alrededor de Tc y TL para suavizar la curva.</summary>
    public static IReadOnlyList<PuntoEspectro> GenerarPuntos(
        ResultadoEspectro r,
        double Tmax = 6.0,
        int cantidad = 240)
    {
        if (Tmax <= 0) throw new ArgumentOutOfRangeException(nameof(Tmax));
        if (cantidad < 10) throw new ArgumentOutOfRangeException(nameof(cantidad));

        var ts = new SortedSet<double>();
        for (int i = 0; i <= cantidad; i++) ts.Add(i * Tmax / cantidad);
        // Puntos clave: 0, Tc, TL para que la curva tenga esquinas limpias.
        ts.Add(0.0);
        ts.Add(r.Tc);
        ts.Add(r.TL);
        return ts.Where(t => t <= Tmax).Select(t => new PuntoEspectro(t, Sa(t, r))).ToList();
    }
}
