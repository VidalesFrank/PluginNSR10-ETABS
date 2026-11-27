using NSR10.Core.Modelos;

namespace NSR10.EtabsAdapter.Modelos;

/// <summary>Una fila de la solicitud de fisuración: qué sección modificar y con qué factores.</summary>
/// <param name="NombreSeccion">Nombre de la PropFrame o PropArea tal como aparece en ETABS.</param>
/// <param name="EsFrame">true = PropFrame (col/viga); false = PropArea (muro/losa).</param>
/// <param name="Tipo">Tipo de uso detectado, para decidir a qué índices aplicar el factor.</param>
/// <param name="FactorI22">Factor absoluto que irá al modifier (NO una multiplicación — el valor
/// final que debe quedar en el modelo). Para frames va al índice 4; para shells se agrega al
/// promedio de los índices de bending/membrana según el tipo.</param>
/// <param name="FactorI33">Idem para el índice 5 del frame, o combinado con I22 en shells.</param>
public sealed record FilaFisuracionRequest(
    string NombreSeccion,
    bool EsFrame,
    TipoElementoFisurable Tipo,
    double FactorI22,
    double FactorI33);

/// <summary>Modificadores originales de una sección guardados antes de aplicar la primera
/// fisuración — la lista completa permite revertir exactamente al estado previo.</summary>
/// <param name="NombreSeccion">Nombre en ETABS.</param>
/// <param name="EsFrame">true = PropFrame; false = PropArea.</param>
/// <param name="Valores">8 valores para frames, 10 para shells. Se vuelven a escribir vía
/// SetModifiers al revertir.</param>
public sealed record ModificadoresOriginal(
    string NombreSeccion,
    bool EsFrame,
    double[] Valores);

/// <summary>Resumen de una corrida del writer: respaldo creado, secciones modificadas, y
/// (si fue la primera vez que se tocaban) los modificadores originales que deben persistirse
/// en el JSON del proyecto para poder revertir en el futuro.</summary>
/// <param name="SeccionesModificadas">Nombre de cada sección que efectivamente recibió SetModifiers.</param>
/// <param name="RutaRespaldoEdb">Ruta del .EDB_preFisuracionNSR10_... creado en esta corrida.</param>
/// <param name="OriginalesNuevos">Si en esta corrida se leyeron modifiers originales por primera
/// vez (no había copia previa), vienen aquí. El caller los persiste.</param>
/// <param name="Advertencias">Mensajes no bloqueantes (ej. secciones no encontradas).</param>
public sealed record ResumenFisuracion(
    IReadOnlyList<string> SeccionesModificadas,
    string? RutaRespaldoEdb,
    IReadOnlyList<ModificadoresOriginal> OriginalesNuevos,
    IReadOnlyList<string> Advertencias);
