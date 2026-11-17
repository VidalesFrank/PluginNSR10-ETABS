using System.Drawing;
using System.Windows.Forms;

namespace NSR10.Plugin.UI;

/// <summary>Item de lista con un punto de color (semáforo) + título + descripción.
/// Se compone en un FlowLayoutPanel vertical. Mantiene su altura según el texto.</summary>
public sealed class ItemSemaforo : Panel
{
    private readonly Label _lblTitulo;
    private readonly Label _lblDescripcion;
    private Severidad _severidad = Severidad.Neutro;

    public ItemSemaforo()
    {
        BackColor = Color.Transparent;
        Width = 320;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(22, 4, 4, 4);

        _lblTitulo = new Label
        {
            AutoSize = true, Font = Tema.CuerpoNegrita, ForeColor = Tema.TextoFuerte,
            Margin = new Padding(0),
        };
        _lblDescripcion = new Label
        {
            AutoSize = true, Font = Tema.Pequeno, ForeColor = Tema.TextoSuave,
            MaximumSize = new Size(320, 0),
            Margin = new Padding(0, 2, 0, 0),
        };

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
        };
        stack.Controls.Add(_lblTitulo);
        stack.Controls.Add(_lblDescripcion);
        Controls.Add(stack);

        DoubleBuffered = true;
    }

    public string TituloItem { get => _lblTitulo.Text; set => _lblTitulo.Text = value; }
    public string DescripcionItem
    {
        get => _lblDescripcion.Text;
        set { _lblDescripcion.Text = value; _lblDescripcion.Visible = !string.IsNullOrEmpty(value); }
    }

    public Severidad Severidad
    {
        get => _severidad;
        set { _severidad = value; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var (fondo, texto) = Tema.ColoresSeveridad(_severidad);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var borde = new Pen(texto, 1.2f);
        using var relleno = new SolidBrush(fondo);
        var r = new Rectangle(4, 8, 12, 12);
        g.FillEllipse(relleno, r);
        g.DrawEllipse(borde, r);
    }
}
