using NSR10.Core.Modelos;

namespace NSR10.EtabsAdapter.Modelos;

/// <summary>Carga espectral escalada con su SF antes y después.</summary>
public sealed record CargaEspectralEscalada(
    string Direccion,
    string Funcion,
    double SFAntes,
    double SFDespues,
    string Csys,
    double Angulo);

/// <summary>Un caso RS modificado durante el ajuste, con sus cargas antes/después.</summary>
public sealed record CasoAjustado(
    string NombreCaso,
    double FactorAplicado,
    IReadOnlyList<CargaEspectralEscalada> Cargas,
    bool TieneCargasEnAmbasDirecciones);

/// <summary>Resumen completo del ajuste. Siempre se devuelve, incluso si no se escribió
/// en el modelo (en cuyo caso <see cref="SeAplicoEscritura"/> es false y los campos de
/// "después" vienen vacíos).</summary>
/// <param name="Calculo">Lo que calculó el Core con los datos previos al ajuste.</param>
/// <param name="SeAplicoEscritura">True si realmente se tocaron los SF del modelo.</param>
/// <param name="RutaRespaldoEdb">Ruta del .EDB respaldado, o null si no se respaldó.</param>
/// <param name="CasosModificados">Casos RS que se escalaron, con el detalle por carga.</param>
/// <param name="VdinXKnDespues">Cortante dinámico X después del re-análisis (null si no se corrió).</param>
/// <param name="VdinYKnDespues">Cortante dinámico Y después del re-análisis.</param>
/// <param name="Advertencias">Avisos no bloqueantes (p. ej. caso con U1 y U2 simultáneos).</param>
public sealed record ResumenAjuste(
    ResultadoAjuste Calculo,
    bool SeAplicoEscritura,
    string? RutaRespaldoEdb,
    IReadOnlyList<CasoAjustado> CasosModificados,
    double? VdinXKnDespues,
    double? VdinYKnDespues,
    IReadOnlyList<string> Advertencias);
