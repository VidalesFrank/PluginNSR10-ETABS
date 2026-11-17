using System;
using System.Drawing;
using System.Windows.Forms;
using ETABSv1;
using NSR10.EtabsAdapter;
using NSR10.Plugin.UI;

namespace NSR10.Plugin;

/// <summary>Formulario principal del plugin (no modal). Un TabControl con las 7 pestañas
/// del flujo NSR-10 (0.Resumen + las 6 originales). Debe llamar a
/// <see cref="cPluginCallback.Finish"/> al cerrarse, si no ETABS queda colgado.</summary>
public sealed partial class FormPrincipal : Form
{
    private readonly cPluginCallback _callback;
    private readonly EstadoPlugin _estado;

    private TabControl _tabs = null!;
    private TabPage _tabResumen = null!, _tabSitio = null!, _tabCasos = null!, _tabModal = null!,
                    _tabFhe = null!, _tabIrreg = null!, _tabAjuste = null!, _tabRecom = null!;
    private Label _lblStatus = null!;
    private Panel _panelStatus = null!;

    public FormPrincipal(cSapModel modelo, cPluginCallback callback)
    {
        _callback = callback ?? throw new ArgumentNullException(nameof(callback));
        var sesion = new EtabsSession(modelo);
        _estado = new EstadoPlugin(sesion);

        ConstruirInterfaz();
        try
        {
            _estado.Pisos = _estado.Modelo.ListarPisos();
            _estado.CasosDetectados = _estado.Casos.ListarCasos();
            if (_estado.Pisos.Count > 0)
            {
                _estado.PisoBase = _estado.Pisos.First().Nombre;      // más bajo
                _estado.HnMetros = _estado.Pisos.Last().Elevacion
                                   - _estado.Pisos.First().Elevacion;
            }
            PoblarPestaña_Sitio();
            PoblarPestaña_Casos();
            RefrescarPestaña_Resumen();
            SetStatus($"Modelo: {sesion.GetRutaModelo()}");
        }
        catch (Exception ex)
        {
            SetStatus("Error al inicializar: " + ex.Message, esError: true);
        }
    }

    private void ConstruirInterfaz()
    {
        Text = "NSR-10 ETABS — análisis sísmico y ajuste dinámico";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        ShowInTaskbar = true;
        ClientSize = new Size(1120, 720);
        MinimumSize = new Size(980, 620);
        Font = Tema.Cuerpo;
        BackColor = Tema.Fondo;

        TopMost = true;
        Shown += (_, _) => { TopMost = false; Activate(); BringToFront(); };

        _tabs = new TabControl
        {
            Dock = DockStyle.Fill, Padding = new Point(14, 7),
            Appearance = TabAppearance.Normal,
            SizeMode = TabSizeMode.Normal,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
        };
        _tabResumen = new TabPage("  Resumen  ");
        _tabSitio   = new TabPage("  1 · Sitio  ");
        _tabCasos   = new TabPage("  2 · Casos  ");
        _tabModal   = new TabPage("  3 · Modal  ");
        _tabFhe     = new TabPage("  4 · FHE  ");
        _tabIrreg   = new TabPage("  5 · Irregularidades  ");
        _tabAjuste  = new TabPage("  6 · Ajuste  ");
        _tabRecom   = new TabPage("  Recomendaciones  ");
        _tabs.TabPages.AddRange(new[] { _tabResumen, _tabSitio, _tabCasos, _tabModal,
                                        _tabFhe, _tabIrreg, _tabAjuste, _tabRecom });

        // Barra de status inferior.
        _panelStatus = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 26,
            BackColor = Tema.FondoTarjeta,
        };
        _lblStatus = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 12, 0),
            Text = "Listo.",
            Font = Tema.Pequeno,
            ForeColor = Tema.TextoSuave,
        };
        _panelStatus.Controls.Add(_lblStatus);

        Controls.Add(_tabs);
        Controls.Add(_panelStatus);

        ConstruirPestañaResumen();
        ConstruirPestañaSitio();
        ConstruirPestañaCasos();
        ConstruirPestañaModal();
        ConstruirPestañaFhe();
        ConstruirPestañaIrregularidades();
        ConstruirPestañaAjuste();
        ConstruirPestañaRecomendaciones();

        _tabs.SelectedIndexChanged += (_, _) => PestañaCambiada();

        FormClosed += FormPrincipal_FormClosed;
    }

    private void PestañaCambiada()
    {
        // Las pestañas que necesitan datos frescos se refrescan al seleccionarse. Así
        // evitamos golpear la API COM cuando el usuario solo mira el dashboard.
        try
        {
            if      (_tabs.SelectedTab == _tabResumen) RefrescarPestaña_Resumen();
            else if (_tabs.SelectedTab == _tabModal)   RefrescarPestaña_Modal();
            else if (_tabs.SelectedTab == _tabFhe)     RefrescarPestaña_Fhe();
            else if (_tabs.SelectedTab == _tabIrreg)   RefrescarPestaña_Irregularidades();
            else if (_tabs.SelectedTab == _tabAjuste)  RefrescarPestaña_Ajuste();
            else if (_tabs.SelectedTab == _tabRecom)   RefrescarPestaña_Recomendaciones();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, esError: true);
        }
    }

    private void SetStatus(string texto, bool esError = false)
    {
        _lblStatus.Text = texto;
        _lblStatus.ForeColor = esError ? Tema.Error : Tema.TextoSuave;
    }

    private void FormPrincipal_FormClosed(object? sender, FormClosedEventArgs e)
    {
        try { _estado.Sesion.Dispose(); } catch { /* best-effort */ }
        try { _callback.Finish(0); } catch { /* best-effort */ }
    }
}
