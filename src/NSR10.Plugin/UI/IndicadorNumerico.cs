using System.Drawing;
using System.Windows.Forms;

namespace NSR10.Plugin.UI;

/// <summary>Bloque compacto "etiqueta + valor grande + sublínea" para destacar KPIs en el
/// dashboard (R, φp, factor, Vs, etc.). Se dibuja con doble buffer para que al refrescar
/// no haya parpadeo.</summary>
public sealed class IndicadorNumerico : Panel
{
    private string _etiqueta = string.Empty;
    private string _valor = "—";
    private string _sub = string.Empty;
    private Color _colorValor = Tema.TextoFuerte;

    public IndicadorNumerico()
    {
        BackColor = Color.Transparent;
        DoubleBuffered = true;
        Height = 72;
        Width = 180;
        Padding = new Padding(10, 6, 10, 6);
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    public string Etiqueta
    {
        get => _etiqueta;
        set { _etiqueta = value ?? string.Empty; Invalidate(); }
    }

    public string Valor
    {
        get => _valor;
        set { _valor = value ?? "—"; Invalidate(); }
    }

    public string Subtitulo
    {
        get => _sub;
        set { _sub = value ?? string.Empty; Invalidate(); }
    }

    public Color ColorValor
    {
        get => _colorValor;
        set { _colorValor = value; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        using var brEtq = new SolidBrush(Tema.TextoSuave);
        g.DrawString(_etiqueta, Tema.Pequeno, brEtq, 0, 2);

        using var brVal = new SolidBrush(_colorValor);
        g.DrawString(_valor, Tema.Numerico, brVal, -2, 16);

        if (!string.IsNullOrEmpty(_sub))
        {
            using var brSub = new SolidBrush(Tema.TextoSuave);
            g.DrawString(_sub, Tema.Pequeno, brSub, 0, 50);
        }
    }
}
