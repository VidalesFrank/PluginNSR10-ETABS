using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter;
using NSR10.Plugin.UI;

namespace NSR10.Plugin;

public sealed partial class FormPrincipal
{
    private DataGridView _dgvIrreg = null!;
    private DataGridView _dgvDetalle = null!;
    private Label _lblIrregRes = null!;
    private Label _lblDetalleTitulo = null!;
    private Label _lblIrregAviso = null!;
    private ComboBox _cbCasoIrreg = null!;
    private Button _btnRecalcularIrreg = null!;
    private GraficoPerfil _graficoPerfilIrreg = null!;
    private bool _refrescandoIrreg;

    private void ConstruirPestañaIrregularidades()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16),
            ColumnCount = 2, RowCount = 4,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));

        root.Controls.Add(new Label { Text = "Caso para detección auto", AutoSize = false, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        _cbCasoIrreg = new ComboBox { Dock = DockStyle.Left, Width = 320, DropDownStyle = ComboBoxStyle.DropDownList };
        _cbCasoIrreg.SelectedIndexChanged += (_, _) =>
        {
            if (_refrescandoIrreg) return;
            RefrescarPestaña_Irregularidades();
        };
        root.Controls.Add(_cbCasoIrreg, 1, 0);

        _lblIrregAviso = new Label
        {
            AutoSize = false, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DarkOrange,
            Font = new Font("Segoe UI", 9f, FontStyle.Italic),
        };
        root.SetColumnSpan(_lblIrregAviso, 2);
        root.Controls.Add(_lblIrregAviso, 0, 1);

        // SplitContainer: arriba la lista general; abajo el detalle de la fila seleccionada.
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill, Orientation = Orientation.Horizontal,
            SplitterDistance = 320, FixedPanel = FixedPanel.Panel2,
        };

        _dgvIrreg = new DataGridView
        {
            Dock = DockStyle.Fill, AutoGenerateColumns = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        _dgvIrreg.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "Codigo", HeaderText = "Código", ReadOnly = true, Width = 70 });
        _dgvIrreg.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "Descripcion", HeaderText = "Descripción", ReadOnly = true,
              AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _dgvIrreg.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "Phi", HeaderText = "φ", ReadOnly = true, Width = 50 });
        _dgvIrreg.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "Modo", HeaderText = "Modo", ReadOnly = true, Width = 110 });
        _dgvIrreg.Columns.Add(new DataGridViewCheckBoxColumn
            { Name = "Presente", HeaderText = "Presente", Width = 70 });
        _dgvIrreg.Columns.Add(new DataGridViewTextBoxColumn
            { Name = "Nota", HeaderText = "Nota / Resumen", Width = 300 });
        _dgvIrreg.CellValueChanged += (_, _) => RecalcularPhi();
        _dgvIrreg.CurrentCellDirtyStateChanged += (_, _) => {
            if (_dgvIrreg.IsCurrentCellDirty) _dgvIrreg.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _dgvIrreg.SelectionChanged += (_, _) => MostrarDetalleFila();
        split.Panel1.Controls.Add(_dgvIrreg);

        var panelDet = new Panel { Dock = DockStyle.Fill };
        _lblDetalleTitulo = new Label
        {
            Dock = DockStyle.Top, Height = 28, Padding = new Padding(4, 6, 0, 0),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Text = "Selecciona una irregularidad para ver el detalle piso a piso.",
        };
        // Split interno: tabla de evidencias a la izquierda, gráfico de perfil a la derecha.
        var splitDet = new SplitContainer
        {
            Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterDistance = 420,
        };
        _dgvDetalle = new DataGridView
        {
            Dock = DockStyle.Fill, AutoGenerateColumns = false, ReadOnly = true,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn
            { HeaderText = "Piso", Width = 110 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn
            { HeaderText = "Dir.", Width = 50 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn
            { HeaderText = "Valor", Width = 100 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn
            { HeaderText = "Criterio activado",
              AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        splitDet.Panel1.Controls.Add(_dgvDetalle);

        _graficoPerfilIrreg = new GraficoPerfil { Dock = DockStyle.Fill };
        splitDet.Panel2.Controls.Add(_graficoPerfilIrreg);

        panelDet.Controls.Add(splitDet);
        panelDet.Controls.Add(_lblDetalleTitulo);
        split.Panel2.Controls.Add(panelDet);

        root.SetColumnSpan(split, 2);
        root.Controls.Add(split, 0, 2);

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
        root.Controls.Add(footer, 0, 3);

        _tabIrreg.Controls.Add(root);
    }

    private IReadOnlyList<DefinicionIrregularidad>? _ordenCatalogo;

    private void RefrescarPestaña_Irregularidades()
    {
        if (_refrescandoIrreg) return;
        _refrescandoIrreg = true;
        try
        {
            RefrescarPestaña_IrregularidadesInterno();
        }
        finally { _refrescandoIrreg = false; }
    }

    private void RefrescarPestaña_IrregularidadesInterno()
    {
        // Poblar el catálogo una sola vez (manuales siempre visibles aunque no haya análisis).
        if (_dgvIrreg.Rows.Count == 0) PoblarFilasCatalogo();

        // Poblar combo de casos (todos los Quake y RS; el usuario elige para derivas/rigidez).
        var casoActual = _cbCasoIrreg.SelectedItem as string;
        _cbCasoIrreg.BeginUpdate();
        _cbCasoIrreg.Items.Clear();
        foreach (var c in _estado.CasosDetectados)
            if (c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.Espectral ||
                c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.EstaticoSismico)
                _cbCasoIrreg.Items.Add(c.Nombre);
        if (casoActual is not null && _cbCasoIrreg.Items.Contains(casoActual))
            _cbCasoIrreg.SelectedItem = casoActual;
        else if (_cbCasoIrreg.Items.Count > 0) _cbCasoIrreg.SelectedIndex = 0;
        _cbCasoIrreg.EndUpdate();

        _estado.DeteccionesAuto.Clear();
        _lblIrregAviso.Text = "";

        // Pre-check: el modelo debe estar analizado para 1aP/1bP y 1aA/1bA (que dependen de
        // tablas de resultados). 2A funciona sin análisis (Mass Summary existe antes).
        bool hayAnalisis = false;
        try { hayAnalisis = _estado.Analisis.HayResultados(); }
        catch (Exception ex)
        {
            SetStatus("No se pudo consultar el estado del análisis: " + ex.Message, esError: true);
        }

        // Si recién hubo cambios, refrescamos el listado de tablas disponibles.
        _estado.Tablas.Helper.InvalidarCache();

        if (!hayAnalisis)
        {
            _lblIrregAviso.Text = "El modelo no tiene análisis vigente: solo se evaluarán " +
                                  "irregularidades manuales y de masa (2A). Corre el análisis en ETABS " +
                                  "y vuelve a refrescar para detectar 1aP/1bP (torsión) y 1aA/1bA (piso flexible).";
        }

        var casoFiltro = _cbCasoIrreg.SelectedItem as string;
        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;

        // El nivel base del edificio se excluye de los chequeos de altura y torsión: en
        // Mass Summary el piso base trae solo el peso propio de arranque de columnas/muros
        // y produciría un falso positivo 2A. En Story Stiffness el nivel base puede tener
        // rigidez inusualmente alta por apoyos rígidos. NSR-10 A.3.3 se evalúa para la
        // estructura SOBRE el nivel base (A.4.2).
        string? pisoBaseExcluir = _estado.PisoBase;
        if (!string.IsNullOrEmpty(pisoBaseExcluir))
            AnexarAviso($"Nivel base '{pisoBaseExcluir}' excluido de los chequeos 1aP/1bP, 1aA/1bA y 2A (A.4.2).");

        // Torsión (1aP / 1bP) — requiere análisis y caso seleccionado.
        if (hayAnalisis && !string.IsNullOrEmpty(casoFiltro))
        {
            try
            {
                var driftFilas = _estado.Tablas.GetMaxOverAvgDrifts(casoFiltro)
                    .Where(d => string.Equals(d.Caso, casoFiltro, StringComparison.OrdinalIgnoreCase));
                var (r1aP, r1bP) = DetectorAutomatico.DetectarTorsionales(
                    AdaptadorIrregularidades.ADriftInputs(driftFilas), pisoBaseExcluir);
                if (r1aP is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_1aP] = r1aP;
                if (r1bP is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_1bP] = r1bP;
            }
            catch (Exception ex)
            {
                AnexarAviso($"No se pudo leer 'Story Max Over Avg Drifts' ({ex.Message}).");
            }
        }

        // Piso flexible (1aA / 1bA) — requiere análisis y caso seleccionado.
        if (hayAnalisis && !string.IsNullOrEmpty(casoFiltro))
        {
            try
            {
                var rigidezFilas = _estado.Tablas.GetStoryStiffness(casoFiltro)
                    .Where(r => string.Equals(r.Caso, casoFiltro, StringComparison.OrdinalIgnoreCase));
                var rigidezInputs = AdaptadorIrregularidades.ARigidezInputs(rigidezFilas).ToList();
                rigidezInputs.Sort((a, b) => Clave(a.Piso).CompareTo(Clave(b.Piso)));
                var (r1aA, r1bA) = DetectorAutomatico.DetectarPisoFlexible(rigidezInputs, pisoBaseExcluir);
                if (r1aA is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_1aA] = r1aA;
                if (r1bA is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_1bA] = r1bA;
            }
            catch (Exception ex)
            {
                AnexarAviso($"No se pudo leer 'Story Stiffness' ({ex.Message}).");
            }
        }

        // Masa (2A) — no necesita análisis, pero sí Mass Summary by Story.
        try
        {
            var masasFilas = _estado.Tablas.GetMassSummaryByStory();
            if (masasFilas.Count > 0)
            {
                var masas = AdaptadorIrregularidades.AMasaInputsX(masasFilas).ToList();
                masas.Sort((a, b) => Clave(a.Piso).CompareTo(Clave(b.Piso)));
                var r2A = DetectorAutomatico.DetectarMasaDispar(masas, pisoBaseExcluir);
                if (r2A is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_2A] = r2A;
            }
            else
            {
                AnexarAviso("Mass Summary by Story no está disponible aún.");
            }
        }
        catch (Exception ex)
        {
            AnexarAviso($"No se pudo leer 'Mass Summary by Story' ({ex.Message}).");
        }

        // Aplicar al grid: marcar presente si hay detección y escribir nota.
        foreach (DataGridViewRow fila in _dgvIrreg.Rows)
        {
            var codigo = (CodigoIrregularidad)fila.Tag!;
            if (_estado.DeteccionesAuto.TryGetValue(codigo, out var auto))
            {
                fila.Cells["Presente"].Value = true;
                fila.Cells["Nota"].Value = auto.Evaluacion.Nota ?? "";
            }
            else
            {
                // Solo limpiamos las que son automáticas; las manuales conservan lo que escribió el usuario.
                var def = Irregularidades.Definicion(codigo);
                if (def.Modo == ModoDeteccion.Auto)
                {
                    fila.Cells["Presente"].Value = false;
                    fila.Cells["Nota"].Value = "";
                }
            }
        }
        RecalcularPhi();
        MostrarDetalleFila();
    }

    private void AnexarAviso(string texto)
    {
        if (string.IsNullOrEmpty(_lblIrregAviso.Text)) _lblIrregAviso.Text = texto;
        else _lblIrregAviso.Text += "  •  " + texto;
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

    private void MostrarDetalleFila()
    {
        _dgvDetalle.Rows.Clear();
        _graficoPerfilIrreg.Configurar(Array.Empty<GraficoPerfil.FilaPerfil>(), null, "Valor");
        if (_dgvIrreg.CurrentRow?.Tag is not CodigoIrregularidad codigo)
        {
            _lblDetalleTitulo.Text = "Selecciona una irregularidad para ver el detalle piso a piso.";
            return;
        }
        var def = Irregularidades.Definicion(codigo);
        if (_estado.DeteccionesAuto.TryGetValue(codigo, out var deteccion))
        {
            _lblDetalleTitulo.Text =
                $"Análisis automático de {codigo.ToString().Replace("Irreg_", "")} ({def.Descripcion}) · " +
                $"{deteccion.Detalles.Count} ocurrencia(s)";
            foreach (var d in deteccion.Detalles)
                _dgvDetalle.Rows.Add(d.Piso, d.Direccion, d.Valor.ToString("F3"), d.Criterio);

            // Perfil visual: valores por piso de los detalles disponibles.
            var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
                .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
            int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;
            var filas = deteccion.Detalles
                .GroupBy(d => d.Piso)
                .Select(g => new GraficoPerfil.FilaPerfil(g.Key, g.Max(x => x.Valor), Resaltada: true))
                .OrderBy(f => Clave(f.Piso))
                .ToList();
            double? umbral = codigo switch
            {
                CodigoIrregularidad.Irreg_1aP => 1.2,
                CodigoIrregularidad.Irreg_1bP => 1.4,
                CodigoIrregularidad.Irreg_1aA => 0.70,
                CodigoIrregularidad.Irreg_1bA => 0.60,
                CodigoIrregularidad.Irreg_2A  => 1.5,
                _ => (double?)null,
            };
            string titulo = codigo switch
            {
                CodigoIrregularidad.Irreg_1aP or CodigoIrregularidad.Irreg_1bP => "δmax / δprom",
                CodigoIrregularidad.Irreg_1aA or CodigoIrregularidad.Irreg_1bA => "K_i / K_sup",
                CodigoIrregularidad.Irreg_2A  => "m_i / m_adyacente",
                _ => "Valor",
            };
            _graficoPerfilIrreg.Configurar(filas, umbral, titulo);
        }
        else if (def.Modo == ModoDeteccion.Auto || def.Modo == ModoDeteccion.Semiautomatica)
        {
            _lblDetalleTitulo.Text =
                $"{codigo.ToString().Replace("Irreg_", "")}: sin ocurrencias detectadas automáticamente " +
                $"para el caso seleccionado.";
        }
        else
        {
            _lblDetalleTitulo.Text =
                $"{codigo.ToString().Replace("Irreg_", "")}: irregularidad manual. " +
                $"Márcala con el checkbox y escribe la justificación en la columna Nota.";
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
