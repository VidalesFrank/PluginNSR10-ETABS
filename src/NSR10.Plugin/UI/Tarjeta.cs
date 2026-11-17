using System.Drawing;
using System.Windows.Forms;

namespace NSR10.Plugin.UI;

/// <summary>Panel con bordes redondeados y título opcional. Pensado para los indicadores
/// del dashboard: título arriba, cuerpo libre debajo. No tiene sombra (ETABS está sobre
/// un fondo oscuro y la sombra generaría artefactos al redibujar).</summary>
public sealed class Tarjeta : Panel
{
    private string _titulo = string.Empty;
    private string _subtitulo = string.Empty;
    private Color _acentoBarra = Tema.Primario;

    public Tarjeta()
    {
        BackColor = Color.Transparent;
        DoubleBuffered = true;
        Padding = new Padding(18, 44, 18, 16);
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    public string Titulo
    {
        get => _titulo;
        set { _titulo = value ?? string.Empty; Invalidate(); }
    }

    public string Subtitulo
    {
        get => _subtitulo;
        set { _subtitulo = value ?? string.Empty; Invalidate(); }
    }

    /// <summary>Color de la barra lateral izquierda. Útil para agrupar tarjetas por tema
    /// (sitio = azul, análisis = alerta si falta, etc.).</summary>
    public Color AcentoBarra
    {
        get => _acentoBarra;
        set { _acentoBarra = value; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);

        Tema.DibujarTarjeta(g, rect, Tema.FondoTarjeta, radio: 10, dibujarBorde: true);

        // Barra de acento vertical pegada al borde izquierdo.
        using (var pincel = new SolidBrush(_acentoBarra))
            g.FillRectangle(pincel, new Rectangle(1, 1, 4, Height - 2));

        if (!string.IsNullOrEmpty(_titulo))
        {
            using var brush = new SolidBrush(Tema.TextoFuerte);
            g.DrawString(_titulo, Tema.Subtitulo, brush, 14, 10);
        }
        if (!string.IsNullOrEmpty(_subtitulo))
        {
            using var brush = new SolidBrush(Tema.TextoSuave);
            g.DrawString(_subtitulo, Tema.Pequeno, brush, 14, 26);
        }

        base.OnPaint(e);
    }
}
