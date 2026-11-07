namespace NSR10.Core.Modelos;

/// <summary>Entrada consolidada para los cálculos NSR-10 en un sitio y edificio dados.</summary>
/// <param name="Municipio">Fila del CSV. De aquí salen Aa, Av, Zona.</param>
/// <param name="Suelo">Tipo de perfil (A..E). F no se admite (lanza en los cálculos).</param>
/// <param name="GrupoUso">Grupo de uso → coeficiente I.</param>
/// <param name="Sistema">Sistema estructural → Ct, α y R0.</param>
/// <param name="HnMetros">Altura del edificio medida desde el nivel base elegido (A.4.2).</param>
public sealed record DatosSitio(
    Municipio Municipio,
    TipoSuelo Suelo,
    GrupoUso GrupoUso,
    Sistema Sistema,
    double HnMetros)
{
    /// <summary>Coeficiente de importancia (A.2.5-1).</summary>
    public double I => GrupoUso switch
    {
        GrupoUso.I => 1.00,
        GrupoUso.II => 1.10,
        GrupoUso.III => 1.25,
        GrupoUso.IV => 1.50,
        _ => throw new InvalidOperationException($"Grupo de uso no soportado: {GrupoUso}"),
    };
}
