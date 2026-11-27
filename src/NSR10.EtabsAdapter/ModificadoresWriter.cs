using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Escritor de los modificadores de sección (Fase 8b). Es la ÚNICA ruta por donde el
/// plugin escribe modifiers al modelo — mantiene las garantías del PROMPT: respaldo del .EDB
/// antes de escribir, nunca borra archivos, operación reversible gracias a la copia de los
/// modifiers originales que persiste el Plugin en el JSON del proyecto.
///
/// Convención de qué índices toca:
/// <list type="bullet">
/// <item><b>Frame</b> (col/viga): índice 4 = I22, índice 5 = I33. Factores separados por campo.</item>
/// <item><b>Wall</b>: factor = (FactorI22+FactorI33)/2 aplicado a f11, f22, m11, m22, m12 —
///      cubre tanto rigidez en-plano (membrana) como fuera-del-plano (bending).</item>
/// <item><b>Slab</b>: factor = (FactorI22+FactorI33)/2 aplicado solo a m11, m22, m12 — las
///      losas reciben principalmente flexión, no carga axial en-plano significativa.</item>
/// </list>
/// Los demás índices (A, As, J, mass, weight, shears) quedan intactos.</summary>
public sealed class ModificadoresWriter
{
    private readonly EtabsSession _sesion;

    public ModificadoresWriter(EtabsSession sesion) => _sesion = sesion;

