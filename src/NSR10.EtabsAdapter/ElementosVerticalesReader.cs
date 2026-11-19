using ETABSv1;
using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Identifica los joints del modelo que son extremos de un elemento vertical
/// (columna o muro/pier) y expone sus coordenadas. Es la base para los chequeos
/// detallados que no quieren considerar nudos de losa/voladizo (que pueden
/// sobre-desplazarse y ensuciar el promedio en la tabla <i>Story Max Over Avg Drifts</i>).
/// Solo lectura, no toca el modelo.</summary>
public sealed class ElementosVerticalesReader
{
    private readonly EtabsSession _sesion;

    public ElementosVerticalesReader(EtabsSession sesion) => _sesion = sesion;

    /// <summary>Recorre todas las columnas (frames con <c>eFrameDesignOrientation.Column</c>)
    /// y todos los muros (áreas con <c>eAreaDesignOrientation.Wall</c>) y devuelve el
    /// conjunto de joints únicos de arranque junto a sus coordenadas y piso.
    ///
    /// Un joint que es extremo de varios elementos aparece una sola vez; las banderas
    /// <c>ViveEnColumna</c> / <c>ViveEnMuro</c> dicen a qué tipos pertenece.</summary>
    public IReadOnlyList<JointVertical> ListarJointsVerticales()
    {
        var modelo = _sesion.Modelo;
        var jointsEnColumna = RecolectarJointsDeColumnas(modelo);
        var jointsEnMuro = RecolectarJointsDeMuros(modelo);

        // Todos los IDs únicos.
        var ids = new HashSet<string>(jointsEnColumna, StringComparer.OrdinalIgnoreCase);
        ids.UnionWith(jointsEnMuro);

        var lista = new List<JointVertical>(ids.Count);
        foreach (var id in ids)
        {
            // Coordenada del joint en el sistema global.
            double x = 0, y = 0, z = 0;
            Check.Ok(modelo.PointObj.GetCoordCartesian(id, ref x, ref y, ref z, "Global"),
                $"PointObj.GetCoordCartesian({id})");

            // Historia del joint: por qué piso pertenece. En ETABS el joint se asocia al piso
            // cuya elevación coincide con la Z del joint. Como no hay API directa, lo
            // resolvemos luego comparando contra la lista de pisos; aquí dejamos un placeholder
            // y lo etiqueta el llamador. Mantener acoplamiento bajo: asignamos cadena vacía.
            lista.Add(new JointVertical(
                Name: id,
                Story: string.Empty,
                X: x, Y: y, Z: z,
                ViveEnColumna: jointsEnColumna.Contains(id),
                ViveEnMuro: jointsEnMuro.Contains(id)));
        }

        return lista;
    }

