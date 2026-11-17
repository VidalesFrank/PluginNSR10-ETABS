using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Plugin.UI;

/// <summary>Control de dibujo del espectro elástico NSR-10 A.2.6. Muestra la curva y los
/// marcadores clave (Tc, TL, Ta, Cu·Ta, T_modal, T_def). Dibuja con GDI+ puro — sin libs
/// de terceros — y usa doble buffer para evitar parpadeo.</summary>
public sealed class GraficoEspectro : Control
{
    private ResultadoEspectro? _espectro;
    private ResultadoPeriodo? _periodo;
    private readonly List<(double T, string Etiqueta, Color Color)> _marcadores = new();
    private double _tMax = 4.0;

    public GraficoEspectro()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.FondoTarjeta;
        Font = Tema.Pequeno;
    }

    /// <summary>Ajusta los datos a graficar; dispara repintado.</summary>
    public void Configurar(ResultadoEspectro? espectro, ResultadoPeriodo? periodo)
    {
        _espectro = espectro;
        _periodo = periodo;
        _marcadores.Clear();
        if (espectro is not null)
        {
            _marcadores.Add((espectro.Tc, "Tc", Tema.Primario));
            _marcadores.Add((espectro.TL, "TL", Tema.Primario));
        }
        if (periodo is not null)
        {
            _marcadores.Add((periodo.Ta,       "Ta",     Tema.Gris));
            _marcadores.Add((periodo.CuTa,     "Cu·Ta",  Tema.Alerta));
            _marcadores.Add((periodo.TModalX,  "TmX",    Tema.Exito));
            _marcadores.Add((periodo.TModalY,  "TmY",    Tema.Exito));
            _marcadores.Add((periodo.TDefX,    "TdefX",  Tema.Error));
            _marcadores.Add((periodo.TDefY,    "TdefY",  Tema.Error));
            _tMax = Math.Max(4.0, Math.Max(periodo.CuTa, Math.Max(periodo.TModalX, periodo.TModalY)) * 1.2);
        }
        else _tMax = Math.Max(4.0, (espectro?.TL ?? 4.0) * 1.3);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        var margen = new Padding(50, 18, 18, 46);
        var plot = new Rectangle(
            margen.Left, margen.Top,
            Math.Max(10, Width - margen.Left - margen.Right),
            Math.Max(10, Height - margen.Top - margen.Bottom));

        if (_espectro is null)
        {
            DibujarMensajeCentrado(g, plot, "Sin datos — define sitio y calcula FHE.");
            DibujarEjes(g, plot, 0, 4, 0, 1);
            return;
        }

        // Puntos del espectro.
        var puntos = Espectro.GenerarPuntos(_espectro, Tmax: _tMax, cantidad: 300);
        double saMax = Math.Max(_espectro.MesetaSa * 1.1, puntos.Max(p => p.SaG) * 1.1);
        saMax = Math.Max(saMax, 0.1);

        DibujarEjes(g, plot, 0, _tMax, 0, saMax);

        // Curva.
        var pts = puntos.Select(p => ToPx(p.T, p.SaG, plot, _tMax, saMax)).ToArray();
        using (var pen = new Pen(Tema.Primario, 2.2f))
            g.DrawLines(pen, pts);

        // Área bajo la curva suavizada.
        using (var brush = new SolidBrush(Color.FromArgb(32, Tema.Primario)))
        {
            var poly = new List<PointF>(pts);
            poly.Add(new PointF(pts[^1].X, plot.Bottom));
            poly.Add(new PointF(pts[0].X,  plot.Bottom));
            g.FillPolygon(brush, poly.ToArray());
        }

        // Marcadores verticales.
        var yaUsados = new List<RectangleF>();
        foreach (var m in _marcadores.Where(m => m.T > 0 && m.T <= _tMax).OrderBy(m => m.T))
        {
            double sa = Espectro.Sa(m.T, _espectro);
            var pTop = ToPx(m.T, sa, plot, _tMax, saMax);
            var pBot = ToPx(m.T, 0, plot, _tMax, saMax);
            using (var pen = new Pen(m.Color, 1.2f) { DashStyle = DashStyle.Dash })
                g.DrawLine(pen, pTop, pBot);
            using (var dot = new SolidBrush(m.Color))
                g.FillEllipse(dot, pTop.X - 3, pTop.Y - 3, 6, 6);

            // Etiqueta evitando colisiones básicas.
            var tamaño = g.MeasureString(m.Etiqueta, Font);
            var rect = new RectangleF(pTop.X - tamaño.Width / 2, pTop.Y - tamaño.Height - 4,
                                      tamaño.Width, tamaño.Height);
            while (yaUsados.Any(r => r.IntersectsWith(rect)))
                rect = new RectangleF(rect.X, rect.Y - tamaño.Height - 2, rect.Width, rect.Height);
            yaUsados.Add(rect);
            using (var textBrush = new SolidBrush(m.Color))
                g.DrawString(m.Etiqueta, Font, textBrush, rect);
        }

        // Pie de gráfico.
        using var brNegro = new SolidBrush(Tema.TextoFuerte);
        g.DrawString("T [s]", Tema.Pequeno, brNegro,
            plot.Left + plot.Width / 2 - 10, plot.Bottom + 22);
        using var brRot = new SolidBrush(Tema.TextoFuerte);
        var state = g.Save();
        g.TranslateTransform(12, plot.Top + plot.Height / 2 + 20);
        g.RotateTransform(-90);
        g.DrawString("Sa [g]", Tema.Pequeno, brRot, 0, 0);
        g.Restore(state);
    }

    private static PointF ToPx(double t, double sa, Rectangle plot, double tMax, double saMax)
    {
        float x = (float)(plot.Left + (t / tMax) * plot.Width);
        float y = (float)(plot.Bottom - (sa / saMax) * plot.Height);
        return new PointF(x, y);
    }

    private static void DibujarEjes(Graphics g, Rectangle plot, double tMin, double tMax,
                                    double saMin, double saMax)
    {
        using var ejePen = new Pen(Tema.TextoSuave, 1f);
        using var gridPen = new Pen(Color.FromArgb(230, 232, 236), 1f) { DashStyle = DashStyle.Dot };
        using var br = new SolidBrush(Tema.TextoSuave);

        // Rejilla + ticks eje X (0, 1, 2, …).
        int pasosX = Math.Max(4, (int)Math.Ceiling(tMax));
        for (int i = 0; i <= pasosX; i++)
        {
            double t = tMin + i * (tMax - tMin) / pasosX;
            float x = (float)(plot.Left + (t - tMin) / (tMax - tMin) * plot.Width);
            g.DrawLine(gridPen, x, plot.Top, x, plot.Bottom);
            g.DrawLine(ejePen, x, plot.Bottom, x, plot.Bottom + 4);
            var s = t.ToString("F1");
            var tam = g.MeasureString(s, Tema.Pequeno);
            g.DrawString(s, Tema.Pequeno, br, x - tam.Width / 2, plot.Bottom + 6);
        }

        int pasosY = 5;
        for (int i = 0; i <= pasosY; i++)
        {
            double sa = saMin + i * (saMax - saMin) / pasosY;
            float y = (float)(plot.Bottom - (sa - saMin) / (saMax - saMin) * plot.Height);
            g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            g.DrawLine(ejePen, plot.Left - 4, y, plot.Left, y);
            var s = sa.ToString("F2");
            var tam = g.MeasureString(s, Tema.Pequeno);
            g.DrawString(s, Tema.Pequeno, br, plot.Left - tam.Width - 6, y - tam.Height / 2);
        }

        g.DrawLine(ejePen, plot.Left, plot.Top, plot.Left, plot.Bottom);
        g.DrawLine(ejePen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
    }

    private static void DibujarMensajeCentrado(Graphics g, Rectangle plot, string texto)
    {
        var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var br = new SolidBrush(Tema.TextoSuave);
        g.DrawString(texto, Tema.Cuerpo, br, plot, fmt);
    }
}
