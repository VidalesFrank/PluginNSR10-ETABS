using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Modelos;
using NSR10.Plugin.UI;

namespace NSR10.Plugin;

/// <summary>Pestaña Fisuración (Fase 8a — solo lectura y preview). Carga todas las secciones
/// del modelo clasificadas (columnas, vigas, muros pier/spandrel, losas) con sus modifiers
/// actuales, y permite al usuario proponer factores por sección.
///
/// En 8a NO escribe al modelo. Los botones de "Aplicar" y "Revertir" se añaden en 8b, junto
/// con la lógica de backup + unlock + SetModifiers.</summary>
public sealed partial class FormPrincipal
{
    private DataGridView _dgvFisuracion = null!;
    private Label _lblFisTitulo = null!;
    private Label _lblFisEstado = null!;
    private Button _btnFisRefrescar = null!;
    private Button _btnFisPresetNsr10 = null!;
    private Button _btnFisPresetOriginal = null!;
    private Button _btnFisAplicar = null!;
    private Button _btnFisRevertir = null!;
    private Button _btnFisCapturarElastico = null!;
    private Button _btnFisCapturarFisurado = null!;
    private Label _lblSnapElastico = null!;
    private Label _lblSnapFisurado = null!;
    private CheckBox _chkFisSoloConcreto = null!;

    // Última corrida del reader — las filas de la tabla referencian estas instancias para
    // aplicar más adelante (8b) los factores propuestos a cada sección sin tener que volver
    // a leer el modelo.
    private readonly List<FilaFisuracion> _filasFisuracion = new();
    private bool _suprimirHandlersFis;

    private void ConstruirPestañaFisuracion()
    {
        _tabFisuracion.BackColor = Tema.Fondo;

        _lblFisTitulo = new Label
        {
            Text = "Fisuración de secciones (NSR-10 C.8.6 / ACI 318 10.11.1)",
            Font = Tema.Titulo, ForeColor = Tema.TextoFuerte,
            AutoSize = true, Location = new Point(18, 14),
        };
        _tabFisuracion.Controls.Add(_lblFisTitulo);

        var lblDesc = new Label
        {
            Location = new Point(18, 44), Width = 1000, Height = 36,
            Font = Tema.Pequeno, ForeColor = Tema.TextoSuave,
            Text = "Factores de reducción de rigidez para análisis sísmico con sección fisurada. " +
                   "Presets NSR-10: columnas 0.70 · vigas 0.35 · muros fisurados 0.35 · losas 0.25. " +
                   "'Aplicar al modelo' crea respaldo .EDB + escribe modifiers. Los originales se " +
                   "guardan en el JSON del proyecto para poder revertir al elástico exacto.",
        };
        _tabFisuracion.Controls.Add(lblDesc);

        var panelBotones = new FlowLayoutPanel
        {
            Location = new Point(18, 86), Width = 1000, Height = 36,
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
        };
        _btnFisRefrescar = Btn("Refrescar lectura", 150, OnFisRefrescar);
        _btnFisPresetNsr10 = Btn("Preset NSR-10", 120, OnFisPresetNsr10);
        _btnFisPresetOriginal = Btn("Volver a 1.0 en tabla", 160, OnFisPresetOriginal);
        _btnFisAplicar = Btn("Aplicar al modelo…", 150, OnFisAplicar);
        _btnFisAplicar.BackColor = Color.FromArgb(29, 78, 216);
        _btnFisAplicar.ForeColor = Color.White;
        _btnFisAplicar.FlatStyle = FlatStyle.Flat;
        _btnFisAplicar.FlatAppearance.BorderSize = 0;
        _btnFisRevertir = Btn("Revertir al elástico original…", 200, OnFisRevertir);
        panelBotones.Controls.Add(_btnFisRefrescar);
        panelBotones.Controls.Add(_btnFisPresetNsr10);
        panelBotones.Controls.Add(_btnFisPresetOriginal);
        panelBotones.Controls.Add(_btnFisAplicar);
        panelBotones.Controls.Add(_btnFisRevertir);

        _chkFisSoloConcreto = new CheckBox
        {
            Text = "Solo material concreto", Checked = true,
            Margin = new Padding(16, 10, 0, 0), AutoSize = true,
            Font = Tema.Cuerpo, ForeColor = Tema.TextoFuerte,
        };
        _chkFisSoloConcreto.CheckedChanged += (_, _) =>
        {
            if (_suprimirHandlersFis) return;
            PoblarFilasFisuracion();
        };
        panelBotones.Controls.Add(_chkFisSoloConcreto);

        _tabFisuracion.Controls.Add(panelBotones);

        // Panel de snapshots (captura y resumen por escenario)
        var panelSnap = new Panel
        {
            Location = new Point(18, 130), Width = 1060, Height = 72,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(249, 250, 251),
        };
        _btnFisCapturarElastico = new Button
        {
            Text = "Capturar como Elástico", Location = new Point(10, 10),
            Width = 180, Height = 28, Font = Tema.Cuerpo, FlatStyle = FlatStyle.System,
        };
        _btnFisCapturarElastico.Click += (_, _) => OnCapturarSnapshot(etiqueta: "Elástico");
        panelSnap.Controls.Add(_btnFisCapturarElastico);

        _lblSnapElastico = new Label
        {
            Location = new Point(200, 14), Width = 320, Height = 48,
            Font = Tema.Pequeno, ForeColor = Tema.TextoSuave, Text = "Sin captura.",
        };
        panelSnap.Controls.Add(_lblSnapElastico);

        _btnFisCapturarFisurado = new Button
        {
            Text = "Capturar como Fisurado", Location = new Point(530, 10),
            Width = 185, Height = 28, Font = Tema.Cuerpo, FlatStyle = FlatStyle.System,
        };
        _btnFisCapturarFisurado.Click += (_, _) => OnCapturarSnapshot(etiqueta: "Fisurado");
        panelSnap.Controls.Add(_btnFisCapturarFisurado);

        _lblSnapFisurado = new Label
        {
            Location = new Point(725, 14), Width = 320, Height = 48,
            Font = Tema.Pequeno, ForeColor = Tema.TextoSuave, Text = "Sin captura.",
        };
        panelSnap.Controls.Add(_lblSnapFisurado);

        _tabFisuracion.Controls.Add(panelSnap);

        _dgvFisuracion = new DataGridView
        {
            Location = new Point(18, 212), Width = 1060, Height = 400,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false, MultiSelect = true,
            Font = Tema.Cuerpo, BackgroundColor = Color.White,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
        };
        ConfigurarColumnasFisuracion();
        _dgvFisuracion.CellEndEdit += OnFisCellEndEdit;
        _tabFisuracion.Controls.Add(_dgvFisuracion);

        _lblFisEstado = new Label
        {
            Location = new Point(18, 620), Width = 1060, Height = 22,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Font = Tema.Pequeno, ForeColor = Tema.TextoSuave,
            Text = "",
        };
        _tabFisuracion.Controls.Add(_lblFisEstado);

        static Button Btn(string text, int width, EventHandler click)
        {
            var b = new Button
            {
                Text = text, Width = width, Height = 28,
                Margin = new Padding(0, 4, 8, 0),
                Font = Tema.Cuerpo, FlatStyle = FlatStyle.System,
            };
            b.Click += click;
            return b;
        }
    }

