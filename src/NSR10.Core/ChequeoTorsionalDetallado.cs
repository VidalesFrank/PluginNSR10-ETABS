using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Chequeo torsional NSR-10 A.3.3.1.1 (1aP/1bP) calculado sobre un subconjunto
/// explícito de joints — típicamente los de arranque de elementos verticales
/// (columnas y muros), para evitar el falso positivo que genera la tabla
/// <i>Story Max Over Avg Drifts</i> de ETABS cuando promedia sobre todo el diafragma
/// e incluye voladizos o nudos de losa que pueden sobre-desplazarse.
///
/// El Core no identifica qué joints son "extremos": eso es responsabilidad del llamador
/// (Adapter + UI), que puede entregar (a) todos los joints verticales (modo filtrado
/// automático), (b) solo los joints seleccionados por el usuario como "esquinas" o
/// extremos, o (c) cualquier otro subconjunto. La razón se calcula igual: el máximo
/// del grupo dividido por el promedio del grupo.</summary>
public static class ChequeoTorsionalDetallado
{
    /// <summary>Calcula la razón δmax / δprom por (piso, dirección) sobre los joints
    /// entregados. Un grupo con un solo joint da razón 1.0 (sin torsión medible).</summary>
    public static IReadOnlyList<RazonTorsionalDetallada> CalcularRazones(
        IEnumerable<JointDespl> desplazamientos)
    {
        var resultados = new List<RazonTorsionalDetallada>();

        var grupos = desplazamientos
            .GroupBy(d => (d.Piso, d.Direccion));

        foreach (var g in grupos)
        {
            var joints = g.ToList();
            if (joints.Count == 0) continue;

            // Trabajamos siempre con el valor absoluto del desplazamiento: los resultados
            // de casos RS son envolventes positivas y los estáticos pueden venir con signo
            // según la dirección aplicada.
            double promedio = joints.Average(j => Math.Abs(j.Desplazamiento));
            var maximo = joints.OrderByDescending(j => Math.Abs(j.Desplazamiento)).First();
            double razon = promedio > 0 ? Math.Abs(maximo.Desplazamiento) / promedio : 1.0;

            resultados.Add(new RazonTorsionalDetallada(
                Piso: g.Key.Piso,
                Direccion: g.Key.Direccion,
                RazonMaxSobrePromedio: razon,
                JointsUsados: joints,
                JointMaximo: maximo));
        }

        return resultados;
    }

    /// <summary>Convierte los resultados del chequeo detallado a los inputs que espera
    /// <see cref="DetectorAutomatico.DetectarTorsionales"/>. Permite reutilizar el motor
    /// ya existente y producir las detecciones 1aP/1bP sin duplicar lógica de umbrales.</summary>
    public static IEnumerable<DriftInput> ADriftInputs(IEnumerable<RazonTorsionalDetallada> razones)
        => razones.Select(r => new DriftInput(r.Piso, r.Direccion, r.RazonMaxSobrePromedio));

    /// <summary>Variante del convertidor para la metodología por pares: la razón que alimenta
    /// al detector es <see cref="RazonTorsionalPorPares.Razon"/>.</summary>
    public static IEnumerable<DriftInput> ADriftInputs(IEnumerable<RazonTorsionalPorPares> razones)
        => razones.Select(r => new DriftInput(r.Piso, r.Direccion, r.Razon));

