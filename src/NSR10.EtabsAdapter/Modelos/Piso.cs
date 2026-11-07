namespace NSR10.EtabsAdapter.Modelos;

/// <summary>Un piso del modelo tal como lo reporta ETABS.</summary>
/// <param name="Nombre">Etiqueta del piso ("Story1", "Base", etc.).</param>
/// <param name="Elevacion">Elevación en m, en el sistema de coordenadas global del modelo.</param>
/// <param name="Altura">Altura entre pisos en m.</param>
/// <param name="EsMaestro">Es master story (los pisos "similar to" lo copian).</param>
public sealed record Piso(
    string Nombre,
    double Elevacion,
    double Altura,
    bool EsMaestro);
