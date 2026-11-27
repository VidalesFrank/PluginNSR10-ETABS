using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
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
    private ComboBox _cbCasoIrregX = null!;
    private ComboBox _cbCasoIrregY = null!;
    private Button _btnRecalcularIrreg = null!;
    private CheckBox _chkTorsionalDetallado = null!;
    private Label _lblTorsionalComparativa = null!;
    private GraficoPerfil _graficoPerfilIrreg = null!;
    private GroupBox _grpEsquinas = null!;
    private TextBox _txtEsq1 = null!, _txtEsq2 = null!, _txtEsq3 = null!, _txtEsq4 = null!;
    private Button _btnDetectarEsq = null!;
    private Button _btnDiagnosticarEsq = null!;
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

        root.Controls.Add(new Label { Text = "Casos sísmicos para auto-chequeo", AutoSize = false, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        var panelCaso = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };

        panelCaso.Controls.Add(new Label { Text = "Dir X:", AutoSize = true, Margin = new Padding(0, 10, 4, 0) });
        _cbCasoIrregX = new ComboBox { Width = 190, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 6, 10, 0) };
        _cbCasoIrregX.SelectedIndexChanged += (_, _) =>
        {
            if (_refrescandoIrreg) return;
            _estado.CasoIrregX = _cbCasoIrregX.SelectedItem as string;
            MarcarConfigSucia();
            RefrescarPestaña_Irregularidades();
        };
        panelCaso.Controls.Add(_cbCasoIrregX);

        panelCaso.Controls.Add(new Label { Text = "Dir Y:", AutoSize = true, Margin = new Padding(0, 10, 4, 0) });
        _cbCasoIrregY = new ComboBox { Width = 190, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 6, 10, 0) };
        _cbCasoIrregY.SelectedIndexChanged += (_, _) =>
        {
            if (_refrescandoIrreg) return;
            _estado.CasoIrregY = _cbCasoIrregY.SelectedItem as string;
            MarcarConfigSucia();
            RefrescarPestaña_Irregularidades();
        };
        panelCaso.Controls.Add(_cbCasoIrregY);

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
            MarcarConfigSucia();
            RefrescarPestaña_Irregularidades();
        };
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

        _btnDiagnosticarEsq = new Button
        {
            Text = "Diagnosticar detección", AutoSize = true, Margin = new Padding(4, 0, 0, 0),
        };
        _btnDiagnosticarEsq.Click += (_, _) => MostrarDiagnosticoEsquinas();
        fila.Controls.Add(_btnDiagnosticarEsq);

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
        var pisoObjetivo = DeterminarStoryCorte();
        var entradas = new[]
        {
            _txtEsq1.Text?.Trim() ?? "",
            _txtEsq2.Text?.Trim() ?? "",
            _txtEsq3.Text?.Trim() ?? "",
            _txtEsq4.Text?.Trim() ?? "",
        }.Where(s => !string.IsNullOrEmpty(s)).ToList();

        // Lo que el usuario escribe es casi seguro un Label ("8", "36"). Lo resolvemos a
        // Name con el piso objetivo como desambiguador. Si el usuario escribió un Name
        // directo, ResolverNameDesdeEntrada lo deja pasar.
        var nuevos = entradas
            .Select(e => ResolverNameDesdeEntrada(e, pisoObjetivo))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _estado.EsquinasTorsionales.Clear();
        _estado.EsquinasTorsionales.AddRange(nuevos);
        MarcarConfigSucia();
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
            string elegidosLabels = string.Join(", ", resultado.JointIds.Select(LabelDeName));
            _lblEsquinasEstado.Text =
                $"Piso usado: {pisoUsado}  ·  {resultado.Candidatos} candidatos ({filtroTxt})  ·  " +
                $"{distTxt}  ·  elegidos (labels): {elegidosLabels}";
            _lblEsquinasEstado.ForeColor = Color.DarkGreen;
            MarcarConfigSucia();
            RefrescarPestaña_Irregularidades();
        }
        catch (Exception ex)
        {
            _lblEsquinasEstado.Text = $"Detección falló: {ex.Message}";
            _lblEsquinasEstado.ForeColor = Color.Firebrick;
        }
    }

    /// <summary>Volcado detallado del estado de detección de esquinas: clasificación de
    /// frames/áreas en ETABS, pisos y sus elevaciones, joints verticales detectados y
    /// agrupados por piso, pool filtrado al piso objetivo con sus coordenadas, bbox y
    /// esquinas elegidas. Se muestra en un dialog con botón para copiar al portapapeles.
    /// El propósito es identificar por qué la detección automática puede estar escogiendo
    /// joints geométricamente equivocados (planta no rectangular, tolerancia de elevación
    /// muy estricta, frames no clasificados como columna, piso objetivo mal calculado).</summary>
    private void MostrarDiagnosticoEsquinas()
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Diagnóstico de detección de esquinas ===");
            sb.AppendLine($"Generado: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();

            var df = _estado.Verticales.DiagnosticarFrames();
            sb.AppendLine($"Frames totales: {df.Total}");
            sb.AppendLine($"  · Columnas (Design Orientation = Column): {df.Columna}");
            sb.AppendLine($"  · Vigas (Beam): {df.Viga}");
            sb.AppendLine($"  · Otros / Null (brace, no clasificado, inclinados): {df.Otros}");
            if (df.Error > 0) sb.AppendLine($"  · Con error al leer orientación: {df.Error}");
            sb.AppendLine();

            var da = _estado.Verticales.DiagnosticarAreas();
            sb.AppendLine($"Áreas totales: {da.Total}");
            sb.AppendLine($"  · Muros (Design Orientation = Wall): {da.Muro}");
            sb.AppendLine($"  · Otros / Null (losas, rampas): {da.Otros}");
            if (da.Error > 0) sb.AppendLine($"  · Con error al leer orientación: {da.Error}");
            sb.AppendLine();

            sb.AppendLine("Pisos reportados por ETABS (ascendente):");
            foreach (var p in _estado.Pisos.OrderBy(p => p.Elevacion))
            {
                string master = p.EsMaestro ? "  [master]" : "";
                sb.AppendLine($"  · {p.Nombre,-14} elev={p.Elevacion,8:F3} m   altura={p.Altura,6:F3} m{master}");
            }
            sb.AppendLine();
            sb.AppendLine($"PisoBase configurado (pestaña Sitio): {(_estado.PisoBase ?? "(no definido)")}");

            string? pisoObjetivo = DeterminarStoryCorte();
            sb.AppendLine($"Piso objetivo para esquinas: {(pisoObjetivo ?? "(no se pudo determinar)")}");
            sb.AppendLine();

            var cache = GetJointsVerticalesCache();
            sb.AppendLine($"Joints verticales en caché: {cache.Count}");
            if (cache.Count > 0)
            {
                double zMin = cache.Values.Min(j => j.Z);
                double zMax = cache.Values.Max(j => j.Z);
                int sinPiso = cache.Values.Count(j => string.IsNullOrEmpty(j.Story));
                sb.AppendLine($"  · Rango Z: [{zMin:F3}, {zMax:F3}] m");
                sb.AppendLine($"  · Columnas: {cache.Values.Count(j => j.ViveEnColumna)}   Muros: {cache.Values.Count(j => j.ViveEnMuro)}");
                sb.AppendLine($"  · Sin piso asignado (fuera de tolerancia ±1 mm en AsignarPisos): {sinPiso}");
                if (sinPiso > 0)
                {
                    sb.AppendLine("     Muestra de joints sin piso (ETABS no pudo resolver Label/Story):");
                    foreach (var j in cache.Values.Where(j => string.IsNullOrEmpty(j.Story)).Take(5))
                        sb.AppendLine($"       Label={j.Label,-6} Name={j.Name,-12} Z={j.Z,8:F4} m");
                }

                var porPiso = cache.Values
                    .GroupBy(j => string.IsNullOrEmpty(j.Story) ? "(sin piso)" : j.Story)
                    .Select(g => new {
                        Piso = g.Key,
                        Total = g.Count(),
                        Col = g.Count(j => j.ViveEnColumna),
                        Mur = g.Count(j => j.ViveEnMuro),
                    })
                    .ToList();

                var ordenPiso = _estado.Pisos.Select((p, i) => (p.Nombre, i))
                    .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
                int Clave(string p) => ordenPiso.TryGetValue(p, out var i) ? i : int.MaxValue;

                sb.AppendLine("  · Distribución por piso:");
                foreach (var g in porPiso.OrderBy(x => Clave(x.Piso)))
                    sb.AppendLine($"       {g.Piso,-14} total={g.Total,3}   col={g.Col,3}   muro={g.Mur,3}");
            }
            sb.AppendLine();

            var (pool, pisoUsado, fuente) = ObtenerPoolDeCandidatos(cache);
            sb.AppendLine($"Pool filtrado (fuente: {fuente}):");
            sb.AppendLine($"  · Piso usado: {pisoUsado}");
            sb.AppendLine($"  · Tamaño del pool: {pool.Count}");

            if (pool.Count > 0)
            {
                double xMin = pool.Min(j => j.X), xMax = pool.Max(j => j.X);
                double yMin = pool.Min(j => j.Y), yMax = pool.Max(j => j.Y);
                sb.AppendLine($"  · Bbox del pool: X=[{xMin:F3}, {xMax:F3}]   Y=[{yMin:F3}, {yMax:F3}]   m");
                sb.AppendLine($"  · En pool — columnas: {pool.Count(j => j.ViveEnColumna)}   muros: {pool.Count(j => j.ViveEnMuro)}");
                sb.AppendLine();
                sb.AppendLine("  Joints del pool (ordenados por Y, luego X). [C]=columna, [M]=muro:");
                sb.AppendLine("  Label = visible en ETABS; Name = unique interno (usado para joins de datos).");
                foreach (var j in pool.OrderBy(j => j.Y).ThenBy(j => j.X))
                {
                    string tags = (j.ViveEnColumna ? "C" : "") + (j.ViveEnMuro ? "M" : "");
                    sb.AppendLine($"       Label={j.Label,-6} Name={j.Name,-12} X={j.X,10:F3}  Y={j.Y,10:F3}  Z={j.Z,8:F3}  [{tags}]");
                }
                sb.AppendLine();

                var res = ElementosVerticalesReader.DetectarEsquinas(pool);
                sb.AppendLine("Detección de esquinas (algoritmo actual = más cercano a cada vértice del bbox):");
                sb.AppendLine($"  · Candidatos tras filtro de pool: {res.Candidatos}   (solo columnas: {(res.SoloColumnas ? "sí" : "no")})");
                if (res.DistanciasBbox.Count == 4)
                {
                    string[] vert = { "(xmin,ymin)", "(xmax,ymin)", "(xmin,ymax)", "(xmax,ymax)" };
                    for (int i = 0; i < 4; i++)
                    {
                        string nm = i < res.JointIds.Count ? res.JointIds[i] : "(n/a)";
                        string lb = i < res.JointIds.Count ? LabelDeName(res.JointIds[i]) : "(n/a)";
                        sb.AppendLine($"  · {vert[i],-14} → Label={lb,-6} Name={nm,-12} d_bbox={res.DistanciasBbox[i],7:F3} m");
                    }
                }
                else
                {
                    var listado = res.JointIds.Select(n => $"Label={LabelDeName(n)} (Name={n})");
                    sb.AppendLine($"  · {res.JointIds.Count} joint(s) escogido(s) (había menos de 4 candidatos en el pool): {string.Join(" | ", listado)}");
                }
                sb.AppendLine();
                sb.AppendLine("Lectura rápida:");
                sb.AppendLine("  · Si d_bbox es grande (> 0.5 m) en alguna esquina, puede que la planta no sea");
                sb.AppendLine("    rectangular (L/U/T) y el joint elegido no sea una esquina real.");
                sb.AppendLine("  · Si el pool es pequeño comparado con el total de joints verticales, revisa que");
                sb.AppendLine("    el piso objetivo sea el correcto y que la asignación por elevación esté funcionando.");
                sb.AppendLine("  · Si hay joints 'sin piso' muchos, baja la tolerancia (desfases de losa en el modelo).");
                sb.AppendLine("  · Si 'Columnas en pool' es 0, los frames verticales no están clasificados como Column.");
            }
            else
            {
                sb.AppendLine("  ⚠ Pool vacío — no hay joints para detectar esquinas.");
            }

            MostrarReporteEnDialogo("Diagnóstico de detección de esquinas", sb.ToString());
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                $"Falló el diagnóstico:\n\n{ex.Message}\n\n{ex.StackTrace}",
                "Diagnóstico", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void MostrarReporteEnDialogo(string titulo, string texto)
    {
        using var dlg = new Form
        {
            Text = titulo,
            Size = new Size(960, 640),
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = true,
            ShowInTaskbar = false,
        };
        var tb = new TextBox
        {
            Multiline = true, ReadOnly = true, Dock = DockStyle.Fill,
            ScrollBars = ScrollBars.Both, WordWrap = false,
            Font = new Font("Consolas", 9.5f),
            Text = texto,
        };
        var panelBtn = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 44,
            FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8),
        };
        var btnCerrar = new Button { Text = "Cerrar", AutoSize = true, Margin = new Padding(4) };
        btnCerrar.Click += (_, _) => dlg.Close();
        var btnCopy = new Button { Text = "Copiar al portapapeles", AutoSize = true, Margin = new Padding(4) };
        btnCopy.Click += (_, _) =>
        {
            try { Clipboard.SetText(texto); btnCopy.Text = "¡Copiado!"; }
            catch (Exception ex) { btnCopy.Text = "Error al copiar: " + ex.Message; }
        };
        panelBtn.Controls.Add(btnCerrar);
        panelBtn.Controls.Add(btnCopy);
        dlg.Controls.Add(tb);
        dlg.Controls.Add(panelBtn);
        dlg.ShowDialog(this);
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
        // El estado guarda Names (ID interno) para joins con JointDrifts. La UI muestra
        // Labels (lo que el usuario ve en ETABS).
        var e = _estado.EsquinasTorsionales;
        _txtEsq1.Text = e.Count > 0 ? LabelDeName(e[0]) : "";
        _txtEsq2.Text = e.Count > 1 ? LabelDeName(e[1]) : "";
        _txtEsq3.Text = e.Count > 2 ? LabelDeName(e[2]) : "";
        _txtEsq4.Text = e.Count > 3 ? LabelDeName(e[3]) : "";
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

        // Poblar ambos combos (solo casos sísmicos: Quake estático + RS). Pre-llenar con
        // lo que el usuario había elegido antes, o con CasoRsX/CasoRsY si están asignados.
        PoblarComboCasoSismico(_cbCasoIrregX, "X");
        PoblarComboCasoSismico(_cbCasoIrregY, "Y");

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

        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;

        // Casos sísmicos a evaluar en cada dirección. Omitimos una dirección si no hay caso
        // asignado — pero avisamos para que el usuario sepa que el chequeo quedó incompleto.
        var casosAEvaluar = new List<(string Caso, string Dir)>();
        if (!string.IsNullOrEmpty(_estado.CasoIrregX)) casosAEvaluar.Add((_estado.CasoIrregX!, "X"));
        else AnexarAviso("No hay caso sísmico asignado para dir X (combo 'Dir X'). 1aP/1bP y 1aA/1bA en X no se evaluarán.");
        if (!string.IsNullOrEmpty(_estado.CasoIrregY)) casosAEvaluar.Add((_estado.CasoIrregY!, "Y"));
        else AnexarAviso("No hay caso sísmico asignado para dir Y (combo 'Dir Y'). 1aP/1bP y 1aA/1bA en Y no se evaluarán.");

        // El nivel base del edificio se excluye de los chequeos de altura y torsión: en
        // Mass Summary el piso base trae solo el peso propio de arranque de columnas/muros
        // y produciría un falso positivo 2A. En Story Stiffness el nivel base puede tener
        // rigidez inusualmente alta por apoyos rígidos. NSR-10 A.3.3 se evalúa para la
        // estructura SOBRE el nivel base (A.4.2).
        string? pisoBaseExcluir = _estado.PisoBase;
        if (!string.IsNullOrEmpty(pisoBaseExcluir))
            AnexarAviso($"Nivel base '{pisoBaseExcluir}' excluido de los chequeos 1aP/1bP, 1aA/1bA y 2A (A.4.2).");

        // Torsión (1aP / 1bP) — corre en AMBAS direcciones y combina al final.
        _ultimoTorsionalPorPares.Clear();
        _razonesEtabsUltimas.Clear();
        _lblTorsionalComparativa.Text = "";
        if (hayAnalisis && casosAEvaluar.Count > 0)
        {
            var driftsParaDetectorTodos = new List<DriftInput>();
            var peoresPorDir = new Dictionary<string, (double EtabsPeor, RazonTorsionalPorPares? ParPeor)>();

            foreach (var (caso, dir) in casosAEvaluar)
            {
                try
                {
                    var driftFilas = _estado.Tablas.GetMaxOverAvgDrifts(caso)
                        .Where(d => string.Equals(d.Caso, caso, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    foreach (var f in driftFilas)
                        _razonesEtabsUltimas[(f.Piso, NormalizarDirCorto(f.Direccion))] = f.Razon;

                    // Filtramos a la dirección objetivo de este caso. El combo del usuario YA
                    // dice en qué dirección estamos; no inferimos del caso.
                    var filasDir = driftFilas
                        .Where(f => string.Equals(NormalizarDirCorto(f.Direccion), dir, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                    if (filasDir.Count == 0 && driftFilas.Count > 0)
                        AnexarAviso($"Caso '{caso}' no reportó filas con componente {dir} en Max Over Avg Drifts.");

                    IEnumerable<DriftInput> driftsEsteCaso = AdaptadorIrregularidades.ADriftInputs(filasDir);

                    // Chequeo detallado por pares (NSR-10 A.3.3.1.1 estricto) si está activo.
                    if (_estado.UsarChequeoTorsionalDetallado)
                    {
                        if (_estado.EsquinasTorsionales.Count < 2)
                        {
                            AnexarAviso("Chequeo por pares activo pero no hay esquinas definidas. " +
                                        "Pulsa 'Detectar automáticamente'. Mientras tanto se usa la tabla de ETABS.");
                        }
                        else
                        {
                            try
                            {
                                var razonesPares = CalcularRazonesPorPares(caso, dir);
                                if (razonesPares.Count > 0)
                                {
                                    foreach (var r in razonesPares)
                                        _ultimoTorsionalPorPares[(r.Piso, r.Direccion)] = r;
                                    driftsEsteCaso = ChequeoTorsionalDetallado.ADriftInputs(razonesPares);

                                    var peorPar = razonesPares.MaxBy(r => r.Razon)!;
                                    double peorEtabsDir = _razonesEtabsUltimas
                                        .Where(kv => string.Equals(kv.Key.Item2, dir, StringComparison.OrdinalIgnoreCase))
                                        .Select(kv => kv.Value).DefaultIfEmpty(1).Max();
                                    peoresPorDir[dir] = (peorEtabsDir, peorPar);
                                }
                                else
                                {
                                    AnexarAviso($"Chequeo por pares no produjo resultados en dir {dir} — se usa la tabla de ETABS.");
                                }
                            }
                            catch (Exception ex)
                            {
                                AnexarAviso($"Chequeo por pares dir {dir} falló ({ex.Message}). Se usa la tabla.");
                            }
                        }
                    }

                    driftsParaDetectorTodos.AddRange(driftsEsteCaso);
                }
                catch (Exception ex)
                {
                    AnexarAviso($"Dir {dir}: no se pudo leer 'Story Max Over Avg Drifts' ({ex.Message}).");
                }
            }

            // Label comparativo: una línea por dirección con el peor piso.
            if (peoresPorDir.Count > 0)
            {
                _lblTorsionalComparativa.Text = string.Join("  ·  ",
                    peoresPorDir.Select(kv =>
                        $"Dir {kv.Key}: ETABS {kv.Value.EtabsPeor:F3} → pares {kv.Value.ParPeor!.Razon:F3} (piso {kv.Value.ParPeor.Piso})"));
            }

            // Detector unificado: la lista mezcla DriftInput de X y Y; el Core preserva la
            // dirección por fila, así que las ocurrencias quedan correctamente etiquetadas.
            var (r1aP, r1bP) = DetectorAutomatico.DetectarTorsionales(driftsParaDetectorTodos, pisoBaseExcluir);
            r1aP = ReescribirNotaPorDireccion(r1aP, "δmax/δprom");
            r1bP = ReescribirNotaPorDireccion(r1bP, "δmax/δprom");
            if (r1aP is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_1aP] = r1aP;
            if (r1bP is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_1bP] = r1bP;
        }

        // Piso flexible (1aA / 1bA) — corre en AMBAS direcciones y combina.
        if (hayAnalisis && casosAEvaluar.Count > 0)
        {
            var rigidezInputsTodos = new List<RigidezInput>();
            foreach (var (caso, dir) in casosAEvaluar)
            {
                try
                {
                    var rigidezFilas = _estado.Tablas.GetStoryStiffness(caso)
                        .Where(r => string.Equals(r.Caso, caso, StringComparison.OrdinalIgnoreCase))
                        .Where(r => string.Equals(NormalizarDirCorto(r.Direccion), dir, StringComparison.OrdinalIgnoreCase));
                    rigidezInputsTodos.AddRange(AdaptadorIrregularidades.ARigidezInputs(rigidezFilas));
                }
                catch (Exception ex)
                {
                    AnexarAviso($"Dir {dir}: no se pudo leer 'Story Stiffness' ({ex.Message}).");
                }
            }
            if (rigidezInputsTodos.Count > 0)
            {
                rigidezInputsTodos.Sort((a, b) =>
                {
                    int c = Clave(a.Piso).CompareTo(Clave(b.Piso));
                    return c != 0 ? c : string.Compare(a.Direccion, b.Direccion, StringComparison.Ordinal);
                });
                var (r1aA, r1bA) = DetectorAutomatico.DetectarPisoFlexible(rigidezInputsTodos, pisoBaseExcluir);
                r1aA = ReescribirNotaPorDireccion(r1aA, "K_i/K_sup");
                r1bA = ReescribirNotaPorDireccion(r1bA, "K_i/K_sup");
                if (r1aA is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_1aA] = r1aA;
                if (r1bA is not null) _estado.DeteccionesAuto[CodigoIrregularidad.Irreg_1bA] = r1bA;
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

    /// <summary>Puebla el combo con los casos sísmicos del modelo (Quake estático + RS).
    /// Pre-selecciona en orden: (1) la preferencia previa del usuario para esta dirección
    /// (<c>_estado.CasoIrreg*</c>), (2) el caso RS* asignado en la pestaña Casos para la
    /// misma dirección, (3) cualquier caso cuyo nombre sugiera esa dirección, (4) el primero
    /// de la lista. La elección queda escrita en <c>_estado.CasoIrreg*</c>.</summary>
    private void PoblarComboCasoSismico(ComboBox combo, string dir)
    {
        var casosSismicos = _estado.CasosDetectados
            .Where(c => c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.Espectral ||
                        c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.EstaticoSismico)
            .Select(c => c.Nombre)
            .ToList();

        combo.BeginUpdate();
        combo.Items.Clear();
        foreach (var n in casosSismicos) combo.Items.Add(n);

        string? preferencia = dir == "X" ? _estado.CasoIrregX : _estado.CasoIrregY;
        string? casoRsPrevio = dir == "X" ? _estado.CasoRsX : _estado.CasoRsY;
        string? elegido = null;

        if (preferencia is not null && casosSismicos.Contains(preferencia)) elegido = preferencia;
        else if (casoRsPrevio is not null && casosSismicos.Contains(casoRsPrevio)) elegido = casoRsPrevio;
        else elegido = casosSismicos.FirstOrDefault(n =>
            DireccionDelCaso(n) is string d && string.Equals(d, dir, StringComparison.OrdinalIgnoreCase));
        if (elegido is null && casosSismicos.Count > 0) elegido = casosSismicos[0];

        if (elegido is not null) combo.SelectedItem = elegido;
        if (dir == "X") _estado.CasoIrregX = elegido;
        else _estado.CasoIrregY = elegido;
        combo.EndUpdate();
    }

    /// <summary>Reescribe la nota de una detección automática agrupando las ocurrencias por
    /// dirección: "X: 3 pisos (peor 1.45) · Y: 1 piso (1.21)". Hace explícito el resumen
    /// cuando el chequeo corre en ambas direcciones simultáneamente.</summary>
    private static DeteccionAutomatica? ReescribirNotaPorDireccion(
        DeteccionAutomatica? det, string etiquetaValor)
    {
        if (det is null) return null;
        var porDir = det.Detalles
            .GroupBy(d => string.IsNullOrEmpty(d.Direccion) ? "—" : d.Direccion.ToUpperInvariant())
            .OrderBy(g => g.Key)
            .ToList();
        if (porDir.Count == 0) return det;

        var partes = porDir.Select(g =>
        {
            int n = g.Count();
            double peor = g.Max(x => x.Valor);
            return n == 1
                ? $"Dir {g.Key}: 1 piso ({etiquetaValor} = {peor:F3})"
                : $"Dir {g.Key}: {n} pisos (peor {etiquetaValor} = {peor:F3})";
        });
        string nota = string.Join("  ·  ", partes);
        var evalMod = det.Evaluacion with { Nota = nota };
        return det with { Evaluacion = evalMod };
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

    /// <summary>Carga (o reutiliza) el inventario de joints verticales del modelo. Cada
    /// joint ya trae Name (interno), Label (visible al usuario) y Story asignados por
    /// ETABS en el reader — no hay que inferir el piso por elevación.</summary>
    private IReadOnlyDictionary<string, NSR10.EtabsAdapter.Modelos.JointVertical> GetJointsVerticalesCache()
    {
        if (_estado.JointsVerticales.Count > 0) return _estado.JointsVerticales;

        var crudos = _estado.Verticales.ListarJointsVerticales();
        _estado.JointsVerticales.Clear();
        foreach (var j in crudos) _estado.JointsVerticales[j.Name] = j;

        // Si al autocargar el JSON del proyecto quedaron esquinas pendientes como
        // coordenadas X,Y, ahora que el cache está poblado las resolvemos a Names.
        ProyectoConfigMapper.ResolverEsquinasPendientes(_estado);
        return _estado.JointsVerticales;
    }

    /// <summary>Devuelve el Label (lo que el usuario ve en ETABS) a partir del Name (unique
    /// interno) consultando el cache. Si no está en el cache, devuelve el Name sin tocar.</summary>
    private string LabelDeName(string name)
        => _estado.JointsVerticales.TryGetValue(name, out var j) ? j.Label : name;

    /// <summary>Resuelve una entrada de usuario (típicamente un Label como "8" o "36") al
    /// Name interno correspondiente, usando el piso objetivo (primer piso aéreo) para
    /// desambiguar — porque los Labels se repiten por piso. Si no encuentra match por Label,
    /// asume que el usuario escribió un Name directo y lo devuelve tal cual.</summary>
    private string ResolverNameDesdeEntrada(string entrada, string? pisoObjetivo)
    {
        if (string.IsNullOrEmpty(entrada)) return entrada;
        var cache = _estado.JointsVerticales;

        // 1) Si lo que escribió es ya un Name válido en el cache, listo.
        if (cache.ContainsKey(entrada)) return entrada;

        // 2) Buscar por Label + piso objetivo.
        if (!string.IsNullOrEmpty(pisoObjetivo))
        {
            var porLabelPiso = cache.Values.FirstOrDefault(j =>
                string.Equals(j.Label, entrada, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(j.Story, pisoObjetivo, StringComparison.OrdinalIgnoreCase));
            if (porLabelPiso is not null) return porLabelPiso.Name;
        }

        // 3) Buscar por Label en cualquier piso (si el usuario no definió PisoBase y el
        // Label es único en el modelo). Si hay colisión, tomamos el primero — no ideal
        // pero mejor que fallar.
        var porLabel = cache.Values.FirstOrDefault(j =>
            string.Equals(j.Label, entrada, StringComparison.OrdinalIgnoreCase));
        if (porLabel is not null) return porLabel.Name;

        // 4) No se pudo resolver: devolver lo que escribió (que fallará aguas abajo pero
        // con mensaje claro).
        return entrada;
    }

    /// <summary>Calcula la razón torsional por pares de extremos (NSR-10 A.3.3.1.1) para el
    /// caso y dirección dados, usando las esquinas del edificio que el usuario definió
    /// (o que la autodetección encontró) y los desplazamientos de arranque de los
    /// elementos verticales en cada piso.
    ///
    /// Las 4 esquinas se guardan como Names de un solo piso (típicamente el primer aéreo).
    /// Pero el chequeo se debe aplicar en TODOS los pisos: se expanden las 4 esquinas base
    /// a los joints equivalentes en todos los pisos por coincidencia de coordenada (X, Y)
    /// — asume columnas pasantes.</summary>
    private IReadOnlyList<NSR10.Core.Modelos.RazonTorsionalPorPares>
        CalcularRazonesPorPares(string caso, string dirSismo)
    {
        var jointsMap = GetJointsVerticalesCache();
        if (jointsMap.Count == 0) return Array.Empty<NSR10.Core.Modelos.RazonTorsionalPorPares>();
        var esquinasExpandidas = ExpandirEsquinasATodosLosPisos(_estado.EsquinasTorsionales);
        var derivas = _estado.Derivas.LeerDerivasPorJoint(caso, dirSismo, jointsMap);
        return ChequeoTorsionalDetallado.CalcularRazonesPorPares(esquinasExpandidas, derivas);
    }

    /// <summary>Convierte los 4 Names "esquinas base" (de un solo piso) al conjunto completo
    /// de Names equivalentes en TODOS los pisos del modelo, por coincidencia de coordenadas
    /// globales (X, Y) con tolerancia pequeña. Asume que las columnas esquineras son
    /// pasantes (misma X, Y en cada piso). Si una columna termina a mitad de altura, solo
    /// aparece en los pisos donde existe — los pisos superiores simplemente no incluirán
    /// ese Name y el cálculo por pares seguirá funcionando con los que queden.</summary>
    private IReadOnlyCollection<string> ExpandirEsquinasATodosLosPisos(
        IReadOnlyCollection<string> esquinasBase,
        double tolerancia = 0.05)
    {
        if (esquinasBase.Count == 0) return esquinasBase;
        var cache = _estado.JointsVerticales;

        // Coordenadas de las esquinas base.
        var posiciones = new List<(double X, double Y)>();
        foreach (var nm in esquinasBase)
            if (cache.TryGetValue(nm, out var j))
                posiciones.Add((j.X, j.Y));
        if (posiciones.Count == 0) return esquinasBase;

        // Para cada joint del cache: si su (X, Y) coincide con alguna de las 4 posiciones
        // esquineras dentro de la tolerancia, lo agregamos. Esto captura automáticamente
        // las 4 columnas pasantes en todos los pisos.
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var j in cache.Values)
        {
            foreach (var (px, py) in posiciones)
            {
                if (Math.Abs(j.X - px) <= tolerancia && Math.Abs(j.Y - py) <= tolerancia)
                {
                    set.Add(j.Name);
                    break;
                }
            }
        }
        return set;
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
        string FmtJoints(ParExtremo p)
            => $"{p.Etiqueta} [{string.Join(",", p.Joints.Select(j => LabelDeName(j.JointId)))}]";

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

        AgregarSnapshotHistorialSiCambio(r);
    }

    /// <summary>Agrega una entrada al historial del proyecto si el R resultante cambió
    /// respecto a la última corrida registrada. Mantiene solo las últimas 20 entradas para
    /// no inflar el JSON indefinidamente.</summary>
    private void AgregarSnapshotHistorialSiCambio(ResultadoIrregularidades r)
    {
        var ultimo = _estado.Historial.Count > 0 ? _estado.Historial[^1] : null;
        if (ultimo is not null && Math.Abs(ultimo.R - r.R) < 1e-6) return;

        var snap = new SnapshotCorrida
        {
            Timestamp = DateTime.Now,
            R = r.R, PhiP = r.PhiP, PhiA = r.PhiA, PhiR = r.PhiR, R0 = r.R0,
            EsIrregular = r.EsIrregular,
            Nota = r.EsIrregular ? "IRREGULAR" : "regular",
        };
        _estado.Historial.Add(snap);
        // Trim a 20 más recientes.
        while (_estado.Historial.Count > 20) _estado.Historial.RemoveAt(0);
        MarcarConfigSucia();
    }
}
