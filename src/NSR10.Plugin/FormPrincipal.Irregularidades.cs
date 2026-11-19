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
    private CheckBox _chkTorsionalDetallado = null!;
    private Label _lblTorsionalComparativa = null!;
    private GraficoPerfil _graficoPerfilIrreg = null!;
    private GroupBox _grpEsquinas = null!;
    private TextBox _txtEsq1 = null!, _txtEsq2 = null!, _txtEsq3 = null!, _txtEsq4 = null!;
    private Button _btnDetectarEsq = null!;
    private Label _lblEsquinasEstado = null!;
    private bool _refrescandoIrreg;

    // Última corrida del chequeo torsional por pares (NSR-10 A.3.3.1.1), por (piso, dir).
    // Alimenta el panel de detalle de 1aP/1bP con el desglose lado-por-lado.
    private readonly Dictionary<(string Piso, string Dir), RazonTorsionalPorPares>
        _ultimoTorsionalPorPares = new();
    // Razones crudas provenientes de la tabla ETABS Story Max Over Avg Drifts, para
    // comparación en el footer.
    private readonly Dictionary<(string Piso, string Dir), double> _razonesEtabsUltimas = new();

    private void ConstruirPestañaIrregularidades()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16),
            ColumnCount = 2, RowCount = 5,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));   // esquinas torsionales
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));

        root.Controls.Add(new Label { Text = "Caso para detección auto", AutoSize = false, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        var panelCaso = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        _cbCasoIrreg = new ComboBox { Width = 320, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 6, 12, 0) };
        _cbCasoIrreg.SelectedIndexChanged += (_, _) =>
        {
            if (_refrescandoIrreg) return;
            RefrescarPestaña_Irregularidades();
        };
        _chkTorsionalDetallado = new CheckBox
        {
            Text = "Chequeo torsional por joints de columnas/muros (ignora voladizos)",
            AutoSize = true,
            Margin = new Padding(0, 9, 0, 0),
            Checked = _estado.UsarChequeoTorsionalDetallado,
        };
        _chkTorsionalDetallado.CheckedChanged += (_, _) =>
        {
            if (_refrescandoIrreg) return;
            _estado.UsarChequeoTorsionalDetallado = _chkTorsionalDetallado.Checked;
            RefrescarPestaña_Irregularidades();
        };
        panelCaso.Controls.Add(_cbCasoIrreg);
        panelCaso.Controls.Add(_chkTorsionalDetallado);
        root.Controls.Add(panelCaso, 1, 0);

        // Fila 1 — joints esquineros para el chequeo torsional por pares (NSR-10 A.3.3.1.1).
        _grpEsquinas = ConstruirGrupoEsquinas();
        root.SetColumnSpan(_grpEsquinas, 2);
        root.Controls.Add(_grpEsquinas, 0, 1);

        _lblIrregAviso = new Label
        {
            AutoSize = false, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DarkOrange,
            Font = new Font("Segoe UI", 9f, FontStyle.Italic),
        };
        root.SetColumnSpan(_lblIrregAviso, 2);
        root.Controls.Add(_lblIrregAviso, 0, 2);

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
        splitDet.Panel1.Controls.Add(_dgvDetalle);

        _graficoPerfilIrreg = new GraficoPerfil { Dock = DockStyle.Fill };
        splitDet.Panel2.Controls.Add(_graficoPerfilIrreg);

        panelDet.Controls.Add(splitDet);
        panelDet.Controls.Add(_lblDetalleTitulo);
        split.Panel2.Controls.Add(panelDet);

        root.SetColumnSpan(split, 2);
        root.Controls.Add(split, 0, 3);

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

        _lblTorsionalComparativa = new Label
        {
            AutoSize = true, Margin = new Padding(20, 6, 0, 0),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
            ForeColor = Color.DimGray,
        };
        footer.Controls.Add(_lblTorsionalComparativa);

        root.SetColumnSpan(footer, 2);
        root.Controls.Add(footer, 0, 4);

        _tabIrreg.Controls.Add(root);
    }

    private GroupBox ConstruirGrupoEsquinas()
    {
        var grp = new GroupBox
        {
            Dock = DockStyle.Fill,
            Text = "Joints esquineros para chequeo torsional por pares (NSR-10 A.3.3.1.1)",
            Padding = new Padding(8, 4, 8, 4),
        };
        var fila = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
        };

        TextBox NuevoTxt(string ph)
        {
            var t = new TextBox { Width = 80, Margin = new Padding(0, 2, 8, 2) };
            t.PlaceholderText = ph;
            t.Leave += (_, _) => AplicarEsquinasDesdeUi();
            return t;
        }
        Label NuevaEtiqueta(string s) => new()
        {
            AutoSize = true, Margin = new Padding(0, 6, 4, 0),
            Font = new Font("Segoe UI", 8.5f),
            Text = s,
        };

        fila.Controls.Add(NuevaEtiqueta("Xmin Ymin:"));
        _txtEsq1 = NuevoTxt("J-xxx");
        fila.Controls.Add(_txtEsq1);
        fila.Controls.Add(NuevaEtiqueta("Xmax Ymin:"));
        _txtEsq2 = NuevoTxt("J-xxx");
        fila.Controls.Add(_txtEsq2);
        fila.Controls.Add(NuevaEtiqueta("Xmin Ymax:"));
        _txtEsq3 = NuevoTxt("J-xxx");
        fila.Controls.Add(_txtEsq3);
        fila.Controls.Add(NuevaEtiqueta("Xmax Ymax:"));
        _txtEsq4 = NuevoTxt("J-xxx");
        fila.Controls.Add(_txtEsq4);

        _btnDetectarEsq = new Button
        {
            Text = "Detectar automáticamente", AutoSize = true, Margin = new Padding(8, 0, 0, 0),
        };
        _btnDetectarEsq.Click += (_, _) => DetectarEsquinas();
        fila.Controls.Add(_btnDetectarEsq);

        _lblEsquinasEstado = new Label
        {
            AutoSize = true, Margin = new Padding(12, 6, 0, 0),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
            ForeColor = Color.DimGray,
            Text = "Las 4 esquinas se usan para ambas direcciones (X e Y). Pulsa Detectar para auto-completar.",
        };
        fila.Controls.Add(_lblEsquinasEstado);

        grp.Controls.Add(fila);
        return grp;
    }

    private void AplicarEsquinasDesdeUi()
    {
        if (_refrescandoIrreg) return;
        var nuevos = new[]
        {
            _txtEsq1.Text?.Trim() ?? "",
            _txtEsq2.Text?.Trim() ?? "",
            _txtEsq3.Text?.Trim() ?? "",
            _txtEsq4.Text?.Trim() ?? "",
        }.Where(s => !string.IsNullOrEmpty(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        _estado.EsquinasTorsionales.Clear();
        _estado.EsquinasTorsionales.AddRange(nuevos);
        RefrescarPestaña_Irregularidades();
    }

    private void DetectarEsquinas()
    {
        try
        {
            var cache = GetJointsVerticalesCache();
            if (cache.Count == 0)
            {
                _lblEsquinasEstado.Text = "No hay joints de elementos verticales en caché todavía. Corre el refresco primero.";
                _lblEsquinasEstado.ForeColor = Color.DarkOrange;
                return;
            }

            var (pool, pisoUsado, fuente) = ObtenerPoolDeCandidatos(cache);
            if (pool.Count == 0)
            {
                _lblEsquinasEstado.Text = $"No hay joints verticales en {fuente}. Define el nivel base en la pestaña Sitio o agrega columnas al modelo.";
                _lblEsquinasEstado.ForeColor = Color.DarkOrange;
                return;
            }

            var resultado = ElementosVerticalesReader.DetectarEsquinas(pool);
            _estado.EsquinasTorsionales.Clear();
            _estado.EsquinasTorsionales.AddRange(resultado.JointIds);
            VolcarEsquinasAUi();

            string distTxt = resultado.DistanciasBbox.Count == 0
                ? "(pocas candidatas, se tomaron todas)"
                : $"dist. a bbox: [{string.Join(", ", resultado.DistanciasBbox.Select(d => d.ToString("F2")))}] m";
            string filtroTxt = resultado.SoloColumnas ? "solo columnas" : "columnas + muros";
            _lblEsquinasEstado.Text =
                $"Piso usado: {pisoUsado}  ·  {resultado.Candidatos} candidatos ({filtroTxt})  ·  " +
                $"{distTxt}  ·  elegidos: {string.Join(", ", resultado.JointIds)}";
            _lblEsquinasEstado.ForeColor = Color.DarkGreen;
            RefrescarPestaña_Irregularidades();
        }
        catch (Exception ex)
        {
            _lblEsquinasEstado.Text = $"Detección falló: {ex.Message}";
            _lblEsquinasEstado.ForeColor = Color.Firebrick;
        }
    }

    /// <summary>Devuelve los joints candidatos al cálculo de esquinas, filtrados al
    /// primer piso aéreo (sobre el nivel base) para evitar que la cimentación o pedestales
    /// metan ruido. Si no hay un piso base configurado, cae a la Z mínima encontrada.
    /// También devuelve el nombre del piso y una etiqueta descriptiva para el log.</summary>
    private (IReadOnlyList<NSR10.EtabsAdapter.Modelos.JointVertical> Pool,
             string PisoUsado, string Fuente)
        ObtenerPoolDeCandidatos(IReadOnlyDictionary<string, NSR10.EtabsAdapter.Modelos.JointVertical> cache)
    {
        // Preferimos el primer piso aéreo porque el nombre del piso base varía entre
        // modelos ("Base", "Cimentacion", "CIM", etc.) y lo único universal es que es
        // el nivel inmediatamente sobre PisoBase si el usuario lo asignó.
        var pisoObjetivo = DeterminarStoryCorte();
        if (!string.IsNullOrEmpty(pisoObjetivo))
        {
            var filtrados = cache.Values
                .Where(j => string.Equals(j.Story, pisoObjetivo, StringComparison.OrdinalIgnoreCase))
                .ToList();
            return (filtrados, pisoObjetivo!, $"el piso '{pisoObjetivo}'");
        }

        // Fallback: Z mínima. Si no hay PisoBase configurado, lo más razonable es
        // tomar el nivel más bajo con joints verticales — pero avisamos en la etiqueta.
        if (cache.Count == 0)
            return (Array.Empty<NSR10.EtabsAdapter.Modelos.JointVertical>(),
                    "(sin joints)", "el modelo");
        double zMin = cache.Values.Min(j => j.Z);
        var porZ = cache.Values.Where(j => Math.Abs(j.Z - zMin) < 1e-3).ToList();
        return (porZ, $"Z≈{zMin:F2}", $"la elevación Z≈{zMin:F2} (sin nivel base configurado)");
    }

    private void VolcarEsquinasAUi()
    {
        var e = _estado.EsquinasTorsionales;
        _txtEsq1.Text = e.Count > 0 ? e[0] : "";
        _txtEsq2.Text = e.Count > 1 ? e[1] : "";
        _txtEsq3.Text = e.Count > 2 ? e[2] : "";
        _txtEsq4.Text = e.Count > 3 ? e[3] : "";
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

        // Auto-detectar esquinas la primera vez que se activa el chequeo por pares
        // (si el usuario no las ha editado todavía). No sobrescribimos si ya hay valores.
        if (_estado.UsarChequeoTorsionalDetallado && _estado.EsquinasTorsionales.Count == 0)
        {
            try
            {
                var cache = GetJointsVerticalesCache();
                if (cache.Count > 0)
                {
                    var (pool, _, _) = ObtenerPoolDeCandidatos(cache);
                    if (pool.Count > 0)
                    {
                        var r = ElementosVerticalesReader.DetectarEsquinas(pool);
                        _estado.EsquinasTorsionales.AddRange(r.JointIds);
                    }
                }
            }
            catch { /* ignoramos; el usuario puede pulsar Detectar manualmente */ }
        }
        VolcarEsquinasAUi();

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
        // NSR-10 A.3.3.1.1 compara el movimiento en la dirección del sismo: para sismo X
        // se chequea la componente δX; para sismo Y la componente δY. La tabla de ETABS
        // reporta ambas componentes por caso (DirX y DirY): si no filtráramos, un caso
        // en Y marcaría irregularidad por el movimiento transversal X — falso positivo.
        _ultimoTorsionalPorPares.Clear();
        _razonesEtabsUltimas.Clear();
        _lblTorsionalComparativa.Text = "";
        if (hayAnalisis && !string.IsNullOrEmpty(casoFiltro))
        {
            IEnumerable<DriftInput> driftsParaDetector;
            var dirCasoETABS = DireccionDelCaso(casoFiltro);
            try
            {
                var driftFilas = _estado.Tablas.GetMaxOverAvgDrifts(casoFiltro)
                    .Where(d => string.Equals(d.Caso, casoFiltro, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                foreach (var f in driftFilas)
                    _razonesEtabsUltimas[(f.Piso, NormalizarDirCorto(f.Direccion))] = f.Razon;

                // Filtrar a la dirección del caso. Si no se puede inferir, avisar y pasar todo.
                if (dirCasoETABS is not null)
                {
                    int antes = driftFilas.Count;
                    driftFilas = driftFilas
                        .Where(f => string.Equals(NormalizarDirCorto(f.Direccion), dirCasoETABS, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (driftFilas.Count == 0 && antes > 0)
                        AnexarAviso($"La tabla no reportó filas con dirección {dirCasoETABS} para el caso " +
                                    $"'{casoFiltro}' — revisa que el caso efectivamente cargue en {dirCasoETABS}.");
                }
                else
                {
                    AnexarAviso($"El caso '{casoFiltro}' no está asignado a X o Y en la pestaña Casos. " +
                                "El chequeo torsional procesa ambas componentes y puede marcar 1aP/1bP por " +
                                "movimiento transversal al sismo (falso positivo). Asigna CasoRsX/CasoRsY.");
                }

                driftsParaDetector = AdaptadorIrregularidades.ADriftInputs(driftFilas);
            }
            catch (Exception ex)
            {
                AnexarAviso($"No se pudo leer 'Story Max Over Avg Drifts' ({ex.Message}).");
                driftsParaDetector = Array.Empty<DriftInput>();
            }

            // Ruta alterna: chequeo por pares de extremos (NSR-10 A.3.3.1.1 estricto).
            // Requiere 2+ esquinas definidas por el usuario (o autodetectadas).
            if (_estado.UsarChequeoTorsionalDetallado)
            {
                var dirSismo = dirCasoETABS;
                if (dirSismo is null)
                {
                    AnexarAviso("Chequeo por pares activo pero el caso seleccionado no coincide con " +
                                "CasoRsX/CasoRsY ni un Quake X/Y. Asigna direcciones en la pestaña Casos. " +
                                "Mientras tanto se usa la tabla de ETABS.");
                }
                else if (_estado.EsquinasTorsionales.Count < 2)
                {
                    AnexarAviso("Chequeo por pares activo pero no hay esquinas definidas. " +
                                "Pulsa 'Detectar automáticamente' o ingresa los 4 joints esquineros. " +
                                "Mientras tanto se usa la tabla de ETABS.");
                }
                else
                {
                    try
                    {
                        var razonesPares = CalcularRazonesPorPares(casoFiltro, dirSismo);
                        if (razonesPares.Count > 0)
                        {
                            foreach (var r in razonesPares)
                                _ultimoTorsionalPorPares[(r.Piso, r.Direccion)] = r;
                            driftsParaDetector = ChequeoTorsionalDetallado.ADriftInputs(razonesPares);

                            double peorEtabs = _razonesEtabsUltimas
                                .Where(kv => string.Equals(kv.Key.Item2, dirSismo, StringComparison.OrdinalIgnoreCase))
                                .Select(kv => kv.Value).DefaultIfEmpty(1).Max();
                            var peor = razonesPares.MaxBy(r => r.Razon)!;
                            _lblTorsionalComparativa.Text =
                                $"Peor piso dir {dirSismo}: ETABS {peorEtabs:F3}  →  por pares " +
                                $"{peor.Razon:F3} (piso {peor.Piso}, {peor.LadoA.Joints.Count + peor.LadoB.Joints.Count} esquinas).";
                        }
                        else
                        {
                            AnexarAviso("Chequeo por pares no produjo resultados — revisa que los joints " +
                                        "esquineros existan y tengan derivas en el caso. Se usa la tabla de ETABS.");
                        }
                    }
                    catch (Exception ex)
                    {
                        AnexarAviso($"Chequeo por pares falló ({ex.Message}). Se usa la tabla de ETABS.");
                    }
                }
            }

            var (r1aP, r1bP) = DetectorAutomatico.DetectarTorsionales(driftsParaDetector, pisoBaseExcluir);
            if (r1aP is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_1aP] = r1aP;
            if (r1bP is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_1bP] = r1bP;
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

        // Ausencia de redundancia (A.3.3.8) — requiere análisis y casos X/Y asignados.
        // Lee cortantes por columna y por pier en el primer piso aéreo (sobre el nivel base):
        // si algún elemento concentra > 35 % del cortante basal, la estructura es no redundante.
        if (hayAnalisis && !string.IsNullOrEmpty(_estado.CasoRsX) && !string.IsNullOrEmpty(_estado.CasoRsY))
        {
            try
            {
                var storyCorte = DeterminarStoryCorte();
                if (storyCorte is not null)
                {
                    var cortantes = _estado.CortantesElem.LeerCortantes(storyCorte,
                        _estado.CasoRsX!, _estado.CasoRsY!);
                    var rRed = DetectorAutomatico.DetectarAusenciaRedundancia(cortantes);
                    if (rRed is not null)
                        _estado.DeteccionesAuto[CodigoIrregularidad.AusenciaRedundancia] = rRed;
                }
                else
                {
                    AnexarAviso("Redundancia (A.3.3.8): no hay un piso sobre el nivel base para evaluar el corte.");
                }
            }
            catch (Exception ex)
            {
                AnexarAviso($"Redundancia (A.3.3.8): no se pudo evaluar automáticamente ({ex.Message}).");
            }
        }
        else if (hayAnalisis)
        {
            AnexarAviso("Redundancia (A.3.3.8): asigna CasoRsX y CasoRsY en la pestaña Casos para la detección automática.");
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

    /// <summary>Normaliza "U1"/"X"/"Ux" → "X"; "U2"/"Y"/"Uy" → "Y"; otros → lo que venga.</summary>
    private static string NormalizarDirCorto(string d)
    {
        var t = (d ?? "").Trim();
        if (t.StartsWith("X", StringComparison.OrdinalIgnoreCase) || t.StartsWith("U1", StringComparison.OrdinalIgnoreCase)) return "X";
        if (t.StartsWith("Y", StringComparison.OrdinalIgnoreCase) || t.StartsWith("U2", StringComparison.OrdinalIgnoreCase)) return "Y";
        return t;
    }

    /// <summary>Resuelve si un caso corresponde al sismo en X o en Y. Prioridad:
    /// (1) asignación explícita del usuario en la pestaña Casos (CasoRsX / CasoRsY);
    /// (2) para casos espectrales, inspección de las cargas (U1 → X, U2 → Y) — si hay
    /// cargas en ambas direcciones es ambiguo y se devuelve null;
    /// (3) fallback por nombre del caso (contiene X/U1 o Y/U2).
    /// Devuelve null si no se puede inferir, para que el llamador avise.</summary>
    private string? DireccionDelCaso(string caso)
    {
        // 1) Asignación explícita.
        if (string.Equals(caso, _estado.CasoRsX, StringComparison.OrdinalIgnoreCase)) return "X";
        if (string.Equals(caso, _estado.CasoRsY, StringComparison.OrdinalIgnoreCase)) return "Y";

        // 2) Inspección de cargas espectrales.
        var cc = _estado.CasosDetectados.FirstOrDefault(c =>
            string.Equals(c.Nombre, caso, StringComparison.OrdinalIgnoreCase));
        if (cc?.Cargas is { Count: > 0 } cargas)
        {
            bool enU1 = cargas.Any(l => l.Direccion.StartsWith("U1", StringComparison.OrdinalIgnoreCase));
            bool enU2 = cargas.Any(l => l.Direccion.StartsWith("U2", StringComparison.OrdinalIgnoreCase));
            if (enU1 && !enU2) return "X";
            if (enU2 && !enU1) return "Y";
            // Carga en ambas: ambiguo, cae a null para que el usuario asigne manualmente.
            if (enU1 && enU2) return null;
        }

        // 3) Fallback por nombre.
        var up = caso.ToUpperInvariant();
        if (up.EndsWith("X") || up.Contains("U1")) return "X";
        if (up.EndsWith("Y") || up.Contains("U2")) return "Y";
        return null;
    }

    /// <summary>Carga (o reutiliza) el inventario de joints verticales del modelo, con sus
    /// coordenadas y piso asignado por elevación.</summary>
    private IReadOnlyDictionary<string, NSR10.EtabsAdapter.Modelos.JointVertical> GetJointsVerticalesCache()
    {
        if (_estado.JointsVerticales.Count > 0) return _estado.JointsVerticales;

        var crudos = _estado.Verticales.ListarJointsVerticales();
        var conPiso = _estado.Verticales.AsignarPisos(crudos, _estado.Pisos);
        _estado.JointsVerticales.Clear();
        foreach (var j in conPiso) _estado.JointsVerticales[j.Name] = j;
        return _estado.JointsVerticales;
    }

    /// <summary>Calcula la razón torsional por pares de extremos (NSR-10 A.3.3.1.1) para el
    /// caso y dirección dados, usando las esquinas del edificio que el usuario definió
    /// (o que la autodetección encontró) y los desplazamientos de arranque de los
    /// elementos verticales en cada piso.</summary>
    private IReadOnlyList<NSR10.Core.Modelos.RazonTorsionalPorPares>
        CalcularRazonesPorPares(string caso, string dirSismo)
    {
        var jointsMap = GetJointsVerticalesCache();
        if (jointsMap.Count == 0) return Array.Empty<NSR10.Core.Modelos.RazonTorsionalPorPares>();
        var derivas = _estado.Derivas.LeerDerivasPorJoint(caso, dirSismo, jointsMap);
        return ChequeoTorsionalDetallado.CalcularRazonesPorPares(_estado.EsquinasTorsionales, derivas);
    }

    /// <summary>Devuelve el nombre del piso inmediatamente sobre el nivel base — el nivel
    /// natural para el "corte" donde se evalúa redundancia. Si no hay piso base registrado,
    /// toma el piso más bajo con elevación &gt; 0.</summary>
    private string? DeterminarStoryCorte()
    {
        if (_estado.Pisos.Count == 0) return null;
        var asc = _estado.Pisos.OrderBy(p => p.Elevacion).ToList();
        if (!string.IsNullOrEmpty(_estado.PisoBase))
        {
            int idx = asc.FindIndex(p => string.Equals(p.Nombre, _estado.PisoBase, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0 && idx + 1 < asc.Count) return asc[idx + 1].Nombre;
        }
        return asc.FirstOrDefault(p => p.Elevacion > 0)?.Nombre;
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
        _dgvDetalle.Columns.Clear();
        _graficoPerfilIrreg.Configurar(Array.Empty<GraficoPerfil.FilaPerfil>(), null, "Valor");
        if (_dgvIrreg.CurrentRow?.Tag is not CodigoIrregularidad codigo)
        {
            _lblDetalleTitulo.Text = "Selecciona una irregularidad para ver el detalle piso a piso.";
            ConfigurarColumnasDetalleGeneral();
            return;
        }
        var def = Irregularidades.Definicion(codigo);
        bool esTorsional = codigo == CodigoIrregularidad.Irreg_1aP || codigo == CodigoIrregularidad.Irreg_1bP;
        bool mostrarPares = esTorsional && _estado.UsarChequeoTorsionalDetallado && _ultimoTorsionalPorPares.Count > 0;

        if (_estado.DeteccionesAuto.TryGetValue(codigo, out var deteccion))
        {
            _lblDetalleTitulo.Text =
                $"Análisis automático de {codigo.ToString().Replace("Irreg_", "")} ({def.Descripcion}) · " +
                $"{deteccion.Detalles.Count} ocurrencia(s)";
            if (mostrarPares)
            {
                ConfigurarColumnasDetalleTorsionalPorPares();
                PoblarDetalleTorsionalPorPares(codigo);
            }
            // Para redundancia, los detalles son elementos verticales con su fracción de V basal.
            else if (codigo == CodigoIrregularidad.AusenciaRedundancia)
            {
                ConfigurarColumnasDetalleRedundancia();
                foreach (var d in deteccion.Detalles)
                    _dgvDetalle.Rows.Add(d.Piso, d.Direccion, (d.Valor * 100).ToString("F1") + " %", d.Criterio);
            }
            else
            {
                ConfigurarColumnasDetalleGeneral();
                foreach (var d in deteccion.Detalles)
                    _dgvDetalle.Rows.Add(d.Piso, d.Direccion, d.Valor.ToString("F3"), d.Criterio);
            }

            // Perfil visual: valores por piso (o por elemento, para redundancia).
            var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
                .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
            int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;
            List<GraficoPerfil.FilaPerfil> filas;
            if (codigo == CodigoIrregularidad.AusenciaRedundancia)
            {
                // Una barra por elemento (ordenado por fracción desc) con el % V basal.
                filas = deteccion.Detalles
                    .OrderByDescending(d => d.Valor)
                    .Select(d => new GraficoPerfil.FilaPerfil(
                        $"{d.Piso} ({d.Direccion})", d.Valor * 100, Resaltada: true))
                    .ToList();
            }
            else
            {
                filas = deteccion.Detalles
                    .GroupBy(d => d.Piso)
                    .Select(g => new GraficoPerfil.FilaPerfil(g.Key, g.Max(x => x.Valor), Resaltada: true))
                    .OrderBy(f => Clave(f.Piso))
                    .ToList();
            }
            double? umbral = codigo switch
            {
                CodigoIrregularidad.Irreg_1aP => 1.2,
                CodigoIrregularidad.Irreg_1bP => 1.4,
                CodigoIrregularidad.Irreg_1aA => 0.70,
                CodigoIrregularidad.Irreg_1bA => 0.60,
                CodigoIrregularidad.Irreg_2A  => 1.5,
                CodigoIrregularidad.AusenciaRedundancia => 35.0,
                _ => (double?)null,
            };
            string titulo = codigo switch
            {
                CodigoIrregularidad.Irreg_1aP or CodigoIrregularidad.Irreg_1bP => "δmax / δprom",
                CodigoIrregularidad.Irreg_1aA or CodigoIrregularidad.Irreg_1bA => "K_i / K_sup",
                CodigoIrregularidad.Irreg_2A  => "m_i / m_adyacente",
                CodigoIrregularidad.AusenciaRedundancia => "% V basal",
                _ => "Valor",
            };
            _graficoPerfilIrreg.Configurar(filas, umbral, titulo);
        }
        else if (mostrarPares)
        {
            // Sin detección pero el usuario quiere auditar los números: también mostramos
            // el desglose por pares (todas las razones quedan por debajo de 1.20).
            ConfigurarColumnasDetalleTorsionalPorPares();
            PoblarDetalleTorsionalPorPares(codigo);
            _lblDetalleTitulo.Text =
                $"{codigo.ToString().Replace("Irreg_", "")}: sin ocurrencias — todas las razones por pares " +
                $"están por debajo del umbral. Muestra los números para auditoría.";
        }
        else if (def.Modo == ModoDeteccion.Auto || def.Modo == ModoDeteccion.Semiautomatica)
        {
            ConfigurarColumnasDetalleGeneral();
            _lblDetalleTitulo.Text =
                $"{codigo.ToString().Replace("Irreg_", "")}: sin ocurrencias detectadas automáticamente " +
                $"para el caso seleccionado.";
        }
        else
        {
            ConfigurarColumnasDetalleGeneral();
            _lblDetalleTitulo.Text =
                $"{codigo.ToString().Replace("Irreg_", "")}: irregularidad manual. " +
                $"Márcala con el checkbox y escribe la justificación en la columna Nota.";
        }
    }

    private void ConfigurarColumnasDetalleGeneral()
    {
        _dgvDetalle.Columns.Clear();
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Piso", Width = 110 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dir.", Width = 50 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Valor", Width = 100 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn
            { HeaderText = "Criterio activado", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
    }

    private void ConfigurarColumnasDetalleRedundancia()
    {
        _dgvDetalle.Columns.Clear();
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Elemento", Width = 110 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dir.", Width = 50 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "% V basal", Width = 100 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn
            { HeaderText = "Criterio activado", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
    }

    private void ConfigurarColumnasDetalleTorsionalPorPares()
    {
        _dgvDetalle.Columns.Clear();
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Piso", Width = 80 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dir", Width = 40 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lado A", Width = 140 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "δA", Width = 90 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lado B", Width = 140 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "δB", Width = 90 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "δmax", Width = 90 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "δprom", Width = 90 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Razón", Width = 70 });
        _dgvDetalle.Columns.Add(new DataGridViewTextBoxColumn
            { HeaderText = "Veredicto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
    }

    /// <summary>Puebla el grid con el desglose por pares y pinta la fila según si supera
    /// el umbral del código (1.2 para 1aP, 1.4 para 1bP). Ordena por piso de abajo arriba.</summary>
    private void PoblarDetalleTorsionalPorPares(CodigoIrregularidad codigo)
    {
        double umbral = codigo == CodigoIrregularidad.Irreg_1bP ? 1.4 : 1.2;
        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;

        var ordenadas = _ultimoTorsionalPorPares.Values
            .OrderBy(r => Clave(r.Piso)).ToList();

        string FmtDelta(double d) => d.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture);
        string FmtJoints(ParExtremo p) => $"{p.Etiqueta} [{string.Join(",", p.Joints.Select(j => j.JointId))}]";

        foreach (var r in ordenadas)
        {
            string veredicto = r.Razon > umbral
                ? $"{r.Razon:F3} > {umbral:F2}  → irregular"
                : $"{r.Razon:F3} ≤ {umbral:F2}  → regular";
            int idx = _dgvDetalle.Rows.Add(
                r.Piso, r.Direccion,
                FmtJoints(r.LadoA), FmtDelta(r.LadoA.DeltaProm),
                FmtJoints(r.LadoB), FmtDelta(r.LadoB.DeltaProm),
                FmtDelta(r.DeltaMax), FmtDelta(r.DeltaProm),
                r.Razon.ToString("F3"),
                veredicto);
            if (r.Razon > umbral)
            {
                _dgvDetalle.Rows[idx].DefaultCellStyle.BackColor = Color.MistyRose;
                _dgvDetalle.Rows[idx].DefaultCellStyle.ForeColor = Color.Firebrick;
            }
        }

        // Gráfico de perfil con la razón por piso.
        var filas = ordenadas
            .Select(r => new GraficoPerfil.FilaPerfil(r.Piso, r.Razon, Resaltada: r.Razon > umbral))
            .ToList();
        _graficoPerfilIrreg.Configurar(filas, umbral, "Razón δmax / δprom (pares)");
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
