using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.Plugin;

public sealed partial class FormPrincipal
{
    private DataGridView _dgvCasos = null!;
    private ComboBox _cbCasoModal = null!, _cbCasoRsX = null!, _cbCasoRsY = null!;
    private Label _lblAyudaCasos = null!;

    private void ConstruirPestañaCasos()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 3,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 170));

        _lblAyudaCasos = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Confirma qué casos modal y espectrales se usan en X e Y. " +
                   "La detección automática identifica los tipos; tú decides el mapeo a direcciones.",
            ForeColor = Color.DimGray,
        };
        root.Controls.Add(_lblAyudaCasos, 0, 0);

        _dgvCasos = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            BackgroundColor = SystemColors.Window,
        };
        _dgvCasos.Columns.Add("Nombre", "Caso");
        _dgvCasos.Columns.Add("Tipo", "Clasificación");
        _dgvCasos.Columns.Add("Detalle", "Detalle");
        _dgvCasos.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
        _dgvCasos.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
        _dgvCasos.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        root.Controls.Add(_dgvCasos, 0, 1);

        var sel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4,
            Padding = new Padding(0, 16, 0, 0),
        };
        sel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        sel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++) sel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        sel.Controls.Add(new Label { Text = "Caso modal", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        _cbCasoModal = ComboCaso();
        _cbCasoModal.SelectedIndexChanged += (_, _) => { _estado.CasoModal = _cbCasoModal.SelectedItem as string; MarcarConfigSucia(); };
        sel.Controls.Add(_cbCasoModal, 1, 0);

        sel.Controls.Add(new Label { Text = "Caso RS en X", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        _cbCasoRsX = ComboCaso();
        _cbCasoRsX.SelectedIndexChanged += (_, _) => { _estado.CasoRsX = _cbCasoRsX.SelectedItem as string; MarcarConfigSucia(); };
        sel.Controls.Add(_cbCasoRsX, 1, 1);

        sel.Controls.Add(new Label { Text = "Caso RS en Y", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        _cbCasoRsY = ComboCaso();
        _cbCasoRsY.SelectedIndexChanged += (_, _) => { _estado.CasoRsY = _cbCasoRsY.SelectedItem as string; MarcarConfigSucia(); };
        sel.Controls.Add(_cbCasoRsY, 1, 2);

        root.Controls.Add(sel, 0, 2);
        _tabCasos.Controls.Add(root);
    }

    private static ComboBox ComboCaso() => new ComboBox
    {
        Dock = DockStyle.Left, Width = 320, DropDownStyle = ComboBoxStyle.DropDownList,
    };

    private void PoblarPestaña_Casos()
    {
        _dgvCasos.Rows.Clear();
        foreach (var c in _estado.CasosDetectados)
        {
            string detalle = c.Tipo == TipoCaso.Espectral && c.Cargas is { Count: > 0 }
                ? string.Join(", ", c.Cargas.Select(l => $"{l.Direccion}:SF={l.FactorEscala}"))
                : "";
            _dgvCasos.Rows.Add(c.Nombre, c.Tipo.ToString(), detalle);
        }

        _cbCasoModal.Items.Clear();
        _cbCasoRsX.Items.Clear();
        _cbCasoRsY.Items.Clear();
        foreach (var c in _estado.CasosDetectados)
        {
            if (c.Tipo == TipoCaso.Modal) _cbCasoModal.Items.Add(c.Nombre);
            if (c.Tipo == TipoCaso.Espectral)
            {
                _cbCasoRsX.Items.Add(c.Nombre);
                _cbCasoRsY.Items.Add(c.Nombre);
            }
        }
        if (_cbCasoModal.Items.Count > 0) _cbCasoModal.SelectedIndex = 0;
        if (_cbCasoRsX.Items.Count > 0) _cbCasoRsX.SelectedIndex = 0;
        if (_cbCasoRsY.Items.Count > 0)
            _cbCasoRsY.SelectedIndex = _cbCasoRsY.Items.Count > 1 ? 1 : 0;
    }
}
