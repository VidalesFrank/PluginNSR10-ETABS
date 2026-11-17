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
