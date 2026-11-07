using System;
using System.Drawing;
using System.Windows.Forms;
using ETABSv1;
using NSR10.EtabsAdapter;

namespace NSR10.Plugin;

/// <summary>Formulario principal del plugin (no modal). Un TabControl con las 6 pestañas
/// del flujo NSR-10. Debe llamar a <see cref="cPluginCallback.Finish"/> al cerrarse,
/// si no ETABS queda colgado.</summary>
public sealed partial class FormPrincipal : Form
{
    private readonly cPluginCallback _callback;
    private readonly EstadoPlugin _estado;

    private TabControl _tabs = null!;
    private TabPage _tabSitio = null!, _tabCasos = null!, _tabModal = null!,
                    _tabFhe = null!, _tabIrreg = null!, _tabAjuste = null!;
    private Label _lblStatus = null!;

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
            SetStatus($"Modelo: {sesion.GetRutaModelo()}");
        }
        catch (Exception ex)
        {
            SetStatus("Error al inicializar: " + ex.Message, esError: true);
        }
    }

    private void ConstruirInterfaz()
    {
        Text = "NSR-10 ETABS — ajuste dinámico e irregularidades";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        ShowInTaskbar = true;
        ClientSize = new Size(1000, 640);
        MinimumSize = new Size(900, 560);
        Font = new Font("Segoe UI", 9f);

        TopMost = true;
        Shown += (_, _) => { TopMost = false; Activate(); BringToFront(); };

        _tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(12, 6) };
        _tabSitio = new TabPage("1. Sitio");
        _tabCasos = new TabPage("2. Casos");
        _tabModal = new TabPage("3. Modal");
        _tabFhe = new TabPage("4. FHE");
        _tabIrreg = new TabPage("5. Irregularidades");
        _tabAjuste = new TabPage("6. Ajuste");
        _tabs.TabPages.AddRange(new[] { _tabSitio, _tabCasos, _tabModal, _tabFhe, _tabIrreg, _tabAjuste });

        // Barra de status inferior (no StatusStrip porque el botón cerrar global lo deja feo).
        var panelStatus = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            BackColor = SystemColors.ControlLight,
        };
        _lblStatus = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 10, 0),
            Text = "Listo.",
        };
        panelStatus.Controls.Add(_lblStatus);

        Controls.Add(_tabs);
        Controls.Add(panelStatus);

        ConstruirPestañaSitio();
        ConstruirPestañaCasos();
        ConstruirPestañaModal();
        ConstruirPestañaFhe();
        ConstruirPestañaIrregularidades();
        ConstruirPestañaAjuste();

        _tabs.SelectedIndexChanged += (_, _) => PestañaCambiada();

        FormClosed += FormPrincipal_FormClosed;
    }

    private void PestañaCambiada()
    {
        // Las pestañas que necesitan datos frescos (modal, fhe, irreg, ajuste) se refrescan
        // cuando se seleccionan. Así evitamos llamar a ETABS innecesariamente.
        try
        {
            if (_tabs.SelectedTab == _tabModal) RefrescarPestaña_Modal();
            else if (_tabs.SelectedTab == _tabFhe) RefrescarPestaña_Fhe();
            else if (_tabs.SelectedTab == _tabIrreg) RefrescarPestaña_Irregularidades();
            else if (_tabs.SelectedTab == _tabAjuste) RefrescarPestaña_Ajuste();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, esError: true);
        }
    }

    private void SetStatus(string texto, bool esError = false)
    {
        _lblStatus.Text = texto;
        _lblStatus.ForeColor = esError ? Color.Firebrick : SystemColors.ControlText;
    }

    private void FormPrincipal_FormClosed(object? sender, FormClosedEventArgs e)
    {
        try { _estado.Sesion.Dispose(); } catch { /* best-effort */ }
        try { _callback.Finish(0); } catch { /* best-effort */ }
    }
}
