namespace NSR10.Core.Modelos;

/// <summary>Cortante tomado por un elemento vertical (columna o pier de muro) en el nivel
/// de corte donde se evalúa la redundancia (típicamente la base, justo encima del nivel
/// base). Un input por (elemento, dirección del sismo).</summary>
/// <param name="ElementoId">Identificador legible: nombre del frame (columna) o del pier.</param>
/// <param name="TipoElemento">"Columna" o "Pier".</param>
/// <param name="Direccion">"X" o "Y" (dirección del caso sísmico que generó el cortante).</param>
/// <param name="Cortante">Cortante en el elemento, en kN, en valor absoluto.</param>
public sealed record CortanteElementoInput(
    string ElementoId,
    string TipoElemento,
    string Direccion,
    double Cortante);
