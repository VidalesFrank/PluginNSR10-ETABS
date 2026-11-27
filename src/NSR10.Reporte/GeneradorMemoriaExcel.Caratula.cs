using System.Globalization;
using ClosedXML.Excel;
using NSR10.Core.Modelos;

namespace NSR10.Reporte;

public sealed partial class GeneradorMemoriaExcel
{
    // ── 1. CARÁTULA ─────────────────────────────────────────────────────────────

    private static void EscribirHojaCaratula(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("Carátula");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);

        EstilosExcel.PintarTitulo1(ws, 1, 1, 4, "Memoria de cálculo sísmico — NSR-10");
        EstilosExcel.PintarTitulo2(ws, 2, 1, 4, "Ajuste dinámico + irregularidades");

        int f = 4;
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Modelo", inputs.NombreModelo);
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Ruta del modelo", inputs.RutaModelo ?? "—");
        EstilosExcel.PintarClaveValor(ws, f++, 1, "Fecha de generación",
            inputs.FechaGeneracion.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        if (inputs.Sitio?.Municipio is Municipio m)
        {
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Municipio",
                $"{m.Nombre} (DANE {m.CodigoDane}) — zona {m.Zona}");
        }
        if (inputs.SistemaResistente is not null)
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Sistema sismo-resistente",
                $"{inputs.SistemaResistente.Nombre} ({inputs.Categoria})");
        if (inputs.Sitio is not null)
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Altura hn (m)", inputs.Sitio.HnMetros, "0.00");

        f += 1;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "Resumen de resultados");

        // Resumen compacto en dos columnas
        var ir = inputs.Irregularidades;
        if (ir is not null)
        {
            EstilosExcel.PintarClaveValor(ws, f++, 1, "φp", ir.PhiP, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "φa", ir.PhiA, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "φr", ir.PhiR, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "R₀", ir.R0, "0.00");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "R = φp·φa·φr·R₀", ir.R, "0.000");
            var veredictoCelda = ws.Cell(f, 1);
            veredictoCelda.Value = "Clasificación";
            veredictoCelda.Style.Font.Bold = true;
            EstilosExcel.PintarVeredicto(ws.Cell(f, 2), !ir.EsIrregular,
                ir.EsIrregular ? "Irregular" : "Regular");
            f++;
        }

        if (inputs.Ajuste is not null)
        {
            f += 1;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "Ajuste dinámico (A.5.4.5)");
            var a = inputs.Ajuste;
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Tolerancia (Vs objetivo)",
                a.Tolerancia, "0.00%");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Factor X requerido", a.X.Factor, "0.0000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Factor Y requerido", a.Y.Factor, "0.0000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Ajuste aplicado al modelo",
                inputs.AjusteAplicado);
            if (!string.IsNullOrEmpty(inputs.RutaRespaldoEdb))
                EstilosExcel.PintarClaveValor(ws, f++, 1, "Respaldo .EDB", inputs.RutaRespaldoEdb);
        }

        // Memo del proyecto (opcional)
        if (!string.IsNullOrWhiteSpace(inputs.MemoProyecto))
        {
            f += 1;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "Notas del proyecto");
            var celda = ws.Cell(f, 1);
            celda.Value = inputs.MemoProyecto;
            celda.Style.Alignment.WrapText = true;
            celda.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
            ws.Range(f, 1, f, 4).Merge();
            ws.Row(f).Height = Math.Min(200, 20 + 14 * inputs.MemoProyecto.Count(c => c == '\n'));
        }

        ws.Column(1).Width = 30;
        ws.Column(2).Width = 45;
        ws.Column(3).Width = 20;
        ws.Column(4).Width = 20;
    }

    // ── 2. SITIO ────────────────────────────────────────────────────────────────

    private static void EscribirHojaSitio(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("Sitio");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 4, "Sitio y amenaza sísmica — NSR-10 A.2");

        int f = 3;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "Ubicación y clasificación");

        if (inputs.Sitio?.Municipio is Municipio m)
        {
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Municipio", m.Nombre);
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Código DANE", m.CodigoDane);
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Zona de amenaza sísmica", m.Zona.ToString());
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Aa (A.2.3)", m.Aa, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Av (A.2.3)", m.Av, "0.000");
        }

        if (inputs.Sitio is not null)
        {
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Tipo de suelo (A.2.4)",
                inputs.Sitio.Suelo.ToString());
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Grupo de uso (A.2.5)",
                inputs.Sitio.GrupoUso.ToString());
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Coeficiente I",
                inputs.Sitio.I, "0.00");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Altura hn (m)",
                inputs.Sitio.HnMetros, "0.00");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Piso base", inputs.PisoBase ?? "—");
        }

        if (inputs.Espectro is not null)
        {
            f += 1;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "Coeficientes del sitio (A.2.4-3/4)");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Fa", inputs.Espectro.Fa, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Fv", inputs.Espectro.Fv, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Tc (s)", inputs.Espectro.Tc, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "TL (s)", inputs.Espectro.TL, "0.00");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Meseta Sa = 2.5·Aa·Fa·I",
                inputs.Espectro.MesetaSa, "0.000");
        }

        f += 1;
        EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "Pisos del modelo");
        if (inputs.Pisos.Count > 0)
        {
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1, "Piso", "Elevación (m)", "Altura entrepiso (m)");
            int ini = f + 1;
            var ordenados = inputs.Pisos.OrderByDescending(p => p.Elevacion).ToList();
            foreach (var p in ordenados)
            {
                ws.Cell(++f + 1, 1).Value = p.Nombre;
                ws.Cell(f + 1, 2).SetValue(p.Elevacion).Style.NumberFormat.Format = "0.00";
                ws.Cell(f + 1, 3).SetValue(p.Altura).Style.NumberFormat.Format = "0.00";
                if (string.Equals(p.Nombre, inputs.PisoBase, StringComparison.OrdinalIgnoreCase))
                {
                    ws.Range(f + 1, 1, f + 1, 3).Style.Fill.BackgroundColor = EstilosExcel.GrisNota;
                    ws.Cell(f + 1, 1).Value = p.Nombre + " (base)";
                }
            }
            f++;
            EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 3));
        }

        ws.Column(1).Width = 32;
        ws.Column(2).Width = 22;
        ws.Column(3).Width = 22;
    }

    // ── 3. SISTEMA R ────────────────────────────────────────────────────────────

    private static void EscribirHojaSistemaR(XLWorkbook wb, InputsMemoria inputs)
    {
        var ws = wb.Worksheets.Add("Sistema R");
        EstilosExcel.AplicarFuenteBaseAHoja(ws);
        EstilosExcel.PintarTitulo1(ws, 1, 1, 4, "Sistema sismo-resistente y R — NSR-10 A.3");

        int f = 3;
        var sr = inputs.SistemaResistente;
        if (sr is not null)
        {
            EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "Sistema");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Nombre", sr.Nombre);
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Clave", sr.Clave);
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Categoría de disipación",
                inputs.Categoria.ToString());
            EstilosExcel.PintarClaveValor(ws, f++, 1, "Ct (A.4.2-1)", sr.Ct, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "α (A.4.2-1)", sr.Alpha, "0.00");

            f += 1;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "R₀ por categoría (A.3-1 / A.3-3)");
            EstilosExcel.PintarEncabezadoTabla(ws, f, 1, "Categoría", "R₀", "Zonas permitidas");
            int ini = f + 1;
            foreach (var cat in new[] {
                CategoriaDisipacion.DMI, CategoriaDisipacion.DMO, CategoriaDisipacion.DES })
            {
                var r0 = sr.ObtenerR0(cat);
                var zonas = sr.ZonasPermitidas.TryGetValue(cat, out var zs) && zs.Count > 0
                    ? string.Join(", ", zs.Select(z => z.ToString()))
                    : "—";
                var fRow = ++f;
                ws.Cell(fRow, 1).Value = cat.ToString();
                if (r0.HasValue)
                {
                    ws.Cell(fRow, 2).Value = r0.Value;
                    ws.Cell(fRow, 2).Style.NumberFormat.Format = "0.00";
                }
                else
                {
                    ws.Cell(fRow, 2).Value = "—";
                }
                ws.Cell(fRow, 3).Value = zonas;
                if (cat == inputs.Categoria)
                    ws.Range(fRow, 1, fRow, 3).Style.Fill.BackgroundColor = EstilosExcel.VerdeOk;
            }
            EstilosExcel.DibujarBordesTabla(ws.Range(ini, 1, f, 3));

            f += 2;
            EstilosExcel.PintarClaveValor(ws, f++, 1, "R₀ seleccionado", inputs.R0, "0.00");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "R₀ sobrescrito manualmente",
                inputs.R0OverrideManual);

            if (inputs.Sitio?.Municipio is Municipio m)
            {
                var hmax = sr.ObtenerHmax(inputs.Categoria, m.Zona);
                EstilosExcel.PintarClaveValor(ws, f++, 1,
                    $"Hmax permitido para {inputs.Categoria} en zona {m.Zona}",
                    hmax.HasValue ? $"{hmax.Value:F2} m" : "sin límite declarado");
                EstilosExcel.PintarClaveValor(ws, f++, 1, "hn del modelo",
                    inputs.Sitio.HnMetros, "0.00");
                bool cumple = !hmax.HasValue || inputs.Sitio.HnMetros <= hmax.Value;
                ws.Cell(f, 1).Value = "Chequeo de altura";
                ws.Cell(f, 1).Style.Font.Bold = true;
                EstilosExcel.PintarVeredicto(ws.Cell(f, 2), cumple,
                    cumple ? "hn ≤ Hmax" : "hn > Hmax (revisar)");
                f++;
            }
        }

        if (inputs.Irregularidades is not null)
        {
            f += 1;
            EstilosExcel.PintarTitulo2(ws, f++, 1, 4, "R resultante (A.3.3.3)");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "φp (planta)",
                inputs.Irregularidades.PhiP, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "φa (altura)",
                inputs.Irregularidades.PhiA, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "φr (redundancia)",
                inputs.Irregularidades.PhiR, "0.000");
            EstilosExcel.PintarClaveValor(ws, f++, 1, "R = φp·φa·φr·R₀",
                inputs.Irregularidades.R, "0.000");
        }

        EstilosExcel.PintarNotaPie(ws, f + 2, 1, 4,
            "Referencias: NSR-10 A.3.1 (categorías DMI/DMO/DES), A.3-1 y A.3-3 (R₀), A.3-4 (Hmax), A.3.3.3 (φ·R).");

        ws.Column(1).Width = 36;
        ws.Column(2).Width = 28;
        ws.Column(3).Width = 36;
        ws.Column(4).Width = 16;
    }
}
