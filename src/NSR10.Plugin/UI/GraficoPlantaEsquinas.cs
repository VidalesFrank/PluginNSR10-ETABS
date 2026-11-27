using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace NSR10.Plugin.UI;

/// <summary>Planta esquemática: dibuja todos los joints verticales del piso objetivo
/// como puntos pequeños (contexto) y las 4 esquinas elegidas como puntos grandes con
/// su Label. Útil para que el usuario vea de un vistazo que las esquinas identificadas
/// efectivamente son las del edificio, y para incluir en el informe.
///
/// Escala los puntos al tamaño del control manteniendo la proporción X/Y para que la
/// planta no se deforme.</summary>
public sealed class GraficoPlantaEsquinas : Control
{
    public sealed record Punto(string Label, double X, double Y, bool EsEsquina);

    private IReadOnlyList<Punto> _puntos = Array.Empty<Punto>();
    private string _titulo = "Planta esquemática";
    private string? _subtitulo;

    public GraficoPlantaEsquinas()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.FondoTarjeta;
        Font = Tema.Pequeno;
    }

    public void Configurar(IReadOnlyList<Punto> puntos, string titulo = "Planta esquemática",
                           string? subtitulo = null)
    {
        _puntos = puntos ?? Array.Empty<Punto>();
        _titulo = titulo;
        _subtitulo = subtitulo;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        using var brTitulo = new SolidBrush(Tema.TextoFuerte);
        g.DrawString(_titulo, Tema.CuerpoNegrita, brTitulo, 8, 6);
        if (!string.IsNullOrEmpty(_subtitulo))
        {
            using var brSub = new SolidBrush(Tema.TextoSuave);
            g.DrawString(_subtitulo, Tema.Pequeno, brSub, 8, 22);
        }

        var plot = new Rectangle(14, 42, Math.Max(10, Width - 28), Math.Max(10, Height - 56));
        if (_puntos.Count == 0)
        {
            using var brMsg = new SolidBrush(Tema.TextoSuave);
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Sin datos de planta.", Tema.Cuerpo, brMsg, plot, fmt);
            return;
        }

        double xMin = _puntos.Min(p => p.X), xMax = _puntos.Max(p => p.X);
        double yMin = _puntos.Min(p => p.Y), yMax = _puntos.Max(p => p.Y);
        double rangoX = Math.Max(1e-9, xMax - xMin);
        double rangoY = Math.Max(1e-9, yMax - yMin);

        // Escala preservando aspect ratio.
        double escala = Math.Min(plot.Width / rangoX, plot.Height / rangoY) * 0.9;
        double anchoVisible = rangoX * escala;
        double altoVisible = rangoY * escala;
        double offX = plot.Left + (plot.Width - anchoVisible) / 2.0 - xMin * escala;
        double offY = plot.Bottom - (plot.Height - altoVisible) / 2.0 + yMin * escala;

        PointF Transformar(double x, double y)
            => new((float)(x * escala + offX), (float)(offY - y * escala));

        // Marco del bounding box (línea tenue para dar contexto).
        var p00 = Transformar(xMin, yMin);
        var p11 = Transformar(xMax, yMax);
        using (var penBbox = new Pen(Tema.Borde, 1f) { DashStyle = DashStyle.Dot })
        {
            var rectBbox = RectangleF.FromLTRB(
                Math.Min(p00.X, p11.X), Math.Min(p00.Y, p11.Y),
                Math.Max(p00.X, p11.X), Math.Max(p00.Y, p11.Y));
            g.DrawRectangle(penBbox, rectBbox.X, rectBbox.Y, rectBbox.Width, rectBbox.Height);
        }

        // Ejes: flecha X al este, flecha Y al norte, en una esquina del control.
        DibujarBrujula(g, plot);

        // Primero los puntos de contexto (pequeños), luego las esquinas (grandes).
        using var brCtx = new SolidBrush(Tema.TextoSuave);
        foreach (var p in _puntos.Where(p => !p.EsEsquina))
        {
            var pt = Transformar(p.X, p.Y);
            g.FillEllipse(brCtx, pt.X - 2.5f, pt.Y - 2.5f, 5f, 5f);
        }

        using var brEsq = new SolidBrush(Tema.Error);
        using var brLbl = new SolidBrush(Tema.TextoFuerte);
        using var penEsq = new Pen(Color.White, 2f);
        foreach (var p in _puntos.Where(p => p.EsEsquina))
        {
            var pt = Transformar(p.X, p.Y);
            g.FillEllipse(brEsq, pt.X - 6.5f, pt.Y - 6.5f, 13f, 13f);
            g.DrawEllipse(penEsq, pt.X - 6.5f, pt.Y - 6.5f, 13f, 13f);
            // Label desplazado para no tapar el punto: va hacia afuera del centroide.
            var centro = new PointF(
                (float)((xMin + xMax) / 2 * escala + offX),
                (float)(offY - (yMin + yMax) / 2 * escala));
            float dx = pt.X - centro.X, dy = pt.Y - centro.Y;
            float mag = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
            float tx = pt.X + dx / mag * 14f;
            float ty = pt.Y + dy / mag * 14f - 6f;
            var tam = g.MeasureString(p.Label, Tema.CuerpoNegrita);
            g.DrawString(p.Label, Tema.CuerpoNegrita, brLbl,
                tx - tam.Width / 2f, ty);
        }
    }

    private static void DibujarBrujula(Graphics g, Rectangle plot)
    {
        float ox = plot.Right - 32f, oy = plot.Bottom - 12f;
        using var pen = new Pen(Tema.TextoSuave, 1.2f) { EndCap = LineCap.ArrowAnchor };
        using var br = new SolidBrush(Tema.TextoSuave);
        g.DrawLine(pen, ox, oy, ox + 20f, oy);           // X →
        g.DrawLine(pen, ox, oy, ox, oy - 20f);           // Y ↑
        g.DrawString("X", Tema.Pequeno, br, ox + 20f, oy - 6f);
        g.DrawString("Y", Tema.Pequeno, br, ox - 10f, oy - 24f);
    }
}
