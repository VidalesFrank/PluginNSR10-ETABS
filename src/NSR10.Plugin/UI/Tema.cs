using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NSR10.Plugin.UI;

/// <summary>Paleta, tipografía y helpers de dibujo compartidos por todo el plugin.
/// Define una identidad visual coherente sin dependencias externas.</summary>
public static class Tema
{
    // Paleta: neutros cálidos + azul profundo para primario, semáforo para severidad.
    public static readonly Color Fondo         = Color.FromArgb(246, 247, 250);
    public static readonly Color FondoTarjeta  = Color.White;
    public static readonly Color Borde         = Color.FromArgb(218, 222, 230);
    public static readonly Color TextoFuerte   = Color.FromArgb( 31,  41,  55);
    public static readonly Color TextoSuave    = Color.FromArgb(107, 114, 128);
    public static readonly Color Primario      = Color.FromArgb( 29,  78, 216);
    public static readonly Color PrimarioSuave = Color.FromArgb(219, 234, 254);
    public static readonly Color Exito         = Color.FromArgb( 22, 163,  74);
    public static readonly Color ExitoSuave    = Color.FromArgb(220, 252, 231);
    public static readonly Color Alerta        = Color.FromArgb(217, 119,   6);
    public static readonly Color AlertaSuave   = Color.FromArgb(254, 243, 199);
    public static readonly Color Error         = Color.FromArgb(185,  28,  28);
    public static readonly Color ErrorSuave    = Color.FromArgb(254, 226, 226);
    public static readonly Color Gris          = Color.FromArgb(156, 163, 175);

    public static readonly Font Titulo    = new Font("Segoe UI Semibold", 13f, FontStyle.Bold);
    public static readonly Font Subtitulo = new Font("Segoe UI Semibold", 10f, FontStyle.Bold);
    public static readonly Font Cuerpo    = new Font("Segoe UI", 9f);
    public static readonly Font CuerpoNegrita = new Font("Segoe UI", 9f, FontStyle.Bold);
    public static readonly Font Numerico  = new Font("Segoe UI Semibold", 18f, FontStyle.Bold);
    public static readonly Font Pequeno   = new Font("Segoe UI", 8.25f);
    public static readonly Font Monoespaciada = new Font("Consolas", 9f);

    /// <summary>Dibuja un rectángulo con bordes redondeados y sombra suave.</summary>
    public static void DibujarTarjeta(Graphics g, Rectangle rect, Color fondo, int radio = 10,
                                      bool dibujarBorde = true)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RectanguloRedondeado(rect, radio);
        using var brush = new SolidBrush(fondo);
        g.FillPath(brush, path);
        if (dibujarBorde)
        {
            using var pen = new Pen(Borde, 1f);
            g.DrawPath(pen, path);
        }
    }

    /// <summary>Dibuja una pastilla (badge) redondeada con texto centrado verticalmente.</summary>
    public static void DibujarBadge(Graphics g, Rectangle rect, Color fondo, Color texto,
                                    string contenido, Font fuente)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RectanguloRedondeado(rect, rect.Height / 2);
        using var brush = new SolidBrush(fondo);
        g.FillPath(brush, path);
        using var fore = new SolidBrush(texto);
        var fmt = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };
        g.DrawString(contenido, fuente, fore, rect, fmt);
    }

    public static GraphicsPath RectanguloRedondeado(Rectangle r, int radio)
    {
        int d = radio * 2;
        var p = new GraphicsPath();
        if (radio <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>Convierte una severidad en un par (fondo, texto) coherente.</summary>
    public static (Color Fondo, Color Texto) ColoresSeveridad(Severidad s) => s switch
    {
        Severidad.Ok     => (ExitoSuave, Exito),
        Severidad.Info   => (PrimarioSuave, Primario),
        Severidad.Aviso  => (AlertaSuave, Alerta),
        Severidad.Error  => (ErrorSuave, Error),
        _                => (Color.FromArgb(243, 244, 246), TextoSuave),
    };
}

public enum Severidad { Neutro, Ok, Info, Aviso, Error }
