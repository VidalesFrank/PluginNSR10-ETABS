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