    /// <summary>Chequeo torsional NSR-10 A.3.3.1.1 por <b>pares de extremos opuestos</b>:
    /// la razón se calcula sobre el promedio de |δ| de cada lado perpendicular al sismo,
    /// no sobre el max/prom de todos los joints del piso. Esta es la metodología estricta
    /// de la norma (dos extremos opuestos) y evita el falso positivo que generan joints
    /// interiores con desplazamientos atípicos.
    ///
    /// Los <paramref name="esquinasJointIds"/> son 2 o más IDs de joints "esquina" del
    /// edificio — típicamente 4 columnas pasantes. La agrupación en pares se infiere de
    /// las coordenadas: en sismo X se parte por coord Y (lados Sur/Norte), en sismo Y
    /// por coord X (lados Oeste/Este). Si en algún piso falta una esquina (ej. retroceso),
    /// ese piso se omite silenciosamente — el chequeo asume elementos verticales continuos.</summary>
    /// <param name="esquinasJointIds">IDs de los joints esquineros (mínimo 2).</param>
    /// <param name="derivas">Desplazamientos por joint, piso y dirección. Se filtran a las
    /// esquinas; los demás se ignoran.</param>
    /// <param name="tolAgrupamiento">Tolerancia (en unidades del modelo) para considerar
    /// dos esquinas en el mismo lado perpendicular. Por defecto 0.5.</param>
    public static IReadOnlyList<RazonTorsionalPorPares> CalcularRazonesPorPares(
        IReadOnlyCollection<string> esquinasJointIds,
        IEnumerable<JointDespl> derivas,
        double tolAgrupamiento = 0.5)
    {
        if (esquinasJointIds.Count < 2)
            throw new ArgumentException(
                "Se requieren al menos 2 esquinas para el chequeo por pares.",
                nameof(esquinasJointIds));

        var setEsquinas = new HashSet<string>(esquinasJointIds, StringComparer.OrdinalIgnoreCase);
        var derivasEsquinas = derivas.Where(d => setEsquinas.Contains(d.JointId)).ToList();

        var resultados = new List<RazonTorsionalPorPares>();
        foreach (var g in derivasEsquinas.GroupBy(d => (d.Piso, d.Direccion)))
        {
            var dir = g.Key.Direccion;
            // JointDrifts puede devolver varias filas por joint (Max/Min, envolventes).
            // Consolidamos a un valor por joint usando el |δ| máximo.
            var porId = g
                .GroupBy(j => j.JointId, StringComparer.OrdinalIgnoreCase)
                .Select(gg => new JointDespl(
                    gg.First().Piso, dir, gg.Key,
                    gg.First().X, gg.First().Y,
                    gg.Max(x => Math.Abs(x.Desplazamiento))))
                .ToList();

            // Para evaluar necesitamos al menos 2 joints distintos en este piso-dirección.
            if (porId.Count < 2) continue;

            // Partimos por coordenada perpendicular al sismo.
            Func<JointDespl, double> coordPerp = dir == "X" ? j => j.Y : j => j.X;
            double cMin = porId.Min(coordPerp);
            double cMax = porId.Max(coordPerp);
            if (cMax - cMin < tolAgrupamiento) continue; // planta degenerada

            var ladoA = porId.Where(j => Math.Abs(coordPerp(j) - cMin) <= tolAgrupamiento).ToList();
            var ladoB = porId.Where(j => Math.Abs(coordPerp(j) - cMax) <= tolAgrupamiento).ToList();
            if (ladoA.Count == 0 || ladoB.Count == 0) continue;

            double deltaA = ladoA.Average(j => Math.Abs(j.Desplazamiento));
            double deltaB = ladoB.Average(j => Math.Abs(j.Desplazamiento));
            double deltaMax = Math.Max(deltaA, deltaB);
            double deltaProm = (deltaA + deltaB) / 2.0;
            double razon = deltaProm > 0 ? deltaMax / deltaProm : 1.0;

            string ejePerp = dir == "X" ? "Y" : "X";
            resultados.Add(new RazonTorsionalPorPares(
                Piso: g.Key.Piso,
                Direccion: dir,
                LadoA: new ParExtremo($"{ejePerp}≈{cMin:F2}", ladoA, deltaA),
                LadoB: new ParExtremo($"{ejePerp}≈{cMax:F2}", ladoB, deltaB),
                DeltaMax: deltaMax,
                DeltaProm: deltaProm,
                Razon: razon));
        }
        return resultados;
    }

    /// <summary>Heurística para seleccionar automáticamente los joints "extremos" de cada
    /// piso: por dirección del sismo, toma los joints con coordenada perpendicular máxima
    /// y mínima (con tolerancia). En sismo X, los extremos son los joints con Y máximo
    /// y mínimo (lados Norte y Sur del edificio); en sismo Y, los extremos son los
    /// joints con X máximo y mínimo (lados Este y Oeste). Esta es la interpretación
    /// práctica de "los dos extremos de la estructura" de A.3.3.1.1.</summary>
    /// <param name="joints">Joints verticales de un piso en una dirección.</param>
    /// <param name="toleranciaMetros">Distancia desde el extremo para considerar un joint
    /// como "en el extremo" (por defecto 0.5 m — captura una pastilla de columnas de
    /// borde). Si la geometría del piso es irregular, se puede subir.</param>
    public static IReadOnlyList<JointDespl> SeleccionarExtremos(
        IReadOnlyList<JointDespl> joints,
        double toleranciaMetros = 0.5)
    {
        if (joints.Count == 0) return joints;

        var dir = joints[0].Direccion;
        // Coordenada perpendicular a la dirección del sismo.
        Func<JointDespl, double> coordPerp = dir == "X" ? j => j.Y : j => j.X;

        double min = joints.Min(coordPerp);
        double max = joints.Max(coordPerp);

        var seleccion = joints.Where(j =>
            Math.Abs(coordPerp(j) - min) <= toleranciaMetros ||
            Math.Abs(coordPerp(j) - max) <= toleranciaMetros).ToList();

        // Degeneración: si todo quedó dentro de la tolerancia (planta muy pequeña o
        // tolerancia demasiado grande), caemos a los extremos literales.
        if (seleccion.Count == joints.Count || seleccion.Count < 2)
        {
            var jMin = joints.OrderBy(coordPerp).First();
            var jMax = joints.OrderByDescending(coordPerp).First();
            return new[] { jMin, jMax };
        }

        return seleccion;
    }
}
