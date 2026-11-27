using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Conjunto de factores de fisuración a aplicar a la rigidez (I para frames, bending
/// y membrana para shells) de elementos de concreto. Siguen la convención común de ACI 318
/// (10.11.1) adoptada en la práctica NSR-10.</summary>
/// <param name="Columnas">Factor para columnas (típ. 0.70).</param>
/// <param name="Vigas">Factor para vigas (típ. 0.35).</param>
/// <param name="MurosNoFisurados">Factor para muros que no han alcanzado agrietamiento (0.70).</param>
/// <param name="MurosFisurados">Factor para muros fisurados / cargas sísmicas (0.35).</param>
/// <param name="Losas">Factor para losas (0.25).</param>
public sealed record FactoresFisuracionPreset(
    double Columnas,
    double Vigas,
    double MurosNoFisurados,
    double MurosFisurados,
    double Losas);

/// <summary>Catálogo de presets de factores de fisuración. El usuario puede sobreescribir
/// valor por valor en la UI; el preset solo es un punto de partida.</summary>
public static class FactoresFisuracion
{
    /// <summary>Preset NSR-10 / ACI estándar. Columnas 0.70, vigas 0.35, muros 0.70/0.35
    /// según hayan alcanzado el agrietamiento, losas 0.25.</summary>
    public static readonly FactoresFisuracionPreset Nsr10 =
        new(Columnas: 0.70, Vigas: 0.35, MurosNoFisurados: 0.70, MurosFisurados: 0.35, Losas: 0.25);

    /// <summary>"Devolver al elástico" — factor 1.0 en todo. Se usa como preset para revertir
    /// los modificadores que se aplicaron con Nsr10.</summary>
    public static readonly FactoresFisuracionPreset Elastico =
        new(Columnas: 1.0, Vigas: 1.0, MurosNoFisurados: 1.0, MurosFisurados: 1.0, Losas: 1.0);

    /// <summary>Factor por defecto para el tipo de elemento según el preset elegido. Para
    /// muros, usa el valor "fisurado" porque es el más habitual bajo cargas sísmicas; el
    /// usuario puede cambiarlo por sección en la UI.</summary>
    public static double FactorPorTipo(FactoresFisuracionPreset p, TipoElementoFisurable tipo)
        => tipo switch
        {
            TipoElementoFisurable.Columna      => p.Columnas,
            TipoElementoFisurable.Viga         => p.Vigas,
            TipoElementoFisurable.Brace        => 1.0,   // no se fisura — típicamente acero
            TipoElementoFisurable.MuroPier     => p.MurosFisurados,
            TipoElementoFisurable.MuroSpandrel => p.MurosFisurados,
            TipoElementoFisurable.Losa         => p.Losas,
            _                                  => 1.0,
        };
}
