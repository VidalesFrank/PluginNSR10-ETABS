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

        int topMargin = 24, botMargin = 42, leftMargin = 74, rightMargin = 16;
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

        // Umbral.
        if (_umbral is double umbral)
        {
            float x = XDeValor(umbral);
            using var pen = new Pen(Tema.Alerta, 1.3f) { DashStyle = DashStyle.Dash };
            g.DrawLine(pen, x, plot.Top, x, plot.Bottom);
            using var brU = new SolidBrush(Tema.Alerta);
            g.DrawString($"umbral {FormatoValor(umbral)}", Tema.Pequeno, brU, x + 3, plot.Top + 2);
        }

        // Dibujar series.
        var ordenIdx = _ordenPisos
            .Select((p, i) => (p, i))
            .ToDictionary(x => x.p, x => x.i, StringComparer.OrdinalIgnoreCase);

        int serieIdx = 0;
        foreach (var serie in _series)
        {
            var puntos = new List<PointF>(serie.Puntos.Count);
            foreach (var pt in serie.Puntos)
                if (ordenIdx.TryGetValue(pt.Piso, out var idx))
                    puntos.Add(new PointF(XDeValor(pt.Valor), YDePiso(idx)));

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

        // Leyenda abajo.
        float legendY = plot.Bottom + 6;
        float legendX = plot.Left;
        foreach (var serie in _series)
        {
            using var brLeg = new SolidBrush(serie.Color);
            g.FillRectangle(brLeg, legendX, legendY + 4, 16, 3);
            using var brTxt = new SolidBrush(Tema.TextoFuerte);
            g.DrawString(serie.Nombre, Tema.Pequeno, brTxt, legendX + 20, legendY);
            SizeF sz = g.MeasureString(serie.Nombre, Tema.Pequeno);
            legendX += 20 + sz.Width + 12;
        }
    }

    private string FormatoValor(double v) => string.IsNullOrEmpty(_unidadValor)
        ? v.ToString(Math.Abs(v) < 1 ? "F4" : "F2")
        : $"{v:F3} {_unidadValor}";
}
