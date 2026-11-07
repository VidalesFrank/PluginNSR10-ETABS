namespace NSR10.EtabsAdapter.Modelos;

/// <summary>Fila de la tabla "Story Max Over Avg Drifts" para detectar irregularidades
/// torsionales (1aP y 1bP).</summary>
/// <param name="Piso">Nombre del piso.</param>
/// <param name="Caso">Caso/combinación.</param>
/// <param name="Direccion">X o Y según ETABS ("X" o "Y").</param>
/// <param name="Razon">δmax,extremo / δprom,extremos (sin unidades).</param>
public sealed record MaxOverAvgDrift(
    string Piso,
    string Caso,
    string Direccion,
    double Razon);

/// <summary>Fila de la tabla "Story Stiffness" (rigidez cortante/deriva por piso).</summary>
public sealed record RigidezPiso(
    string Piso,
    string Caso,
    string Direccion,
    double RigidezKnPorM);

/// <summary>Fila de la tabla "Mass Summary by Story" (masa sísmica por piso).</summary>
public sealed record MasaPorPiso(
    string Piso,
    double MasaXKg,
    double MasaYKg,
    double MasaZKg);
