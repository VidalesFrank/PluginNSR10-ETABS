using System.Globalization;
using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Detección automática de las irregularidades NSR-10 A.3.3 que se pueden inferir
/// de las tablas de ETABS (torsional 1aP/1bP, piso flexible 1aA/1bA, distribución de masa 2A).
///
/// Los inputs ya vienen filtrados al caso elegido por el usuario y, cuando aplica, ordenados
/// de abajo hacia arriba por elevación (requerido para 1aA y 2A).
///
/// Los chequeos de irregularidades NSR-10 A.3.3 se evalúan para la estructura <b>por encima
/// del nivel base</b> (A.4.2). Si se recibe <c>pisoBase</c>, todos los pisos en o por debajo
/// de ese nivel se descartan antes de evaluar — así se evita el falso positivo clásico de
/// 2A donde Mass Summary reporta el piso base con solo el peso propio de arranque de
/// columnas/muros y el primer piso aéreo queda > 1.5× esa masa.
///
/// Las irregularidades manuales y semiautomáticas (2P, 3P, 4P, 5P, 3A, 4A, 5aA, 5bA,
/// AusenciaRedundancia) no se detectan aquí: el usuario las marca en el checklist.</summary>
public static class DetectorAutomatico
{
    /// <summary>Torsional (1aP) y torsional extrema (1bP). Se evalúa cada piso y dirección.
    /// 1bP implica 1aP; devolvemos ambas cuando corresponda para que el motor de φp pueda
    /// tomar correctamente el mínimo.</summary>
    /// <param name="pisoBase">Si se indica, los pisos en o por debajo de este nivel no se
    /// evalúan (coherente con A.4.2 — la estructura sismo-resistente arranca sobre la base).</param>
    public static (DeteccionAutomatica? Irreg1aP, DeteccionAutomatica? Irreg1bP)
        DetectarTorsionales(IEnumerable<DriftInput> filas, string? pisoBase = null)
    {
        var efectivas = ExcluirNivelBase(filas, pisoBase, f => f.Piso);
        var detalles1a = new List<DetalleDeteccion>();
        var detalles1b = new List<DetalleDeteccion>();
        foreach (var f in efectivas)
        {
            if (f.RazonMaxSobrePromedio > 1.4)
                detalles1b.Add(new DetalleDeteccion(
                    f.Piso, f.Direccion, f.RazonMaxSobrePromedio, "δmax,extremo / δprom > 1.4"));
            if (f.RazonMaxSobrePromedio > 1.2)
                detalles1a.Add(new DetalleDeteccion(
                    f.Piso, f.Direccion, f.RazonMaxSobrePromedio, "δmax,extremo / δprom > 1.2"));
        }
        var auto1a = Armar(CodigoIrregularidad.Irreg_1aP, detalles1a);
        var auto1b = Armar(CodigoIrregularidad.Irreg_1bP, detalles1b);
        return (auto1a, auto1b);
    }

    /// <summary>Piso flexible 1aA y extremo 1bA. Por dirección: compara K_i con K_{i+1} y con
    /// el promedio de los 3 pisos superiores (si existen).
    ///   1aA: K_i &lt; 0.70·K_{i+1}   OR   K_i &lt; 0.80·prom(3 superiores).
    ///   1bA: K_i &lt; 0.60·K_{i+1}   OR   K_i &lt; 0.70·prom(3 superiores).
    /// Las filas deben venir ordenadas de abajo hacia arriba por elevación.</summary>
    public static (DeteccionAutomatica? Irreg1aA, DeteccionAutomatica? Irreg1bA)
        DetectarPisoFlexible(IReadOnlyList<RigidezInput> filas, string? pisoBase = null)
    {
        var efectivas = ExcluirNivelBase((IEnumerable<RigidezInput>)filas, pisoBase, f => f.Piso).ToList();

        var detalles1a = new List<DetalleDeteccion>();
        var detalles1b = new List<DetalleDeteccion>();

        foreach (var direccion in efectivas.Select(f => f.Direccion).Distinct())
        {
            var porDir = efectivas.Where(f => string.Equals(f.Direccion, direccion, StringComparison.OrdinalIgnoreCase))
                              .ToList();
            // porDir[0] = piso más bajo; porDir[^1] = más alto.
            for (int i = 0; i < porDir.Count - 1; i++)
            {
                double Ki = porDir[i].RigidezKnPorM;
                double Kup = porDir[i + 1].RigidezKnPorM;

                // Promedio de los 3 superiores (si existen).
                var superiores = porDir.Skip(i + 1).Take(3).ToList();
                double? promSup = superiores.Count == 3 ? superiores.Average(r => r.RigidezKnPorM) : (double?)null;

                string piso = porDir[i].Piso;
                string dir = porDir[i].Direccion;

                // 1bA primero (más severo).
                if (Kup > 0 && Ki < 0.60 * Kup)
                    detalles1b.Add(new DetalleDeteccion(piso, dir, Ki / Kup,
                        $"K_i / K_i+1 = {Ki / Kup:F3} < 0.60"));
                else if (promSup is double ps && ps > 0 && Ki < 0.70 * ps)
                    detalles1b.Add(new DetalleDeteccion(piso, dir, Ki / ps,
                        $"K_i / prom(3 sup) = {Ki / ps:F3} < 0.70"));

                // 1aA (incluye todo lo que gatilla 1bA; el motor toma el mínimo de φ).
                if (Kup > 0 && Ki < 0.70 * Kup)
                    detalles1a.Add(new DetalleDeteccion(piso, dir, Ki / Kup,
                        $"K_i / K_i+1 = {Ki / Kup:F3} < 0.70"));
                else if (promSup is double ps2 && ps2 > 0 && Ki < 0.80 * ps2)
                    detalles1a.Add(new DetalleDeteccion(piso, dir, Ki / ps2,
                        $"K_i / prom(3 sup) = {Ki / ps2:F3} < 0.80"));
            }
        }
        return (Armar(CodigoIrregularidad.Irreg_1aA, detalles1a),
                Armar(CodigoIrregularidad.Irreg_1bA, detalles1b));
    }

