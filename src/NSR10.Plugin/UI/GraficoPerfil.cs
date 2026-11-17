using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace NSR10.Plugin.UI;

/// <summary>Barras horizontales por piso (abajo→arriba). Útil para visualizar derivas,
/// rigideces, masas o cualquier magnitud por piso. Soporta una línea de umbral para
/// marcar el criterio de irregularidad activo.</summary>
public sealed class GraficoPerfil : Control
{
    public sealed record FilaPerfil(string Piso, double Valor, bool Resaltada);

    private IReadOnlyList<FilaPerfil> _filas = Array.Empty<FilaPerfil>();
    private double? _umbral;
    private string _tituloValor = "Valor";

    public GraficoPerfil()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.FondoTarjeta;
        Font = Tema.Pequeno;
    }

    public void Configurar(IReadOnlyList<FilaPerfil> filas, double? umbral = null,
                           string tituloValor = "Valor")
    {
        _filas = filas ?? Array.Empty<FilaPerfil>();
        _umbral = umbral;
        _tituloValor = tituloValor;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        var plot = new Rectangle(70, 24, Math.Max(10, Width - 100), Math.Max(10, Height - 44));
        using var brTitulo = new SolidBrush(Tema.TextoFuerte);
        g.DrawString(_tituloValor, Tema.CuerpoNegrita, brTitulo, plot.Left, 4);

        if (_filas.Count == 0)
        {
            using var brMsg = new SolidBrush(Tema.TextoSuave);
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Sin datos.", Tema.Cuerpo, brMsg, plot, fmt);
            return;
        }

        double maxVal = Math.Max(1e-12, _filas.Max(f => Math.Abs(f.Valor)));
        if (_umbral is double u) maxVal = Math.Max(maxVal, Math.Abs(u) * 1.1);

        int n = _filas.Count;
        float altoBarra = Math.Max(10f, (plot.Height - 6f * n) / n);

        for (int i = 0; i < n; i++)
        {
            var f = _filas[i];
            float ancho = (float)(Math.Abs(f.Valor) / maxVal * plot.Width);
            float y = plot.Bottom - (i + 1) * (altoBarra + 6f) + 3f;
            var rectBarra = new RectangleF(plot.Left, y, Math.Max(1f, ancho), altoBarra);

            var color = f.Resaltada ? Tema.Error : Tema.Primario;
            using (var br = new SolidBrush(color))
                g.FillRectangle(br, rectBarra);

            using var brText = new SolidBrush(Tema.TextoFuerte);
            g.DrawString(f.Piso, Tema.Pequeno, brText, 4, y + 1);
            g.DrawString(f.Valor.ToString(Math.Abs(f.Valor) < 1 ? "F3" : "F0"),
                Tema.Pequeno, brText, plot.Left + ancho + 4, y + 1);
        }

        if (_umbral is double umbral)
        {
            float x = (float)(plot.Left + Math.Abs(umbral) / maxVal * plot.Width);
            using var pen = new Pen(Tema.Alerta, 1.3f) { DashStyle = DashStyle.Dash };
            g.DrawLine(pen, x, plot.Top + 2, x, plot.Bottom);
            using var brU = new SolidBrush(Tema.Alerta);
            g.DrawString($"umbral {umbral:F2}", Tema.Pequeno, brU, x + 3, plot.Top + 4);
        }
    }
}
