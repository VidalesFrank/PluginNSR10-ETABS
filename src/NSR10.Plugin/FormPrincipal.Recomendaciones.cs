using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NSR10.Plugin.UI;

namespace NSR10.Plugin;

public sealed partial class FormPrincipal
{
    private FlowLayoutPanel _panelRecomList = null!;
    private Label _lblRecomResumen = null!;
    private Button _btnRefrescarRecom = null!;

    private void ConstruirPestañaRecomendaciones()
    {
        _tabRecom.BackColor = Tema.Fondo;

        var header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Tema.Fondo };
        var titulo = new Label
        {
            Text = "Recomendaciones de modelación NSR-10",
            Font = Tema.Titulo, ForeColor = Tema.TextoFuerte,
            AutoSize = true, Location = new Point(18, 14),
        };
        _lblRecomResumen = new Label
        {
            Font = Tema.Pequeno, ForeColor = Tema.TextoSuave,
            AutoSize = true, Location = new Point(18, 40),
        };
        _btnRefrescarRecom = new Button
        {
            Text = "Volver a evaluar", FlatStyle = FlatStyle.Flat, BackColor = Tema.Primario,
            ForeColor = Color.White, Font = Tema.CuerpoNegrita, Height = 32, Width = 140,
            Anchor = AnchorStyles.Top | AnchorStyles.Right, Cursor = Cursors.Hand,
        };
        _btnRefrescarRecom.FlatAppearance.BorderSize = 0;
        _btnRefrescarRecom.Click += (_, _) => RefrescarPestaña_Recomendaciones();
        header.Resize += (_, _) =>
            _btnRefrescarRecom.Location = new Point(header.Width - _btnRefrescarRecom.Width - 18, 16);
        header.Controls.Add(titulo);
        header.Controls.Add(_lblRecomResumen);
        header.Controls.Add(_btnRefrescarRecom);

        _panelRecomList = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoScroll = true, Padding = new Padding(14, 8, 14, 14), BackColor = Tema.Fondo,
        };

        _tabRecom.Controls.Add(_panelRecomList);
        _tabRecom.Controls.Add(header);
    }

    private void RefrescarPestaña_Recomendaciones()
    {
        _panelRecomList.Controls.Clear();
        var recoms = Recomendador.Evaluar(_estado);
        int crit = recoms.Count(r => r.Nivel == NivelRecomendacion.Critico);
        int adv  = recoms.Count(r => r.Nivel == NivelRecomendacion.Advertencia);
        int sug  = recoms.Count(r => r.Nivel == NivelRecomendacion.Sugerencia);

        _lblRecomResumen.Text = recoms.Count == 0
            ? "Sin hallazgos. El modelo cumple los prechequeos básicos."
            : $"{crit} crítica(s)   ·   {adv} advertencia(s)   ·   {sug} sugerencia(s)";

        if (recoms.Count == 0)
        {
            _panelRecomList.Controls.Add(TarjetaExito());
            return;
        }

        foreach (var r in recoms)
            _panelRecomList.Controls.Add(TarjetaRecomendacion(r));
    }

    private static Tarjeta TarjetaExito()
    {
        var t = new Tarjeta
        {
            Titulo = "Modelo sin hallazgos críticos",
            Subtitulo = "Puedes avanzar con el cálculo de FHE y el ajuste dinámico",
            AcentoBarra = Tema.Exito, Width = 860, Height = 100, Margin = new Padding(0, 0, 0, 10),
        };
        var l = new Label
        {
            Dock = DockStyle.Fill, Font = Tema.Cuerpo, ForeColor = Tema.TextoFuerte,
            Text = "Los pre-chequeos básicos NSR-10 pasaron. Revisa los resultados en las " +
                   "pestañas FHE, Irregularidades y Ajuste.",
        };
        t.Controls.Add(l);
        return t;
    }

    private static Tarjeta TarjetaRecomendacion(Recomendacion r)
    {
        var acento = r.Nivel switch
        {
            NivelRecomendacion.Critico     => Tema.Error,
            NivelRecomendacion.Advertencia => Tema.Alerta,
            NivelRecomendacion.Sugerencia  => Tema.Primario,
            _                              => Tema.Gris,
        };
        var t = new Tarjeta
        {
            Titulo = r.Titulo,
            Subtitulo = $"{Etiqueta(r.Nivel)}  ·  {r.Referencia}",
            AcentoBarra = acento,
            Width = 860, Height = 180, Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(18, 48, 18, 14),
        };

        var contenido = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoSize = false, AutoScroll = false, BackColor = Color.Transparent,
        };

        contenido.Controls.Add(ParrafoEtiquetado("Hallazgo", r.Mensaje));
        contenido.Controls.Add(ParrafoEtiquetado("Cómo corregir", r.ComoCorregir));

        t.Controls.Add(contenido);
        t.Resize += (_, _) =>
        {
            foreach (Control c in contenido.Controls)
                if (c is Panel p && p.Controls.Count > 1 && p.Controls[1] is Label lb)
                    lb.MaximumSize = new Size(Math.Max(100, t.Width - 180), 0);
        };
        return t;
    }

    private static string Etiqueta(NivelRecomendacion n) => n switch
    {
        NivelRecomendacion.Critico     => "CRÍTICO",
        NivelRecomendacion.Advertencia => "ADVERTENCIA",
        NivelRecomendacion.Sugerencia  => "SUGERENCIA",
        _                              => "INFO",
    };

    private static Panel ParrafoEtiquetado(string etiqueta, string texto)
    {
        var p = new Panel { AutoSize = true, Margin = new Padding(0, 0, 0, 4), BackColor = Color.Transparent };
        var lblEtq = new Label
        {
            Text = etiqueta, Font = Tema.Pequeno, ForeColor = Tema.TextoSuave,
            AutoSize = false, Width = 110, Height = 20, Location = new Point(0, 0),
        };
        var lblTxt = new Label
        {
            Text = texto, Font = Tema.Cuerpo, ForeColor = Tema.TextoFuerte,
            AutoSize = true, MaximumSize = new Size(700, 0),
            Location = new Point(110, 0),
        };
        p.Controls.Add(lblEtq);
        p.Controls.Add(lblTxt);
        p.Height = Math.Max(20, lblTxt.PreferredHeight);
        lblTxt.SizeChanged += (_, _) => p.Height = Math.Max(20, lblTxt.PreferredHeight);
        return p;
    }
}
