namespace NSR10.Core.Modelos;

/// <summary>Desplazamiento (o deriva) de un joint para un caso de sismo, en la dirección del
/// sismo. Es el input para el chequeo torsional detallado sobre un subconjunto de nudos
/// (típicamente los de arranque de columnas/muros, excluyendo voladizos).</summary>
/// <param name="Piso">Nombre del piso.</param>
/// <param name="Direccion">"X" o "Y" (dirección del caso sísmico).</param>
/// <param name="JointId">Identificador único del nudo (nombre del PointObj/PointElm).</param>
/// <param name="X">Coordenada X global, para trazabilidad y agrupamiento por extremos.</param>
/// <param name="Y">Coordenada Y global, idem.</param>
/// <param name="Desplazamiento">
/// Desplazamiento (o deriva) del joint en la dirección del sismo. En valor absoluto.
/// Se pasa en las unidades que el llamador elija; la razón max/prom es adimensional.
/// </param>
public sealed record JointDespl(
    string Piso,
    string Direccion,
    string JointId,
    double X,
    double Y,
    double Desplazamiento);

/// <summary>Resultado del chequeo torsional detallado para un piso y una dirección: la razón
/// calculada y la trazabilidad completa de qué joints se usaron y cuál fue el máximo.</summary>
/// <param name="Piso">Piso evaluado.</param>
/// <param name="Direccion">"X" o "Y".</param>
/// <param name="RazonMaxSobrePromedio">δmax / δprom sobre los joints del subconjunto.</param>
/// <param name="JointsUsados">Los joints considerados (sin filtrar valores nulos).</param>
/// <param name="JointMaximo">El joint con el desplazamiento máximo que define δmax.</param>
public sealed record RazonTorsionalDetallada(
    string Piso,
    string Direccion,
    double RazonMaxSobrePromedio,
    IReadOnlyList<JointDespl> JointsUsados,
    JointDespl JointMaximo);
