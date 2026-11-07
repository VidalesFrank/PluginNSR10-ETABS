using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Tablas de amplificación del suelo (NSR-10 A.2.4-3 y A.2.4-4) con interpolación
/// lineal entre columnas. Fuera del rango 0.10 ≤ Aa|Av ≤ 0.50 se usa el extremo más cercano
/// (PROMPT §5.1). Perfil F no se soporta aquí: requiere A.2.10.</summary>
public static class TablasFaFv
{
    // Puntos de interpolación comunes a Fa (en Aa) y Fv (en Av).
    private static readonly double[] _puntos =
        { 0.10, 0.15, 0.20, 0.25, 0.30, 0.35, 0.40, 0.45, 0.50 };

    // Tabla A.2.4-3: Fa por tipo de suelo, en función de Aa.
    private static readonly Dictionary<TipoSuelo, double[]> _tablaFa = new()
    {
        [TipoSuelo.A] = new[] { 0.8, 0.8, 0.8, 0.8, 0.8, 0.8, 0.8, 0.8, 0.8 },
        [TipoSuelo.B] = new[] { 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0 },
        [TipoSuelo.C] = new[] { 1.2, 1.2, 1.2, 1.15, 1.1, 1.05, 1.0, 1.0, 1.0 },
        [TipoSuelo.D] = new[] { 1.6, 1.5, 1.4, 1.3, 1.2, 1.15, 1.1, 1.05, 1.0 },
        [TipoSuelo.E] = new[] { 2.5, 2.1, 1.7, 1.45, 1.2, 1.05, 0.9, 0.9, 0.9 },
    };

    // Tabla A.2.4-4: Fv por tipo de suelo, en función de Av.
    private static readonly Dictionary<TipoSuelo, double[]> _tablaFv = new()
    {
        [TipoSuelo.A] = new[] { 0.8, 0.8, 0.8, 0.8, 0.8, 0.8, 0.8, 0.8, 0.8 },
        [TipoSuelo.B] = new[] { 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0 },
        [TipoSuelo.C] = new[] { 1.7, 1.65, 1.6, 1.55, 1.5, 1.45, 1.4, 1.35, 1.3 },
        [TipoSuelo.D] = new[] { 2.4, 2.2, 2.0, 1.9, 1.8, 1.7, 1.6, 1.55, 1.5 },
        [TipoSuelo.E] = new[] { 3.5, 3.35, 3.2, 3.0, 2.8, 2.6, 2.4, 2.4, 2.4 },
    };

    public static double Fa(double Aa, TipoSuelo suelo)
    {
        ValidarSuelo(suelo);
        return Interpolar(Aa, _tablaFa[suelo]);
    }

    public static double Fv(double Av, TipoSuelo suelo)
    {
        ValidarSuelo(suelo);
        return Interpolar(Av, _tablaFv[suelo]);
    }

    private static void ValidarSuelo(TipoSuelo suelo)
    {
        if (suelo == TipoSuelo.F)
            throw new InvalidOperationException(
                "Perfil de suelo tipo F: requiere estudio particular de amplificación (NSR-10 A.2.10). " +
                "No se puede calcular Fa/Fv con tablas.");
    }

    private static double Interpolar(double x, double[] valores)
    {
        if (x <= _puntos[0]) return valores[0];
        if (x >= _puntos[^1]) return valores[^1];
        for (int i = 1; i < _puntos.Length; i++)
        {
            if (x <= _puntos[i])
            {
                double t = (x - _puntos[i - 1]) / (_puntos[i] - _puntos[i - 1]);
                return valores[i - 1] + t * (valores[i] - valores[i - 1]);
            }
        }
        return valores[^1]; // defensivo; nunca cae aquí porque arriba se clampa
    }
}
