namespace NSR10.EtabsAdapter.Modelos;

/// <summary>Un joint del modelo que es nudo de arranque (extremo inferior o superior)
/// de al menos un elemento vertical — columna o muro (pier). Tiene coordenadas globales
/// y el piso al que pertenece.
///
/// ETABS maneja dos identificadores por joint: <paramref name="Name"/> es el
/// <i>unique name</i> interno (único en todo el modelo, el que devuelven las APIs
/// <c>FrameObj.GetPoints</c>, <c>Results.JointDrifts</c>, etc.), y <paramref name="Label"/>
/// es el identificador visible que el usuario ve en pantalla ("8", "36", "311"),
/// que se renumera por piso y por tanto NO es único globalmente — hay que combinarlo
/// con <paramref name="Story"/> para desambiguar. El plugin usa Name para joins
/// internos y Label para toda la UI que ve el usuario.</summary>
public sealed record JointVertical(
    string Name,
    string Label,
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
