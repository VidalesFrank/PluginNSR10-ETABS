namespace NSR10.Core.Modelos;

/// <summary>Parámetros del espectro elástico (NSR-10 A.2.6) en g.</summary>
/// <param name="Aa">Aceleración horizontal (del municipio).</param>
/// <param name="Av">Aceleración vertical.</param>
/// <param name="Fa">Coeficiente del sitio para el rango de aceleración (A.2.4-3).</param>
/// <param name="Fv">Coeficiente del sitio para el rango de velocidades (A.2.4-4).</param>
/// <param name="I">Coeficiente de importancia.</param>
/// <param name="Tc">Período de esquina corto (s).</param>
/// <param name="TL">Período de esquina largo (s).</param>
/// <param name="MesetaSa">Valor plano 2.5·Aa·Fa·I.</param>
public sealed record ResultadoEspectro(
    double Aa, double Av, double Fa, double Fv, double I,
    double Tc, double TL, double MesetaSa);

/// <summary>Punto discreto del espectro para graficar o comparar con la función de ETABS.</summary>
public sealed record PuntoEspectro(double T, double SaG);