    private void ConfigurarColumnasFisuracion()
    {
        _dgvFisuracion.Columns.Clear();
        _dgvFisuracion.Columns.Add(new DataGridViewTextBoxColumn { Name = "col_sec", HeaderText = "Sección", Width = 150, ReadOnly = true });
        _dgvFisuracion.Columns.Add(new DataGridViewTextBoxColumn { Name = "col_tipo", HeaderText = "Tipo de uso", Width = 110, ReadOnly = true });
        _dgvFisuracion.Columns.Add(new DataGridViewTextBoxColumn { Name = "col_mat", HeaderText = "Material", Width = 100, ReadOnly = true });
        _dgvFisuracion.Columns.Add(new DataGridViewTextBoxColumn { Name = "col_objs", HeaderText = "Objetos", Width = 70, ReadOnly = true });
        _dgvFisuracion.Columns.Add(new DataGridViewTextBoxColumn { Name = "col_i22_act", HeaderText = "I22 actual", Width = 85, ReadOnly = true });
        _dgvFisuracion.Columns.Add(new DataGridViewTextBoxColumn { Name = "col_i33_act", HeaderText = "I33 actual", Width = 85, ReadOnly = true });
        _dgvFisuracion.Columns.Add(new DataGridViewTextBoxColumn { Name = "col_i22_prop", HeaderText = "I22 propuesto", Width = 105 });
        _dgvFisuracion.Columns.Add(new DataGridViewTextBoxColumn { Name = "col_i33_prop", HeaderText = "I33 propuesto", Width = 105 });
        _dgvFisuracion.Columns.Add(new DataGridViewCheckBoxColumn { Name = "col_apply", HeaderText = "Aplicar", Width = 65 });

        foreach (DataGridViewColumn c in _dgvFisuracion.Columns)
        {
            c.HeaderCell.Style.BackColor = Color.FromArgb(242, 242, 242);
            c.HeaderCell.Style.Font = new Font(Tema.Cuerpo, FontStyle.Bold);
        }
    }

