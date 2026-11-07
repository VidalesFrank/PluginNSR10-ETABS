using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Plugin;

public sealed partial class FormPrincipal
{
    private Label _lblFheResumen = null!;
    private NumericUpDown _nudMasa = null!;
    private Button _btnCalcularFhe = null!;
    private DataGridView _dgvFhe = null!;

    private void ConstruirPestañaFhe()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16),
            ColumnCount = 2, RowCount = 4,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));

        root.Controls.Add(new Label { Text = "Masa sísmica (kg)", AutoSize = false, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        _nudMasa = new NumericUpDown { Dock = DockStyle.Left, Width = 180, Minimum = 0m, Maximum = 1_000_000_000m,
                                       DecimalPlaces = 1, Increment = 100m, ThousandsSeparator = true };
        _nudMasa.ValueChanged += (_, _) => _estado.MasaKg = (double)_nudMasa.Value;
        root.Controls.Add(_nudMasa, 1, 0);

        _btnCalcularFhe = new Button { Text = "Calcular FHE", AutoSize = true };
        _btnCalcularFhe.Click += (_, _) => CalcularFhe();
        root.Controls.Add(new Label { Text = "" }, 0, 1);
        root.Controls.Add(_btnCalcularFhe, 1, 1);

        _dgvFhe = new DataGridView
        {
            Dock = DockStyle.Fill, AutoGenerateColumns = false, ReadOnly = true,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
        };
        _dgvFhe.Columns.Add("Variable", "Variable");
        _dgvFhe.Columns.Add("Valor", "Valor");
        _dgvFhe.Columns.Add("Formula", "Fórmula / Referencia");
        _dgvFhe.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
        _dgvFhe.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
        _dgvFhe.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        root.SetColumnSpan(_dgvFhe, 2);
        root.Controls.Add(_dgvFhe, 0, 2);

        _lblFheResumen = new Label
        {
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold), Padding = new Padding(0, 10, 0, 0),
        };
        root.SetColumnSpan(_lblFheResumen, 2);
        root.Controls.Add(_lblFheResumen, 0, 3);

        _tabFhe.Controls.Add(root);
    }

    private void RefrescarPestaña_Fhe()
    {
        // Prellenar masa desde Mass Summary by Story si no hay un valor manual aún.
        if (_estado.MasaKg <= 0)
        {
            try
            {
                var masas = _estado.Tablas.GetMassSummaryByStory();
                if (masas.Count > 0)
                    _estado.MasaKg = masas.Sum(m => m.MasaXKg);
            }
            catch { /* best-effort */ }
        }
        _nudMasa.Value = (decimal)Math.Max(0, _estado.MasaKg);
    }

    private void CalcularFhe()
    {
        var sitio = _estado.ConstruirSitio();
        if (sitio is null) { SetStatus("Define el municipio en la pestaña Sitio.", esError: true); return; }
        if (_estado.Suelo == TipoSuelo.F)
        {
            SetStatus("Perfil F: requiere estudio A.2.10. No se puede calcular automáticamente.", esError: true);
            return;
        }
        if (_estado.TModalX <= 0 || _estado.TModalY <= 0)
        {
            SetStatus("Primero refresca la pestaña Modal para obtener T fundamental X y Y.", esError: true);
            return;
        }

        try
        {
            var esp = Espectro.Calcular(sitio);
            var per = PeriodoAproximado.Calcular(sitio, esp, _estado.TModalX, _estado.TModalY);
            var fhe = Fhe.Calcular(esp, per, _estado.MasaKg, _estado.OpcionT);
            _estado.Espectro = esp;
            _estado.Periodo = per;
            _estado.Fhe = fhe;

            _dgvFhe.Rows.Clear();
            Fila("Fa", $"{esp.Fa:F3}", "Tabla A.2.4-3 con interpolación");
            Fila("Fv", $"{esp.Fv:F3}", "Tabla A.2.4-4 con interpolación");
            Fila("I",  $"{sitio.I:F2}", "Grupo de uso A.2.5-1");
            Fila("Tc", $"{esp.Tc:F5} s", "0.48·Av·Fv / (Aa·Fa)   A.2.6");
            Fila("TL", $"{esp.TL:F3} s", "2.4·Fv   A.2.6");
            Fila("Meseta Sa", $"{esp.MesetaSa:F4} g", "2.5·Aa·Fa·I   A.2.6");
            Fila("Ta", $"{per.Ta:F4} s", $"Ct·hn^α = {sitio.Sistema.Ct}·{sitio.HnMetros:F2}^{sitio.Sistema.Alpha}  A.4.2-1");
            Fila("Cu", $"{per.Cu:F3}", "max(1.75 − 1.2·Av·Fv ; 1.20)  A.4.2-2");
            Fila("Cu·Ta", $"{per.CuTa:F4} s", "A.4.2");
            Fila("T modal X", $"{per.TModalX:F4} s", "Máxima participación UX");
            Fila("T modal Y", $"{per.TModalY:F4} s", "Máxima participación UY");
            Fila("T def X", $"{per.TDefX:F4} s", "min(T_modal_X, Cu·Ta)");
            Fila("T def Y", $"{per.TDefY:F4} s", "min(T_modal_Y, Cu·Ta)");
            Fila("Sa(T def X)", $"{Espectro.Sa(per.TDefX, esp):F4} g", "A.2.6");
            Fila("Sa(T def Y)", $"{Espectro.Sa(per.TDefY, esp):F4} g", "A.2.6");
            Fila("Sa(T modal X)", $"{Espectro.Sa(per.TModalX, esp):F4} g", "Referencia");
            Fila("Sa(T modal Y)", $"{Espectro.Sa(per.TModalY, esp):F4} g", "Referencia");
            Fila("k(T def X)", $"{PeriodoAproximado.K(per.TDefX):F4}", "A.4.3-3");
            Fila("k(T def Y)", $"{PeriodoAproximado.K(per.TDefY):F4}", "A.4.3-3");
            Fila("Masa", $"{_estado.MasaKg:N1} kg", "Mass Summary by Story (editable)");
            Fila("Vs X", $"{fhe.X.VsKn:F2} kN", "Sa(T)·g·M   A.4.3");
            Fila("Vs Y", $"{fhe.Y.VsKn:F2} kN", "Sa(T)·g·M   A.4.3");

            _lblFheResumen.Text = $"Vs X = {fhe.X.VsKn:F2} kN     Vs Y = {fhe.Y.VsKn:F2} kN";
            _lblFheResumen.ForeColor = Color.DarkGreen;
            SetStatus("FHE calculado.");
        }
        catch (Exception ex)
        {
            SetStatus("Error al calcular FHE: " + ex.Message, esError: true);
        }
    }

    private void Fila(string v, string val, string formula) => _dgvFhe.Rows.Add(v, val, formula);
}
