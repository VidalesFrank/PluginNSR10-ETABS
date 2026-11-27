namespace NSR10.Core.Modelos;

/// <summary>Captura del comportamiento del edificio en un escenario (elástico / fisurado) en
/// un instante dado. Permite comparar lado a lado cómo cambian los períodos, cortantes,
/// derivas y P-Δ al aplicar los factores de fisuración.
///
/// Se persiste en el JSON del proyecto para que al reabrir el modelo el usuario no tenga que
/// re-correr análisis — solo las nuevas corridas regeneran el snapshot vigente.</summary>
/// <param name="Timestamp">Momento de la captura.</param>
/// <param name="Etiqueta">"Elástico" o "Fisurado" (texto corto para UI).</param>
/// <param name="ComboDerivaX">Combo/caso usado para medir derivas en X (trazabilidad).</param>
/// <param name="ComboDerivaY">Combo/caso usado para medir derivas en Y.</param>
/// <param name="TModalX">Período modal en X (s).</param>
/// <param name="TModalY">Período modal en Y (s).</param>
/// <param name="VsXKn">Cortante basal estático Vs en X (kN).</param>
/// <param name="VsYKn">Cortante basal estático Vs en Y (kN).</param>
/// <param name="VdinXKn">Cortante dinámico del caso RS en X (kN).</param>
/// <param name="VdinYKn">Cortante dinámico del caso RS en Y (kN).</param>
/// <param name="DesplazTopXm">Desplazamiento del nivel superior en X (m), como Σ Δᵢ entrepiso.</param>
/// <param name="DesplazTopYm">Idem en Y.</param>
/// <param name="DerivaMaxX">Peor Δ/h adimensional en X (entre todos los pisos, modo Entrepiso).</param>
/// <param name="DerivaMaxY">Idem en Y.</param>
/// <param name="DerivaMaxPisoX">Piso donde se produce DerivaMaxX (para trazabilidad).</param>
/// <param name="DerivaMaxPisoY">Idem.</param>
/// <param name="QMaxX">Peor coeficiente de estabilidad Q en X.</param>
/// <param name="QMaxY">Idem en Y.</param>
/// <param name="QMaxPisoX">Piso donde se produce QMaxX.</param>
/// <param name="QMaxPisoY">Idem.</param>
/// <param name="Derivas">Tabla completa de derivas evaluadas (los 3 modos del cache en el
/// momento de la captura). Puede estar vacía si la pestaña Derivas no se había refrescado.</param>
/// <param name="PDelta">Tabla completa de evaluaciones P-Δ por piso×dir.</param>
public sealed record SnapshotEscenario(
    DateTime Timestamp,
    string Etiqueta,
    string? ComboDerivaX,
    string? ComboDerivaY,
    double? TModalX,
    double? TModalY,
    double? VsXKn,
    double? VsYKn,
    double? VdinXKn,
    double? VdinYKn,
    double? DesplazTopXm,
    double? DesplazTopYm,
    double? DerivaMaxX,
    double? DerivaMaxY,
    string? DerivaMaxPisoX,
    string? DerivaMaxPisoY,
    double? QMaxX,
    double? QMaxY,
    string? QMaxPisoX,
    string? QMaxPisoY,
    IReadOnlyList<DerivaEvaluacion> Derivas,
    IReadOnlyList<EvaluacionPDelta> PDelta);
