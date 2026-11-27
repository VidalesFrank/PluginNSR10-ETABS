using System.Drawing;
using ClosedXML.Excel;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.Reporte.Graficos;

namespace NSR10.Reporte;

public sealed partial class GeneradorMemoriaExcel
{
    // ── 8. DERIVAS ──────────────────────────────────────────────────────────────

    private static void EscribirHojaDerivas(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("Derivas");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 8, "Chequeo de derivas de entrepiso — NSR-10 A.6.4");

        int f = 3;
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Combo deriva X", inputs.ComboDerivaX ?? "—");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Combo deriva Y", inputs.ComboDerivaY ?? "—");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Límite A.6.4",
            inputs.LimiteDeriva, "0.00%");
        EstilosExcel.PintarNotaPie(ws, f++, 1, 8,
            "A.6.4.1 — concreto regular: Δ/h ≤ 1.0 %. A.6.4.2.1 — irregularidades extremas: ≤ 0.5 %.");

        var modos = new[]
        {
            (Nombre: "Entrepiso",      Modo: ModoDeriva.Entrepiso,  Datos: inputs.DerivasEntrepiso),
            (Nombre: "Centro de masa", Modo: ModoDeriva.CentroMasa, Datos: inputs.DerivasCentroMasa),
            (Nombre: "Verticales",     Modo: ModoDeriva.Verticales, Datos: inputs.DerivasVerticales),
        };

        // Tabla por modo
        foreach (var mod in modos)
        {
            f += 1;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 8, $"Modo: {mod.Nombre}");
            if (mod.Datos is null || mod.Datos.Count == 0)
            {
                ws.Cell(f++, 1).Value = "Sin datos para este modo.";
                continue;
            }
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
                "Piso", "Dir", "Δ/h", "Δ (m)", "h (m)", "Límite", "Veredicto");
            int ini = f + 1;
            // Orden: por piso asc elevación, por dirección X antes Y (uso el orden del DataGridView)
            foreach (var d in mod.Datos)
            {
                f++;
                ws.Cell(f, 1).Value = d.Piso;
                ws.Cell(f, 2).Value = FmtNombreDireccion(d.Direccion);
                ws.Cell(f, 3).SetValue(d.Razon).Style.NumberFormat.Format = "0.00%";
                if (d.Delta.HasValue)
                    ws.Cell(f, 4).SetValue(d.Delta.Value).Style.NumberFormat.Format = "0.0000";
                else ws.Cell(f, 4).Value = "—";
                if (d.Altura.HasValue)
                    ws.Cell(f, 5).SetValue(d.Altura.Value).Style.NumberFormat.Format = "0.00";
                else ws.Cell(f, 5).Value = "—";
                ws.Cell(f, 6).SetValue(d.Limite).Style.NumberFormat.Format = "0.00%";
                EstilosExcel.PintarVeredicto(ws.Cell(f, 7), d.Cumple);
            }
            EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 7));
        }

        // Gráfico perfil combinado al final
        var pisosArriba = PisosArriba(inputs).Select(p => p.Nombre).ToList();
        if (pisosArriba.Count > 0 && modos.Any(m => m.Datos is { Count: > 0 }))
        {
            var pngX = GenerarPngPerfilDerivas(pisosArriba, modos, "X", inputs.LimiteDeriva);
            var pngY = GenerarPngPerfilDerivas(pisosArriba, modos, "Y", inputs.LimiteDeriva);

            int filaImg = f + 2;
            using (var ms = new MemoryStream(pngX))
                ws.AddPicture(ms, "DerivasX")
                    .MoveTo(ws.Cell(filaImg, 1))
                    .WithSize(560, 400);
            using (var ms = new MemoryStream(pngY))
                ws.AddPicture(ms, "DerivasY")
                    .MoveTo(ws.Cell(filaImg, 5))
                    .WithSize(560, 400);
        }

        ws.Column(1).Width = 14;
        ws.Column(2).Width = 7;
        for (int c = 3; c <= 7; c++) ws.Column(c).Width = 14;
    }

    private static byte[] GenerarPngPerfilDerivas(
        IReadOnlyList<string> pisos,
        (string Nombre, ModoDeriva Modo, IReadOnlyList<DerivaEvaluacion>? Datos)[] modos,
        string direccion,
        double limite)
    {
        var series = new List<SeriePerfil>();
        var colores = new[] { RenderPng.ColorSerieX, RenderPng.ColorSerieY, RenderPng.ColorSerieAux };
        for (int i = 0; i < modos.Length; i++)
        {
            if (modos[i].Datos is null) continue;
            // Un mismo (piso, dir) puede aparecer múltiples veces en la envolvente de ETABS
            // (Max/Min, varios casos). Agregamos por máximo para el gráfico.
            var porPiso = modos[i].Datos!
                .Where(d => string.Equals(d.Direccion, direccion, StringComparison.OrdinalIgnoreCase))
                .GroupBy(d => d.Piso, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Max(d => d.Razon), StringComparer.OrdinalIgnoreCase);
            var valores = pisos.Select(p => porPiso.TryGetValue(p, out var v) ? v : 0.0).ToList();
            series.Add(new SeriePerfil(modos[i].Nombre, colores[i % colores.Length], valores));
        }

        using var bmp = RenderPng.NuevoLienzo(1120, 800);
        using var g = Graphics.FromImage(bmp);
        RenderPng.DibujarPerfilPisos(g, new Rectangle(0, 0, 1120, 800),
            pisos, series,
            tituloEjeX: "Δ/h (adimensional)",
            titulo: $"Deriva por piso — dirección {direccion}",
            umbralX: limite,
            etiquetaUmbral: $"Límite {limite:P1}");
        return RenderPng.ABytesPng(bmp);
    }

    // ── 9. P-Δ ──────────────────────────────────────────────────────────────────

    private static void EscribirHojaPDelta(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("P-Delta");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 10, "Efectos P-Δ — NSR-10 A.6.5");

        int f = 3;
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Modo de deriva usado",
            FmtModoDeriva(inputs.ModoPDelta));
        EstilosExcel.PintarNotaPie(ws, f++, 1, 10,
            "Q ≤ 0.10: efectos despreciables. 0.10 < Q ≤ 0.30: amplificar por 1/(1−Q). Q > 0.30: rediseñar.");

        if (inputs.PDelta is null || inputs.PDelta.Count == 0)
        {
            ws.Cell(f, 1).Value = "P-Δ no evaluado.";
            return;
        }

        f += 1;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 10, "Resultados por piso");
        EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
            "Piso", "Dir", "P (kN)", "Δ (m)", "V (kN)", "h (m)",
            "Q", "Veredicto", "Factor 1/(1−Q)");
        int ini = f + 1;
        foreach (var d in inputs.PDelta)
        {
            f++;
            ws.Cell(f, 1).Value = d.Piso;
            ws.Cell(f, 2).Value = FmtNombreDireccion(d.Direccion);
            ws.Cell(f, 3).SetValue(d.P).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(f, 4).SetValue(d.Delta).Style.NumberFormat.Format = "0.0000";
            ws.Cell(f, 5).SetValue(d.V).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(f, 6).SetValue(d.Altura).Style.NumberFormat.Format = "0.00";
            ws.Cell(f, 7).SetValue(d.Q).Style.NumberFormat.Format = "0.0000";

            var veredictoCelda = ws.Cell(f, 8);
            veredictoCelda.Style.Font.Bold = true;
            veredictoCelda.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            veredictoCelda.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            switch (d.Veredicto)
            {
                case VeredictoPDelta.Ok:
                    veredictoCelda.Value = "OK";
                    veredictoCelda.Style.Fill.BackgroundColor = EstilosExcel.VerdeOk;
                    break;
                case VeredictoPDelta.Amplificar:
                    veredictoCelda.Value = "Amplificar";
                    veredictoCelda.Style.Fill.BackgroundColor = EstilosExcel.AmarilloAlerta;
                    break;
                case VeredictoPDelta.Rediseñar:
                    veredictoCelda.Value = "Rediseñar";
                    veredictoCelda.Style.Fill.BackgroundColor = EstilosExcel.RojoFalla;
                    break;
            }

            if (double.IsPositiveInfinity(d.FactorAmplificacion))
                ws.Cell(f, 9).Value = "—";
            else
                ws.Cell(f, 9).SetValue(d.FactorAmplificacion).Style.NumberFormat.Format = "0.0000";
        }
        EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 9));

        // Gráfico perfil Q por piso
        var pisosArriba = PisosArriba(inputs).Select(p => p.Nombre).ToList();
        if (pisosArriba.Count > 0)
        {
            int filaImg = f + 2;
            var pngQ = GenerarPngPerfilQ(pisosArriba, inputs.PDelta);
            using var ms = new MemoryStream(pngQ);
            ws.AddPicture(ms, "QPorPiso")
                .MoveTo(ws.Cell(filaImg, 1))
                .WithSize(900, 420);
        }

        EstilosExcel.PintarNotaPie(ws, f + 2, 1, 10,
            "Referencia: NSR-10 A.6.5 (coeficiente de estabilidad Q).");

        ws.Column(1).Width = 14;
        ws.Column(2).Width = 7;
        for (int c = 3; c <= 9; c++) ws.Column(c).Width = 16;
    }

    private static byte[] GenerarPngPerfilQ(
        IReadOnlyList<string> pisos, IReadOnlyList<EvaluacionPDelta> datos)
    {
        // Si hay varias filas por (piso, dir) tomamos el Q máximo (más conservador).
        var porPisoX = datos
            .Where(d => string.Equals(d.Direccion, "X", StringComparison.OrdinalIgnoreCase))
            .GroupBy(d => d.Piso, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Max(d => d.Q), StringComparer.OrdinalIgnoreCase);
        var porPisoY = datos
            .Where(d => string.Equals(d.Direccion, "Y", StringComparison.OrdinalIgnoreCase))
            .GroupBy(d => d.Piso, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Max(d => d.Q), StringComparer.OrdinalIgnoreCase);

        var series = new List<SeriePerfil>
        {
            new("Q X", RenderPng.ColorSerieX,
                pisos.Select(p => porPisoX.TryGetValue(p, out var v) ? v : 0.0).ToList()),
            new("Q Y", RenderPng.ColorSerieY,
                pisos.Select(p => porPisoY.TryGetValue(p, out var v) ? v : 0.0).ToList()),
        };

        using var bmp = RenderPng.NuevoLienzo(1800, 840);
        using var g = Graphics.FromImage(bmp);
        RenderPng.DibujarPerfilPisos(g, new Rectangle(0, 0, 1800, 840),
            pisos, series,
            tituloEjeX: "Q — coeficiente de estabilidad",
            titulo: "Coeficiente P-Δ por piso",
            umbralX: ChequeoPDelta.UmbralOk,
            etiquetaUmbral: "Q = 0.10 (OK)");
        return RenderPng.ABytesPng(bmp);
    }
}
