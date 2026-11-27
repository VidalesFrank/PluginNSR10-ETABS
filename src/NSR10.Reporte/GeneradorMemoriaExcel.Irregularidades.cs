using ClosedXML.Excel;
using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Reporte;

public sealed partial class GeneradorMemoriaExcel
{
    // ── 10. IRREGULARIDADES — RESUMEN ───────────────────────────────────────────

    private static void EscribirHojaIrregResumen(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("Irregularidades");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 6, "Irregularidades estructurales — NSR-10 A.3.3");

        int f = 3;
        var ir = inputs.Irregularidades;
        if (ir is null)
        {
            ws.Cell(f, 1).Value = "Chequeo de irregularidades no ejecutado.";
            return;
        }

        EstilosExcel.PintarTitulo2(ws, f++, 1, 6, "Resumen");
        EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
            "Código", "Tipo", "Modo", "Presente", "φ", "Nota");
        int ini = f + 1;

        // Ordenar: Planta → Altura → Redundancia; dentro de cada tipo el orden del enum
        foreach (var ev in ir.Evaluaciones
            .OrderBy(e => e.Definicion.Tipo)
            .ThenBy(e => (int)e.Definicion.Codigo))
        {
            f++;
            ws.Cell(f, 1).Value = FmtCodigoIrreg(ev.Definicion.Codigo);
            ws.Cell(f, 2).Value = ev.Definicion.Tipo.ToString();
            ws.Cell(f, 3).Value = ev.Definicion.Modo.ToString();
            EstilosExcel.PintarVeredicto(ws.Cell(f, 4), !ev.Presente,
                ev.Presente ? "Sí" : "No");
            ws.Cell(f, 5).SetValue(ev.Definicion.Phi).Style.NumberFormat.Format = "0.000";
            ws.Cell(f, 6).Value = ev.Nota ?? "—";
            ws.Cell(f, 6).Style.Alignment.WrapText = true;
            if (!string.IsNullOrEmpty(ev.Nota) && ev.Nota.Length > 80)
                ws.Row(f).Height = 28;
        }
        EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 6));

        f += 2;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 6, "Coeficientes finales (A.3.3.3)");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "φp (planta)", ir.PhiP, "0.000");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "φa (altura)", ir.PhiA, "0.000");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "φr (redundancia)", ir.PhiR, "0.000");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "R₀", ir.R0, "0.00");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "R = φp·φa·φr·R₀", ir.R, "0.000");

        EstilosExcel.PintarNotaPie(ws, f + 2, 1, 6,
            "Las irregularidades 1aP/1bP, 1aA/1bA, 2A y la ausencia de redundancia tienen hojas " +
            "detalladas con los valores por piso y los criterios detonantes.");

        ws.Column(1).Width = 10;
        ws.Column(2).Width = 16;
        ws.Column(3).Width = 16;
        ws.Column(4).Width = 12;
        ws.Column(5).Width = 10;
        ws.Column(6).Width = 70;
    }

    // ── 11. IRREGULARIDAD 1aP / 1bP — TORSIÓN ───────────────────────────────────

    private static void EscribirHojaIrreg1aP1bP(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("1aP-1bP Torsión");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 8,
            "Irregularidad torsional 1aP / 1bP — NSR-10 A.3.3.1.1");

        int f = 3;
        EstilosExcel.PintarNotaPie(ws, f++, 1, 8,
            "Criterio: δmax,extremo / δprom. 1aP si > 1.20 (φp = 0.90). 1bP si > 1.40 (φp = 0.80).");

        // Tabla A: razones por piso-dirección (ETABS Story Max Over Avg Drifts)
        f += 1;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 8, "Razones δmax/δprom (ETABS Story Max Over Avg Drifts)");
        var deteccion1aP = inputs.DeteccionesAuto.TryGetValue(
            CodigoIrregularidad.Irreg_1aP, out var d1a) ? d1a : null;
        var deteccion1bP = inputs.DeteccionesAuto.TryGetValue(
            CodigoIrregularidad.Irreg_1bP, out var d1b) ? d1b : null;

        if (inputs.RazonesTorsionalesEtabs is { Count: > 0 })
        {
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
                "Piso", "Dir", "δmax / δprom", "1aP (>1.20)", "1bP (>1.40)");
            int ini = f + 1;
            foreach (var kv in inputs.RazonesTorsionalesEtabs.OrderBy(k => k.Key.Piso).ThenBy(k => k.Key.Dir))
            {
                f++;
                ws.Cell(f, 1).Value = kv.Key.Piso;
                ws.Cell(f, 2).Value = FmtNombreDireccion(kv.Key.Dir);
                ws.Cell(f, 3).SetValue(kv.Value).Style.NumberFormat.Format = "0.000";
                bool hit1a = kv.Value > 1.20;
                bool hit1b = kv.Value > 1.40;
                EstilosExcel.PintarVeredicto(ws.Cell(f, 4), !hit1a, hit1a ? "1aP" : "—");
                EstilosExcel.PintarVeredicto(ws.Cell(f, 5), !hit1b, hit1b ? "1bP" : "—");
            }
            EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 5));
        }
        else
        {
            ws.Cell(f++, 1).Value = "Sin razones agregadas de ETABS disponibles.";
        }

        // Tabla B: Pares de extremos (chequeo detallado A.3.3.1.1 por 4 esquinas)
        if (inputs.TorsionalPorPares is { Count: > 0 })
        {
            f += 2;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 8,
                "Chequeo detallado por pares de extremos (4 esquinas, A.3.3.1.1 estricto)");
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
                "Piso", "Dir", "Lado A", "δprom A", "Lado B", "δprom B", "δmax/δprom", "Veredicto");
            int ini = f + 1;
            foreach (var r in inputs.TorsionalPorPares
                .OrderBy(x => x.Piso).ThenBy(x => x.Direccion))
            {
                f++;
                ws.Cell(f, 1).Value = r.Piso;
                ws.Cell(f, 2).Value = FmtNombreDireccion(r.Direccion);
                ws.Cell(f, 3).Value = r.LadoA.Etiqueta;
                ws.Cell(f, 4).SetValue(r.LadoA.DeltaProm).Style.NumberFormat.Format = "0.00E+00";
                ws.Cell(f, 5).Value = r.LadoB.Etiqueta;
                ws.Cell(f, 6).SetValue(r.LadoB.DeltaProm).Style.NumberFormat.Format = "0.00E+00";
                ws.Cell(f, 7).SetValue(r.Razon).Style.NumberFormat.Format = "0.000";
                string texto = r.Razon > 1.40 ? "1bP"
                             : r.Razon > 1.20 ? "1aP"
                             : "—";
                EstilosExcel.PintarVeredicto(ws.Cell(f, 8), r.Razon <= 1.20, texto);
            }
            EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 8));
        }

        // Detalle individual de las detecciones automáticas (1aP / 1bP)
        if (deteccion1aP?.Detalles is { Count: > 0 } || deteccion1bP?.Detalles is { Count: > 0 })
        {
            f += 2;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 8, "Ocurrencias detectadas automáticamente");
            foreach (var par in new[] { ("1aP", deteccion1aP), ("1bP", deteccion1bP) })
            {
                if (par.Item2 is null) continue;
                var det = par.Item2.Detalles;
                if (det.Count == 0) continue;
                EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
                    $"{par.Item1} — Piso", "Dir", "Valor", "Criterio detonante");
                int ini2 = f + 1;
                foreach (var d in det)
                {
                    f++;
                    ws.Cell(f, 1).Value = d.Piso;
                    ws.Cell(f, 2).Value = FmtNombreDireccion(d.Direccion);
                    ws.Cell(f, 3).SetValue(d.Valor).Style.NumberFormat.Format = "0.000";
                    ws.Cell(f, 4).Value = d.Criterio;
                }
                EstilosExcel.DibujarBordesTabla(ws.Range(ini2, 1, f, 4));
                f += 1;
            }
        }

        ws.Column(1).Width = 14;
        ws.Column(2).Width = 7;
        for (int c = 3; c <= 8; c++) ws.Column(c).Width = 16;
    }

    // ── 12. IRREGULARIDAD 1aA / 1bA — PISO FLEXIBLE ─────────────────────────────

    private static void EscribirHojaIrreg1aA1bA(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("1aA-1bA Piso flex");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 7,
            "Piso flexible — Irregularidad 1aA / 1bA (NSR-10 A.3.3.2)");

        int f = 3;
        EstilosExcel.PintarNotaPie(ws, f++, 1, 7,
            "1aA: K_i < 0.70·K_i+1  OR  K_i < 0.80·promedio(3 pisos superiores). " +
            "1bA (extremo): K_i < 0.60·K_i+1  OR  K_i < 0.70·promedio(3 superiores).");

        var det1a = inputs.DeteccionesAuto.TryGetValue(CodigoIrregularidad.Irreg_1aA, out var d1aA)
            ? d1aA : null;
        var det1b = inputs.DeteccionesAuto.TryGetValue(CodigoIrregularidad.Irreg_1bA, out var d1bA)
            ? d1bA : null;

        if (det1a is null && det1b is null)
        {
            ws.Cell(++f, 1).Value = "Sin detecciones automáticas disponibles. Verifica que la " +
                "tabla Story Stiffness haya sido leída.";
        }
        else
        {
            f += 1;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 7, "Pisos que activaron el criterio");
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
                "Código", "Piso", "Dir", "Valor", "Criterio detonante");
            int ini = f + 1;
            foreach (var par in new[] { ("1aA", det1a), ("1bA", det1b) })
            {
                if (par.Item2 is null) continue;
                foreach (var d in par.Item2.Detalles)
                {
                    f++;
                    ws.Cell(f, 1).Value = par.Item1;
                    ws.Cell(f, 2).Value = d.Piso;
                    ws.Cell(f, 3).Value = FmtNombreDireccion(d.Direccion);
                    ws.Cell(f, 4).SetValue(d.Valor).Style.NumberFormat.Format = "0.000";
                    ws.Cell(f, 5).Value = d.Criterio;
                    if (par.Item1 == "1bA")
                        ws.Range(f, 1, f, 5).Style.Fill.BackgroundColor = EstilosExcel.RojoFalla;
                }
            }
            if (f >= ini) EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 5));
        }

        EstilosExcel.PintarNotaPie(ws, f + 2, 1, 7,
            "Referencia: NSR-10 A.3.3.2 Tabla A.3-6 — irregularidades de rigidez en altura.");

        ws.Column(1).Width = 10;
        ws.Column(2).Width = 14;
        ws.Column(3).Width = 7;
        ws.Column(4).Width = 12;
        ws.Column(5).Width = 60;
    }

    // ── 13. IRREGULARIDAD 2A + REDUNDANCIA ──────────────────────────────────────

    private static void EscribirHojaIrreg2AyRedundancia(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("2A y Redundancia");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 6,
            "Irregularidad de masa 2A y Redundancia (A.3.3.8)");

        int f = 3;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 6, "2A — Distribución de masa (A.3.3.2 Tabla A.3-6)");
        EstilosExcel.PintarNotaPie(ws, f++, 1, 6,
            "Se marca 2A si m_i > 1.5·m_adyacente (arriba o abajo). Excepción: cubierta liviana.");

        var det2A = inputs.DeteccionesAuto.TryGetValue(CodigoIrregularidad.Irreg_2A, out var d2A)
            ? d2A : null;
        if (det2A is not null && det2A.Detalles.Count > 0)
        {
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1, "Piso", "m_i / m_adyacente", "Criterio");
            int ini = f + 1;
            foreach (var d in det2A.Detalles)
            {
                f++;
                ws.Cell(f, 1).Value = d.Piso;
                ws.Cell(f, 2).SetValue(d.Valor).Style.NumberFormat.Format = "0.000";
                ws.Cell(f, 3).Value = d.Criterio;
            }
            EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 3));
        }
        else
        {
            ws.Cell(f++, 1).Value = "Sin pisos con irregularidad de masa detectada.";
        }

        // Redundancia (A.3.3.8)
        f += 2;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 6, "Ausencia de redundancia (A.3.3.8)");
        EstilosExcel.PintarNotaPie(ws, f++, 1, 6,
            "Se marca si algún elemento vertical (columna o pier) toma más del 35 % del cortante " +
            "basal en alguna dirección. φr = 0.75 cuando hay irregularidad; φr = 1.00 cuando no.");

        var detR = inputs.DeteccionesAuto.TryGetValue(
            CodigoIrregularidad.AusenciaRedundancia, out var dR) ? dR : null;
        if (detR is not null && detR.Detalles.Count > 0)
        {
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
                "Elemento", "Dir", "Fracción del V basal", "Criterio");
            int ini = f + 1;
            foreach (var d in detR.Detalles)
            {
                f++;
                ws.Cell(f, 1).Value = d.Piso;  // en DetalleDeteccion, Piso reutilizado como id elemento
                ws.Cell(f, 2).Value = FmtNombreDireccion(d.Direccion);
                ws.Cell(f, 3).SetValue(d.Valor).Style.NumberFormat.Format = "0.00%";
                ws.Cell(f, 4).Value = d.Criterio;
                ws.Range(f, 1, f, 4).Style.Fill.BackgroundColor = EstilosExcel.RojoFalla;
            }
            EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 4));
        }
        else
        {
            ws.Cell(f++, 1).Value = "Ningún elemento vertical supera el 35 % del cortante basal. " +
                "φr = 1.00.";
        }

        // Historial — al final de esta hoja o en una propia? Se pide "Historial" en el plan original
        // pero tenerlo acá evita 14 hojas. Si el usuario pide separar, se mueve.
        if (inputs.Historial is { Count: > 0 })
        {
            f += 2;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 6, "Historial de corridas");
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
                "Fecha", "R", "φp", "φa", "φr", "Nota");
            int ini = f + 1;
            foreach (var h in inputs.Historial.OrderByDescending(x => x.Timestamp))
            {
                f++;
                ws.Cell(f, 1).Value = h.Timestamp.ToString("yyyy-MM-dd HH:mm");
                ws.Cell(f, 2).SetValue(h.R).Style.NumberFormat.Format = "0.000";
                ws.Cell(f, 3).SetValue(h.PhiP).Style.NumberFormat.Format = "0.000";
                ws.Cell(f, 4).SetValue(h.PhiA).Style.NumberFormat.Format = "0.000";
                ws.Cell(f, 5).SetValue(h.PhiR).Style.NumberFormat.Format = "0.000";
                ws.Cell(f, 6).Value = h.Nota;
            }
            EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 6));
        }

        ws.Column(1).Width = 18;
        ws.Column(2).Width = 12;
        ws.Column(3).Width = 20;
        ws.Column(4).Width = 60;
        ws.Column(5).Width = 10;
        ws.Column(6).Width = 50;
    }
}