    /// <summary>Corre el análisis del modelo. Útil para encadenarlo al apply/revertir de
    /// fisuración sin que el usuario tenga que ir a ETABS. Devuelve el status de cada caso
    /// al finalizar — status 4 = Finished OK.</summary>
    public IReadOnlyDictionary<string, int> CorrerAnalisis()
    {
        Check.Ok(_sesion.Modelo.Analyze.RunAnalysis(), "Analyze.RunAnalysis");
        int n = 0; string[] casos = Array.Empty<string>(); int[] status = Array.Empty<int>();
        Check.Ok(_sesion.Modelo.Analyze.GetCaseStatus(ref n, ref casos, ref status), "Analyze.GetCaseStatus");
        var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < n; i++) dict[casos[i]] = status[i];
        return dict;
    }

    /// <summary>Aplica los factores propuestos a cada sección indicada. Si <paramref name="originalesExistentes"/>
    /// está vacío (primer apply del proyecto), este método lee los modifiers actuales de cada
    /// sección antes de modificarlos y los devuelve en <see cref="ResumenFisuracion.OriginalesNuevos"/>
    /// para que el caller los persista. En apply posteriores se asume que los originales ya se
    /// capturaron y no se leen de nuevo — así se evita que un segundo apply "sobre un ya fisurado"
    /// contamine los originales.</summary>
    public ResumenFisuracion Aplicar(
        IReadOnlyList<FilaFisuracionRequest> filas,
        IReadOnlyList<ModificadoresOriginal> originalesExistentes)
    {
        if (filas.Count == 0)
            return new ResumenFisuracion(Array.Empty<string>(), null, Array.Empty<ModificadoresOriginal>(),
                new[] { "No hay secciones marcadas para aplicar." });

        string ruta = _sesion.GetRutaModelo();
        if (string.IsNullOrWhiteSpace(ruta))
            throw new InvalidOperationException(
                "El modelo no está guardado en disco. Guárdalo antes de aplicar la fisuración " +
                "(File → Save) para que el plugin pueda crear el respaldo .EDB.");

        // 1. Guardar en ruta actual + respaldo
        Check.Ok(_sesion.Modelo.File.Save(ruta), $"File.Save({ruta})");
        string respaldo = Respaldar(ruta);

        // 2. Leer originales la primera vez (si no se habían guardado antes)
        var yaGuardados = new HashSet<(string nombre, bool esFrame)>(
            originalesExistentes.Select(o => (o.NombreSeccion, o.EsFrame)));
        var originalesNuevos = new List<ModificadoresOriginal>();
        foreach (var f in filas)
        {
            if (yaGuardados.Contains((f.NombreSeccion, f.EsFrame))) continue;
            var original = LeerModifiers(f.NombreSeccion, f.EsFrame);
            if (original is not null)
                originalesNuevos.Add(new ModificadoresOriginal(f.NombreSeccion, f.EsFrame, original));
        }

        // 3. Unlock
        Check.Ok(_sesion.Modelo.SetModelIsLocked(false), "SetModelIsLocked(false)");

        // 4. Para cada fila: leer modifiers actuales, aplicar factor en los índices correspondientes
        var modificadas = new List<string>();
        var advertencias = new List<string>();
        foreach (var f in filas)
        {
            var actuales = LeerModifiers(f.NombreSeccion, f.EsFrame);
            if (actuales is null)
            {
                advertencias.Add($"No se pudo leer modifiers de '{f.NombreSeccion}' — se omite.");
                continue;
            }
            var nuevos = AplicarFactores(actuales, f);
            if (EscribirModifiers(f.NombreSeccion, f.EsFrame, nuevos))
                modificadas.Add(f.NombreSeccion);
            else
                advertencias.Add($"No se pudo escribir modifiers en '{f.NombreSeccion}'.");
        }

        // 5. Save
        Check.Ok(_sesion.Modelo.File.Save(ruta), $"File.Save({ruta}) tras SetModifiers");

        return new ResumenFisuracion(modificadas, respaldo, originalesNuevos, advertencias);
    }

    /// <summary>Restaura exactamente los valores de modifier guardados antes del primer apply.
    /// Requiere respaldo del .EDB previo y escritura; no corre análisis (ETABS lo decide el usuario).</summary>
    public ResumenFisuracion Revertir(IReadOnlyList<ModificadoresOriginal> originales)
    {
        if (originales.Count == 0)
            return new ResumenFisuracion(Array.Empty<string>(), null, Array.Empty<ModificadoresOriginal>(),
                new[] { "No hay modificadores originales guardados para revertir." });

        string ruta = _sesion.GetRutaModelo();
        if (string.IsNullOrWhiteSpace(ruta))
            throw new InvalidOperationException("El modelo no está guardado en disco.");

        Check.Ok(_sesion.Modelo.File.Save(ruta), $"File.Save({ruta})");
        string respaldo = Respaldar(ruta, sufijo: "preReversionNSR10");

        Check.Ok(_sesion.Modelo.SetModelIsLocked(false), "SetModelIsLocked(false)");

        var modificadas = new List<string>();
        var advertencias = new List<string>();
        foreach (var o in originales)
        {
            if (EscribirModifiers(o.NombreSeccion, o.EsFrame, o.Valores))
                modificadas.Add(o.NombreSeccion);
            else
                advertencias.Add($"No se pudo revertir modifiers de '{o.NombreSeccion}'.");
        }

        Check.Ok(_sesion.Modelo.File.Save(ruta), $"File.Save({ruta}) tras revert");

        return new ResumenFisuracion(modificadas, respaldo, Array.Empty<ModificadoresOriginal>(), advertencias);
    }

    private double[]? LeerModifiers(string nombre, bool esFrame)
    {
        if (esFrame)
        {
            double[] mods = new double[8];
            return _sesion.Modelo.PropFrame.GetModifiers(nombre, ref mods) == 0 && mods.Length == 8
                ? mods : null;
        }
        else
        {
            double[] mods = new double[10];
            return _sesion.Modelo.PropArea.GetModifiers(nombre, ref mods) == 0 && mods.Length == 10
                ? mods : null;
        }
    }

    private bool EscribirModifiers(string nombre, bool esFrame, double[] valores)
    {
        if (esFrame)
            return _sesion.Modelo.PropFrame.SetModifiers(nombre, ref valores) == 0;
        else
            return _sesion.Modelo.PropArea.SetModifiers(nombre, ref valores) == 0;
    }

    /// <summary>Calcula el nuevo array de modifiers aplicando los factores del request a los
    /// índices que corresponden al tipo de uso. Los demás índices quedan inalterados.</summary>
    private static double[] AplicarFactores(double[] actuales, FilaFisuracionRequest f)
    {
        var nuevos = (double[])actuales.Clone();
        if (f.EsFrame)
        {
            // Frame: índice 4 = I22, índice 5 = I33
            nuevos[4] = f.FactorI22;
            nuevos[5] = f.FactorI33;
        }
        else
        {
            double factor = (f.FactorI22 + f.FactorI33) / 2.0;
            if (f.Tipo is TipoElementoFisurable.MuroPier or TipoElementoFisurable.MuroSpandrel)
            {
                // Wall: aplicamos a membrana (f11, f22) y bending (m11, m22, m12)
                nuevos[0] = factor; // f11
                nuevos[1] = factor; // f22
                nuevos[3] = factor; // m11
                nuevos[4] = factor; // m22
                nuevos[5] = factor; // m12
            }
            else
            {
                // Slab: solo bending (m11, m22, m12)
                nuevos[3] = factor;
                nuevos[4] = factor;
                nuevos[5] = factor;
            }
        }
        return nuevos;
    }

    private static string Respaldar(string rutaOriginal, string sufijo = "preFisuracionNSR10")
    {
        string dir = Path.GetDirectoryName(rutaOriginal)
            ?? throw new InvalidOperationException($"No se pudo determinar la carpeta de '{rutaOriginal}'.");
        string nombre = Path.GetFileNameWithoutExtension(rutaOriginal);
        string ext = Path.GetExtension(rutaOriginal);
        string ts = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string destino = Path.Combine(dir, $"{nombre}_{sufijo}_{ts}{ext}");
        if (File.Exists(destino))
        {
            string tagUnico = Guid.NewGuid().ToString("N")[..6];
            destino = Path.Combine(dir, $"{nombre}_{sufijo}_{ts}_{tagUnico}{ext}");
        }
        File.Copy(rutaOriginal, destino, overwrite: false);
        return destino;
    }
}
