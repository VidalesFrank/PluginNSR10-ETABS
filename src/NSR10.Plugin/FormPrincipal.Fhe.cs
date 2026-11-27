using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Modelos;
using NSR10.Plugin.UI;

namespace NSR10.Plugin;

public sealed partial class FormPrincipal
{
    private Label _lblFheResumen = null!;
    private NumericUpDown _nudMasa = null!;
    private Button _btnCalcularFhe = null!;
    private DataGridView _dgvFhe = null!;
    private GraficoEspectro _graficoEspectro = null!;

    private ComboBox _cbFuenteMasa = null!;
    private Button _btnLeerMasa = null!;

    private const string FuenteAuto = "(Automática) Mass Summary by Story";

    private void ConstruirPestañaFhe()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16),
            ColumnCount = 2, RowCount = 5,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));   // fuente masa
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));   // masa
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));   // botón calcular
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // grid
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));   // resumen

        // Fila: Fuente de masa
        root.Controls.Add(new Label
        {
            Text = "Fuente de masa",
            AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
        }, 0, 0);
        var panelFuente = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        _cbFuenteMasa = new ComboBox
        {
            Width = 420, DropDownStyle = ComboBoxStyle.DropDownList,
        };
        _cbFuenteMasa.SelectedIndexChanged += (_, _) => FuenteMasaCambio();
        _btnLeerMasa = new Button { Text = "Leer masa", AutoSize = true, Margin = new Padding(8, 3, 0, 3) };
        _btnLeerMasa.Click += (_, _) => LeerMasaDesdeFuente();
        panelFuente.Controls.Add(_cbFuenteMasa);
        panelFuente.Controls.Add(_btnLeerMasa);
        root.Controls.Add(panelFuente, 1, 0);

        // Fila: Masa editable
        root.Controls.Add(new Label
        {
            Text = "Masa sísmica (kg)",
            AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
        }, 0, 1);
        _nudMasa = new NumericUpDown
        {
            Dock = DockStyle.Left, Width = 200, Minimum = 0m, Maximum = 1_000_000_000m,
            DecimalPlaces = 1, Increment = 100m, ThousandsSeparator = true,
        };
        _nudMasa.ValueChanged += (_, _) => _estado.MasaKg = (double)_nudMasa.Value;
        root.Controls.Add(_nudMasa, 1, 1);

        // Fila: Botón calcular
        _btnCalcularFhe = new Button { Text = "Calcular FHE", AutoSize = true };
        _btnCalcularFhe.Click += (_, _) => CalcularFhe();
        root.Controls.Add(new Label(), 0, 2);
        root.Controls.Add(_btnCalcularFhe, 1, 2);

        // Grid + gráfico lado a lado.
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill, Orientation = Orientation.Vertical,
            SplitterDistance = 540,
        };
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
        split.Panel1.Controls.Add(_dgvFhe);

        var panelGraf = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        var tarjGraf = new Tarjeta
        {
            Dock = DockStyle.Fill,
            Titulo = "Espectro elástico Sa(T)",
            Subtitulo = "NSR-10 A.2.6 — marcadores en Tc, TL, Ta, Cu·Ta, T_modal, T_def",
            AcentoBarra = Tema.Primario, Padding = new Padding(10, 48, 10, 10),
        };
        _graficoEspectro = new GraficoEspectro { Dock = DockStyle.Fill };
        tarjGraf.Controls.Add(_graficoEspectro);
        panelGraf.Controls.Add(tarjGraf);
        split.Panel2.Controls.Add(panelGraf);

        root.SetColumnSpan(split, 2);
        root.Controls.Add(split, 0, 3);

        // Resumen
        _lblFheResumen = new Label
        {
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold), Padding = new Padding(0, 10, 0, 0),
        };
        root.SetColumnSpan(_lblFheResumen, 2);
        root.Controls.Add(_lblFheResumen, 0, 4);

        _tabFhe.Controls.Add(root);
    }

    private void RefrescarPestaña_Fhe()
    {
        // Rellena el combo de fuente de masa si está vacío.
        if (_cbFuenteMasa.Items.Count == 0)
        {
            _cbFuenteMasa.BeginUpdate();
            _cbFuenteMasa.Items.Add(FuenteAuto);
            // Casos estáticos (los que pueden representar peso sísmico).
            foreach (var c in _estado.CasosDetectados)
                if (c.TipoCrudoApi == ETABSv1.eLoadCaseType.LinearStatic
                    || c.TipoCrudoApi == ETABSv1.eLoadCaseType.NonlinearStatic)
                    _cbFuenteMasa.Items.Add($"Caso: {c.Nombre}");
            // Combinaciones
            try
            {
                if (_estado.Combinaciones.Count == 0)
                    _estado.Combinaciones = _estado.Casos.ListarCombinaciones();
            }
            catch { /* best-effort */ }
            foreach (var combo in _estado.Combinaciones)
                _cbFuenteMasa.Items.Add($"Combo: {combo}");
            _cbFuenteMasa.SelectedIndex = 0;
            _cbFuenteMasa.EndUpdate();
        }

        // Prellenar masa automática una sola vez si no hay valor manual.
        if (_estado.MasaKg <= 0 && _cbFuenteMasa.SelectedIndex == 0)
        {
            try
            {
                _estado.Tablas.Helper.InvalidarCache();
                var masas = _estado.Tablas.GetMassSummaryByStory();
                if (masas.Count > 0) _estado.MasaKg = masas.Sum(m => m.MasaXKg);
            }
            catch { /* best-effort */ }
        }
        _nudMasa.Value = (decimal)Math.Max(0, _estado.MasaKg);

        // Pre-visualización: si el sitio está definido podemos dibujar el espectro de una vez,
        // aunque el ingeniero todavía no haya pulsado "Calcular FHE".
        if (_graficoEspectro is not null)
        {
            try
            {
                var sitio = _estado.ConstruirSitio();
                if (sitio is not null && _estado.Suelo != TipoSuelo.F)
                    _graficoEspectro.Configurar(Espectro.Calcular(sitio), _estado.Periodo);
            }
            catch { /* best-effort */ }
        }
    }

    private void FuenteMasaCambio()
    {
        if (_cbFuenteMasa.SelectedItem is not string s) return;
        if (s == FuenteAuto)
        {
            _estado.FuenteMasaNombre = null;
            _estado.FuenteMasaEsCombo = false;
        }
        else if (s.StartsWith("Caso: "))
        {
            _estado.FuenteMasaNombre = s.Substring("Caso: ".Length);
            _estado.FuenteMasaEsCombo = false;
        }
        else if (s.StartsWith("Combo: "))
        {
            _estado.FuenteMasaNombre = s.Substring("Combo: ".Length);
            _estado.FuenteMasaEsCombo = true;
        }
    }

    private void LeerMasaDesdeFuente()
    {
        try
        {
            if (string.IsNullOrEmpty(_estado.FuenteMasaNombre))
            {
                var masas = _estado.Tablas.GetMassSummaryByStory();
                if (masas.Count == 0)
                    throw new InvalidOperationException("Mass Summary by Story no disponible.");
                _estado.MasaKg = masas.Sum(m => m.MasaXKg);
                SetStatus($"Masa automática: {_estado.MasaKg:N1} kg desde Mass Summary by Story.");
            }
            else
            {
                Cursor = Cursors.WaitCursor;
                double m = _estado.Analisis.GetMasaKgDesdeCasoOCombo(
                    _estado.FuenteMasaNombre, _estado.FuenteMasaEsCombo);
                _estado.MasaKg = m;
                string tipo = _estado.FuenteMasaEsCombo ? "combo" : "caso";
                SetStatus($"Masa desde {tipo} '{_estado.FuenteMasaNombre}': " +
                          $"{m:N1} kg (W = {m * 9.81 / 1000.0:N2} kN).");
            }
            _nudMasa.Value = (decimal)Math.Max(0, _estado.MasaKg);
        }
        catch (Exception ex)
        {
            SetStatus("Error al leer masa: " + ex.Message, esError: true);
        }
        finally { Cursor = Cursors.Default; }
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
            var fhe = NSR10.Core.Fhe.Calcular(esp, per, _estado.MasaKg, _estado.OpcionT);
            _estado.Espectro = esp;
            _estado.Periodo = per;
            _estado.Fhe = fhe;

            _dgvFhe.Rows.Clear();
            Fila("Fa", $"{esp.Fa:F3}", "Tabla A.2.4-3 con interpolación");
            Fila("Fv", $"{esp.Fv:F3}", "Tabla A.2.4-4 con interpolación");
            Fila("I", $"{sitio.I:F2}", "Grupo de uso A.2.5-1");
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
            string origen = string.IsNullOrEmpty(_estado.FuenteMasaNombre)
                ? "Mass Summary by Story"
                : $"{(_estado.FuenteMasaEsCombo ? "Combo" : "Caso")}: {_estado.FuenteMasaNombre}  (|FZ|/g)";
            Fila("Masa", $"{_estado.MasaKg:N1} kg", origen);
            Fila("Peso W", $"{_estado.MasaKg * 9.81 / 1000.0:N2} kN", "W = M·g");
            Fila("Vs X", $"{fhe.X.VsKn:F2} kN", "Sa(T)·g·M   A.4.3");
            Fila("Vs Y", $"{fhe.Y.VsKn:F2} kN", "Sa(T)·g·M   A.4.3");

            // Veredicto explícito T modal vs Cu·Ta (NSR-10 A.4.2): si T modal supera Cu·Ta,
            // el motor tomó Cu·Ta — hay que informarlo al usuario.
            string veredictoTx = per.TModalX > per.CuTa
                ? $"⚠ T modal X ({per.TModalX:F3}) > Cu·Ta ({per.CuTa:F3}) — se usó Cu·Ta"
                : $"✓ T def X = T modal X ({per.TModalX:F3}) ≤ Cu·Ta";
            string veredictoTy = per.TModalY > per.CuTa
                ? $"⚠ T modal Y ({per.TModalY:F3}) > Cu·Ta ({per.CuTa:F3}) — se usó Cu·Ta"
                : $"✓ T def Y = T modal Y ({per.TModalY:F3}) ≤ Cu·Ta";
            bool algunoLimitado = per.TModalX > per.CuTa || per.TModalY > per.CuTa;

            _lblFheResumen.Text = $"Vs X = {fhe.X.VsKn:F2} kN     Vs Y = {fhe.Y.VsKn:F2} kN     " +
                                  $"W = {_estado.MasaKg * 9.81 / 1000.0:N2} kN\n" +
                                  veredictoTx + "   ·   " + veredictoTy;
            _lblFheResumen.ForeColor = algunoLimitado ? Color.DarkOrange : Color.DarkGreen;
            _graficoEspectro.Configurar(esp, per);
            SetStatus("FHE calculado.");
        }
        catch (Exception ex)
        {
            SetStatus("Error al calcular FHE: " + ex.Message, esError: true);
        }
    }

    private void Fila(string v, string val, string formula) => _dgvFhe.Rows.Add(v, val, formula);
}
