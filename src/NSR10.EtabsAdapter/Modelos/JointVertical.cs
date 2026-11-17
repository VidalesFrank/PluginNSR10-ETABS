namespace NSR10.EtabsAdapter.Modelos;

/// <summary>Un joint del modelo que es nudo de arranque (extremo inferior o superior)
/// de al menos un elemento vertical — columna o muro (pier). Tiene coordenadas globales
/// y el piso al que pertenece.</summary>
public sealed record JointVertical(
    string Name,
    string Story,
    double X,
    double Y,
    double Z,
    bool ViveEnColumna,
    bool ViveEnMuro);

/// <summary>Desplazamiento lateral de un joint para un caso sísmico, componente del
/// desplazamiento en la dirección del caso. Las unidades son las que ETABS reporte en
/// <c>JointDrifts</c> con las unidades presentes de la sesión.</summary>
public sealed record JointDesplazamiento(
    string Name,
    string Story,
    string LoadCase,
    string Direccion,     // "X" o "Y"
    double Despl);
