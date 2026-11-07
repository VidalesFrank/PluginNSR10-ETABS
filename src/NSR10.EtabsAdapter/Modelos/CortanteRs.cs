namespace NSR10.EtabsAdapter.Modelos;

/// <summary>Reacción base para un caso espectral. Los valores son envolventes, por lo que
/// siempre se toma el valor absoluto para comparar contra Vs.</summary>
public sealed record CortanteRsBase(
    string Caso,
    double FxKn,   // |FX|
    double FyKn,   // |FY|
    double FzKn);  // |FZ|