    private void EntrarPestaña_Fisuracion()
    {
        if (_filasFisuracion.Count == 0)
            OnFisRefrescar(this, EventArgs.Empty);
        RefrescarEtiquetasSnapshot();
    }

    private void RefrescarEtiquetasSnapshot()
    {
        _lblSnapElastico.Text = DescribirSnapshot(_estado.SnapshotElastico) ?? "Sin captura.";
        _lblSnapFisurado.Text = DescribirSnapshot(_estado.SnapshotFisurado) ?? "Sin captura.";
    }

    private static string? DescribirSnapshot(SnapshotEscenario? s)
    {
        if (s is null) return null;
        var sb = new System.Text.StringBuilder();
        sb.Append(s.Timestamp.ToString("yyyy-MM-dd HH:mm")).Append("  ·  ");
        if (s.TModalX is double tx && s.TModalY is double ty)
            sb.Append($"T: {tx:F2}/{ty:F2} s  ");
        if (s.DerivaMaxX is double dx && s.DerivaMaxY is double dy)
            sb.Append($"· Δ/h máx: {dx:P2}/{dy:P2}  ");
        if (s.QMaxX is double qx && s.QMaxY is double qy)
            sb.Append($"· Q máx: {qx:F3}/{qy:F3}");
        return sb.ToString();
    }

    private void OnCapturarSnapshot(string etiqueta)
    {
        try
        {
            var snap = NSR10.Core.CapturaSnapshot.Crear(
                etiqueta: etiqueta,
                comboDerivaX: _estado.ComboDerivaX,
                comboDerivaY: _estado.ComboDerivaY,
                tModalX: _estado.TModalX,
                tModalY: _estado.TModalY,
                fhe: _estado.Fhe,
                ajuste: _estado.Ajustado?.Calculo,
                derivas: _ultimoDerivas,
                pdelta: _ultimoPDelta);

            if (etiqueta == "Elástico") _estado.SnapshotElastico = snap;
            else _estado.SnapshotFisurado = snap;

            MarcarConfigSucia();
            GuardarConfigAhora();

            RefrescarEtiquetasSnapshot();

            _lblFisEstado.Text = $"Snapshot '{etiqueta}' capturado. " +
                                 "Recuerda que si no has corrido análisis en ETABS desde el último " +
                                 "cambio de modifiers, los datos son los del análisis previo.";
            _lblFisEstado.ForeColor = Tema.Exito;
        }
        catch (Exception ex)
        {
            _lblFisEstado.Text = "Error al capturar snapshot: " + ex.Message;
            _lblFisEstado.ForeColor = Tema.Error;
        }
    }

    private void OnFisRefrescar(object? sender, EventArgs e)
    {
        try
        {
            _lblFisEstado.Text = "Leyendo secciones del modelo…";
            _lblFisEstado.ForeColor = Tema.TextoSuave;
            Application.DoEvents();

            var secciones = _estado.Secciones.ListarSecciones();

            // Factor sugerido inicial: NSR-10. El usuario puede sobreescribir después.
            _filasFisuracion.Clear();
            foreach (var s in secciones)
            {
                double factor = s.Material == MaterialFisurable.Concreto
                    ? FactoresFisuracion.FactorPorTipo(FactoresFisuracion.Nsr10, s.TipoUso)
                    : 1.0;
                _filasFisuracion.Add(new FilaFisuracion(
                    seccion: s,
                    factorI22: factor,
                    factorI33: factor,
                    aplicar: s.Material == MaterialFisurable.Concreto && s.CantidadObjetos > 0 && factor < 1.0));
            }

            PoblarFilasFisuracion();

            int cCol = _filasFisuracion.Count(f => f.Seccion.TipoUso == TipoElementoFisurable.Columna);
            int cVig = _filasFisuracion.Count(f => f.Seccion.TipoUso == TipoElementoFisurable.Viga);
            int cMur = _filasFisuracion.Count(f => f.Seccion.TipoUso is TipoElementoFisurable.MuroPier or TipoElementoFisurable.MuroSpandrel);
            int cLos = _filasFisuracion.Count(f => f.Seccion.TipoUso == TipoElementoFisurable.Losa);
            _lblFisEstado.Text =
                $"{_filasFisuracion.Count} filas · Columnas: {cCol} · Vigas: {cVig} · Muros: {cMur} · Losas: {cLos}.";
            _lblFisEstado.ForeColor = Tema.Exito;
        }
        catch (Exception ex)
        {
            _lblFisEstado.Text = "Error: " + ex.Message;
            _lblFisEstado.ForeColor = Tema.Error;
        }
    }

