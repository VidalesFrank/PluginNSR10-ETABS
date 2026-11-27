namespace NSR10.Core.Modelos;

/// <summary>Sistema estructural con sus parámetros de período aproximado (NSR-10 A.4.2-1)
/// y su R0. Es el formato "instanciado" que consume el motor de cálculo — se obtiene de un
/// <see cref="SistemaResistente"/> fijando una <see cref="CategoriaDisipacion"/>.</summary>
/// <param name="Nombre">Descripción del sistema, para trazabilidad en la memoria.</param>
/// <param name="Ct">Coeficiente para Ta = Ct·hn^α.</param>
/// <param name="Alpha">Exponente α.</param>
/// <param name="R0">Coeficiente de disipación de energía básico (A.3.3.3).</param>
public sealed record Sistema(
    string Nombre,
    double Ct,
    double Alpha,
    double R0);

/// <summary>Catálogo mínimo de sistemas listado en la tabla A.4.2-1. El usuario puede además
/// crear uno libre con sus propios Ct/α. Se mantiene por compatibilidad con código previo —
/// nuevos flujos deben usar <see cref="SistemaResistente"/> con categoría de disipación.</summary>
public static class SistemasEstructurales
{
    /// <summary>Pórticos de concreto reforzado resistentes a momento, no limitados por
    /// elementos más rígidos.</summary>
    public static readonly Sistema PorticosConcretoNoLimitados =
        new("Pórticos de concreto reforzado (no limitados)", Ct: 0.047, Alpha: 0.90, R0: 7.0);

    /// <summary>Pórticos de acero estructural no limitados por elementos más rígidos.</summary>
    public static readonly Sistema PorticosAceroNoLimitados =
        new("Pórticos de acero estructural (no limitados)", Ct: 0.072, Alpha: 0.80, R0: 7.0);

    /// <summary>Pórticos arriostrados de acero con diagonales excéntricas restringidas a pandeo.</summary>
    public static readonly Sistema PorticosArriostradosExcentricos =
        new("Pórticos arriostrados de acero con diagonales excéntricas", Ct: 0.073, Alpha: 0.75, R0: 7.0);

    /// <summary>"Todos los otros sistemas" (fila por defecto de la tabla A.4.2-1).</summary>
    public static readonly Sistema OtrosSistemas =
        new("Otros sistemas estructurales", Ct: 0.049, Alpha: 0.75, R0: 5.0);

    public static IReadOnlyList<Sistema> Catalogo { get; } = new[]
    {
        PorticosConcretoNoLimitados,
        PorticosAceroNoLimitados,
        PorticosArriostradosExcentricos,
        OtrosSistemas,
    };
}

