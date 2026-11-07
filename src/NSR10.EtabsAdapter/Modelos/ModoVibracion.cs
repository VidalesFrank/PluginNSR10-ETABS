namespace NSR10.EtabsAdapter.Modelos;

/// <summary>Un modo de vibración con su participación modal (tabla "Modal Participating
/// Mass Ratios" de ETABS).</summary>
/// <param name="CasoModal">Caso modal asociado (ej. "Modal").</param>
/// <param name="NumeroModo">Número del modo (1..N).</param>
/// <param name="PeriodoS">Período del modo en segundos.</param>
/// <param name="UX">Participación modal de masa en X (0..1).</param>
/// <param name="UY">Participación modal en Y (0..1).</param>
/// <param name="UZ">Participación modal en Z (0..1).</param>
/// <param name="SumUX">Acumulado de UX hasta este modo (0..1).</param>
/// <param name="SumUY">Acumulado de UY.</param>
public sealed record ModoVibracion(
    string CasoModal,
    int NumeroModo,
    double PeriodoS,
    double UX,
    double UY,
    double UZ,
    double SumUX,
    double SumUY);
