using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Catálogo y motor de cálculo de irregularidades (NSR-10 A.3.3).
/// Corrige el bug de la hoja Excel: φp y φa se toman como el <b>mínimo</b> de los φ presentes,
/// no un φ fijo.</summary>
public static class Irregularidades
{
    public static readonly IReadOnlyList<DefinicionIrregularidad> Catalogo = new DefinicionIrregularidad[]
    {
        new(CodigoIrregularidad.Irreg_1aP, TipoIrregularidad.Planta,   0.9, ModoDeteccion.Auto,
            "Torsional: δmax,extremo > 1.2 · δprom,extremos (solo diafragma rígido)."),
        new(CodigoIrregularidad.Irreg_1bP, TipoIrregularidad.Planta,   0.8, ModoDeteccion.Auto,
            "Torsional extrema: δmax,extremo > 1.4 · δprom,extremos."),
        new(CodigoIrregularidad.Irreg_2P,  TipoIrregularidad.Planta,   0.9, ModoDeteccion.Manual,
            "Retrocesos excesivos en las esquinas."),
        new(CodigoIrregularidad.Irreg_3P,  TipoIrregularidad.Planta,   0.9, ModoDeteccion.Manual,
            "Discontinuidad en el diafragma."),
        new(CodigoIrregularidad.Irreg_4P,  TipoIrregularidad.Planta,   0.8, ModoDeteccion.Manual,
            "Desplazamiento del plano de acción de elementos verticales."),
        new(CodigoIrregularidad.Irreg_5P,  TipoIrregularidad.Planta,   0.9, ModoDeteccion.Manual,
            "Sistemas no paralelos."),
        new(CodigoIrregularidad.Irreg_1aA, TipoIrregularidad.Altura,   0.9, ModoDeteccion.Auto,
            "Piso flexible: K_i < 0.70·K_i+1 o < 0.80·prom(3 superiores)."),
        new(CodigoIrregularidad.Irreg_1bA, TipoIrregularidad.Altura,   0.8, ModoDeteccion.Auto,
            "Piso flexible extremo: K_i < 0.60·K_i+1 o < 0.70·prom(3 superiores)."),
        new(CodigoIrregularidad.Irreg_2A,  TipoIrregularidad.Altura,   0.9, ModoDeteccion.Auto,
            "Distribución de masa: m_i > 1.5·m_adyacente (excepto cubierta más liviana)."),
        new(CodigoIrregularidad.Irreg_3A,  TipoIrregularidad.Altura,   0.9, ModoDeteccion.Semiautomatica,
            "Geométrica: dimensión horizontal > 1.3 · la del piso adyacente."),
        new(CodigoIrregularidad.Irreg_4A,  TipoIrregularidad.Altura,   0.8, ModoDeteccion.Manual,
            "Desplazamiento dentro del plano de acción."),
        new(CodigoIrregularidad.Irreg_5aA, TipoIrregularidad.Altura,   0.9, ModoDeteccion.Manual,
            "Piso débil: resistencia < 0.80 · piso superior."),
        new(CodigoIrregularidad.Irreg_5bA, TipoIrregularidad.Altura,   0.8, ModoDeteccion.Manual,
            "Piso débil extremo: resistencia < 0.65 · piso superior."),
        new(CodigoIrregularidad.AusenciaRedundancia, TipoIrregularidad.Redundancia, 0.75, ModoDeteccion.Auto,
            "Ausencia de redundancia (A.3.3.8): algún elemento vertical toma > 35 % del V basal."),
    };

    private static readonly Dictionary<CodigoIrregularidad, DefinicionIrregularidad> _porCodigo =
        Catalogo.ToDictionary(d => d.Codigo);

    public static DefinicionIrregularidad Definicion(CodigoIrregularidad codigo)
        => _porCodigo.TryGetValue(codigo, out var d)
            ? d
            : throw new KeyNotFoundException($"Código {codigo} no está en el catálogo.");

    /// <summary>Calcula φp, φa, φr y R a partir de las irregularidades presentes.
    /// φp = min de los φ de planta presentes (1.0 si ninguna). φa idem altura.
    /// φr = 0.75 si hay AusenciaRedundancia, 1.0 si no. R = φa·φp·φr·R0.
    /// <br/>
    /// Una estructura se considera <b>irregular</b> (para la clasificación A.5.4.5 del ajuste
    /// dinámico al 90 % vs. 80 %) si <i>cualquiera</i> de los tres coeficientes cae por debajo
    /// de 1.0 — incluyendo φr. La ausencia de redundancia es una irregularidad por sí sola
    /// según A.3.3.8.</summary>
    public static ResultadoIrregularidades Calcular(
        IEnumerable<EvaluacionIrregularidad> evaluaciones,
        double R0)
    {
        if (R0 <= 0) throw new ArgumentOutOfRangeException(nameof(R0));
        var lista = evaluaciones.ToList();

        var presentes = lista.Where(e => e.Presente).Select(e => e.Definicion).ToList();

        double phiP = Minimo(presentes.Where(d => d.Tipo == TipoIrregularidad.Planta));
        double phiA = Minimo(presentes.Where(d => d.Tipo == TipoIrregularidad.Altura));
        bool sinRedundancia = presentes.Any(d => d.Tipo == TipoIrregularidad.Redundancia);
        double phiR = sinRedundancia ? 0.75 : 1.0;

        double R = phiA * phiP * phiR * R0;
        bool esIrregular = phiP < 1.0 || phiA < 1.0 || phiR < 1.0;

        return new ResultadoIrregularidades(phiP, phiA, phiR, R0, R, esIrregular, lista);
    }

    private static double Minimo(IEnumerable<DefinicionIrregularidad> defs)
    {
        var phis = defs.Select(d => d.Phi).ToList();
        return phis.Count == 0 ? 1.0 : phis.Min();
    }
}
