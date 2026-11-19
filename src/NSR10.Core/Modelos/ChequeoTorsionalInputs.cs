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

/// <summary>Un "lado" perpendicular a la dirección del sismo, representado por los joints
/// esquineros que lo delimitan y el promedio de |δ| del par. NSR-10 A.3.3.1.1 compara el
/// movimiento de los dos lados opuestos perpendiculares al sismo.</summary>
/// <param name="Etiqueta">Nombre descriptivo del lado, p. ej. "Y≈0.00" (lado Sur en sismo X).</param>
/// <param name="Joints">Joints esquineros del lado, con sus desplazamientos.</param>
/// <param name="DeltaProm">Promedio de |δ| del par en la dirección del sismo.</param>
public sealed record ParExtremo(
    string Etiqueta,
    IReadOnlyList<JointDespl> Joints,
    double DeltaProm);

/// <summary>Resultado del chequeo torsional por pares de extremos (metodología NSR-10
/// A.3.3.1.1): se compara el promedio de |δ| de cada lado perpendicular al sismo y la razón
/// es el cociente entre el lado más desfavorable y el promedio global.</summary>
/// <param name="Piso">Piso evaluado.</param>
/// <param name="Direccion">"X" o "Y".</param>
/// <param name="LadoA">Lado con coordenada perpendicular mínima (p. ej. Y=0 para sismo X).</param>
/// <param name="LadoB">Lado opuesto (coordenada perpendicular máxima).</param>
/// <param name="DeltaMax">Mayor entre DeltaProm de A y B.</param>
/// <param name="DeltaProm">Promedio de los dos DeltaProm (A y B).</param>
/// <param name="Razon">DeltaMax / DeltaProm. Compararlo contra 1.2 (1aP) y 1.4 (1bP).</param>
public sealed record RazonTorsionalPorPares(
    string Piso,
    string Direccion,
    ParExtremo LadoA,
    ParExtremo LadoB,
    double DeltaMax,
    double DeltaProm,
    double Razon);
