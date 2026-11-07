namespace NSR10.Core.Modelos;

/// <summary>Sistema estructural con sus parámetros de período aproximado (NSR-10 A.4.2-1)
/// y su R0.</summary>
/// <param name="Nombre">Descripción del sistema, para trazabilidad en la memoria.</param>
/// <param name="Ct">Coeficiente para Ta = Ct·hn^α.</param>
/// <param name="Alpha">Exponente α.</param>
/// <param name="R0">Coeficiente de disipación de energía básico (A.3.3.3). Entrada manual.</param>
public sealed record Sistema(
    string Nombre,
    double Ct,
    double Alpha,
    double R0);

/// <summary>Catálogo mínimo de sistemas listado en la tabla A.4.2-1. El usuario puede además
/// crear uno libre con sus propios Ct/α.</summary>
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
