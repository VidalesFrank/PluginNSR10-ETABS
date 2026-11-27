using ClosedXML.Excel;
using NSR10.Core.Modelos;

namespace NSR10.Reporte;

/// <summary>Genera la memoria de cálculo NSR-10 en formato Excel (.xlsx). El libro contiene
/// 13 hojas con el detalle completo del flujo normativo: sitio, sistema R, espectro, modal,
/// FHE, ajuste dinámico, derivas, P-Δ, resumen de irregularidades y tablas detalladas por
/// chequeo (torsional 1aP/1bP, piso flexible 1aA/1bA, masa 2A + redundancia).
///
/// Diseñado para ser llamado desde el Plugin cuando el usuario presiona "Generar memoria Excel".
/// El Plugin construye un <see cref="InputsMemoria"/> con todos los datos ya calculados del
/// estado vivo; este generador es puro y no toca ETABS ni WinForms (sí usa System.Drawing
/// para los gráficos embebidos).</summary>
public sealed partial class GeneradorMemoriaExcel
{
    /// <summary>Genera el archivo .xlsx en la ruta indicada.</summary>
    public void Generar(InputsMemoria inputs, string rutaDestino)
    {
        if (string.IsNullOrWhiteSpace(rutaDestino))
            throw new ArgumentException("Ruta de destino vacía.", nameof(rutaDestino));

        using var wb = new XLWorkbook();
        // Fuente por defecto del libro.
        wb.Style.Font.FontName = EstilosExcel.NombreFuente;
        wb.Style.Font.FontSize = EstilosExcel.TamañoFuenteBase;

        EscribirHojaCaratula(wb, inputs);
        EscribirHojaSitio(wb, inputs);
        EscribirHojaSistemaR(wb, inputs);
        EscribirHojaEspectro(wb, inputs);
        EscribirHojaModal(wb, inputs);
        EscribirHojaFhe(wb, inputs);
        EscribirHojaAjusteDinamico(wb, inputs);
        EscribirHojaDerivas(wb, inputs);
        EscribirHojaPDelta(wb, inputs);
        EscribirHojaIrregResumen(wb, inputs);
        EscribirHojaIrreg1aP1bP(wb, inputs);
        EscribirHojaIrreg1aA1bA(wb, inputs);
        EscribirHojaIrreg2AyRedundancia(wb, inputs);

        wb.SaveAs(rutaDestino);
    }

    // ── Helpers compartidos ─────────────────────────────────────────────────────

    private static string FmtNombreDireccion(string dir)
        => string.Equals(dir, "X", StringComparison.OrdinalIgnoreCase) ? "X"
         : string.Equals(dir, "Y", StringComparison.OrdinalIgnoreCase) ? "Y"
         : dir;

    private static string FmtCodigoIrreg(CodigoIrregularidad c) => c switch
    {
        CodigoIrregularidad.Irreg_1aP => "1aP",
        CodigoIrregularidad.Irreg_1bP => "1bP",
        CodigoIrregularidad.Irreg_2P => "2P",
        CodigoIrregularidad.Irreg_3P => "3P",
        CodigoIrregularidad.Irreg_4P => "4P",
        CodigoIrregularidad.Irreg_5P => "5P",
        CodigoIrregularidad.Irreg_1aA => "1aA",
        CodigoIrregularidad.Irreg_1bA => "1bA",
        CodigoIrregularidad.Irreg_2A => "2A",
        CodigoIrregularidad.Irreg_3A => "3A",
        CodigoIrregularidad.Irreg_4A => "4A",
        CodigoIrregularidad.Irreg_5aA => "5aA",
        CodigoIrregularidad.Irreg_5bA => "5bA",
        CodigoIrregularidad.AusenciaRedundancia => "Redund.",
        _ => c.ToString(),
    };

    private static string FmtModoDeriva(ModoDeriva m) => m switch
    {
        ModoDeriva.Entrepiso => "Entrepiso",
        ModoDeriva.CentroMasa => "Centro de masa",
        ModoDeriva.Verticales => "Verticales",
        _ => m.ToString(),
    };

    /// <summary>Lista los pisos de abajo hacia arriba por elevación (excluye los que están al
    /// o por debajo del nivel base, si está definido). Se usa para ordenar perfiles.</summary>
    private static IReadOnlyList<Piso> PisosArriba(InputsMemoria inputs)
    {
        if (inputs.Pisos.Count == 0) return inputs.Pisos;
        var ordenados = inputs.Pisos.OrderBy(p => p.Elevacion).ToList();
        if (!string.IsNullOrEmpty(inputs.PisoBase))
        {
            int idx = ordenados.FindIndex(p =>
                string.Equals(p.Nombre, inputs.PisoBase, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) ordenados = ordenados.Skip(idx + 1).ToList();
        }
        return ordenados;
    }
}
