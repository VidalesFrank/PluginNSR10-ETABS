namespace NSR10.Core.Modelos;

/// <summary>Resultados del cortante basal por FHE (NSR-10 A.4.3) para una dirección.</summary>
/// <param name="T">Período usado para Sa.</param>
/// <param name="SaG">Sa(T) en g.</param>
/// <param name="MasaKg">Masa sísmica por encima del nivel base.</param>
/// <param name="VsKn">Cortante basal estático Vs en kN.</param>
/// <param name="K">Exponente de distribución en altura.</param>
public sealed record ResultadoFhePorDireccion(
    double T,
    double SaG,
    double MasaKg,
    double VsKn,
    double K);

/// <summary>Resultados agregados de FHE para ambas direcciones y ambas opciones de T.</summary>
/// <param name="X">Dirección X.</param>
/// <param name="Y">Dirección Y.</param>
/// <param name="OpcionT">Qué período se usó para el coeficiente estático y k.</param>
public sealed record ResultadoFhe(
    ResultadoFhePorDireccion X,
    ResultadoFhePorDireccion Y,
    OpcionTParaCyK OpcionT);
