using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace NSR10.Plugin;

public sealed partial class FormPrincipal
{
    private DataGridView _dgvModal = null!;
    private Label _lblModalRes = null!;
    private Button _btnRefrescarModal = null!;

    private void ConstruirPestañaModal()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16),
            ColumnCount = 1, RowCount = 3,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));

        _btnRefrescarModal = new Button { Text = "Refrescar desde ETABS", AutoSize = true };
        _btnRefrescarModal.Click += (_, _) => RefrescarPestaña_Modal();
        root.Controls.Add(_btnRefrescarModal, 0, 0);

        _dgvModal = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false, ReadOnly = true,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
        };
        _dgvModal.Columns.Add("Modo", "#");
        _dgvModal.Columns.Add("T", "Período (s)");
        _dgvModal.Columns.Add("UX", "UX");
        _dgvModal.Columns.Add("UY", "UY");
        _dgvModal.Columns.Add("SumUX", "ΣUX");
        _dgvModal.Columns.Add("SumUY", "ΣUY");
        foreach (DataGridViewColumn c in _dgvModal.Columns)
            c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        root.Controls.Add(_dgvModal, 0, 1);

        _lblModalRes = new Label
        {
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(0, 10, 0, 0), Font = new Font("Segoe UI", 9f),
        };
        root.Controls.Add(_lblModalRes, 0, 2);

        _tabModal.Controls.Add(root);
    }

    private void RefrescarPestaña_Modal()
    {
        _dgvModal.Rows.Clear();
        _lblModalRes.Text = string.Empty;
        _lblModalRes.ForeColor = SystemColors.ControlText;

        if (!_estado.Analisis.HayResultados())
        {
            _lblModalRes.Text = "⚠ El modelo no está analizado. Corre el análisis en ETABS y vuelve.";
            _lblModalRes.ForeColor = Color.DarkOrange;
            return;
        }

        try
        {
            var modos = _estado.Analisis.GetParticipacionesModales(_estado.CasoModal);
            foreach (var m in modos)
                _dgvModal.Rows.Add(m.NumeroModo, m.PeriodoS.ToString("F4"),
                    m.UX.ToString("F4"), m.UY.ToString("F4"),
                    m.SumUX.ToString("F4"), m.SumUY.ToString("F4"));

            if (modos.Count == 0) { _lblModalRes.Text = "No hay modos."; return; }

            var tx = modos.OrderByDescending(m => m.UX).First();
            var ty = modos.OrderByDescending(m => m.UY).First();
            _estado.TModalX = tx.PeriodoS;
            _estado.TModalY = ty.PeriodoS;

            double sumX = modos.Last().SumUX;
            double sumY = modos.Last().SumUY;
            bool cumpleMasaX = sumX >= 0.9;
            bool cumpleMasaY = sumY >= 0.9;
            string vx = cumpleMasaX ? $"✓ ΣUX = {sumX:P1} ≥ 90 %"
                                    : $"⚠ ΣUX = {sumX:P1} < 90 % — aumenta modos (A.5.4.2)";
            string vy = cumpleMasaY ? $"✓ ΣUY = {sumY:P1} ≥ 90 %"
                                    : $"⚠ ΣUY = {sumY:P1} < 90 % — aumenta modos (A.5.4.2)";
            bool fallaMasa = !cumpleMasaX || !cumpleMasaY;
            _lblModalRes.ForeColor = fallaMasa ? Color.DarkOrange : Color.DarkGreen;
            _lblModalRes.Text =
                $"T fundamental X = {tx.PeriodoS:F4} s (modo {tx.NumeroModo}, UX={tx.UX:P2})\n" +
                $"T fundamental Y = {ty.PeriodoS:F4} s (modo {ty.NumeroModo}, UY={ty.UY:P2})\n" +
                vx + "   ·   " + vy;
        }
        catch (Exception ex)
        {
            _lblModalRes.Text = "Error: " + ex.Message;
            _lblModalRes.ForeColor = Color.Firebrick;
        }
    }
}
