using ETABSv1;

namespace NSR10.EtabsAdapter.Modelos;

/// <summary>Clasificación de un caso de carga para el flujo del plugin.</summary>
public enum TipoCaso { Modal, Espectral, EstaticoSismico, Otro }

/// <summary>Carga aplicada dentro de un caso de espectro de respuesta.</summary>
/// <param name="Direccion">"U1", "U2", "U3" según la API de ETABS.</param>
/// <param name="FuncionEspectral">Nombre de la función espectral asociada.</param>
/// <param name="FactorEscala">Scale Factor actual en ETABS. Es el que se modifica al ajustar.</param>
/// <param name="SistemaCoord">Sistema de coordenadas de la carga.</param>
/// <param name="AnguloGrados">Ángulo de la excitación (grados).</param>
public sealed record CargaEspectral(
    string Direccion,
    string FuncionEspectral,
    double FactorEscala,
    string SistemaCoord,
    double AnguloGrados);

/// <summary>Un caso de carga detectado en el modelo.</summary>
/// <param name="Nombre">Nombre tal como aparece en ETABS.</param>
/// <param name="Tipo">Clasificación para el flujo NSR-10.</param>
/// <param name="TipoCrudoApi">Tipo exacto que devuelve <c>cLoadCases.GetTypeOAPI_1</c>.</param>
/// <param name="Cargas">Solo para casos Espectral: desglose de direcciones excitadas.</param>
public sealed record CasoCarga(
    string Nombre,
    TipoCaso Tipo,
    eLoadCaseType TipoCrudoApi,
    IReadOnlyList<CargaEspectral>? Cargas = null);

/// <summary>Un patrón de carga tipo Quake (sísmico estático) con su excentricidad y C.</summary>
/// <param name="Nombre">Nombre del patrón.</param>
/// <param name="Codigo">Código autoseismic reportado por ETABS (p. ej. "User Coefficient", "ASCE 7-16").</param>
public sealed record PatronSismico(
    string Nombre,
    string Codigo);
