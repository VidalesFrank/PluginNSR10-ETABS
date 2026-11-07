namespace NSR10.Core.Modelos;

/// <summary>Resultado del ajuste A.5.4.5 para una dirección.</summary>
/// <param name="VsKn">Cortante estático Vs en la dirección.</param>
/// <param name="VdinKn">Cortante dinámico del caso RS en la base.</param>
/// <param name="PorcentajeObjetivo">0.80 si regular, 0.90 si irregular.</param>
/// <param name="VObjetivoKn">p·Vs.</param>
/// <param name="Factor">Factor requerido = VObjetivo / Vdin.</param>
/// <param name="RequiereIncremento">True si hay que escalar hacia arriba.</param>
/// <param name="FactorReduccion">Si no requiere incremento, factor con el que se podría reducir
/// (= V_obj / V_din &lt; 1).</param>
public sealed record ResultadoAjustePorDireccion(
    double VsKn,
    double VdinKn,
    double PorcentajeObjetivo,
    double VObjetivoKn,
    double Factor,
    bool RequiereIncremento,
    double FactorReduccion);

/// <summary>Resultado del ajuste para ambas direcciones.</summary>
public sealed record ResultadoAjuste(
    ResultadoAjustePorDireccion X,
    ResultadoAjustePorDireccion Y,
    bool EsIrregular,
    double Tolerancia);
