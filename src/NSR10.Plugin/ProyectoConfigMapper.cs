using System;
using System.Collections.Generic;
using System.Linq;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.Plugin;

/// <summary>Mapea entre <see cref="EstadoPlugin"/> (estado en memoria, con tipos del Core)
/// y <see cref="ProyectoConfig"/> (modelo serializable a JSON). Encapsula las conversiones
/// de identificadores volátiles (p. ej. esquinas: Names ↔ coordenadas) para que el JSON
/// persista entre ediciones del modelo ETABS.</summary>
public static class ProyectoConfigMapper
{
    /// <summary>Serializa el estado actual al modelo persistente. No captura cosas
    /// derivables (como los resultados calculados: ResultadoEspectro, etc.) — esos se
    /// reconstruyen al refrescar.</summary>
    public static ProyectoConfig ADto(EstadoPlugin estado)
    {
        var cache = estado.JointsVerticales;

        // Esquinas: traducimos Names → coordenadas X,Y buscando en el cache. Si el cache está
        // vacío (modelo cargado sin haber pasado por Irregularidades), no podemos; dejamos
        // la lista vacía y al cargar las volvemos a autodetectar.
        var esquinas = new List<CoordEsquina>();
        foreach (var name in estado.EsquinasTorsionales)
            if (cache.TryGetValue(name, out var j))
                esquinas.Add(new CoordEsquina { X = j.X, Y = j.Y });

        return new ProyectoConfig
        {
            MunicipioCodigoDane = estado.Municipio?.CodigoDane,
            MunicipioNombre = estado.Municipio?.Nombre,
            Suelo = estado.Suelo.ToString(),
            Grupo = (int)estado.Grupo,
            SistemaClave = estado.SistemaResistente?.Clave,
            CategoriaDisipacion = estado.Categoria.ToString(),
            R0 = estado.R0,
            R0OverrideManual = estado.R0OverrideManual,
            PisoBase = estado.PisoBase,
            HnMetros = estado.HnMetros,

            CasoModal = estado.CasoModal,
            CasoRsX = estado.CasoRsX,
            CasoRsY = estado.CasoRsY,
            CasoIrregX = estado.CasoIrregX,
            CasoIrregY = estado.CasoIrregY,

            ComboDerivaX = estado.ComboDerivaX,
            ComboDerivaY = estado.ComboDerivaY,
            ModoPDelta = estado.ModoPDelta.ToString(),

            FuenteMasaNombre = estado.FuenteMasaNombre,
            FuenteMasaEsCombo = estado.FuenteMasaEsCombo,
            MasaKg = estado.MasaKg > 0 ? estado.MasaKg : (double?)null,

            UsarChequeoTorsionalDetallado = estado.UsarChequeoTorsionalDetallado,
            EsquinasTorsionales = esquinas,

            // Historial se preserva de la config previa (lo mantiene EstadoPlugin.Historial).
            Historial = estado.Historial.ToList(),

            // Fisuración (Fase 8b): modificadores originales — trasladamos del record del
            // Adapter al DTO plano que persiste al JSON.
            ModificadoresOriginales = estado.ModificadoresOriginales
                .Select(o => new ModificadoresOriginalDto
                {
                    NombreSeccion = o.NombreSeccion,
                    EsFrame = o.EsFrame,
                    Valores = o.Valores,
                })
                .ToList(),

            // Fisuración (Fase 8c): snapshots de comportamiento (records nullable, STJ los
            // serializa directo).
            SnapshotElastico = estado.SnapshotElastico,
            SnapshotFisurado = estado.SnapshotFisurado,

            EsModeloFisurado = estado.EsModeloFisurado,
            ModoDerivaComparacion = estado.ModoDerivaComparacion.ToString(),
        };
    }

