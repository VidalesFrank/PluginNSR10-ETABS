using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter;

namespace NSR10.Plugin;

public sealed partial class FormPrincipal
{
    private DataGridView _dgvIrreg = null!;
    private Label _lblIrregRes = null!;
    private ComboBox _cbCasoIrreg = null!;
    private Button _btnRecalcularIrreg = null!;

    private void ConstruirPestañaIrregularidades()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16),
            ColumnCount = 2, RowCount = 3,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));

        root.Controls.Add(new Label { Text = "Caso para detección auto", AutoSize = false, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        _cbCasoIrreg = new ComboBox { Dock = DockStyle.Left, Width = 320, DropDownStyle = ComboBoxStyle.DropDownList };
        root.Controls.Add(_cbCasoIrreg, 1, 0);

        _dgvIrreg = new DataGridView
        {
            Dock = DockStyle.Fill, AutoGenerateColumns = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
        };
        _dgvIrreg.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "Codigo", HeaderText = "Código", ReadOnly = true });
        _dgvIrreg.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "Descripcion", HeaderText = "Descripción", ReadOnly = true,
              AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _dgvIrreg.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "Phi", HeaderText = "φ", ReadOnly = true });
        _dgvIrreg.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "Modo", HeaderText = "Modo", ReadOnly = true });
        _dgvIrreg.Columns.Add(new DataGridViewCheckBoxColumn
            { Name = "Presente", HeaderText = "Presente" });
        _dgvIrreg.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "Nota", HeaderText = "Nota / Detalle" });
        _dgvIrreg.CellValueChanged += (_, _) => RecalcularPhi();
        _dgvIrreg.CurrentCellDirtyStateChanged += (_, _) => {
            if (_dgvIrreg.IsCurrentCellDirty) _dgvIrreg.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        root.SetColumnSpan(_dgvIrreg, 2);
        root.Controls.Add(_dgvIrreg, 0, 1);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        _btnRecalcularIrreg = new Button { Text = "Refrescar detección automática", AutoSize = true };
        _btnRecalcularIrreg.Click += (_, _) => RefrescarPestaña_Irregularidades();
        footer.Controls.Add(_btnRecalcularIrreg);

        _lblIrregRes = new Label
        {
            AutoSize = true, Margin = new Padding(20, 6, 0, 0),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
        };
        footer.Controls.Add(_lblIrregRes);
        root.SetColumnSpan(footer, 2);
        root.Controls.Add(footer, 0, 2);

        _tabIrreg.Controls.Add(root);
    }

    private IReadOnlyList<DefinicionIrregularidad>? _ordenCatalogo;

    private void RefrescarPestaña_Irregularidades()
    {
        // Poblar combo de casos (todos los Quake y RS; el usuario elige para derivas/rigidez).
        _cbCasoIrreg.BeginUpdate();
        _cbCasoIrreg.Items.Clear();
        foreach (var c in _estado.CasosDetectados)
            if (c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.Espectral ||
                c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.EstaticoSismico)
                _cbCasoIrreg.Items.Add(c.Nombre);
        if (_cbCasoIrreg.Items.Count > 0 && _cbCasoIrreg.SelectedIndex < 0)
            _cbCasoIrreg.SelectedIndex = 0;
        _cbCasoIrreg.EndUpdate();

        if (_dgvIrreg.Rows.Count == 0) PoblarFilasCatalogo();

        // Detección automática a partir de las tablas filtradas por el caso elegido.
        var casoFiltro = _cbCasoIrreg.SelectedItem as string;
        var autoMap = new Dictionary<CodigoIrregularidad, (bool presente, string nota)>();

        try
        {
            if (!string.IsNullOrEmpty(casoFiltro))
            {
                var driftFilas = _estado.Tablas.GetMaxOverAvgDrifts()
                    .Where(d => string.Equals(d.Caso, casoFiltro, StringComparison.OrdinalIgnoreCase));
                var (r1aP, r1bP) = DetectorAutomatico.DetectarTorsionales(
                    AdaptadorIrregularidades.ADriftInputs(driftFilas));
                if (r1aP is not null) autoMap[CodigoIrregularidad.Irreg_1aP] = (true, r1aP.Evaluacion.Nota ?? "");
                if (r1bP is not null) autoMap[CodigoIrregularidad.Irreg_1bP] = (true, r1bP.Evaluacion.Nota ?? "");

                var rigidezFilas = _estado.Tablas.GetStoryStiffness()
                    .Where(r => string.Equals(r.Caso, casoFiltro, StringComparison.OrdinalIgnoreCase));
                var rigidezInputs = AdaptadorIrregularidades.ARigidezInputs(rigidezFilas).ToList();
                var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
                    .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
                rigidezInputs.Sort((a, b) => Clave(a.Piso).CompareTo(Clave(b.Piso)));
                int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;
                var (r1aA, r1bA) = DetectorAutomatico.DetectarPisoFlexible(rigidezInputs);
                if (r1aA is not null) autoMap[CodigoIrregularidad.Irreg_1aA] = (true, r1aA.Evaluacion.Nota ?? "");
                if (r1bA is not null) autoMap[CodigoIrregularidad.Irreg_1bA] = (true, r1bA.Evaluacion.Nota ?? "");
            }

            var masasFilas = _estado.Tablas.GetMassSummaryByStory();
            var masas = AdaptadorIrregularidades.AMasaInputsX(masasFilas).ToList();
            var pisoOrdenM = _estado.Pisos.Select((p, i) => (p.Nombre, i))
                .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
            masas.Sort((a, b) =>
                (pisoOrdenM.TryGetValue(a.Piso, out var ia) ? ia : int.MaxValue)
                .CompareTo(pisoOrdenM.TryGetValue(b.Piso, out var ib) ? ib : int.MaxValue));
            var r2A = DetectorAutomatico.DetectarMasaDispar(masas);
            if (r2A is not null) autoMap[CodigoIrregularidad.Irreg_2A] = (true, r2A.Evaluacion.Nota ?? "");
        }
        catch (Exception ex)
        {
            SetStatus("Advertencia al leer tablas de irregularidad: " + ex.Message, esError: true);
        }

        // Aplicar al grid.
        foreach (DataGridViewRow fila in _dgvIrreg.Rows)
        {
            var codigo = (CodigoIrregularidad)fila.Tag!;
            if (autoMap.TryGetValue(codigo, out var auto))
            {
                fila.Cells["Presente"].Value = true;
                fila.Cells["Nota"].Value = auto.nota;
            }
        }
        RecalcularPhi();
    }

    private void PoblarFilasCatalogo()
    {
        _ordenCatalogo = Irregularidades.Catalogo;
        foreach (var def in _ordenCatalogo)
        {
            int idx = _dgvIrreg.Rows.Add(def.Codigo.ToString().Replace("Irreg_", ""), def.Descripcion,
                def.Phi.ToString("F2"), def.Modo.ToString(), false, "");
            _dgvIrreg.Rows[idx].Tag = def.Codigo;
        }
    }

    private void RecalcularPhi()
    {
        if (_ordenCatalogo is null) return;
        var evaluaciones = new List<EvaluacionIrregularidad>();
        foreach (DataGridViewRow fila in _dgvIrreg.Rows)
        {
            if (fila.Tag is not CodigoIrregularidad cod) continue;
            bool presente = fila.Cells["Presente"].Value is bool b && b;
            string? nota = fila.Cells["Nota"].Value as string;
            evaluaciones.Add(new EvaluacionIrregularidad(
                Irregularidades.Definicion(cod), presente, string.IsNullOrWhiteSpace(nota) ? null : nota));
        }
        var r = Irregularidades.Calcular(evaluaciones, _estado.R0);
        _estado.Irregularidades = r;
        _lblIrregRes.Text = $"φp = {r.PhiP:F2}   φa = {r.PhiA:F2}   φr = {r.PhiR:F2}   " +
                            $"R = φa·φp·φr·R0 = {r.R:F3}   " +
                            (r.EsIrregular ? "→ IRREGULAR (p=0.90)" : "→ regular (p=0.80)");
        _lblIrregRes.ForeColor = r.EsIrregular ? Color.DarkOrange : Color.DarkGreen;
    }
}