    /// <summary>Distribución de masa 2A (NSR-10 Tabla A.3-6): m_i &gt; 1.5·m_adyacente.
    /// Excepción NSR-10: cuando el adyacente "hacia arriba" es la cubierta y ésta es más
    /// liviana que el piso inferior (caso típico de cubiertas livianas), se ignora esa
    /// comparación. Así se evita el falso positivo del piso debajo de una cubierta liviana.
    /// Las masas deben venir ordenadas de abajo hacia arriba.</summary>
    /// <param name="pisoBase">Si se indica, los pisos en o por debajo de este nivel no se
    /// evalúan. Mass Summary by Story suele incluir el nivel base con solo el peso propio
    /// de arranque de columnas y muros; sin esta exclusión, el primer piso aéreo casi
    /// siempre superaría el 1.5× del nivel base y generaría un falso positivo de 2A.</param>
    public static DeteccionAutomatica? DetectarMasaDispar(
        IReadOnlyList<MasaInput> masas, string? pisoBase = null)
    {
        var efectivas = ExcluirNivelBase((IEnumerable<MasaInput>)masas, pisoBase, m => m.Piso).ToList();

        var detalles = new List<DetalleDeteccion>();
        int n = efectivas.Count;
        for (int i = 0; i < n; i++)
        {
            double m = efectivas[i].MasaKg;
            double? mAbajo = i > 0 ? efectivas[i - 1].MasaKg : (double?)null;
            double? mArriba = i < n - 1 ? efectivas[i + 1].MasaKg : (double?)null;

            bool activadoAbajo = mAbajo is double va && va > 0 && m > 1.5 * va;

            bool activadoArriba = false;
            if (mArriba is double vb && vb > 0 && m > 1.5 * vb)
            {
                // Si el adyacente hacia arriba es la cubierta y es más liviano que este piso,
                // la excepción NSR-10 ignora esta comparación.
                bool arribaEsCubierta = (i + 1 == n - 1);
                bool cubiertaLiviana = arribaEsCubierta && vb < m;
                if (!cubiertaLiviana) activadoArriba = true;
            }

            if (activadoAbajo || activadoArriba)
            {
                double razon = Math.Max(
                    activadoAbajo ? m / (mAbajo ?? double.NaN) : 0,
                    activadoArriba ? m / (mArriba ?? double.NaN) : 0);
                detalles.Add(new DetalleDeteccion(
                    Piso: efectivas[i].Piso,
                    Direccion: string.Empty,
                    Valor: razon,
                    Criterio: $"m_i / m_adyacente = {razon.ToString("F2", CultureInfo.InvariantCulture)} > 1.50"));
            }
        }
        return Armar(CodigoIrregularidad.Irreg_2A, detalles);
    }

    /// <summary>Elimina los pisos en o por debajo de <paramref name="pisoBase"/> (si se indica
    /// y se encuentra en la secuencia). Los inputs deben venir ordenados de abajo hacia
    /// arriba. Si no se encuentra el piso, no se filtra nada: así un nombre mal escrito no
    /// esconde silenciosamente la data.</summary>
    private static IEnumerable<T> ExcluirNivelBase<T>(
        IEnumerable<T> items, string? pisoBase, Func<T, string> getPiso)
    {
        if (string.IsNullOrEmpty(pisoBase)) return items;
        var lista = items.ToList();
        int idxBase = -1;
        for (int i = 0; i < lista.Count; i++)
            if (string.Equals(getPiso(lista[i]), pisoBase, StringComparison.OrdinalIgnoreCase))
            { idxBase = i; break; }
        if (idxBase < 0) return lista;
        return lista.Skip(idxBase + 1);
    }

    private static DeteccionAutomatica? Armar(CodigoIrregularidad codigo, List<DetalleDeteccion> detalles)
    {
        if (detalles.Count == 0) return null;
        var def = Irregularidades.Definicion(codigo);
        var peor = detalles.MaxBy(d => d.Valor) ?? detalles[0];
        var nota = detalles.Count == 1
            ? $"Piso '{peor.Piso}' dir {peor.Direccion}: {peor.Criterio}."
            : $"{detalles.Count} ocurrencias (peor: piso '{peor.Piso}' dir {peor.Direccion}, valor {peor.Valor:F3}).";
        var eval = new EvaluacionIrregularidad(
            Definicion: def,
            Presente: true,
            Nota: nota,
            ValorDetonante: peor.Valor,
            Piso: peor.Piso);
        return new DeteccionAutomatica(eval, detalles);
    }
}
