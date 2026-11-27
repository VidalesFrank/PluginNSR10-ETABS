using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using NSR10.Core.Modelos;

namespace NSR10.Plugin;

/// <summary>Configuración persistente de un proyecto NSR-10 — se serializa a JSON junto
/// al archivo .EDB de ETABS como <c>&lt;modelo&gt;.EDB.nsr10.json</c>. Al reabrir el modelo,
/// el plugin recupera todo lo que el usuario había seleccionado (municipio, sistema, casos,
/// esquinas, etc.) sin tener que volver a ingresarlo.
///
/// Las esquinas torsionales se guardan como <b>coordenadas X,Y</b>, no como Names de joints:
/// si el modelo se edita y ETABS renumera los joints, los Names cambian pero las coordenadas
/// no. Al cargar, se resuelven a Names buscando el joint más cercano en el piso objetivo.</summary>
public sealed class ProyectoConfig
{
    /// <summary>Versión del esquema. Si se hacen cambios incompatibles en el futuro, se puede
    /// incrementar y migrar los JSON viejos.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Marca de agua del último guardado.</summary>
    public DateTime GuardadoEn { get; set; } = DateTime.Now;

    // Sitio
    public int? MunicipioCodigoDane { get; set; }
    public string? MunicipioNombre { get; set; }
    public string? Suelo { get; set; }
    public int? Grupo { get; set; }
    public string? SistemaClave { get; set; }
    public string? CategoriaDisipacion { get; set; }
    public double? R0 { get; set; }
    public bool R0OverrideManual { get; set; }
    public string? PisoBase { get; set; }
    public double? HnMetros { get; set; }

    // Casos
    public string? CasoModal { get; set; }
    public string? CasoRsX { get; set; }
    public string? CasoRsY { get; set; }
    public string? CasoIrregX { get; set; }
    public string? CasoIrregY { get; set; }

    // Derivas (pestaña 7) + P-Δ (pestaña 8)
    public string? ComboDerivaX { get; set; }
    public string? ComboDerivaY { get; set; }
    public string? ModoPDelta { get; set; }    // Entrepiso / CentroMasa / Verticales

    // Masa
    public string? FuenteMasaNombre { get; set; }
    public bool FuenteMasaEsCombo { get; set; }
    public double? MasaKg { get; set; }

    // Torsión
    public bool UsarChequeoTorsionalDetallado { get; set; }
    public List<CoordEsquina> EsquinasTorsionales { get; set; } = new();

    // Historial (3c)
    public List<SnapshotCorrida> Historial { get; set; } = new();

    // Fisuración (Fase 8b) — modificadores originales de secciones, capturados antes del primer
    // apply. Permiten revertir al estado elástico exacto sin tener que re-leer desde el .EDB.
    public List<ModificadoresOriginalDto> ModificadoresOriginales { get; set; } = new();

    // Fisuración (Fase 8c) — snapshots de comportamiento elástico vs fisurado. Records serializables
    // vía System.Text.Json; permiten re-cargar la comparación sin re-correr análisis.
    public SnapshotEscenario? SnapshotElastico { get; set; }
    public SnapshotEscenario? SnapshotFisurado { get; set; }

    // Estado del modelo para evaluar derivas (afecta el límite por defecto).
    public bool EsModeloFisurado { get; set; }

    // Modo de deriva seleccionado en la pestaña Comparación.
    public string? ModoDerivaComparacion { get; set; }
}

/// <summary>Modificadores de una PropFrame (8 valores) o PropArea (10) tal como estaban
/// ANTES del primer apply de fisuración. El writer los usa para "Revertir a originales".</summary>
public sealed class ModificadoresOriginalDto
{
    public string NombreSeccion { get; set; } = "";
    public bool EsFrame { get; set; }
    public double[] Valores { get; set; } = Array.Empty<double>();
}

/// <summary>Coordenada X,Y de una esquina torsional. Guardarla en vez del Name hace que
/// sobreviva renumeraciones de joints en ETABS.</summary>
public sealed class CoordEsquina
{
    public double X { get; set; }
    public double Y { get; set; }
}

/// <summary>Snapshot de una corrida completa de irregularidades (3c — historial lite).
/// Se agrega automáticamente cuando el valor de R resultante cambia desde la última.</summary>
public sealed class SnapshotCorrida
{
    public DateTime Timestamp { get; set; }
    public double R { get; set; }
    public double PhiP { get; set; }
    public double PhiA { get; set; }
    public double PhiR { get; set; }
    public double R0 { get; set; }
    public bool EsIrregular { get; set; }
    public string Nota { get; set; } = "";
}

/// <summary>Lee y escribe <see cref="ProyectoConfig"/> en un archivo JSON junto al .EDB del
/// modelo ETABS. Formato: <c>&lt;ruta-del-edb&gt;.nsr10.json</c> — ej: si el modelo es
/// <c>C:\obras\torre.EDB</c>, la config va a <c>C:\obras\torre.EDB.nsr10.json</c>.
///
/// Si el .EDB aún no se guardó (modelo nuevo sin ruta), devuelve rutas y métodos no-op y
/// loggea un aviso — el usuario debe guardar el modelo primero para persistir config.</summary>
public static class ProyectoConfigRepository
{
    private static readonly JsonSerializerOptions Opciones = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>Devuelve la ruta del JSON para un .EDB dado. Vacía si no hay ruta de modelo.</summary>
    public static string GetRutaJson(string? rutaEdb)
        => string.IsNullOrWhiteSpace(rutaEdb) ? string.Empty : rutaEdb + ".nsr10.json";

    /// <summary>Carga la configuración desde el JSON si existe, o <c>null</c> si no.</summary>
    /// <returns>Config cargada, o null si no hay archivo o hubo error al parsear.</returns>
    public static ProyectoConfig? Cargar(string? rutaEdb)
    {
        var ruta = GetRutaJson(rutaEdb);
        if (string.IsNullOrEmpty(ruta) || !File.Exists(ruta)) return null;
        try
        {
            var texto = File.ReadAllText(ruta);
            return JsonSerializer.Deserialize<ProyectoConfig>(texto, Opciones);
        }
        catch
        {
            // JSON corrupto o incompatible: devolvemos null para que el plugin inicie
            // con config vacía. No borramos el archivo — el usuario puede repararlo.
            return null;
        }
    }

    /// <summary>Guarda la configuración al JSON (sobreescribe). Si la ruta del .EDB está
    /// vacía (modelo no guardado), no hace nada y devuelve false.</summary>
    /// <returns>true si guardó; false si no había ruta o falló el guardado.</returns>
    public static bool Guardar(string? rutaEdb, ProyectoConfig config)
    {
        var ruta = GetRutaJson(rutaEdb);
        if (string.IsNullOrEmpty(ruta)) return false;
        try
        {
            config.GuardadoEn = DateTime.Now;
            var texto = JsonSerializer.Serialize(config, Opciones);
            File.WriteAllText(ruta, texto);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Borra el JSON del proyecto si existe (útil para el botón "Resetear config").</summary>
    public static bool Borrar(string? rutaEdb)
    {
        var ruta = GetRutaJson(rutaEdb);
        if (string.IsNullOrEmpty(ruta) || !File.Exists(ruta)) return false;
        try { File.Delete(ruta); return true; }
        catch { return false; }
    }
}
