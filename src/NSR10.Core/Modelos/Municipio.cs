namespace NSR10.Core.Modelos;

/// <summary>Fila del catálogo NSR-10 de aceleraciones por municipio (Apéndice A-4).</summary>
/// <param name="Nombre">Nombre tal como aparece en el CSV (mayúsculas, sin tildes normalizadas).</param>
/// <param name="CodigoDane">Código DANE del municipio; sirve para distinguir homónimos.</param>
/// <param name="Aa">Aceleración pico efectiva horizontal.</param>
/// <param name="Av">Aceleración pico efectiva vertical (velocidad).</param>
/// <param name="Zona">Zona de amenaza sísmica (informativa).</param>
public sealed record Municipio(
    string Nombre,
    int CodigoDane,
    double Aa,
    double Av,
    ZonaAmenaza Zona);