/// <summary>Sistema sismo-resistente NSR-10 con su matriz de R₀ por categoría de disipación,
/// zonas de amenaza donde cada categoría está permitida, y alturas máximas aplicables.
/// Es la fuente de verdad para construir un <see cref="Sistema"/> instanciado una vez que el
/// usuario elige la categoría (DMI / DMO / DES) y la ciudad (de la que se obtiene la zona).
///
/// Los valores siguen la tabla NSR-10 A.3-1/A.3-3 para los sistemas de concreto reforzado
/// más usados en Colombia; los límites de altura se basan en A.3-4 aproximado — valores
/// marcados con <see cref="double.PositiveInfinity"/> se interpretan como "sin límite".</summary>
/// <param name="Nombre">Descripción legible.</param>
/// <param name="Clave">Identificador estable para persistir en JSON (sobrevive renombres de UI).</param>
/// <param name="Ct">Coeficiente Ct de A.4.2-1.</param>
/// <param name="Alpha">Exponente α de A.4.2-1.</param>
/// <param name="R0PorCategoria">R₀ por categoría de disipación (NSR-10 A.3-1/A.3-3).</param>
/// <param name="ZonasPermitidas">Para cada categoría, las zonas en que está admitida (A.3-2).</param>
/// <param name="HmaxMetros">Altura máxima permitida por combinación (categoría, zona). Si
/// la combinación no está en el mapa, se asume que no hay límite explícito.</param>
public sealed record SistemaResistente(
    string Nombre,
    string Clave,
    double Ct,
    double Alpha,
    IReadOnlyDictionary<CategoriaDisipacion, double> R0PorCategoria,
    IReadOnlyDictionary<CategoriaDisipacion, HashSet<ZonaAmenaza>> ZonasPermitidas,
    IReadOnlyDictionary<(CategoriaDisipacion Cat, ZonaAmenaza Zona), double> HmaxMetros)
{
    /// <summary>¿Está permitida esta combinación de categoría y zona?</summary>
    public bool EsCombinacionPermitida(CategoriaDisipacion cat, ZonaAmenaza zona)
        => ZonasPermitidas.TryGetValue(cat, out var zonas) && zonas.Contains(zona);

    /// <summary>R₀ nominal para la categoría dada. Devuelve null si la categoría no aplica
    /// al sistema (p. ej. "Combinado" no tiene DMI).</summary>
    public double? ObtenerR0(CategoriaDisipacion cat)
        => R0PorCategoria.TryGetValue(cat, out var r) ? r : (double?)null;

    /// <summary>Altura máxima permitida (m) para la combinación. Devuelve null si no hay
    /// límite declarado (equivale a "sin límite").</summary>
    public double? ObtenerHmax(CategoriaDisipacion cat, ZonaAmenaza zona)
        => HmaxMetros.TryGetValue((cat, zona), out var h) && !double.IsPositiveInfinity(h)
            ? h : (double?)null;

    /// <summary>Construye el <see cref="Sistema"/> clásico (Ct, α, R₀) para compatibilidad
    /// con el resto del motor de cálculo. Si la categoría no aplica, usa un R₀ por defecto.</summary>
    public Sistema ConSistemaClasico(CategoriaDisipacion cat)
        => new(Nombre, Ct, Alpha, ObtenerR0(cat) ?? 5.0);
}

/// <summary>Catálogo NSR-10 de sistemas sismo-resistentes con sus R₀ por categoría. Por ahora
/// cubre los tres más usados en Colombia (concreto reforzado): pórticos, muros, combinado.
/// Se agrega más según demanda del usuario.
///
/// <b>Valores de referencia</b> (NSR-10 Tabla A.3-1 y A.3-3):
/// <list type="bullet">
/// <item>Pórticos de concreto: DMI=2.5 (solo B), DMO=5.0 (B/I), DES=7.0 (B/I/A).</item>
/// <item>Muros de concreto:    DMI=2.5 (solo B), DMO=4.0 (B/I), DES=5.0 (B/I/A).</item>
/// <item>Combinado:            DMO=5.0 (B/I),   DES=7.0 (B/I/A). (Sin DMI.)</item>
/// </list>
/// Los Hmax son aproximados y el usuario puede sobreescribir el R₀ si su proyecto tiene
/// condiciones especiales.</summary>
public static class SistemasResistentes
{
    private static IReadOnlyDictionary<CategoriaDisipacion, HashSet<ZonaAmenaza>> ZonasBasIntAlta() => new Dictionary<CategoriaDisipacion, HashSet<ZonaAmenaza>>
    {
        [CategoriaDisipacion.DES] = new() { ZonaAmenaza.BAJA, ZonaAmenaza.INTERMEDIA, ZonaAmenaza.ALTA },
        [CategoriaDisipacion.DMO] = new() { ZonaAmenaza.BAJA, ZonaAmenaza.INTERMEDIA },
        [CategoriaDisipacion.DMI] = new() { ZonaAmenaza.BAJA },
    };

    private static IReadOnlyDictionary<CategoriaDisipacion, HashSet<ZonaAmenaza>> ZonasSoloCombinado() => new Dictionary<CategoriaDisipacion, HashSet<ZonaAmenaza>>
    {
        [CategoriaDisipacion.DES] = new() { ZonaAmenaza.BAJA, ZonaAmenaza.INTERMEDIA, ZonaAmenaza.ALTA },
        [CategoriaDisipacion.DMO] = new() { ZonaAmenaza.BAJA, ZonaAmenaza.INTERMEDIA },
    };

