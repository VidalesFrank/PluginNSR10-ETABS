using System.IO;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.Reporte;
using PisoReporte = NSR10.Reporte.Piso;
using PisoAdapter = NSR10.EtabsAdapter.Modelos.Piso;

namespace NSR10.Plugin;

/// <summary>Convierte el estado vivo del plugin (<see cref="EstadoPlugin"/>) al DTO que
/// consume el generador de memoria Excel. Mantiene al Reporte desacoplado del Plugin.
///
/// Las evaluaciones de derivas y P-Δ ya están cacheadas en los campos privados
/// <c>_ultimoDerivas</c> y <c>_ultimoPDelta</c> del formulario — por eso el mapper las recibe
/// como parámetros en vez de recalcularlas: así el reporte refleja exactamente lo que ve el
/// usuario en pantalla.</summary>
internal static class MemoriaExcelMapper
{
    public static InputsMemoria Construir(
        EstadoPlugin estado,
        string rutaModelo,
        IReadOnlyList<DerivaEvaluacion> ultimoDerivas,
        IReadOnlyList<EvaluacionPDelta> ultimoPDelta,
        IReadOnlyDictionary<(string Piso, string Dir), RazonTorsionalPorPares> torsionalPorPares,
        IReadOnlyDictionary<(string Piso, string Dir), double> razonesEtabs,
        string? memoProyecto,
        double limiteDeriva)
    {
        var sitio = estado.ConstruirSitio();
        var puntosEspectro = estado.Espectro is not null
            ? Espectro.GenerarPuntos(estado.Espectro)
            : null;

        // Hmax permitido según zona y categoría
        double? hmax = null;
        if (estado.SistemaResistente is not null && estado.Municipio is not null)
            hmax = estado.SistemaResistente.ObtenerHmax(estado.Categoria, estado.Municipio.Zona);

        // Convertir pisos del Adapter al tipo del Reporte
        var pisos = estado.Pisos
            .Select(p => new PisoReporte(p.Nombre, p.Elevacion, p.Altura))
            .ToList();

        // Separar derivas por modo
        IReadOnlyList<DerivaEvaluacion>? derivasEntrepiso = null;
        IReadOnlyList<DerivaEvaluacion>? derivasCentroMasa = null;
        IReadOnlyList<DerivaEvaluacion>? derivasVerticales = null;
        if (ultimoDerivas.Count > 0)
        {
            derivasEntrepiso = ultimoDerivas.Where(d => d.Modo == ModoDeriva.Entrepiso).ToList();
            derivasCentroMasa = ultimoDerivas.Where(d => d.Modo == ModoDeriva.CentroMasa).ToList();
            derivasVerticales = ultimoDerivas.Where(d => d.Modo == ModoDeriva.Verticales).ToList();
            if (derivasEntrepiso.Count == 0) derivasEntrepiso = null;
            if (derivasCentroMasa.Count == 0) derivasCentroMasa = null;
            if (derivasVerticales.Count == 0) derivasVerticales = null;
        }

        // Historial: tipo del Plugin → DTO del Reporte
        var historial = estado.Historial
            .Select(h => new SnapshotCorridaDto(
                h.Timestamp, h.R, h.PhiP, h.PhiA, h.PhiR, h.R0, h.EsIrregular, h.Nota))
            .ToList();

        // Torsional por pares desde el dict (plano para el reporte)
        var torsionalLista = torsionalPorPares.Values.ToList();

        return new InputsMemoria(
            NombreModelo: string.IsNullOrEmpty(rutaModelo)
                ? "(modelo sin guardar)"
                : Path.GetFileNameWithoutExtension(rutaModelo),
            RutaModelo: string.IsNullOrEmpty(rutaModelo) ? null : rutaModelo,
            FechaGeneracion: DateTime.Now,
            MemoProyecto: memoProyecto,

            Sitio: sitio,
            Categoria: estado.Categoria,
            SistemaResistente: estado.SistemaResistente,
            R0: estado.R0,
            R0OverrideManual: estado.R0OverrideManual,
            HmaxPermitidoMetros: hmax,

            PisoBase: estado.PisoBase,
            Pisos: pisos,

            CasoModal: estado.CasoModal,
            CasoRsX: estado.CasoRsX,
            CasoRsY: estado.CasoRsY,
            CasoIrregX: estado.CasoIrregX,
            CasoIrregY: estado.CasoIrregY,
            ComboDerivaX: estado.ComboDerivaX,
            ComboDerivaY: estado.ComboDerivaY,
            FuenteMasaNombre: estado.FuenteMasaNombre,
            FuenteMasaEsCombo: estado.FuenteMasaEsCombo,

            TModalX: estado.TModalX,
            TModalY: estado.TModalY,
            MasaKg: estado.MasaKg,
            OpcionT: estado.OpcionT,

            Espectro: estado.Espectro,
            PuntosEspectro: puntosEspectro,
            Periodo: estado.Periodo,
            Fhe: estado.Fhe,
            Ajuste: estado.Ajustado?.Calculo,
            AjusteAplicado: estado.Ajustado?.SeAplicoEscritura ?? false,
            RutaRespaldoEdb: estado.Ajustado?.RutaRespaldoEdb,
            Irregularidades: estado.Irregularidades,

            DeteccionesAuto: estado.DeteccionesAuto,

            TorsionalPorPares: torsionalLista,
            RazonesTorsionalesEtabs: razonesEtabs,

            DerivasEntrepiso: derivasEntrepiso,
            DerivasCentroMasa: derivasCentroMasa,
            DerivasVerticales: derivasVerticales,
            LimiteDeriva: limiteDeriva,

            PDelta: ultimoPDelta.Count > 0 ? ultimoPDelta : null,
            ModoPDelta: estado.ModoPDelta,

            Historial: historial.Count > 0 ? historial : null);
    }
}
