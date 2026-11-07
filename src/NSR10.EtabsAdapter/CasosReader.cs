using ETABSv1;
using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Detecta automáticamente casos y patrones relevantes: modal, espectrales y
/// estáticos sísmicos (Quake). El usuario debe confirmar cuáles son X y cuáles Y antes de
/// calcular (la API no lo sabe por sí sola).</summary>
public sealed class CasosReader
{
    private readonly EtabsSession _sesion;

    public CasosReader(EtabsSession sesion) => _sesion = sesion;

    /// <summary>Lista todos los casos del modelo, clasificándolos para el flujo del plugin.</summary>
    public IReadOnlyList<CasoCarga> ListarCasos()
    {
        int num = 0;
        string[] nombres = Array.Empty<string>();
        // eLoadCaseType.LinearStatic se usa como "placeholder"; la sobrecarga sin filtro:
        // GetNameList(ref num, ref names, type) exige un type, así que iteramos tipos y unimos.
        var tipos = new[]
        {
            eLoadCaseType.LinearStatic, eLoadCaseType.NonlinearStatic,
            eLoadCaseType.Modal, eLoadCaseType.ResponseSpectrum,
            eLoadCaseType.LinearHistory, eLoadCaseType.NonlinearHistory,
            eLoadCaseType.LinearDynamic, eLoadCaseType.NonlinearDynamic,
            eLoadCaseType.Buckling, eLoadCaseType.LinearStaticMultiStep,
            eLoadCaseType.HyperStatic,
        };
        var todos = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in tipos)
        {
            num = 0; nombres = Array.Empty<string>();
            // Count puede devolver 0 → GetNameList lanza; comprobar antes:
            if (_sesion.Modelo.LoadCases.Count(t) == 0) continue;
            Check.Ok(_sesion.Modelo.LoadCases.GetNameList(ref num, ref nombres, t),
                $"LoadCases.GetNameList({t})");
            foreach (var n in nombres) todos.Add(n);
        }

        var casos = new List<CasoCarga>();
        foreach (var nombre in todos)
        {
            eLoadCaseType tipoApi = default; int subType = 0;
            eLoadPatternType patronT = default; int designT = 0, designSub = 0;
            Check.Ok(_sesion.Modelo.LoadCases.GetTypeOAPI_1(
                nombre, ref tipoApi, ref subType, ref patronT, ref designT, ref designSub),
                $"LoadCases.GetTypeOAPI_1({nombre})");

            var clasificacion = tipoApi switch
            {
                eLoadCaseType.Modal => TipoCaso.Modal,
                eLoadCaseType.ResponseSpectrum => TipoCaso.Espectral,
                eLoadCaseType.LinearStatic when patronT == eLoadPatternType.Quake
                    => TipoCaso.EstaticoSismico,
                _ => TipoCaso.Otro,
            };

            IReadOnlyList<CargaEspectral>? cargas = null;
            if (clasificacion == TipoCaso.Espectral)
                cargas = LeerCargasEspectrales(nombre);

            casos.Add(new CasoCarga(nombre, clasificacion, tipoApi, cargas));
        }
        return casos;
    }

    /// <summary>Lista todas las combinaciones de respuesta definidas en el modelo.
    /// Las combinaciones no tienen "tipo de caso"; se identifican por nombre.</summary>
    public IReadOnlyList<string> ListarCombinaciones()
    {
        int num = 0; string[] nombres = Array.Empty<string>();
        Check.Ok(_sesion.Modelo.RespCombo.GetNameList(ref num, ref nombres),
            "RespCombo.GetNameList");
        return nombres.ToList();
    }

    /// <summary>Lista los patrones de carga tipo Quake (sísmicos estáticos).</summary>
    public IReadOnlyList<PatronSismico> ListarPatronesSismicos()
    {
        int num = 0; string[] nombres = Array.Empty<string>();
        Check.Ok(_sesion.Modelo.LoadPatterns.GetNameList(ref num, ref nombres),
            "LoadPatterns.GetNameList");

        var sismicos = new List<PatronSismico>();
        foreach (var n in nombres)
        {
            eLoadPatternType tipo = default;
            Check.Ok(_sesion.Modelo.LoadPatterns.GetLoadType(n, ref tipo),
                $"LoadPatterns.GetLoadType({n})");
            if (tipo != eLoadPatternType.Quake) continue;

            string codigo = string.Empty;
            // GetAutoSeismicCode puede devolver "" si no tiene autoseísmico; no es error.
            _sesion.Modelo.LoadPatterns.GetAutoSeismicCode(n, ref codigo);
            sismicos.Add(new PatronSismico(n, codigo ?? string.Empty));
        }
        return sismicos;
    }

    private IReadOnlyList<CargaEspectral> LeerCargasEspectrales(string caso)
    {
        int n = 0;
        string[] direcciones = Array.Empty<string>();  // "U1", "U2", "U3", "R1"...
        string[] funciones = Array.Empty<string>();    // nombre de la función espectral
        double[] factores = Array.Empty<double>();     // SF
        string[] csys = Array.Empty<string>();
        double[] angulos = Array.Empty<double>();
        // Firma CSI: GetLoads(Name, NumberLoads, LoadName[], Func[], SF[], CSys[], Ang[])
        // LoadName contiene la dirección de aceleración.
        Check.Ok(_sesion.Modelo.LoadCases.ResponseSpectrum.GetLoads(
            caso, ref n, ref direcciones, ref funciones, ref factores, ref csys, ref angulos),
            $"ResponseSpectrum.GetLoads({caso})");

        var cargas = new List<CargaEspectral>(n);
        for (int i = 0; i < n; i++)
        {
            cargas.Add(new CargaEspectral(
                Direccion: direcciones[i],
                FuncionEspectral: funciones[i],
                FactorEscala: factores[i],
                SistemaCoord: csys[i],
                AnguloGrados: angulos[i]));
        }
        return cargas;
    }
}
