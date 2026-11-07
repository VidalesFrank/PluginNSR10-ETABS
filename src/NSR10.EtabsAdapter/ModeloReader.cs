using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Lectura de la geometría general del modelo (pisos). Solo lectura.</summary>
public sealed class ModeloReader
{
    private readonly EtabsSession _sesion;

    public ModeloReader(EtabsSession sesion) => _sesion = sesion;

    /// <summary>Lee todos los pisos ordenados de abajo hacia arriba por elevación.
    /// Incluye un piso sintético "Base" al inicio con la elevación base del modelo
    /// (devuelta por <c>GetStories_2</c>). Esto permite al usuario elegir como "nivel base"
    /// tanto la base del modelo (típico en edificios con sótanos) como cualquier piso aéreo.</summary>
    public IReadOnlyList<Piso> ListarPisos()
    {
        var story = _sesion.Modelo.Story;
        double elevBase = 0; int num = 0;
        string[] nombres = Array.Empty<string>();
        double[] elevs = Array.Empty<double>();
        double[] alturas = Array.Empty<double>();
        bool[] esMaestro = Array.Empty<bool>();
        string[] similarTo = Array.Empty<string>();
        bool[] esSplice = Array.Empty<bool>();
        double[] spliceH = Array.Empty<double>();
        int[] colores = Array.Empty<int>();

        Check.Ok(story.GetStories_2(
            ref elevBase, ref num, ref nombres, ref elevs, ref alturas,
            ref esMaestro, ref similarTo, ref esSplice, ref spliceH, ref colores),
            "Story.GetStories_2");

        var pisos = new List<Piso>(num + 1)
        {
            // Piso sintético "Base" en la elevación base del modelo.
            new Piso("Base", elevBase, 0, false),
        };
        for (int i = 0; i < num; i++)
            pisos.Add(new Piso(nombres[i], elevs[i], alturas[i], esMaestro[i]));
        return pisos.OrderBy(p => p.Elevacion).ToList();
    }
}
