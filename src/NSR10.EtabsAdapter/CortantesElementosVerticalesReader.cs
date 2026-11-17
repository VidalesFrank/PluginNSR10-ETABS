using ETABSv1;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Lee el cortante tomado por cada elemento vertical (columna o pier de muro) en
/// el nivel de corte indicado, para los casos sísmicos del usuario. Entrega los inputs
/// listos para <c>DetectorAutomatico.DetectarAusenciaRedundancia</c>.
///
/// Para columnas usamos <c>Results.FrameForce</c> y tomamos la componente V2 (cortante en
/// el eje débil local, pero para columnas verticales en ETABS el eje local 1 apunta hacia
/// arriba y V2/V3 son las cortantes laterales). Para muros usamos <c>Results.PierForce</c>,
/// que suma el cortante de todas las áreas de un pier en cada piso — es exactamente lo
/// que piensa el ingeniero cuando habla de "muro".</summary>
public sealed class CortantesElementosVerticalesReader
{
    private readonly EtabsSession _sesion;

    public CortantesElementosVerticalesReader(EtabsSession sesion) => _sesion = sesion;

    /// <summary>Lee cortantes por columna y por pier para dos casos (uno por dirección) en
    /// el nivel <paramref name="storyCorte"/>. El nivel típico de corte es el primer piso
    /// aéreo (justo sobre la base): allí todas las columnas del edificio están cortadas y
    /// la suma de los V_elemento coincide con el V basal.</summary>
    /// <param name="storyCorte">Nombre del piso donde se evalúa la redundancia.</param>
    /// <param name="casoSismoX">Caso (RS o Quake) representando el sismo en X.</param>
    /// <param name="casoSismoY">Caso (RS o Quake) representando el sismo en Y.</param>
    public IReadOnlyList<CortanteElementoInput> LeerCortantes(
        string storyCorte,
        string casoSismoX,
        string casoSismoY)
    {
        if (string.IsNullOrWhiteSpace(storyCorte))
            throw new ArgumentException("storyCorte vacío", nameof(storyCorte));

        var salida = new List<CortanteElementoInput>();

        // --- Columnas ---
        var columnas = ListarColumnasEnStory(storyCorte);

        salida.AddRange(LeerCortantesFramePorCaso(columnas, casoSismoX, "X"));
        salida.AddRange(LeerCortantesFramePorCaso(columnas, casoSismoY, "Y"));

        // --- Piers (muros) ---
        salida.AddRange(LeerCortantesPierPorCaso(storyCorte, casoSismoX, "X"));
        salida.AddRange(LeerCortantesPierPorCaso(storyCorte, casoSismoY, "Y"));

        return salida;
    }

    private IReadOnlyList<string> ListarColumnasEnStory(string story)
    {
        var modelo = _sesion.Modelo;
        int num = 0; string[] nombres = Array.Empty<string>();
        Check.Ok(modelo.FrameObj.GetNameListOnStory(story, ref num, ref nombres),
            $"FrameObj.GetNameListOnStory({story})");

        var cols = new List<string>(num);
        foreach (var f in nombres)
        {
            eFrameDesignOrientation orient = eFrameDesignOrientation.Null;
            if (modelo.FrameObj.GetDesignOrientation(f, ref orient) != 0) continue;
            if (orient == eFrameDesignOrientation.Column) cols.Add(f);
        }
        return cols;
    }

    private IEnumerable<CortanteElementoInput> LeerCortantesFramePorCaso(
        IReadOnlyList<string> columnas, string caso, string direccionSismo)
    {
        if (columnas.Count == 0 || string.IsNullOrWhiteSpace(caso)) yield break;
        SeleccionarCasoParaOutput(caso);

        foreach (var col in columnas)
        {
            int num = 0;
            string[] obj = Array.Empty<string>(), elm = Array.Empty<string>();
            double[] objSta = Array.Empty<double>(), elmSta = Array.Empty<double>();
            string[] lc = Array.Empty<string>(), stepType = Array.Empty<string>();
            double[] stepNum = Array.Empty<double>();
            double[] P = Array.Empty<double>(), V2 = Array.Empty<double>(), V3 = Array.Empty<double>();
            double[] T = Array.Empty<double>(), M2 = Array.Empty<double>(), M3 = Array.Empty<double>();

            if (_sesion.Modelo.Results.FrameForce(col, eItemTypeElm.ObjectElm,
                    ref num, ref obj, ref objSta, ref elm, ref elmSta,
                    ref lc, ref stepType, ref stepNum,
                    ref P, ref V2, ref V3, ref T, ref M2, ref M3) != 0)
                continue;
            if (num == 0) continue;

            // Tomamos el máximo absoluto de la cortante lateral a lo largo del frame.
            // Para una columna vertical en ETABS, el eje 1 local es vertical; V2 y V3 son
            // las dos cortantes laterales. Combinamos (sqrt(V2²+V3²)) para que el cortante
            // sea independiente de la orientación del eje local 2/3 del usuario.
            double maxV = 0;
            for (int i = 0; i < num; i++)
            {
                double v = Math.Sqrt(V2[i] * V2[i] + V3[i] * V3[i]);
                if (v > maxV) maxV = v;
            }
            if (maxV > 0)
                yield return new CortanteElementoInput(col, "Columna", direccionSismo, maxV);
        }
    }

    private IEnumerable<CortanteElementoInput> LeerCortantesPierPorCaso(
        string storyCorte, string caso, string direccionSismo)
    {
        if (string.IsNullOrWhiteSpace(caso)) yield break;
        SeleccionarCasoParaOutput(caso);

        int num = 0;
        string[] story = Array.Empty<string>(), pierName = Array.Empty<string>();
        string[] lc = Array.Empty<string>(), loc = Array.Empty<string>();
        double[] P = Array.Empty<double>(), V2 = Array.Empty<double>(), V3 = Array.Empty<double>();
        double[] T = Array.Empty<double>(), M2 = Array.Empty<double>(), M3 = Array.Empty<double>();

        if (_sesion.Modelo.Results.PierForce(ref num, ref story, ref pierName, ref lc, ref loc,
                ref P, ref V2, ref V3, ref T, ref M2, ref M3) != 0)
            yield break;

        // Agrupar por (pier, story) y quedarse con el máximo |V2|+|V3| del grupo. Location
        // puede traer "Top"/"Bottom" por pier y por paso (Max/Min); nos interesa el peor.
        var porPier = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < num; i++)
        {
            if (!string.Equals(story[i], storyCorte, StringComparison.OrdinalIgnoreCase)) continue;
            double v = Math.Sqrt(V2[i] * V2[i] + V3[i] * V3[i]);
            if (!porPier.TryGetValue(pierName[i], out var actual) || v > actual)
                porPier[pierName[i]] = v;
        }

        foreach (var kv in porPier)
            if (kv.Value > 0)
                yield return new CortanteElementoInput(kv.Key, "Pier", direccionSismo, kv.Value);
    }

    private void SeleccionarCasoParaOutput(string caso)
    {
        Check.Ok(_sesion.Modelo.Results.Setup.DeselectAllCasesAndCombosForOutput(),
            "Setup.DeselectAllCasesAndCombosForOutput");
        Check.Ok(_sesion.Modelo.Results.Setup.SetCaseSelectedForOutput(caso, true),
            $"Setup.SetCaseSelectedForOutput({caso})");
    }
}
