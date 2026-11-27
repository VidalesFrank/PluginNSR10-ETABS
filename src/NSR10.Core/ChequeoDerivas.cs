using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Chequeo de derivas de entrepiso NSR-10 A.6.4. La norma limita Δ/h a 1 % (concreto
/// regular) o 0.5 % para estructuras con irregularidades extremas. La elección del límite
/// la hace el llamador (UI) en función del veredicto de regularidad.
///
/// El Core no distingue de qué modo vienen los inputs — solo compara razón contra límite.
/// La captura y el etiquetado del modo (Entrepiso / Centro de masa / Verticales) son
/// responsabilidad del Adapter o la UI, que pasan el campo <see cref="DerivaInput.Modo"/>.</summary>
public static class ChequeoDerivas
{
    /// <summary>Límite de deriva estándar NSR-10 A.6.4.1 para concreto reforzado regular.</summary>
    public const double LimiteRegular = 0.010;

    /// <summary>Límite reducido NSR-10 A.6.4.2.1 para estructuras con irregularidades
    /// extremas (1bP, 1bA, 2P, 3P y combinaciones específicas).</summary>
    public const double LimiteExtremo = 0.005;

    /// <summary>Evalúa cada input contra el límite y marca cumple/no cumple.</summary>
    public static IReadOnlyList<DerivaEvaluacion> Evaluar(
        IEnumerable<DerivaInput> inputs, double limite = LimiteRegular)
    {
        if (limite <= 0) throw new ArgumentOutOfRangeException(nameof(limite));
        var res = new List<DerivaEvaluacion>();
        foreach (var d in inputs)
            res.Add(new DerivaEvaluacion(
                Piso: d.Piso,
                Direccion: d.Direccion,
                Modo: d.Modo,
                Razon: d.Razon,
                Delta: d.Delta,
                Altura: d.Altura,
                Limite: limite,
                Cumple: d.Razon <= limite));
        return res;
    }

    /// <summary>Resumen compacto: para cada dirección, el peor piso y su razón.</summary>
    public static IReadOnlyList<(string Direccion, ModoDeriva Modo, string PeorPiso, double PeorRazon, bool CumpleGlobal)>
        Resumir(IEnumerable<DerivaEvaluacion> evaluaciones)
    {
        var res = new List<(string, ModoDeriva, string, double, bool)>();
        foreach (var g in evaluaciones.GroupBy(e => (e.Direccion, e.Modo)))
        {
            var peor = g.MaxBy(e => e.Razon);
            if (peor is null) continue;
            bool global = g.All(e => e.Cumple);
            res.Add((g.Key.Direccion, g.Key.Modo, peor.Piso, peor.Razon, global));
        }
        return res;
    }
}