    /// <summary>Aplica la config cargada al estado. Las esquinas se resuelven de coordenadas
    /// a Names solo si el cache de joints ya está poblado — si no, se dejan pendientes y se
    /// aplican en el siguiente refresh de Irregularidades.</summary>
    public static void AplicarA(ProyectoConfig cfg, EstadoPlugin estado)
    {
        // Municipio por código DANE.
        if (cfg.MunicipioCodigoDane is int dane)
            estado.Municipio = Municipios.Catalogo
                .FirstOrDefault(m => m.CodigoDane == dane);

        if (!string.IsNullOrEmpty(cfg.Suelo) &&
            Enum.TryParse<TipoSuelo>(cfg.Suelo, true, out var suelo))
            estado.Suelo = suelo;

        if (cfg.Grupo is int grupo && Enum.IsDefined(typeof(GrupoUso), grupo))
            estado.Grupo = (GrupoUso)grupo;

        estado.SistemaResistente = SistemasResistentes.PorClave(cfg.SistemaClave);
        if (!string.IsNullOrEmpty(cfg.CategoriaDisipacion) &&
            Enum.TryParse<CategoriaDisipacion>(cfg.CategoriaDisipacion, true, out var cat))
            estado.Categoria = cat;

        estado.R0OverrideManual = cfg.R0OverrideManual;
        if (cfg.R0 is double r0 && r0 > 0) estado.R0 = r0;

        // Si el sistema está en el catálogo, reconstruimos SistemaSismico (clásico) desde él
        // para que el resto del motor de cálculo (Espectro, PeríodoAproximado, Fhe) tenga
        // Ct/α coherentes con la elección del usuario.
        if (estado.SistemaResistente is SistemaResistente sr)
            estado.SistemaSismico = sr.ConSistemaClasico(estado.Categoria);

        estado.PisoBase = cfg.PisoBase;
        if (cfg.HnMetros is double hn && hn > 0) estado.HnMetros = hn;

        estado.CasoModal = cfg.CasoModal;
        estado.CasoRsX = cfg.CasoRsX;
        estado.CasoRsY = cfg.CasoRsY;
        estado.CasoIrregX = cfg.CasoIrregX;
        estado.CasoIrregY = cfg.CasoIrregY;

        estado.ComboDerivaX = cfg.ComboDerivaX;
        estado.ComboDerivaY = cfg.ComboDerivaY;
        if (!string.IsNullOrEmpty(cfg.ModoPDelta) &&
            Enum.TryParse<ModoDeriva>(cfg.ModoPDelta, true, out var m))
            estado.ModoPDelta = m;

        estado.FuenteMasaNombre = cfg.FuenteMasaNombre;
        estado.FuenteMasaEsCombo = cfg.FuenteMasaEsCombo;
        if (cfg.MasaKg is double mkg && mkg > 0) estado.MasaKg = mkg;

        estado.UsarChequeoTorsionalDetallado = cfg.UsarChequeoTorsionalDetallado;

        // Esquinas pendientes: guardamos las coordenadas; se resuelven a Names cuando el
        // cache esté disponible (llamador invoca ResolverEsquinasPendientes).
        estado.EsquinasPorCoords.Clear();
        estado.EsquinasPorCoords.AddRange(cfg.EsquinasTorsionales);

        estado.Historial.Clear();
        estado.Historial.AddRange(cfg.Historial);

        // Fisuración: recuperamos los modificadores originales guardados en apply anteriores.
        estado.ModificadoresOriginales.Clear();
        foreach (var o in cfg.ModificadoresOriginales)
        {
            if (o.Valores is null || o.Valores.Length == 0) continue;
            estado.ModificadoresOriginales.Add(
                new ModificadoresOriginal(o.NombreSeccion, o.EsFrame, o.Valores));
        }

        // Snapshots de fisuración — se cargan directamente al estado.
        estado.SnapshotElastico = cfg.SnapshotElastico;
        estado.SnapshotFisurado = cfg.SnapshotFisurado;

        estado.EsModeloFisurado = cfg.EsModeloFisurado;
        if (!string.IsNullOrEmpty(cfg.ModoDerivaComparacion) &&
            Enum.TryParse<ModoDeriva>(cfg.ModoDerivaComparacion, true, out var modoCmp))
            estado.ModoDerivaComparacion = modoCmp;
    }

    /// <summary>Resuelve las esquinas que quedaron pendientes (como coordenadas) a Names
    /// usando el cache de joints verticales. Llamar después de que el cache se pueble —
    /// típicamente al entrar por primera vez a Irregularidades.</summary>
    /// <param name="tolerancia">Tolerancia en m para matchear joint por coordenada.</param>
    public static void ResolverEsquinasPendientes(EstadoPlugin estado, double tolerancia = 0.3)
    {
        if (estado.EsquinasPorCoords.Count == 0) return;
        if (estado.JointsVerticales.Count == 0) return;

        var nuevos = new List<string>();
        foreach (var coord in estado.EsquinasPorCoords)
        {
            var match = estado.JointsVerticales.Values
                .OrderBy(j => (j.X - coord.X) * (j.X - coord.X) + (j.Y - coord.Y) * (j.Y - coord.Y))
                .FirstOrDefault();
            if (match is not null)
            {
                double d2 = (match.X - coord.X) * (match.X - coord.X) + (match.Y - coord.Y) * (match.Y - coord.Y);
                if (d2 <= tolerancia * tolerancia) nuevos.Add(match.Name);
            }
        }
        if (nuevos.Count > 0)
        {
            estado.EsquinasTorsionales.Clear();
            estado.EsquinasTorsionales.AddRange(nuevos.Distinct(StringComparer.OrdinalIgnoreCase));
            estado.EsquinasPorCoords.Clear();
        }
    }
}
