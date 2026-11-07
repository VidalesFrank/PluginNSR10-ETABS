using System.Globalization;
using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Detección automática de las irregularidades NSR-10 A.3.3 que se pueden inferir
/// de las tablas de ETABS (torsional 1aP/1bP, piso flexible 1aA/1bA, distribución de masa 2A).
///
/// Los inputs ya vienen filtrados al caso elegido por el usuario y, cuando aplica, ordenados
/// de abajo hacia arriba por elevación (requerido para 1aA y 2A).
/// Las irregularidades manuales y semiautomáticas (2P, 3P, 4P, 5P, 3A, 4A, 5aA, 5bA,
/// AusenciaRedundancia) no se detectan aquí: el usuario las marca en el checklist.</summary>
public static class DetectorAutomatico
{
    /// <summary>Torsional (1aP) y torsional extrema (1bP). Se evalúa cada piso y dirección.
    /// 1bP implica 1aP; devolvemos ambas cuando corresponda para que el motor de φp pueda
    /// tomar correctamente el mínimo.</summary>
    public static (DeteccionAutomatica? Irreg1aP, DeteccionAutomatica? Irreg1bP)
        DetectarTorsionales(IEnumerable<DriftInput> filas)
    {
        var detalles1a = new List<DetalleDeteccion>();
        var detalles1b = new List<DetalleDeteccion>();
        foreach (var f in filas)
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
        DetectarPisoFlexible(IReadOnlyList<RigidezInput> filas)
    {
        var detalles1a = new List<DetalleDeteccion>();
        var detalles1b = new List<DetalleDeteccion>();

        foreach (var direccion in filas.Select(f => f.Direccion).Distinct())
        {
            var porDir = filas.Where(f => string.Equals(f.Direccion, direccion, StringComparison.OrdinalIgnoreCase))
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

    /// <summary>Distribución de masa 2A: m_i &gt; 1.5·m_adyacente.
    /// Excepción NSR-10: cuando el adyacente "hacia arriba" es la cubierta y ésta es más
    /// liviana que el piso inferior (caso típico de cubiertas livianas), se ignora esa
    /// comparación. Así se evita el falso positivo del piso debajo de una cubierta liviana.
    /// Las masas deben venir ordenadas de abajo hacia arriba.</summary>
    public static DeteccionAutomatica? DetectarMasaDispar(IReadOnlyList<MasaInput> masas)
    {
        var detalles = new List<DetalleDeteccion>();
        int n = masas.Count;
        for (int i = 0; i < n; i++)
        {
            double m = masas[i].MasaKg;
            double? mAbajo = i > 0 ? masas[i - 1].MasaKg : (double?)null;
            double? mArriba = i < n - 1 ? masas[i + 1].MasaKg : (double?)null;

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
                    Piso: masas[i].Piso,
                    Direccion: string.Empty,
                    Valor: razon,
                    Criterio: $"m_i / m_adyacente = {razon.ToString("F2", CultureInfo.InvariantCulture)} > 1.50"));
            }
        }
        return Armar(CodigoIrregularidad.Irreg_2A, detalles);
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
