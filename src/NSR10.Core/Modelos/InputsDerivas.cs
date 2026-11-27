namespace NSR10.Core.Modelos;

/// <summary>Modo de cálculo de la deriva de entrepiso para los chequeos NSR-10 A.6.4.
/// Determina de qué fuente de datos se obtiene Δ/h.</summary>
public enum ModoDeriva
{
    /// <summary>Envolvente de "Story Drifts" de ETABS (incluye todos los nudos del diafragma).</summary>
    Entrepiso,
    /// <summary>Calculada a partir de los desplazamientos del centro de masa del diafragma.
    /// Solo aplicable a estructuras regulares.</summary>
    CentroMasa,
    /// <summary>Máxima de los joints de arranque de elementos verticales (columnas y pieres de
    /// muros), excluyendo voladizos y nudos de losa que pueden ensuciar la envolvente.</summary>
    Verticales,
}

/// <summary>Input para el chequeo de deriva: ya trae la razón adimensional Δ/h.
/// Los campos opcionales permiten trazabilidad (ver el Δ absoluto y la altura del piso
/// que lo originan). El modo identifica de qué tabla/método provino la razón.</summary>
/// <param name="Piso">Piso evaluado.</param>
/// <param name="Direccion">"X" o "Y".</param>
/// <param name="Razon">Δ/h adimensional.</param>
/// <param name="Delta">Deriva absoluta en las unidades del modelo (opcional, trazabilidad).</param>
/// <param name="Altura">Altura entrepiso en metros (opcional, trazabilidad).</param>
/// <param name="Modo">Modo de cálculo que produjo la razón.</param>
public sealed record DerivaInput(
    string Piso,
    string Direccion,
    double Razon,
    double? Delta = null,
    double? Altura = null,
    ModoDeriva Modo = ModoDeriva.Entrepiso);

/// <summary>Resultado del chequeo de deriva para un piso-dirección-modo.</summary>
public sealed record DerivaEvaluacion(
    string Piso,
    string Direccion,
    ModoDeriva Modo,
    double Razon,
    double? Delta,
    double? Altura,
    double Limite,
    bool Cumple);

/// <summary>Input para el chequeo P-Δ (NSR-10 A.6.5). Todos los valores deben ser absolutos
/// y en unidades consistentes.</summary>
/// <param name="Piso">Piso evaluado.</param>
/// <param name="Direccion">"X" o "Y".</param>
/// <param name="P">Peso acumulado sobre el piso (kN).</param>
/// <param name="Delta">Deriva entrepiso absoluta (m) — NO razón; se multiplica por el peso.</param>
/// <param name="V">Cortante sísmico de piso en la dirección (kN).</param>
/// <param name="Altura">Altura entrepiso (m).</param>
public sealed record PDeltaInput(
    string Piso,
    string Direccion,
    double P,
    double Delta,
    double V,
    double Altura);

/// <summary>Veredicto NSR-10 A.6.5.1 según el coeficiente de estabilidad Qᵢ:
/// Qᵢ ≤ 0.10 — efectos P-Δ despreciables;
/// 0.10 &lt; Qᵢ ≤ 0.30 — amplificar fuerzas y deflexiones por 1/(1-Qᵢ);
/// Qᵢ &gt; 0.30 — estructura potencialmente inestable, rediseñar.</summary>
public enum VeredictoPDelta { Ok, Amplificar, Rediseñar }

/// <summary>Resultado del chequeo P-Δ para un piso-dirección.</summary>
public sealed record EvaluacionPDelta(
    string Piso,
    string Direccion,
    double P,
    double Delta,
    double V,
    double Altura,
    double Q,
    VeredictoPDelta Veredicto,
    /// <summary>Factor de amplificación 1/(1-Q) cuando el veredicto es Amplificar; 1.0 en OK;
    /// double.PositiveInfinity para Rediseñar (como señal de "no aplicable").</summary>
    double FactorAmplificacion);
