using NSR10.Core;

namespace NSR10.EtabsAdapter.Modelos;

/// <summary>Entrada del ajuste A.5.4.5. El Core decide el porcentaje objetivo con
/// <see cref="EsIrregular"/>.</summary>
/// <param name="CasoRsX">Nombre del caso RS asignado a X. Puede ser el mismo que CasoRsY.</param>
/// <param name="CasoRsY">Nombre del caso RS asignado a Y.</param>
/// <param name="VsXKn">Cortante estático Vs en X (del Core).</param>
/// <param name="VsYKn">Cortante estático Vs en Y (del Core).</param>
/// <param name="EsIrregular">φp &lt; 1 o φa &lt; 1 → p = 0.90; si no, 0.80.</param>
/// <param name="Tolerancia">Factor extra en la escritura: SF_nuevo = SF·factor·(1+tol).</param>
public sealed record SolicitudAjuste(
    string CasoRsX,
    string CasoRsY,
    double VsXKn,
    double VsYKn,
    bool EsIrregular,
    double Tolerancia = AjusteDinamico.ToleranciaPorDefecto);
