using System.Drawing;
using ClosedXML.Excel;
using NSR10.Core.Modelos;
using NSR10.Reporte.Graficos;

namespace NSR10.Reporte;

public sealed partial class GeneradorMemoriaExcel
{
    // ── 4. ESPECTRO ─────────────────────────────────────────────────────────────

    private static void EscribirHojaEspectro(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("Espectro");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 6, "Espectro elástico de diseño — NSR-10 A.2.6");

        int f = 3;
        if (inputs.Espectro is null)
        {
            ws.Cell(f, 1).Value = "Espectro no calculado.";
            return;
        }

        var e = inputs.Espectro;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 6, "Parámetros");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Aa", e.Aa, "0.000");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Av", e.Av, "0.000");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Fa", e.Fa, "0.000");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Fv", e.Fv, "0.000");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "I", e.I, "0.00");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Tc (s)", e.Tc, "0.000");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "TL (s)", e.TL, "0.00");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Meseta Sa", e.MesetaSa, "0.000");

        f += 1;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 6, "Puntos del espectro Sa(T)");
        var puntos = inputs.PuntosEspectro;
        if (puntos is not null && puntos.Count > 0)
        {
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1, "T (s)", "Sa (g)");
            int ini = f + 1;
            foreach (var p in puntos)
            {
                f++;
                ws.Cell(f, 1).SetValue(p.T).Style.NumberFormat.Format = "0.000";
                ws.Cell(f, 2).SetValue(p.SaG).Style.NumberFormat.Format = "0.0000";
            }
            EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 2));

            // Gráfico embebido a la derecha — proporción 1600×820 escalada a 720×369 px en Excel
            var pngEspectro = GenerarPngEspectro(e, puntos);
            using var ms = new MemoryStream(pngEspectro);
            ws.AddPicture(ms, "Espectro")
                .MoveTo(ws.Cell(ini - 1, 4))
                .WithSize(720, 369);
        }

        EstilosExcel.PintarNotaPie(ws, f + 2, 1, 6,
            "Referencias: NSR-10 A.2.6-1 (espectro), A.2.6-2 (Sa), A.2.4-3 (Fa), A.2.4-4 (Fv).");

        ws.Column(1).Width = 14;
        ws.Column(2).Width = 14;
        ws.Column(3).Width = 4;
    }

    private static byte[] GenerarPngEspectro(ResultadoEspectro e, IReadOnlyList<PuntoEspectro> puntos)
    {
        using var bmp = RenderPng.NuevoLienzo(1600, 820);
        using var g = Graphics.FromImage(bmp);

        // Espectro de aceleraciones Sa(T) en g
        var puntosSa = puntos.Select(p => new PuntoXY(p.T, p.SaG)).ToList();

        // Espectro de desplazamientos Sd(T) = Sa(T) · g · T² / (4π²), en metros
        const double gAcel = 9.80665;
        const double cuatroPi2 = 4.0 * Math.PI * Math.PI;
        var puntosSd = puntos.Select(p => new PuntoXY(
            p.T, p.SaG * gAcel * p.T * p.T / cuatroPi2)).ToList();

        var serieSa = new SerieXY(
            Etiqueta: "Espectro elástico de aceleraciones Sa(T)",
            Color: RenderPng.ColorSerieX,
            Puntos: puntosSa,
            Suave: true,
            Dashed: false,
            ConMarcadores: false,
            Grosor: 2.6f);

        var serieSd = new SerieXY(
            Etiqueta: "Espectro elástico de desplazamientos Sd(T)",
            Color: RenderPng.ColorSerieSd,
            Puntos: puntosSd,
            Suave: true,
            Dashed: true,
            ConMarcadores: false,
            Grosor: 2.2f,
            UsaEjeSecundario: true);

        // Unidades principales: X cada 1.0 s (periodos típicos 0-6 s), Y cada 0.1 g (Sa típico
        // 0-0.6 g). Minor ticks a mitad de cada paso principal.
        RenderPng.DibujarXY(g, new Rectangle(0, 0, 1600, 820),
            new[] { serieSa, serieSd },
            tituloEjeX: "Período T (s)",
            tituloEjeY: "Sa (g)",
            titulo: "Espectros elásticos de aceleraciones y desplazamientos — NSR-10 A.2.6",
            xMinFijo: 0,
            xMaxFijo: Math.Max(6.0, e.TL * 1.2),
            yMinFijo: 0,
            unidadPrincipalX: 1.0,
            unidadPrincipalY: 0.1,
            tituloEjeYSecundario: "Sd (m)",
            yMinSecundario: 0,
            unidadPrincipalYSecundario: 0.05);

        return RenderPng.ABytesPng(bmp);
    }

    // ── 5. MODAL ────────────────────────────────────────────────────────────────

    private static void EscribirHojaModal(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("Modal");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 4, "Análisis modal — NSR-10 A.5.4.2");

        int f = 3;
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Caso modal", inputs.CasoModal ?? "—");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "T modal en X (s)", inputs.TModalX, "0.000");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "T modal en Y (s)", inputs.TModalY, "0.000");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Masa sísmica total (kg)", inputs.MasaKg, "#,##0");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Fuente de masa",
            inputs.FuenteMasaNombre is null
                ? "Mass Summary (automático)"
                : $"{inputs.FuenteMasaNombre} ({(inputs.FuenteMasaEsCombo ? "combo" : "caso")})");

        if (inputs.Periodo is not null)
        {
            var p = inputs.Periodo;
            f += 1;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "Períodos de diseño");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Ta (A.4.2-3)", p.Ta, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Cu (A.4.2-2)", p.Cu, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Cu·Ta (s)", p.CuTa, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "T diseño X (s)", p.TDefX, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "T diseño Y (s)", p.TDefY, "0.000");

            // Veredicto T vs Cu·Ta
            f += 1;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "Chequeo T modal vs Cu·Ta");
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1, "Dir", "T modal (s)", "Cu·Ta (s)", "Veredicto");
            int ini = f + 1;
            foreach (var (dir, tm) in new[] { ("X", p.TModalX), ("Y", p.TModalY) })
            {
                f++;
                ws.Cell(f, 1).Value = dir;
                ws.Cell(f, 2).SetValue(tm).Style.NumberFormat.Format = "0.000";
                ws.Cell(f, 3).SetValue(p.CuTa).Style.NumberFormat.Format = "0.000";
                bool ok = tm <= p.CuTa;
                EstilosExcel.PintarVeredicto(ws.Cell(f, 4), ok,
                    ok ? "T ≤ Cu·Ta" : "T > Cu·Ta (usar Cu·Ta)");
            }
            EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 4));
        }

        EstilosExcel.PintarNotaPie(ws, f + 2, 1, 4,
            "Referencia: NSR-10 A.4.2 (período), A.5.4.2 (modal); si T modal > Cu·Ta se usa Cu·Ta.");

        ws.Column(1).Width = 32;
        ws.Column(2).Width = 22;
        ws.Column(3).Width = 20;
        ws.Column(4).Width = 26;
    }

    // ── 6. FHE ──────────────────────────────────────────────────────────────────

    private static void EscribirHojaFhe(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("FHE");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 5, "Fuerza horizontal equivalente — NSR-10 A.4.3");

        int f = 3;
        if (inputs.Fhe is null)
        {
            ws.Cell(f, 1).Value = "FHE no calculado.";
            return;
        }

        EstilosExcel.PintarClaveValor(ws, f++, 1, "Opción T para C y k", inputs.Fhe.OpcionT.ToString());

        f += 1;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 5, "Cortante basal estático Vs");
        EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
            "Dir", "T (s)", "Sa (g)", "Masa (kg)", "Vs (kN)");
        int ini = f + 1;
        foreach (var (dir, d) in new[] { ("X", inputs.Fhe.X), ("Y", inputs.Fhe.Y) })
        {
            f++;
            ws.Cell(f, 1).Value = dir;
            ws.Cell(f, 2).SetValue(d.T).Style.NumberFormat.Format = "0.000";
            ws.Cell(f, 3).SetValue(d.SaG).Style.NumberFormat.Format = "0.0000";
            ws.Cell(f, 4).SetValue(d.MasaKg).Style.NumberFormat.Format = "#,##0";
            ws.Cell(f, 5).SetValue(d.VsKn).Style.NumberFormat.Format = "#,##0.00";
        }
        EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 5));

        f += 2;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 5, "Exponente k de distribución en altura (A.4.3-2)");
        EstilosExcel.PintarEncabezadoTabla(ws, f, 1, "Dir", "k");
        ini = f + 1;
        f++;
        ws.Cell(f, 1).Value = "X"; ws.Cell(f, 2).SetValue(inputs.Fhe.X.K).Style.NumberFormat.Format = "0.000";
        f++;
        ws.Cell(f, 1).Value = "Y"; ws.Cell(f, 2).SetValue(inputs.Fhe.Y.K).Style.NumberFormat.Format = "0.000";
        EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 2));

        EstilosExcel.PintarNotaPie(ws, f + 2, 1, 5,
            "Referencias: NSR-10 A.4.3-1 (C), A.4.3-2 (k), A.4.3-3 (Vs), A.4.3-4 (Fx).");

        ws.Column(1).Width = 10;
        ws.Column(2).Width = 14;
        ws.Column(3).Width = 14;
        ws.Column(4).Width = 18;
        ws.Column(5).Width = 16;
    }

    // ── 7. AJUSTE DINÁMICO ──────────────────────────────────────────────────────

    private static void EscribirHojaAjusteDinamico(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("Ajuste dinámico");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 7, "Ajuste del cortante dinámico — NSR-10 A.5.4.5");

        int f = 3;
        if (inputs.Ajuste is null)
        {
            ws.Cell(f, 1).Value = "Ajuste dinámico no evaluado.";
            return;
        }

        var a = inputs.Ajuste;
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Clasificación de regularidad",
            a.EsIrregular ? "Irregular" : "Regular");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Porcentaje objetivo", a.Tolerancia, "0.00%");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Caso RS en X", inputs.CasoRsX ?? "—");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Caso RS en Y", inputs.CasoRsY ?? "—");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Ajuste aplicado al modelo", inputs.AjusteAplicado);
        if (!string.IsNullOrEmpty(inputs.RutaRespaldoEdb))
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Respaldo .EDB", inputs.RutaRespaldoEdb);

        f += 1;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 7, "Comparación por dirección");
        EstilosExcel.PintarEncabezadoTabla(ws, f, 1,
            "Dir", "Vs (kN)", "V dinámico (kN)", "V objetivo (kN)",
            "Factor requerido", "Requiere ajuste", "Factor de reducción posible");
        int ini = f + 1;
        foreach (var (dir, d) in new[] { ("X", a.X), ("Y", a.Y) })
        {
            f++;
            ws.Cell(f, 1).Value = dir;
            ws.Cell(f, 2).SetValue(d.VsKn).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(f, 3).SetValue(d.VdinKn).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(f, 4).SetValue(d.VObjetivoKn).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(f, 5).SetValue(d.Factor).Style.NumberFormat.Format = "0.0000";
            EstilosExcel.PintarVeredicto(ws.Cell(f, 6), !d.RequiereIncremento,
                d.RequiereIncremento ? "Sí (escalar)" : "No");
            ws.Cell(f, 7).SetValue(d.FactorReduccion).Style.NumberFormat.Format = "0.0000";
        }
        EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 7));

        EstilosExcel.PintarNotaPie(ws, f + 2, 1, 7,
            "Referencia: NSR-10 A.5.4.5. Porcentaje objetivo = 0.80·Vs (regular) o 0.90·Vs (irregular). " +
            "Si V dinámico < V objetivo se escalan los SF del caso RS por el factor requerido.");

        ws.Column(1).Width = 6;
        for (int c = 2; c <= 7; c++) ws.Column(c).Width = 20;
    }
}
