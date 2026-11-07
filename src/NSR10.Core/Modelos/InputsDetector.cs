namespace NSR10.Core.Modelos;

/// <summary>Una fila de "Story Max Over Avg Drifts" ya filtrada al caso elegido.</summary>
/// <param name="Piso">Nombre del piso.</param>
/// <param name="Direccion">"X" o "Y".</param>
/// <param name="RazonMaxSobrePromedio">δmax,extremo / δprom,extremos. Sin unidades.</param>
public sealed record DriftInput(string Piso, string Direccion, double RazonMaxSobrePromedio);

/// <summary>Una fila de "Story Stiffness" ya filtrada al caso elegido.</summary>
/// <param name="Piso">Nombre del piso.</param>
/// <param name="Direccion">"X" o "Y".</param>
/// <param name="RigidezKnPorM">Rigidez de piso (cortante/deriva) en kN/m.</param>
public sealed record RigidezInput(string Piso, string Direccion, double RigidezKnPorM);

/// <summary>Masa sísmica agregada por piso (ya reducida a un escalar — típicamente UX o UY
/// de "Mass Summary by Story"; son iguales en modelos con diafragma rígido).</summary>
public sealed record MasaInput(string Piso, double MasaKg);

/// <summary>Un pedazo concreto de evidencia de por qué se detectó una irregularidad.</summary>
/// <param name="Piso">Piso donde se disparó.</param>
/// <param name="Direccion">"X", "Y" o vacío si no aplica (p. ej. masa).</param>
/// <param name="Valor">Valor numérico calculado (razón, rigidez, masa…).</param>
/// <param name="Criterio">Descripción breve del criterio normativo activado.</param>
public sealed record DetalleDeteccion(
    string Piso,
    string Direccion,
    double Valor,
    string Criterio);

/// <summary>Resultado de la detección automática para una irregularidad: la evaluación que
/// alimenta al motor de <see cref="NSR10.Core.Irregularidades"/>, más la lista de detalles
/// piso-por-piso que la disparan (para memoria y para que el usuario valide).</summary>
public sealed record DeteccionAutomatica(
    EvaluacionIrregularidad Evaluacion,
    IReadOnlyList<DetalleDeteccion> Detalles);
