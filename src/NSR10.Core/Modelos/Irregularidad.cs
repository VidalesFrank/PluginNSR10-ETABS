namespace NSR10.Core.Modelos;

/// <summary>Plano o altura, para separar irregularidades según A.3.3.</summary>
public enum TipoIrregularidad { Planta, Altura, Redundancia }

/// <summary>Cómo se detecta la irregularidad.</summary>
public enum ModoDeteccion { Auto, Semiautomatica, Manual }

/// <summary>Descripción de una irregularidad NSR-10 con su coeficiente φ.</summary>
public sealed record DefinicionIrregularidad(
    CodigoIrregularidad Codigo,
    TipoIrregularidad Tipo,
    double Phi,
    ModoDeteccion Modo,
    string Descripcion);

/// <summary>Resultado concreto de la evaluación de una irregularidad en un edificio.</summary>
/// <param name="Definicion">Catálogo que generó este resultado.</param>
/// <param name="Presente">True si la irregularidad aplica.</param>
/// <param name="Nota">Si se sobrescribe un auto, es obligatorio dejar nota.</param>
/// <param name="ValorDetonante">Valor numérico que disparó el chequeo automático (p. ej. relación δmax/δprom).</param>
/// <param name="Piso">Piso donde se presenta, cuando aplica.</param>
public sealed record EvaluacionIrregularidad(
    DefinicionIrregularidad Definicion,
    bool Presente,
    string? Nota = null,
    double? ValorDetonante = null,
    string? Piso = null);

/// <summary>Agrupa los coeficientes finales φp, φa, φr y el R resultante (A.3.3.3).</summary>
public sealed record ResultadoIrregularidades(
    double PhiP,
    double PhiA,
    double PhiR,
    double R0,
    double R,
    bool EsIrregular,
    IReadOnlyList<EvaluacionIrregularidad> Evaluaciones);