    private void PoblarFilasFisuracion()
    {
        _suprimirHandlersFis = true;
        try
        {
            _dgvFisuracion.Rows.Clear();
            bool soloConcreto = _chkFisSoloConcreto.Checked;
            foreach (var f in _filasFisuracion)
            {
                if (soloConcreto && f.Seccion.Material != MaterialFisurable.Concreto) continue;

                int ir = _dgvFisuracion.Rows.Add();
                var row = _dgvFisuracion.Rows[ir];
                row.Cells["col_sec"].Value = f.Seccion.Nombre;
                row.Cells["col_tipo"].Value = FormatearTipo(f.Seccion.TipoUso);
                row.Cells["col_mat"].Value = f.Seccion.Material == MaterialFisurable.Concreto
                    ? $"Concreto ({f.Seccion.MaterialNombre})"
                    : f.Seccion.Material.ToString();
                row.Cells["col_objs"].Value = f.Seccion.CantidadObjetos;

                double i22Act, i33Act;
                if (f.Seccion.EsFrame)
                {
                    i22Act = f.Seccion.ModifiersActuales.Count > 4 ? f.Seccion.ModifiersActuales[4] : 1.0;
                    i33Act = f.Seccion.ModifiersActuales.Count > 5 ? f.Seccion.ModifiersActuales[5] : 1.0;
                }
                else
                {
                    // Para areas: mostramos m11 (idx 3) y m22 (idx 4) como "I22" y "I33" por paralelismo
                    i22Act = f.Seccion.ModifiersActuales.Count > 3 ? f.Seccion.ModifiersActuales[3] : 1.0;
                    i33Act = f.Seccion.ModifiersActuales.Count > 4 ? f.Seccion.ModifiersActuales[4] : 1.0;
                }
                row.Cells["col_i22_act"].Value = i22Act.ToString("F3", CultureInfo.InvariantCulture);
                row.Cells["col_i33_act"].Value = i33Act.ToString("F3", CultureInfo.InvariantCulture);
                row.Cells["col_i22_prop"].Value = f.FactorI22Propuesto.ToString("F3", CultureInfo.InvariantCulture);
                row.Cells["col_i33_prop"].Value = f.FactorI33Propuesto.ToString("F3", CultureInfo.InvariantCulture);
                row.Cells["col_apply"].Value = f.Aplicar;

                // Solo editable / aplicable si es concreto
                bool editable = f.Seccion.Material == MaterialFisurable.Concreto;
                row.Cells["col_i22_prop"].ReadOnly = !editable;
                row.Cells["col_i33_prop"].ReadOnly = !editable;
                row.Cells["col_apply"].ReadOnly = !editable;

                if (!editable)
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(245, 245, 245);
                    row.DefaultCellStyle.ForeColor = Color.Gray;
                }
                else if (f.Aplicar)
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(226, 239, 218);
                }

                row.Tag = f;
            }
        }
        finally
        {
            _suprimirHandlersFis = false;
        }
    }

    private void OnFisCellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        if (_suprimirHandlersFis) return;
        var row = _dgvFisuracion.Rows[e.RowIndex];
        if (row.Tag is not FilaFisuracion fila) return;

        var colName = _dgvFisuracion.Columns[e.ColumnIndex].Name;
        if (colName == "col_i22_prop")
        {
            if (TryParseFactor(row.Cells[e.ColumnIndex].Value?.ToString(), out var v))
                fila.FactorI22Propuesto = v;
            row.Cells[e.ColumnIndex].Value = fila.FactorI22Propuesto.ToString("F3", CultureInfo.InvariantCulture);
        }
        else if (colName == "col_i33_prop")
        {
            if (TryParseFactor(row.Cells[e.ColumnIndex].Value?.ToString(), out var v))
                fila.FactorI33Propuesto = v;
            row.Cells[e.ColumnIndex].Value = fila.FactorI33Propuesto.ToString("F3", CultureInfo.InvariantCulture);
        }
        else if (colName == "col_apply")
        {
            fila.Aplicar = row.Cells[e.ColumnIndex].Value is bool b && b;
            row.DefaultCellStyle.BackColor = fila.Aplicar
                ? Color.FromArgb(226, 239, 218) : Color.White;
        }
    }

    private static bool TryParseFactor(string? raw, out double valor)
    {
        valor = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        raw = raw.Replace(',', '.');
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out valor)) return false;
        if (valor < 0.01) valor = 0.01;    // factor mínimo razonable
        if (valor > 1.5) valor = 1.5;      // típicamente no se amplifica
        return true;
    }

    private void OnFisPresetNsr10(object? sender, EventArgs e) => AplicarPreset(FactoresFisuracion.Nsr10);
    private void OnFisPresetOriginal(object? sender, EventArgs e) => AplicarPreset(FactoresFisuracion.Elastico);

    /// <summary>Corre el análisis tras aplicar o revertir fisuración. Separa el feedback del
    /// MessageBox de confirmación: la UI se congela durante RunAnalysis (ETABS es síncrono),
    /// así que mostramos un label actualizado y disablemos los botones.</summary>
    private void EjecutarAnalisisPostApply()
    {
        try
        {
            _btnFisAplicar.Enabled = false;
            _btnFisRevertir.Enabled = false;
            _lblFisEstado.Text = "Corriendo análisis en ETABS… (esto puede tomar un rato)";
            _lblFisEstado.ForeColor = Tema.TextoSuave;
            Cursor = Cursors.WaitCursor;
            Application.DoEvents();

            var status = _estado.Modificadores.CorrerAnalisis();
            int noOk = status.Values.Count(v => v != 4);

            if (noOk == 0)
            {
                _lblFisEstado.Text = $"Análisis finalizado OK en {status.Count} casos.";
                _lblFisEstado.ForeColor = Tema.Exito;
            }
            else
            {
                _lblFisEstado.Text = $"Análisis terminó, pero {noOk} caso(s) no finalizaron OK " +
                                     $"(status ≠ 4). Revisa ETABS.";
                _lblFisEstado.ForeColor = Color.FromArgb(180, 100, 0);
            }
        }
        catch (Exception ex)
        {
            _lblFisEstado.Text = "Error al correr análisis: " + ex.Message;
            _lblFisEstado.ForeColor = Tema.Error;
        }
        finally
        {
            Cursor = Cursors.Default;
            _btnFisAplicar.Enabled = true;
            _btnFisRevertir.Enabled = true;
        }
    }

    private void OnFisAplicar(object? sender, EventArgs e)
    {
        var aAplicar = _filasFisuracion
            .Where(f => f.Aplicar && f.Seccion.Material == MaterialFisurable.Concreto)
            .ToList();
        if (aAplicar.Count == 0)
        {
            _lblFisEstado.Text = "No hay secciones marcadas para aplicar.";
            _lblFisEstado.ForeColor = Tema.Error;
            return;
        }

        var conf = MessageBox.Show(this,
            $"Se escribirán modificadores en {aAplicar.Count} secciones.\n" +
            "El plugin creará un respaldo del .EDB antes de modificar.\n" +
            "El modelo quedará DESBLOQUEADO (los resultados se borran).\n\n" +
            "¿Continuar?",
            "Aplicar fisuración",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (conf != DialogResult.Yes) return;

        try
        {
            _btnFisAplicar.Enabled = false;
            _lblFisEstado.Text = "Aplicando…";
            _lblFisEstado.ForeColor = Tema.TextoSuave;
            Application.DoEvents();

            var request = aAplicar.Select(f => new FilaFisuracionRequest(
                NombreSeccion: f.Seccion.Nombre,
                EsFrame: f.Seccion.EsFrame,
                Tipo: f.Seccion.TipoUso,
                FactorI22: f.FactorI22Propuesto,
                FactorI33: f.FactorI33Propuesto)).ToList();

            var resumen = _estado.Modificadores.Aplicar(request, _estado.ModificadoresOriginales);

            // Persistir originales nuevos
            if (resumen.OriginalesNuevos.Count > 0)
            {
                _estado.ModificadoresOriginales.AddRange(resumen.OriginalesNuevos);
                MarcarConfigSucia();
                GuardarConfigAhora();
            }

            SetStatus($"Fisuración aplicada a {resumen.SeccionesModificadas.Count} secciones. " +
                      $"Respaldo: {System.IO.Path.GetFileName(resumen.RutaRespaldoEdb)}");

            // Ofrecer correr el análisis automáticamente — ahorra ir a ETABS y pulsar F5.
            var corr = MessageBox.Show(this,
                $"Fisuración aplicada a {resumen.SeccionesModificadas.Count} secciones.\n" +
                $"Respaldo: {System.IO.Path.GetFileName(resumen.RutaRespaldoEdb)}\n\n" +
                "¿Correr análisis ahora para dejar el modelo listo?",
                "Correr análisis",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
            if (corr == DialogResult.Yes) EjecutarAnalisisPostApply();

            OnFisRefrescar(this, EventArgs.Empty); // re-lee modifiers actualizados
        }
        catch (Exception ex)
        {
            _lblFisEstado.Text = "Error al aplicar: " + ex.Message;
            _lblFisEstado.ForeColor = Tema.Error;
            MessageBox.Show(this, ex.ToString(), "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnFisAplicar.Enabled = true;
        }
    }

    private void OnFisRevertir(object? sender, EventArgs e)
    {
        if (_estado.ModificadoresOriginales.Count == 0)
        {
            _lblFisEstado.Text = "No hay modificadores originales guardados — nada que revertir.";
            _lblFisEstado.ForeColor = Tema.Error;
            return;
        }

        var conf = MessageBox.Show(this,
            $"Se restaurarán los modificadores originales de {_estado.ModificadoresOriginales.Count} " +
            "secciones (los que estaban antes del primer apply).\n" +
            "El plugin creará un respaldo del .EDB antes.\n\n" +
            "¿Continuar?",
            "Revertir al elástico original",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (conf != DialogResult.Yes) return;

        try
        {
            _btnFisRevertir.Enabled = false;
            _lblFisEstado.Text = "Revirtiendo…";
            Application.DoEvents();

            var resumen = _estado.Modificadores.Revertir(_estado.ModificadoresOriginales);

            SetStatus($"Revertido en {resumen.SeccionesModificadas.Count} secciones.");

            var corr = MessageBox.Show(this,
                $"Revertido en {resumen.SeccionesModificadas.Count} secciones.\n" +
                $"Respaldo: {System.IO.Path.GetFileName(resumen.RutaRespaldoEdb)}\n\n" +
                "¿Correr análisis ahora para dejar el modelo elástico listo?",
                "Correr análisis",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
            if (corr == DialogResult.Yes) EjecutarAnalisisPostApply();

            OnFisRefrescar(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            _lblFisEstado.Text = "Error al revertir: " + ex.Message;
            _lblFisEstado.ForeColor = Tema.Error;
            MessageBox.Show(this, ex.ToString(), "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _btnFisRevertir.Enabled = true;
        }
    }

    private void AplicarPreset(FactoresFisuracionPreset preset)
    {
        foreach (var f in _filasFisuracion)
        {
            if (f.Seccion.Material != MaterialFisurable.Concreto) continue;
            double factor = FactoresFisuracion.FactorPorTipo(preset, f.Seccion.TipoUso);
            f.FactorI22Propuesto = factor;
            f.FactorI33Propuesto = factor;
            f.Aplicar = f.Seccion.CantidadObjetos > 0 && factor < 1.0;
        }
        PoblarFilasFisuracion();
        _lblFisEstado.Text = $"Preset aplicado a {_filasFisuracion.Count(f => f.Aplicar)} secciones.";
        _lblFisEstado.ForeColor = Tema.Exito;
    }

    private static string FormatearTipo(TipoElementoFisurable t) => t switch
    {
        TipoElementoFisurable.Columna      => "Columna",
        TipoElementoFisurable.Viga         => "Viga",
        TipoElementoFisurable.Brace        => "Diagonal",
        TipoElementoFisurable.MuroPier     => "Muro (pier)",
        TipoElementoFisurable.MuroSpandrel => "Muro (spandrel)",
        TipoElementoFisurable.Losa         => "Losa",
        _                                  => "Otro",
    };

    /// <summary>Fila mutable de la tabla — contiene la sección leída del modelo y los
    /// factores que el usuario propone. En 8b, el writer consume esta lista.</summary>
    private sealed class FilaFisuracion
    {
        public SeccionFisurable Seccion { get; }
        public double FactorI22Propuesto { get; set; }
        public double FactorI33Propuesto { get; set; }
        public bool Aplicar { get; set; }

        public FilaFisuracion(SeccionFisurable seccion, double factorI22, double factorI33, bool aplicar)
        {
            Seccion = seccion;
            FactorI22Propuesto = factorI22;
            FactorI33Propuesto = factorI33;
            Aplicar = aplicar;
        }
    }
}