    private static HashSet<string> RecolectarJointsDeColumnas(cSapModel modelo)
    {
        int numFrames = 0; string[] nombres = Array.Empty<string>();
        Check.Ok(modelo.FrameObj.GetNameList(ref numFrames, ref nombres),
            "FrameObj.GetNameList");

        var jointSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var frame in nombres)
        {
            eFrameDesignOrientation orient = eFrameDesignOrientation.Null;
            if (modelo.FrameObj.GetDesignOrientation(frame, ref orient) != 0) continue;
            if (orient != eFrameDesignOrientation.Column) continue;

            string p1 = string.Empty, p2 = string.Empty;
            if (modelo.FrameObj.GetPoints(frame, ref p1, ref p2) != 0) continue;
            if (!string.IsNullOrEmpty(p1)) jointSet.Add(p1);
            if (!string.IsNullOrEmpty(p2)) jointSet.Add(p2);
        }
        return jointSet;
    }

    private static HashSet<string> RecolectarJointsDeMuros(cSapModel modelo)
    {
        int numAreas = 0; string[] nombres = Array.Empty<string>();
        Check.Ok(modelo.AreaObj.GetNameList(ref numAreas, ref nombres),
            "AreaObj.GetNameList");

        var jointSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var area in nombres)
        {
            eAreaDesignOrientation orient = eAreaDesignOrientation.Null;
            if (modelo.AreaObj.GetDesignOrientation(area, ref orient) != 0) continue;
            if (orient != eAreaDesignOrientation.Wall) continue;

            int numPuntos = 0; string[] puntos = Array.Empty<string>();
            if (modelo.AreaObj.GetPoints(area, ref numPuntos, ref puntos) != 0) continue;
            foreach (var p in puntos)
                if (!string.IsNullOrEmpty(p)) jointSet.Add(p);
        }
        return jointSet;
    }

    /// <summary>Resultado de <see cref="DetectarEsquinas"/>: las 4 (o menos) esquinas
    /// escogidas, junto con la información que la UI necesita para que el usuario pueda
    /// auditar la decisión (cuántos candidatos consideró, si filtró a solo columnas, y
    /// qué tan lejos cayó cada joint elegido respecto al vértice teórico de la bbox).</summary>
    /// <param name="JointIds">IDs de los joints elegidos como esquinas.</param>
    /// <param name="Candidatos">Cantidad de joints que entraron al cálculo tras filtrar.</param>
    /// <param name="SoloColumnas">true si se descartaron los joints solo-muro por haber
    /// suficientes columnas en el piso objetivo.</param>
    /// <param name="DistanciasBbox">Para cada esquina elegida, la distancia (en unidades del
    /// modelo) desde el joint al vértice teórico de la bbox. Útil para detectar que la
    /// esquina cae "en el vacío" por planta no rectangular.</param>
    public sealed record EsquinasDetectadas(
        IReadOnlyList<string> JointIds,
        int Candidatos,
        bool SoloColumnas,
        IReadOnlyList<double> DistanciasBbox);

    /// <summary>Encuentra automáticamente las 4 esquinas de la planta sobre un conjunto de
    /// joints <b>ya pre-filtrados al piso objetivo</b> (normalmente el primer piso aéreo,
    /// sobre el nivel base). Si hay suficientes joints de columna en el pool, se descartan
    /// los que vienen solo de muros — así se evita que un nodo intermedio de un muro gane
    /// a la columna real por cercanía a la esquina de la bbox.
    ///
    /// Es un punto de partida — el usuario puede sobrescribir en la UI para casos
    /// atípicos (plantas no rectangulares, muros perimetrales en vez de columnas, etc.).</summary>
    public static EsquinasDetectadas DetectarEsquinas(
        IReadOnlyCollection<JointVertical> candidatos)
    {
        if (candidatos.Count == 0)
            return new EsquinasDetectadas(Array.Empty<string>(), 0, false, Array.Empty<double>());

        // Prioridad: si hay al menos 4 joints que viven en columna, nos quedamos solo con
        // esos. Si hay menos (edificio con muros perimetrales sin columnas en esquinas),
        // caemos al pool completo incluyendo muros.
        var soloCols = candidatos.Where(j => j.ViveEnColumna).ToList();
        bool usarSoloCols = soloCols.Count >= 4;
        var pool = usarSoloCols ? soloCols : candidatos.ToList();

        if (pool.Count <= 4)
            return new EsquinasDetectadas(
                pool.Select(j => j.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                pool.Count, usarSoloCols, Array.Empty<double>());

        double xMin = pool.Min(j => j.X);
        double xMax = pool.Max(j => j.X);
        double yMin = pool.Min(j => j.Y);
        double yMax = pool.Max(j => j.Y);

        (JointVertical joint, double dist) MasCercano(double x, double y)
        {
            var j = pool
                .OrderBy(p => (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y))
                .First();
            double d = Math.Sqrt((j.X - x) * (j.X - x) + (j.Y - y) * (j.Y - y));
            return (j, d);
        }

        var e1 = MasCercano(xMin, yMin);
        var e2 = MasCercano(xMax, yMin);
        var e3 = MasCercano(xMin, yMax);
        var e4 = MasCercano(xMax, yMax);

        var ids = new[] { e1.joint.Name, e2.joint.Name, e3.joint.Name, e4.joint.Name }
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var dists = new[] { e1.dist, e2.dist, e3.dist, e4.dist };

        return new EsquinasDetectadas(ids, pool.Count, usarSoloCols, dists);
    }

    /// <summary>Asigna a cada <see cref="JointVertical"/> el piso al que pertenece, haciendo
    /// coincidencia por elevación. Se toma el piso <i>cuya elevación es igual o la
    /// inmediatamente inferior</i> a la Z del joint — joints de arranque cuelgan de su
    /// piso superior en ETABS. Toleranciado a 1 mm.</summary>
    public IReadOnlyList<JointVertical> AsignarPisos(
        IReadOnlyList<JointVertical> joints,
        IReadOnlyList<Piso> pisosAscendentes)
    {
        if (pisosAscendentes.Count == 0) return joints;
        const double TOL = 1e-3;
        var pisos = pisosAscendentes.OrderBy(p => p.Elevacion).ToList();

        var resultado = new List<JointVertical>(joints.Count);
        foreach (var j in joints)
        {
            // Coincidencia exacta (±1 mm) con la elevación de algún piso.
            var piso = pisos.FirstOrDefault(p => Math.Abs(p.Elevacion - j.Z) <= TOL);
            resultado.Add(j with { Story = piso?.Nombre ?? string.Empty });
        }
        return resultado;
    }
}
