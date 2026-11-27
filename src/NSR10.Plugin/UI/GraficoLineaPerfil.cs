using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace NSR10.Plugin.UI;

/// <summary>Perfil vertical del edificio (Y=pisos ascendente, X=valor). Dibuja una o más
/// series como línea continua con marcadores scatter en cada piso. Pensado para visualizar
/// la "forma" de la deriva o del Qᵢ — típico en informes sísmicos.
///
/// Soporta múltiples series superpuestas (hasta 4) con colores distintos y una línea
/// vertical de umbral.</summary>
public sealed class GraficoLineaPerfil : Control
{
    public sealed record Serie(string Nombre, Color Color, IReadOnlyList<(string Piso, double Valor)> Puntos);

    private IReadOnlyList<Serie> _series = Array.Empty<Serie>();
    private IReadOnlyList<string> _ordenPisos = Array.Empty<string>();
    private double? _umbral;
    private string? _umbralEtiqueta;
    private double? _umbral2;
    private string? _umbral2Etiqueta;
    private string _titulo = "Perfil";
    private string _unidadValor = "";

    public GraficoLineaPerfil()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.FondoTarjeta;
        Font = Tema.Pequeno;
    }

    /// <summary>Configura las series y el orden de pisos (de abajo hacia arriba). El umbral
    /// pinta una línea vertical de referencia. <paramref name="unidadValor"/> se usa en
    /// las etiquetas del eje X (p. ej. "%" o "").</summary>
    public void Configurar(IReadOnlyList<Serie> series, IReadOnlyList<string> ordenPisosAscendente,
        double? umbral, string titulo, string unidadValor = "")
    {
        _series = series ?? Array.Empty<Serie>();
        _ordenPisos = ordenPisosAscendente ?? Array.Empty<string>();
        _umbral = umbral;
        _umbralEtiqueta = null;
        _umbral2 = null;
        _umbral2Etiqueta = null;
        _titulo = titulo;
        _unidadValor = unidadValor;
        Invalidate();
    }

    /// <summary>Overload con dos umbrales (p. ej. elástico 1 % + fisurado 1.43 %) y etiquetas
    /// personalizadas. Se pintan como líneas verticales de colores distintos.</summary>
    public void Configurar(IReadOnlyList<Serie> series, IReadOnlyList<string> ordenPisosAscendente,
        double? umbral1, string? etiqueta1,
        double? umbral2, string? etiqueta2,
        string titulo, string unidadValor = "")
    {
        _series = series ?? Array.Empty<Serie>();
        _ordenPisos = ordenPisosAscendente ?? Array.Empty<string>();
        _umbral = umbral1;
        _umbralEtiqueta = etiqueta1;
        _umbral2 = umbral2;
        _umbral2Etiqueta = etiqueta2;
        _titulo = titulo;
        _unidadValor = unidadValor;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        using var brTitulo = new SolidBrush(Tema.TextoFuerte);
        g.DrawString(_titulo, Tema.CuerpoNegrita, brTitulo, 8, 4);

        int topMargin = 24, botMargin = 72, leftMargin = 74, rightMargin = 24;
        var plot = new Rectangle(leftMargin, topMargin,
            Math.Max(10, Width - leftMargin - rightMargin),
            Math.Max(10, Height - topMargin - botMargin));

        if (_series.Count == 0 || _ordenPisos.Count == 0)
        {
            using var brMsg = new SolidBrush(Tema.TextoSuave);
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Sin datos.", Tema.Cuerpo, brMsg, plot, fmt);
            return;
        }

        // Calcular rangos.
        double maxVal = Math.Max(1e-12,
            _series.SelectMany(s => s.Puntos).Select(p => Math.Abs(p.Valor)).DefaultIfEmpty(0).Max());
        if (_umbral is double u) maxVal = Math.Max(maxVal, Math.Abs(u) * 1.15);
        if (_umbral2 is double u2) maxVal = Math.Max(maxVal, Math.Abs(u2) * 1.15);
        int nPisos = _ordenPisos.Count;

        float pxPorPiso = (float)(plot.Height - 10f) / Math.Max(1, nPisos - 1);
        float YDePiso(int idx) => plot.Bottom - 5f - idx * pxPorPiso;
        float XDeValor(double v) => plot.Left + (float)(Math.Abs(v) / maxVal * (plot.Width - 10));

        // Ejes.
        using (var penEje = new Pen(Tema.Borde, 1f))
        {
            g.DrawLine(penEje, plot.Left, plot.Top, plot.Left, plot.Bottom);
            g.DrawLine(penEje, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
        }
        using var brEjeTxt = new SolidBrush(Tema.TextoSuave);

        // Etiquetas de piso (eje Y).
        for (int i = 0; i < nPisos; i++)
        {
            float y = YDePiso(i);
            g.DrawString(_ordenPisos[i], Tema.Pequeno, brEjeTxt, 4, y - 7);
            using var penTick = new Pen(Tema.Borde, 0.5f) { DashStyle = DashStyle.Dot };
            g.DrawLine(penTick, plot.Left, y, plot.Right, y);
        }

        // Ticks + labels del eje X — 5 marcas de 0 a maxVal con sus valores debajo.
        const int nTicksX = 5;
        using (var penTickX = new Pen(Tema.Borde, 1f))
        using (var brTickTxt = new SolidBrush(Tema.TextoSuave))
        {
            for (int i = 0; i <= nTicksX; i++)
            {
                double xv = maxVal * i / nTicksX;
                float x = XDeValor(xv);
                g.DrawLine(penTickX, x, plot.Bottom, x, plot.Bottom + 4);
                string etq = FormatoValor(xv);
                var sz = g.MeasureString(etq, Tema.Pequeno);
                g.DrawString(etq, Tema.Pequeno, brTickTxt, x - sz.Width / 2, plot.Bottom + 6);
            }
        }

        // Umbrales (hasta 2 — ej. elástico y fisurado). Solo línea vertical punteada; los
        // textos van a la leyenda abajo para no congestionar el área del plot.
        Color colorUmbral1 = Tema.Alerta;
        Color colorUmbral2 = Color.FromArgb(155, 45, 48); // rojo muted (fisurado)
        if (_umbral is double umbral)
        {
            float x = XDeValor(umbral);
            using var pen = new Pen(colorUmbral1, 1.3f) { DashStyle = DashStyle.Dash };
            g.DrawLine(pen, x, plot.Top, x, plot.Bottom);
        }
        if (_umbral2 is double umbral2)
        {
            float x = XDeValor(umbral2);
            using var pen = new Pen(colorUmbral2, 1.3f) { DashStyle = DashStyle.Dash };
            g.DrawLine(pen, x, plot.Top, x, plot.Bottom);
        }

        // Dibujar series.
        var ordenIdx = _ordenPisos
            .Select((p, i) => (p, i))
            .ToDictionary(x => x.p, x => x.i, StringComparer.OrdinalIgnoreCase);

        int serieIdx = 0;
        foreach (var serie in _series)
        {
            // Proyectamos cada punto a (idx, PointF). ORDENAMOS por idx antes de dibujar la
            // línea: si no, el DrawLines sigue el orden de la lista y zigzaguea entre pisos
            // cuando la serie no viene ordenada por elevación.
            var puntosConIdx = new List<(int Idx, PointF P)>(serie.Puntos.Count);
            foreach (var pt in serie.Puntos)
                if (ordenIdx.TryGetValue(pt.Piso, out var idx))
                    puntosConIdx.Add((idx, new PointF(XDeValor(pt.Valor), YDePiso(idx))));
            puntosConIdx.Sort((a, b) => a.Idx.CompareTo(b.Idx));
            var puntos = puntosConIdx.Select(p => p.P).ToList();

            if (puntos.Count >= 2)
            {
                using var penLinea = new Pen(serie.Color, 2.0f);
                g.DrawLines(penLinea, puntos.ToArray());
            }
            using var brPt = new SolidBrush(serie.Color);
            using var penPt = new Pen(Color.White, 1.5f);
            foreach (var p in puntos)
            {
                g.FillEllipse(brPt, p.X - 4f, p.Y - 4f, 8f, 8f);
                g.DrawEllipse(penPt, p.X - 4f, p.Y - 4f, 8f, 8f);
            }
            serieIdx++;
        }

        // Leyenda (debajo de los tick labels del eje X). Incluye las series + las etiquetas
        // de los umbrales — así el área del plot queda limpia y la lectura es más directa.
        float legendY = plot.Bottom + 28;
        float legendX = plot.Left;
        using var brTxtLeg = new SolidBrush(Tema.TextoFuerte);

        foreach (var serie in _series)
        {
            using var brLeg = new SolidBrush(serie.Color);
            g.FillRectangle(brLeg, legendX, legendY + 4, 16, 3);
            g.DrawString(serie.Nombre, Tema.Pequeno, brTxtLeg, legendX + 20, legendY);
            SizeF sz = g.MeasureString(serie.Nombre, Tema.Pequeno);
            legendX += 20 + sz.Width + 14;
        }
        if (_umbral is not null)
        {
            string etq = _umbralEtiqueta ?? $"umbral {FormatoValor(_umbral.Value)}";
            using var penU = new Pen(colorUmbral1, 1.3f) { DashStyle = DashStyle.Dash };
            g.DrawLine(penU, legendX, legendY + 5, legendX + 16, legendY + 5);
            g.DrawString(etq, Tema.Pequeno, brTxtLeg, legendX + 20, legendY);
            SizeF sz = g.MeasureString(etq, Tema.Pequeno);
            legendX += 20 + sz.Width + 14;
        }
        if (_umbral2 is not null)
        {
            string etq = _umbral2Etiqueta ?? $"umbral {FormatoValor(_umbral2.Value)}";
            using var penU2 = new Pen(colorUmbral2, 1.3f) { DashStyle = DashStyle.Dash };
            g.DrawLine(penU2, legendX, legendY + 5, legendX + 16, legendY + 5);
            g.DrawString(etq, Tema.Pequeno, brTxtLeg, legendX + 20, legendY);
        }
    }

    private string FormatoValor(double v) => string.IsNullOrEmpty(_unidadValor)
        ? v.ToString(Math.Abs(v) < 1 ? "F4" : "F2")
        : $"{v:F3} {_unidadValor}";
}
