using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.Plugin;

public sealed partial class FormPrincipal
{
    private Label _lblAjusteDatos = null!, _lblAjusteFactor = null!;
    private Button _btnAplicarAjuste = null!, _btnReducir = null!;
    private TextBox _txtResumenAjuste = null!;

    private void ConstruirPestañaAjuste()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16),
            ColumnCount = 1, RowCount = 4,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblAjusteDatos = new Label
        {
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 9.5f),
        };
        root.Controls.Add(_lblAjusteDatos, 0, 0);

        _lblAjusteFactor = new Label
        {
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
        };
        root.Controls.Add(_lblAjusteFactor, 0, 1);

        var botones = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        _btnAplicarAjuste = new Button { Text = "Aplicar ajuste (incrementa SF)", AutoSize = true, Padding = new Padding(10, 4, 10, 4) };
        _btnAplicarAjuste.Click += (_, _) => AplicarAjusteConConfirmacion(reducir: false);
        _btnReducir = new Button { Text = "Reducir al mínimo (reduce SF)", AutoSize = true, Padding = new Padding(10, 4, 10, 4),
                                   Margin = new Padding(16, 3, 0, 3), ForeColor = Color.DarkBlue };
        _btnReducir.Click += (_, _) => AplicarAjusteConConfirmacion(reducir: true);
        botones.Controls.Add(_btnAplicarAjuste);
        botones.Controls.Add(_btnReducir);
        root.Controls.Add(botones, 0, 2);

        _txtResumenAjuste = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 9f), BackColor = SystemColors.Window,
        };
        root.Controls.Add(_txtResumenAjuste, 0, 3);

        _tabAjuste.Controls.Add(root);
    }

    private void RefrescarPestaña_Ajuste()
    {
        _lblAjusteDatos.Text = "";
        _lblAjusteFactor.Text = "";
        _btnAplicarAjuste.Enabled = false;
        _btnReducir.Enabled = false;

        if (_estado.Fhe is null)
        {
            _lblAjusteDatos.Text = "Calcula primero la FHE en la pestaña 4.";
            _lblAjusteDatos.ForeColor = Color.DarkOrange;
            return;
        }
        if (_estado.Irregularidades is null)
        {
            _lblAjusteDatos.Text = "Calcula primero las irregularidades en la pestaña 5.";
            _lblAjusteDatos.ForeColor = Color.DarkOrange;
            return;
        }
        if (string.IsNullOrEmpty(_estado.CasoRsX) || string.IsNullOrEmpty(_estado.CasoRsY))
        {
            _lblAjusteDatos.Text = "Selecciona los casos RS en X e Y en la pestaña 2.";
            _lblAjusteDatos.ForeColor = Color.DarkOrange;
            return;
        }

        try
        {
            var vdinX = _estado.Analisis.GetReaccionBase(_estado.CasoRsX).FxKn;
            var vdinY = _estado.Analisis.GetReaccionBase(_estado.CasoRsY).FyKn;
            var vsX = _estado.Fhe.X.VsKn;
            var vsY = _estado.Fhe.Y.VsKn;
            var r = AjusteDinamico.Calcular(vsX, vdinX, vsY, vdinY, _estado.Irregularidades.EsIrregular);

            _lblAjusteDatos.ForeColor = SystemColors.ControlText;
            _lblAjusteDatos.Text =
                $"Vs X = {vsX:F2} kN     V_din X = {vdinX:F2} kN     V_obj X ({r.X.PorcentajeObjetivo:P0}·Vs) = {r.X.VObjetivoKn:F2} kN\n" +
                $"Vs Y = {vsY:F2} kN     V_din Y = {vdinY:F2} kN     V_obj Y = {r.Y.VObjetivoKn:F2} kN";

            var fx = r.X.Factor; var fy = r.Y.Factor;
            string txtX = r.X.RequiereIncremento ? $"X: factor = {fx:F4} (REQUIERE INCREMENTO)"
                                                 : $"X: factor = {fx:F4} (cumple; reducción posible {fx:F3})";
            string txtY = r.Y.RequiereIncremento ? $"Y: factor = {fy:F4} (REQUIERE INCREMENTO)"
                                                 : $"Y: factor = {fy:F4} (cumple; reducción posible {fy:F3})";
            _lblAjusteFactor.Text = txtX + "     " + txtY;
            _lblAjusteFactor.ForeColor = (r.X.RequiereIncremento || r.Y.RequiereIncremento)
                ? Color.Firebrick : Color.DarkGreen;

            _btnAplicarAjuste.Enabled = (r.X.RequiereIncremento || r.Y.RequiereIncremento);
            _btnReducir.Enabled = (!r.X.RequiereIncremento && r.X.Factor < 0.999) ||
                                  (!r.Y.RequiereIncremento && r.Y.Factor < 0.999);
        }
        catch (Exception ex)
        {
            _lblAjusteDatos.Text = "Error al leer V_din: " + ex.Message;
            _lblAjusteDatos.ForeColor = Color.Firebrick;
        }
    }

    private void AplicarAjusteConConfirmacion(bool reducir)
    {
        if (_estado.Fhe is null || _estado.Irregularidades is null) return;
        if (string.IsNullOrEmpty(_estado.CasoRsX) || string.IsNullOrEmpty(_estado.CasoRsY)) return;

        string titulo = reducir ? "Reducir al mínimo" : "Aplicar ajuste dinámico";
        string msg = reducir
            ? "El plugin REDUCIRÁ los SF de los casos RS porque el dinámico supera el objetivo.\n\n" +
              "Esto desbloqueará el modelo (perdiendo resultados actuales), reescribirá los SF y " +
              "volverá a correr el análisis. Antes de hacerlo se creará un respaldo .EDB.\n\n¿Continuar?"
            : "El plugin INCREMENTARÁ los SF de los casos RS para cumplir A.5.4.5.\n\n" +
              "Esto desbloqueará el modelo (perdiendo resultados actuales), reescribirá los SF y " +
              "volverá a correr el análisis. Antes de hacerlo se creará un respaldo .EDB.\n\n¿Continuar?";
        var resp = MessageBox.Show(this, msg, titulo, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
        if (resp != DialogResult.OK) return;

        var solicitud = new SolicitudAjuste(
            CasoRsX: _estado.CasoRsX,
            CasoRsY: _estado.CasoRsY,
            VsXKn: _estado.Fhe.X.VsKn,
            VsYKn: _estado.Fhe.Y.VsKn,
            EsIrregular: _estado.Irregularidades.EsIrregular);

        try
        {
            Cursor = Cursors.WaitCursor;
            var resumen = reducir ? _estado.Ajuste.AplicarReduccion(solicitud)
                                  : _estado.Ajuste.AplicarIncremento(solicitud);
            _estado.Ajustado = resumen;
            MostrarResumen(resumen);
            SetStatus(resumen.SeAplicoEscritura
                ? $"Ajuste aplicado. Respaldo: {resumen.RutaRespaldoEdb}"
                : "No se requirió modificación del modelo.");
            RefrescarPestaña_Ajuste();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Error al aplicar el ajuste:\n\n" + ex.Message, titulo,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            SetStatus(ex.Message, esError: true);
        }
        finally { Cursor = Cursors.Default; }
    }

    private void MostrarResumen(ResumenAjuste r)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Resumen del ajuste A.5.4.5 ===");
        sb.AppendLine($"Es irregular: {r.Calculo.EsIrregular}   p = {(r.Calculo.EsIrregular ? 0.90 : 0.80):P0}   tol = {r.Calculo.Tolerancia:P2}");
        sb.AppendLine();
        sb.AppendLine($"X: Vs={r.Calculo.X.VsKn:F2}  V_din(antes)={r.Calculo.X.VdinKn:F2}  factor={r.Calculo.X.Factor:F4}  requiere={r.Calculo.X.RequiereIncremento}");
        sb.AppendLine($"Y: Vs={r.Calculo.Y.VsKn:F2}  V_din(antes)={r.Calculo.Y.VdinKn:F2}  factor={r.Calculo.Y.Factor:F4}  requiere={r.Calculo.Y.RequiereIncremento}");
        sb.AppendLine();
        if (!r.SeAplicoEscritura)
        {
            sb.AppendLine("No se escribió en el modelo (no se requería o fue reducción no solicitada).");
        }
        else
        {
            sb.AppendLine($"Respaldo: {r.RutaRespaldoEdb}");
            sb.AppendLine();
            sb.AppendLine("Casos modificados:");
            foreach (var c in r.CasosModificados)
            {
                sb.AppendLine($"  · {c.NombreCaso}  factor aplicado = {c.FactorAplicado:F6}" +
                              (c.TieneCargasEnAmbasDirecciones ? "  [U1+U2]" : ""));
                foreach (var l in c.Cargas)
                    sb.AppendLine($"       {l.Direccion}  SF: {l.SFAntes:F4} → {l.SFDespues:F4}");
            }
            sb.AppendLine();
            sb.AppendLine($"V_din después (re-análisis): X = {r.VdinXKnDespues:F2} kN, Y = {r.VdinYKnDespues:F2} kN");
        }
        if (r.Advertencias.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Advertencias:");
            foreach (var a in r.Advertencias) sb.AppendLine("  ⚠ " + a);
        }
        _txtResumenAjuste.Text = sb.ToString();
    }
}