    // Hmax conservador — infinito donde NSR-10 no limita explícitamente; 20 m para DMI que
    // suele tener limitación práctica. Ajustar en el futuro contra la tabla A.3-4 completa.
    private static IReadOnlyDictionary<(CategoriaDisipacion, ZonaAmenaza), double> HmaxDefault() => new Dictionary<(CategoriaDisipacion, ZonaAmenaza), double>
    {
        [(CategoriaDisipacion.DMI, ZonaAmenaza.BAJA)]       = 20.0,
        [(CategoriaDisipacion.DMO, ZonaAmenaza.BAJA)]       = double.PositiveInfinity,
        [(CategoriaDisipacion.DMO, ZonaAmenaza.INTERMEDIA)] = double.PositiveInfinity,
        [(CategoriaDisipacion.DES, ZonaAmenaza.BAJA)]       = double.PositiveInfinity,
        [(CategoriaDisipacion.DES, ZonaAmenaza.INTERMEDIA)] = double.PositiveInfinity,
        [(CategoriaDisipacion.DES, ZonaAmenaza.ALTA)]       = double.PositiveInfinity,
    };

    /// <summary>Pórticos resistentes a momento de concreto reforzado (NSR-10 A.3-1).</summary>
    public static readonly SistemaResistente PorticosConcreto = new(
        Nombre: "Pórticos resistentes a momento (concreto)",
        Clave: "PORTICOS_CONCRETO",
        Ct: 0.047, Alpha: 0.90,
        R0PorCategoria: new Dictionary<CategoriaDisipacion, double>
        {
            [CategoriaDisipacion.DMI] = 2.5,
            [CategoriaDisipacion.DMO] = 5.0,
            [CategoriaDisipacion.DES] = 7.0,
        },
        ZonasPermitidas: ZonasBasIntAlta(),
        HmaxMetros: HmaxDefault());

    /// <summary>Muros estructurales de concreto reforzado (NSR-10 A.3-3).</summary>
    public static readonly SistemaResistente MurosConcreto = new(
        Nombre: "Muros estructurales (concreto)",
        Clave: "MUROS_CONCRETO",
        Ct: 0.049, Alpha: 0.75,
        R0PorCategoria: new Dictionary<CategoriaDisipacion, double>
        {
            [CategoriaDisipacion.DMI] = 2.5,
            [CategoriaDisipacion.DMO] = 4.0,
            [CategoriaDisipacion.DES] = 5.0,
        },
        ZonasPermitidas: ZonasBasIntAlta(),
        HmaxMetros: HmaxDefault());

    /// <summary>Combinado pórticos + muros (pórticos resisten ≥ 25 % del V basal). NSR-10
    /// no admite DMI para combinado en la práctica común.</summary>
    public static readonly SistemaResistente Combinado = new(
        Nombre: "Combinado pórticos + muros (concreto)",
        Clave: "COMBINADO_CONCRETO",
        Ct: 0.049, Alpha: 0.75,
        R0PorCategoria: new Dictionary<CategoriaDisipacion, double>
        {
            [CategoriaDisipacion.DMO] = 5.0,
            [CategoriaDisipacion.DES] = 7.0,
        },
        ZonasPermitidas: ZonasSoloCombinado(),
        HmaxMetros: HmaxDefault());

    public static IReadOnlyList<SistemaResistente> Catalogo { get; } = new[]
    {
        PorticosConcreto,
        MurosConcreto,
        Combinado,
    };

    /// <summary>Busca un sistema por su clave estable. Devuelve null si no existe (p. ej.
    /// el JSON guardado apunta a un sistema que ya no está en el catálogo).</summary>
    public static SistemaResistente? PorClave(string? clave)
        => clave is null ? null : Catalogo.FirstOrDefault(s =>
            string.Equals(s.Clave, clave, StringComparison.OrdinalIgnoreCase));
}
