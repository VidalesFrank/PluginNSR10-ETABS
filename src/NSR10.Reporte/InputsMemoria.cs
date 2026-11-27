using NSR10.Core.Modelos;

namespace NSR10.Reporte;

/// <summary>DTO de entrada para el generador de memoria. El Plugin arma este objeto a partir
/// de su <c>EstadoPlugin</c> (estado vivo), y el <see cref="GeneradorMemoriaExcel"/> lo
/// consume. Mantiene <c>NSR10.Reporte</c> desacoplado de ETABS y de WinForms, lo que permite
/// generar el reporte en pruebas con datos sintéticos.</summary>
public sealed record InputsMemoria(
    // Metadatos del modelo y la corrida
    string NombreModelo,
    string? RutaModelo,
    DateTime FechaGeneracion,
    string? MemoProyecto,

    // Sitio
    DatosSitio? Sitio,
    CategoriaDisipacion Categoria,
    SistemaResistente? SistemaResistente,
    double R0,
    bool R0OverrideManual,
    double? HmaxPermitidoMetros,

    // Geometría / pisos
    string? PisoBase,
    IReadOnlyList<Piso> Pisos,

    // Casos elegidos
    string? CasoModal,
    string? CasoRsX,
    string? CasoRsY,
    string? CasoIrregX,
    string? CasoIrregY,
    string? ComboDerivaX,
    string? ComboDerivaY,
    string? FuenteMasaNombre,
    bool FuenteMasaEsCombo,

    // Modal
    double TModalX,
    double TModalY,
    double MasaKg,
    OpcionTParaCyK OpcionT,

    // Resultados del Core
    ResultadoEspectro? Espectro,
    IReadOnlyList<PuntoEspectro>? PuntosEspectro,
    ResultadoPeriodo? Periodo,
    ResultadoFhe? Fhe,
    ResultadoAjuste? Ajuste,
    bool AjusteAplicado,
    string? RutaRespaldoEdb,
    ResultadoIrregularidades? Irregularidades,

    // Chequeos detallados (por código → detecciones detallado)
    IReadOnlyDictionary<CodigoIrregularidad, DeteccionAutomatica> DeteccionesAuto,

    // Torsional por pares (A.3.3.1.1 estricto)
    IReadOnlyList<RazonTorsionalPorPares>? TorsionalPorPares,
    IReadOnlyDictionary<(string Piso, string Dir), double>? RazonesTorsionalesEtabs,

    // Derivas por modo — cada lista ya evaluada vs límite A.6.4
    IReadOnlyList<DerivaEvaluacion>? DerivasEntrepiso,
    IReadOnlyList<DerivaEvaluacion>? DerivasCentroMasa,
    IReadOnlyList<DerivaEvaluacion>? DerivasVerticales,
    double LimiteDeriva,

    // P-Δ ya evaluado
    IReadOnlyList<EvaluacionPDelta>? PDelta,
    ModoDeriva ModoPDelta,

    // Historial de corridas
    IReadOnlyList<SnapshotCorridaDto>? Historial
);

/// <summary>Snapshot mínimo de una corrida para el historial del reporte. Independiente del
/// tipo del Plugin para mantener Reporte sin dependencias upstream.</summary>
public sealed record SnapshotCorridaDto(
    DateTime Timestamp,
    double R,
    double PhiP,
    double PhiA,
    double PhiR,
    double R0,
    bool EsIrregular,
    string Nota);

/// <summary>Piso para el reporte — equivalente al modelo del Adapter pero puesto en Core para
/// que Reporte pueda referenciarlo sin tocar EtabsAdapter.</summary>
public sealed record Piso(string Nombre, double Elevacion, double Altura);
