using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Arma un <see cref="SnapshotEscenario"/> a partir de las entradas que el plugin ya
/// tiene a mano — resultados del Core (Fhe, Ajuste, Periodo) + caches de las pestañas Derivas
/// y P-Δ. Lógica pura, sin dependencia del Adapter — así se puede testear con datos sintéticos.
/// </summary>
public static class CapturaSnapshot
{
    /// <summary>Crea el snapshot resumiendo métricas y agregando los tableros completos.</summary>
    public static SnapshotEscenario Crear(
        string etiqueta,
        string? comboDerivaX,
        string? comboDerivaY,
        double? tModalX,
        double? tModalY,
        ResultadoFhe? fhe,
        ResultadoAjuste? ajuste,
        IReadOnlyList<DerivaEvaluacion> derivas,
        IReadOnlyList<EvaluacionPDelta> pdelta)
    {
        // Desplazamiento del nivel superior: usamos la suma de los Δ entrepiso de la dirección.
        // El modo Entrepiso es el que mejor refleja ETABS Story Drifts; si no hay, probamos CM
        // y luego Verticales como fallback.
        var modoReferencia = EscogerModoDisplazamiento(derivas);
        double? desplazX = SumarDeltaEntrepiso(derivas, "X", modoReferencia);
        double? desplazY = SumarDeltaEntrepiso(derivas, "Y", modoReferencia);

        // Peor deriva por dirección — entre todas las filas disponibles (cualquier modo), el
        // piso donde ocurre; útil como métrica de un solo número para comparar escenarios.
        var peorX = derivas
            .Where(d => string.Equals(d.Direccion, "X", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(d => d.Razon)
            .FirstOrDefault();
        var peorY = derivas
            .Where(d => string.Equals(d.Direccion, "Y", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(d => d.Razon)
            .FirstOrDefault();

        var peorQX = pdelta
            .Where(p => string.Equals(p.Direccion, "X", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Q)
            .FirstOrDefault();
        var peorQY = pdelta
            .Where(p => string.Equals(p.Direccion, "Y", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Q)
            .FirstOrDefault();

        return new SnapshotEscenario(
            Timestamp: DateTime.Now,
            Etiqueta: etiqueta,
            ComboDerivaX: comboDerivaX,
            ComboDerivaY: comboDerivaY,
            TModalX: tModalX > 0 ? tModalX : null,
            TModalY: tModalY > 0 ? tModalY : null,
            VsXKn: fhe?.X.VsKn,
            VsYKn: fhe?.Y.VsKn,
            VdinXKn: ajuste?.X.VdinKn,
            VdinYKn: ajuste?.Y.VdinKn,
            DesplazTopXm: desplazX,
            DesplazTopYm: desplazY,
            DerivaMaxX: peorX?.Razon,
            DerivaMaxY: peorY?.Razon,
            DerivaMaxPisoX: peorX?.Piso,
            DerivaMaxPisoY: peorY?.Piso,
            QMaxX: peorQX?.Q,
            QMaxY: peorQY?.Q,
            QMaxPisoX: peorQX?.Piso,
            QMaxPisoY: peorQY?.Piso,
            Derivas: derivas.ToList(),
            PDelta: pdelta.ToList());
    }

    /// <summary>Preferencia: Entrepiso > CentroMasa > Verticales. Devuelve el primer modo que
    /// tenga al menos una fila con <c>Delta</c> no nulo.</summary>
    private static ModoDeriva? EscogerModoDisplazamiento(IReadOnlyList<DerivaEvaluacion> derivas)
    {
        foreach (var modo in new[] { ModoDeriva.Entrepiso, ModoDeriva.CentroMasa, ModoDeriva.Verticales })
            if (derivas.Any(d => d.Modo == modo && d.Delta is > 0))
                return modo;
        return null;
    }

    private static double? SumarDeltaEntrepiso(
        IReadOnlyList<DerivaEvaluacion> derivas, string dir, ModoDeriva? modo)
    {
        if (modo is null) return null;
        var filas = derivas
            .Where(d => d.Modo == modo &&
                        string.Equals(d.Direccion, dir, StringComparison.OrdinalIgnoreCase) &&
                        d.Delta is > 0)
            .ToList();
        if (filas.Count == 0) return null;
        return filas.Sum(d => d.Delta!.Value);
    }
}
