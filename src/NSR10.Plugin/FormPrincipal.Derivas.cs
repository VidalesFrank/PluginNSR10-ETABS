using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.Plugin.UI;

namespace NSR10.Plugin;

/// <summary>Pestaña de chequeo de derivas de entrepiso (NSR-10 A.6.4). Permite evaluar las
/// derivas en 3 modos simultáneos para comparar:
/// <list type="bullet">
/// <item>Entrepiso (envolvente ETABS) · usa "Story Drifts".</item>
/// <item>Centro de masa · usa "Story Center Of Mass Displacement" y calcula Δ/h.</item>
/// <item>Verticales · usa Joint Drifts filtradas a joints de columnas y pieres.</item>
/// </list>
/// El usuario elige una combinación/caso por dirección (X e Y) y la pestaña corre los 3
/// modos en paralelo, marcando cuál supera el límite.</summary>
public sealed partial class FormPrincipal
{
    private Label _lblDerTitulo = null!;
    private Label _lblDerAviso = null!;
    private ComboBox _cbComboDerX = null!;
    private ComboBox _cbComboDerY = null!;
    private NumericUpDown _nudLimiteDeriva = null!;
    private ComboBox _cbDerEstado = null!;
    private DataGridView _dgvDer = null!;
    private GraficoLineaPerfil _grafDerX = null!;
    private GraficoLineaPerfil _grafDerY = null!;
    private Button _btnDerRefrescar = null!;
    private Button _btnDerCopiar = null!;
    private Button _btnDerDiagnosticar = null!;
    private SplitContainer _splitDerRaiz = null!;
    private SplitContainer _splitDerGraficos = null!;
    private bool _derSplitsAjustados;
    private bool _suprimirHandlersDer;

    // Última corrida — cache para copy to clipboard.
    private readonly List<DerivaEvaluacion> _ultimoDerivas = new();

    private void ConstruirPestañaDerivas()
    {
        _tabDerivas.BackColor = Tema.Fondo;

        var header = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Tema.Fondo };
        _lblDerTitulo = new Label
        {
            Text = "Chequeo de derivas de entrepiso (NSR-10 A.6.4)",
            Font = Tema.Titulo, ForeColor = Tema.TextoFuerte,
            AutoSize = true, Location = new Point(18, 10),
        };
        header.Controls.Add(_lblDerTitulo);

        // Fila de combos + límite + botones. Con los combos "Combo X/Y", "Estado modelo",
        // "Límite" y los 3 botones (Refrescar, Copiar, Diagnosticar), el ancho necesario
        // ronda los 1400 px. WrapContents=false para mantener todo en una línea.
        var panelCtrl = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
            Location = new Point(18, 44), Width = 1400, Height = 32,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        panelCtrl.Controls.Add(new Label { Text = "Combo dir X:", AutoSize = true, Margin = new Padding(0, 8, 4, 0) });
        _cbComboDerX = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 4, 12, 0) };
        _cbComboDerX.SelectedIndexChanged += (_, _) =>
        {
            if (_suprimirHandlersDer) return;
            _estado.ComboDerivaX = _cbComboDerX.SelectedItem as string;
            MarcarConfigSucia();
            // No auto-refrescar: evita crashes nativos de ETABS al cambiar combos.
            // El usuario pulsa "Refrescar" cuando quiere consultar.
            _lblDerAviso.Text = "Selección guardada — pulsa 'Refrescar' para evaluar.";
            _lblDerAviso.ForeColor = Color.FromArgb(29, 78, 216);
        };
        panelCtrl.Controls.Add(_cbComboDerX);

        panelCtrl.Controls.Add(new Label { Text = "Combo dir Y:", AutoSize = true, Margin = new Padding(0, 8, 4, 0) });
        _cbComboDerY = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 4, 12, 0) };
        _cbComboDerY.SelectedIndexChanged += (_, _) =>
        {
            if (_suprimirHandlersDer) return;
            _estado.ComboDerivaY = _cbComboDerY.SelectedItem as string;
            MarcarConfigSucia();
            _lblDerAviso.Text = "Selección guardada — pulsa 'Refrescar' para evaluar.";
            _lblDerAviso.ForeColor = Color.FromArgb(29, 78, 216);
        };
        panelCtrl.Controls.Add(_cbComboDerY);

        panelCtrl.Controls.Add(new Label { Text = "Estado modelo:", AutoSize = true, Margin = new Padding(0, 8, 4, 0) });
        _cbDerEstado = new ComboBox
        {
            Width = 100, DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 4, 8, 0),
        };
        _cbDerEstado.Items.AddRange(new object[] { "Elástico", "Fisurado" });
        _cbDerEstado.SelectedIndex = _estado.EsModeloFisurado ? 1 : 0;
        _cbDerEstado.SelectedIndexChanged += (_, _) =>
        {
            if (_suprimirHandlersDer) return;
            bool fisurado = _cbDerEstado.SelectedIndex == 1;
            _estado.EsModeloFisurado = fisurado;
            // Actualizar límite por defecto: 1.0 % elástico, 1/0.70 ≈ 1.4286 % fisurado.
            double nuevoLim = fisurado
                ? ChequeoDerivas.LimiteRegular / 0.70 * 100.0
                : ChequeoDerivas.LimiteRegular * 100.0;
            _suprimirHandlersDer = true;
            try { _nudLimiteDeriva.Value = (decimal)Math.Round(nuevoLim, 4); }
            finally { _suprimirHandlersDer = false; }
            MarcarConfigSucia();
            if (_ultimoDerivas.Count > 0) RearmarTablaDerivasConNuevoLimite();
        };
        panelCtrl.Controls.Add(_cbDerEstado);

        panelCtrl.Controls.Add(new Label { Text = "Límite Δ/h (%):", AutoSize = true, Margin = new Padding(0, 8, 4, 0) });
        double valorLimiteInicial = _estado.EsModeloFisurado
            ? ChequeoDerivas.LimiteRegular / 0.70 * 100.0
            : ChequeoDerivas.LimiteRegular * 100.0;
        _nudLimiteDeriva = new NumericUpDown
        {
            Width = 80, DecimalPlaces = 3, Minimum = 0.100m, Maximum = 10.000m,
            Increment = 0.100m, Value = (decimal)Math.Round(valorLimiteInicial, 4),
            Margin = new Padding(0, 4, 8, 0),
        };
        _nudLimiteDeriva.ValueChanged += (_, _) =>
        {
            if (_suprimirHandlersDer) return;
            // Si ya hay datos cargados, recalcular es barato (no toca ETABS); solo rearma la tabla.
            if (_ultimoDerivas.Count > 0) RearmarTablaDerivasConNuevoLimite();
        };
        panelCtrl.Controls.Add(_nudLimiteDeriva);

        _btnDerRefrescar = new Button
        {
            Text = "Refrescar", FlatStyle = FlatStyle.Flat, BackColor = Tema.Primario,
            ForeColor = Color.White, Font = Tema.CuerpoNegrita, Width = 100, Height = 28,
            Margin = new Padding(0, 4, 8, 0), Cursor = Cursors.Hand,
        };
        _btnDerRefrescar.FlatAppearance.BorderSize = 0;
        _btnDerRefrescar.Click += (_, _) => RefrescarPestaña_Derivas();
        panelCtrl.Controls.Add(_btnDerRefrescar);

        _btnDerCopiar = new Button
        {
            Text = "Copiar reporte", FlatStyle = FlatStyle.Flat, BackColor = Color.White,
            ForeColor = Tema.Primario, Font = Tema.CuerpoNegrita, Width = 130, Height = 28,
            Margin = new Padding(0, 4, 8, 0), Cursor = Cursors.Hand,
        };
        _btnDerCopiar.FlatAppearance.BorderColor = Tema.Primario;
        _btnDerCopiar.Click += (_, _) => CopiarReporteDerivas();
        panelCtrl.Controls.Add(_btnDerCopiar);

        _btnDerDiagnosticar = new Button
        {
            Text = "Diagnosticar lectura", FlatStyle = FlatStyle.Flat, BackColor = Color.White,
            ForeColor = Color.DimGray, Font = Tema.Pequeno, Width = 140, Height = 28,
            Margin = new Padding(0, 4, 0, 0), Cursor = Cursors.Hand,
        };
        _btnDerDiagnosticar.FlatAppearance.BorderColor = Color.DimGray;
        _btnDerDiagnosticar.Click += (_, _) => DiagnosticarLecturaDerivas();
        panelCtrl.Controls.Add(_btnDerDiagnosticar);

        header.Controls.Add(panelCtrl);

        _lblDerAviso = new Label
        {
            Dock = DockStyle.Top, Height = 28,
            Font = new Font("Segoe UI", 9f, FontStyle.Italic),
            ForeColor = Color.DarkOrange, BackColor = Tema.Fondo,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(20, 0, 20, 0),
        };

        _splitDerRaiz = new SplitContainer
        {
            Dock = DockStyle.Fill, Orientation = Orientation.Vertical,
        };
        _dgvDer = new DataGridView
        {
            Dock = DockStyle.Fill, AutoGenerateColumns = false, ReadOnly = true,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        ConfigurarColumnasDerivas();
        _splitDerRaiz.Panel1.Controls.Add(_dgvDer);

        // Panel derecho: 2 gráficos de perfil (dir X e Y). Cada uno superpone las 3 series
        // (modos a/b/c) como líneas con puntos, para apreciar la "forma" de la deriva.
        _splitDerGraficos = new SplitContainer
        {
            Dock = DockStyle.Fill, Orientation = Orientation.Vertical,
        };
        _grafDerX = new GraficoLineaPerfil { Dock = DockStyle.Fill };
        _grafDerY = new GraficoLineaPerfil { Dock = DockStyle.Fill };
        _splitDerGraficos.Panel1.Controls.Add(_grafDerX);
        _splitDerGraficos.Panel2.Controls.Add(_grafDerY);
        _splitDerRaiz.Panel2.Controls.Add(_splitDerGraficos);

        _tabDerivas.Controls.Add(_splitDerRaiz);
        _tabDerivas.Controls.Add(_lblDerAviso);
        _tabDerivas.Controls.Add(header);
    }

    private void ConfigurarColumnasDerivas()
    {
        _dgvDer.Columns.Clear();
        _dgvDer.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Piso", Width = 90, ReadOnly = true });
        _dgvDer.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dir",  Width = 40, ReadOnly = true });
        _dgvDer.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Δa (entrepiso)", Width = 120, ReadOnly = true });
        _dgvDer.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Δb (CM)",        Width = 110, ReadOnly = true });
        _dgvDer.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Δc (verticales)", Width = 130, ReadOnly = true });
        _dgvDer.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Límite", Width = 90, ReadOnly = true });
        _dgvDer.Columns.Add(new DataGridViewTextBoxColumn
            { HeaderText = "Veredicto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
    }

    private void AjustarSplitsDerivasSiFalta()
    {
        if (_derSplitsAjustados) return;
        if (_splitDerRaiz.Width < 400 || _splitDerRaiz.Height < 200) return;
        try
        {
            int dist = Math.Max(300, _splitDerRaiz.Width * 55 / 100);
            _splitDerRaiz.SplitterDistance = Math.Min(dist, _splitDerRaiz.Width - 100);
            _splitDerRaiz.Panel1MinSize = 200;
            _splitDerRaiz.Panel2MinSize = 200;

            if (_splitDerGraficos.Width > 100)
            {
                _splitDerGraficos.SplitterDistance = Math.Max(80, _splitDerGraficos.Width / 3);
            }
            _derSplitsAjustados = true;
        }
        catch { /* best-effort */ }
    }

    /// <summary>Puebla los combos SIN consultar resultados. Se llama al entrar a la pestaña
    /// — no toca ETABS más allá de leer la lista de combinaciones y casos. La evaluación
    /// real (que sí consulta Story Drifts / CM / JointDrifts) va en el botón "Refrescar".</summary>
    private void EntrarPestaña_Derivas()
    {
        AjustarSplitsDerivasSiFalta();
        _suprimirHandlersDer = true;
        try { PoblarCombosCombinaciones(); }
        finally { _suprimirHandlersDer = false; }
        if (_dgvDer.Rows.Count == 0)
        {
            _lblDerAviso.Text = "Selecciona combos X e Y y pulsa 'Refrescar' para evaluar.";
            _lblDerAviso.ForeColor = Color.FromArgb(29, 78, 216);
        }
    }

    private void RefrescarPestaña_Derivas()
    {
        AjustarSplitsDerivasSiFalta();

        // Poblar combos con combinaciones + casos sísmicos (con supresión de handlers para
        // evitar reentrada cuando el autocargado pre-selecciona valores).
        _suprimirHandlersDer = true;
        try { PoblarCombosCombinaciones(); }
        finally { _suprimirHandlersDer = false; }

        _lblDerAviso.Text = "";
        _dgvDer.Rows.Clear();
        _ultimoDerivas.Clear();

        bool hayAnalisis = false;
        try { hayAnalisis = _estado.Analisis.HayResultados(); } catch { }
        if (!hayAnalisis)
        {
            _lblDerAviso.Text = "El modelo no tiene análisis vigente. Corre el análisis en ETABS y vuelve.";
            _grafDerX.Configurar(Array.Empty<GraficoLineaPerfil.Serie>(), Array.Empty<string>(), null, "Dir X — sin datos", "%");
            _grafDerY.Configurar(Array.Empty<GraficoLineaPerfil.Serie>(), Array.Empty<string>(), null, "Dir Y — sin datos", "%");
            return;
        }

        // Invalidar cache del listado de tablas: ETABS puede exponer tablas nuevas DESPUÉS
        // de que seleccionemos output, y el cache del helper puede quedar stale.
        _estado.Tablas.Helper.InvalidarCache();

        // Límite se ingresa en % en la UI pero el Core trabaja con razón adimensional.
        double limite = (double)_nudLimiteDeriva.Value / 100.0;
        var dirsAEvaluar = new List<(string Caso, string Dir)>();
        if (!string.IsNullOrEmpty(_estado.ComboDerivaX)) dirsAEvaluar.Add((_estado.ComboDerivaX!, "X"));
        else AnexarAvisoDer("No hay combinación asignada para dir X — el chequeo en X no se evaluará.");
        if (!string.IsNullOrEmpty(_estado.ComboDerivaY)) dirsAEvaluar.Add((_estado.ComboDerivaY!, "Y"));
        else AnexarAvisoDer("No hay combinación asignada para dir Y — el chequeo en Y no se evaluará.");

        // Para modo Verticales necesitamos el cache de JointsVerticales.
        var jointsMap = GetJointsVerticalesCache();

        // Correr los 3 modos en paralelo para cada dirección. Determinamos si cada selección
        // del usuario es combinación o caso — CRÍTICO porque ETABS crashea si se llama
        // SetCaseSelectedForOutput con el nombre de una combo (o viceversa).
        var inputsTotal = new List<DerivaInput>();
        foreach (var (caso, dir) in dirsAEvaluar)
        {
            bool esCombo = _estado.Combinaciones.Contains(caso, StringComparer.OrdinalIgnoreCase);
            bool esCaso  = _estado.CasosDetectados.Any(c => string.Equals(c.Nombre, caso, StringComparison.OrdinalIgnoreCase));
            if (!esCombo && !esCaso)
            {
                AnexarAvisoDer($"Dir {dir}: '{caso}' no está entre los casos ni combinaciones conocidos; se omite.");
                continue;
            }

            int antesA = inputsTotal.Count;
            try { inputsTotal.AddRange(_estado.DerivasPorModo.GetDerivasEntrepiso(caso, dir, esCombo)); }
            catch (Exception ex) { AnexarAvisoDer($"Entrepiso dir {dir}: {ex.Message}"); }
            if (inputsTotal.Count == antesA)
                AnexarAvisoDer($"Entrepiso dir {dir}: sin filas (revisá que 'Story Drifts' exista para este combo en ETABS).");

            int antesB = inputsTotal.Count;
            try { inputsTotal.AddRange(_estado.DerivasPorModo.GetDerivasCentroMasa(caso, dir, _estado.Pisos, esCombo)); }
            catch (Exception ex) { AnexarAvisoDer($"Centro de masa dir {dir}: {ex.Message}"); }
            if (inputsTotal.Count == antesB)
                AnexarAvisoDer($"CM dir {dir}: sin filas (requiere 'Diaphragm Center Of Mass Displacement' en v23).");

            int antesC = inputsTotal.Count;
            try { inputsTotal.AddRange(_estado.DerivasPorModo.GetDerivasVerticales(caso, dir, jointsMap, esCombo)); }
            catch (Exception ex) { AnexarAvisoDer($"Verticales dir {dir}: {ex.Message}"); }
            if (inputsTotal.Count == antesC)
                AnexarAvisoDer($"Verticales dir {dir}: sin filas (cache de joints vacío o Results.JointDrifts falló).");
        }

        var evaluaciones = ChequeoDerivas.Evaluar(inputsTotal, limite).ToList();
        _ultimoDerivas.AddRange(evaluaciones);

        PoblarFilasDerivas(evaluaciones, limite);
        ActualizarGraficosDerivas(evaluaciones, limite);
    }

    private void PoblarCombosCombinaciones()
    {
        // La lista combina: combinaciones del modelo + casos sísmicos (Quake/RS).
        if (_estado.Combinaciones.Count == 0)
            try { _estado.Combinaciones = _estado.Casos.ListarCombinaciones(); } catch { }
        var casosSismicos = _estado.CasosDetectados
            .Where(c => c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.Espectral ||
                        c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.EstaticoSismico)
            .Select(c => c.Nombre);
        var items = _estado.Combinaciones.Concat(casosSismicos)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        PoblarComboSi(items, _cbComboDerX, _estado.ComboDerivaX);
        PoblarComboSi(items, _cbComboDerY, _estado.ComboDerivaY);
    }

    private static void PoblarComboSi(IReadOnlyList<string> items, ComboBox cb, string? seleccion)
    {
        cb.BeginUpdate();
        cb.Items.Clear();
        foreach (var i in items) cb.Items.Add(i);
        if (seleccion is not null && items.Contains(seleccion, StringComparer.OrdinalIgnoreCase))
            cb.SelectedItem = items.First(i => string.Equals(i, seleccion, StringComparison.OrdinalIgnoreCase));
        cb.EndUpdate();
    }

    private void PoblarFilasDerivas(IReadOnlyList<DerivaEvaluacion> evals, double limite)
    {
        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;

        // Agrupamos por (Piso, Dir) y mostramos los 3 modos lado a lado.
        var grupos = evals
            .GroupBy(e => (e.Piso, e.Direccion))
            .OrderByDescending(g => Clave(g.Key.Piso))
            .ThenBy(g => g.Key.Direccion)
            .ToList();

        foreach (var g in grupos)
        {
            double? ra = g.FirstOrDefault(e => e.Modo == ModoDeriva.Entrepiso)?.Razon;
            double? rb = g.FirstOrDefault(e => e.Modo == ModoDeriva.CentroMasa)?.Razon;
            double? rc = g.FirstOrDefault(e => e.Modo == ModoDeriva.Verticales)?.Razon;

            string veredicto = ArmarVeredictoDeriva(ra, rb, rc, limite);
            bool fallaAlgun = (ra > limite) || (rb > limite) || (rc > limite);

            int idx = _dgvDer.Rows.Add(
                g.Key.Piso, g.Key.Direccion,
                FmtRazon(ra, limite), FmtRazon(rb, limite), FmtRazon(rc, limite),
                $"{limite * 100:F3} %",
                veredicto);
            if (fallaAlgun)
            {
                _dgvDer.Rows[idx].DefaultCellStyle.BackColor = Tema.ErrorSuave;
                _dgvDer.Rows[idx].DefaultCellStyle.ForeColor = Tema.Error;
            }
            else
            {
                _dgvDer.Rows[idx].DefaultCellStyle.ForeColor = Tema.Exito;
            }
        }
    }

    private static string FmtRazon(double? r, double limite)
    {
        if (r is null) return "—";
        var pct = r.Value * 100.0;
        var txt = $"{pct:F3} %";
        return r.Value > limite ? $"{txt} ✗" : $"{txt} ✓";
    }

    private static string ArmarVeredictoDeriva(double? ra, double? rb, double? rc, double limite)
    {
        var sobre = new List<string>();
        if (ra is double va && va > limite) sobre.Add($"a ({va * 100:F2} %)");
        if (rb is double vb && vb > limite) sobre.Add($"b ({vb * 100:F2} %)");
        if (rc is double vc && vc > limite) sobre.Add($"c ({vc * 100:F2} %)");
        if (sobre.Count == 0) return "✓ todos cumplen";
        return $"✗ supera en: {string.Join(" · ", sobre)}";
    }

    private void ActualizarGraficosDerivas(IReadOnlyList<DerivaEvaluacion> evals, double limite)
    {
        // Ordenamos pisos de abajo hacia arriba (natural para edificio) y los convertimos
        // a % para la visualización de la línea. El nivel base entra como primer punto con
        // deriva 0 para que el perfil "arranque" desde la base y la deformada se vea limpia.
        var pisosOrden = _estado.Pisos.OrderBy(p => p.Elevacion).Select(p => p.Nombre).ToList();
        string? pisoBase = !string.IsNullOrEmpty(_estado.PisoBase) &&
                           pisosOrden.Contains(_estado.PisoBase, StringComparer.OrdinalIgnoreCase)
                           ? _estado.PisoBase : null;

        (string Piso, double Valor)[] Puntos(string dir, ModoDeriva m)
        {
            var puntos = evals.Where(e => e.Direccion == dir && e.Modo == m)
                    .GroupBy(e => e.Piso)
                    .Select(g => (Piso: g.Key, Valor: g.Max(e => e.Razon) * 100.0))
                    .ToList();
            if (puntos.Count > 0 && pisoBase is not null &&
                !puntos.Any(p => string.Equals(p.Piso, pisoBase, StringComparison.OrdinalIgnoreCase)))
                puntos.Insert(0, (pisoBase, 0.0));
            return puntos.ToArray();
        }

        var seriesX = new List<GraficoLineaPerfil.Serie>
        {
            new("Entrepiso",  Color.FromArgb(29, 78, 216),  Puntos("X", ModoDeriva.Entrepiso)),
            new("Centro masa", Color.FromArgb(5, 150, 105), Puntos("X", ModoDeriva.CentroMasa)),
            new("Verticales", Color.FromArgb(185, 28, 28),  Puntos("X", ModoDeriva.Verticales)),
        }.Where(s => s.Puntos.Count > 0).ToList();

        var seriesY = new List<GraficoLineaPerfil.Serie>
        {
            new("Entrepiso",  Color.FromArgb(29, 78, 216),  Puntos("Y", ModoDeriva.Entrepiso)),
            new("Centro masa", Color.FromArgb(5, 150, 105), Puntos("Y", ModoDeriva.CentroMasa)),
            new("Verticales", Color.FromArgb(185, 28, 28),  Puntos("Y", ModoDeriva.Verticales)),
        }.Where(s => s.Puntos.Count > 0).ToList();

        double umbralPct = limite * 100.0;
        _grafDerX.Configurar(seriesX, pisosOrden, umbralPct, "Perfil derivas Dir X", "%");
        _grafDerY.Configurar(seriesY, pisosOrden, umbralPct, "Perfil derivas Dir Y", "%");
    }

    private void AnexarAvisoDer(string texto)
    {
        if (string.IsNullOrEmpty(_lblDerAviso.Text)) _lblDerAviso.Text = texto;
        else _lblDerAviso.Text += "  •  " + texto;
    }

    /// <summary>Re-evalúa cumple/no-cumple con el nuevo límite SIN volver a consultar ETABS.
    /// Reusa <c>_ultimoDerivas</c> (los inputs crudos) ya cargados.</summary>
    private void RearmarTablaDerivasConNuevoLimite()
    {
        if (_ultimoDerivas.Count == 0) return;
        // El NumericUpDown está en %; el Core espera razón adimensional.
        double limite = (double)_nudLimiteDeriva.Value / 100.0;
        var inputs = _ultimoDerivas.Select(e => new DerivaInput(
            e.Piso, e.Direccion, e.Razon, e.Delta, e.Altura, e.Modo));
        var nuevas = ChequeoDerivas.Evaluar(inputs, limite).ToList();
        _ultimoDerivas.Clear();
        _ultimoDerivas.AddRange(nuevas);
        _dgvDer.Rows.Clear();
        PoblarFilasDerivas(nuevas, limite);
        ActualizarGraficosDerivas(nuevas, limite);
    }

    /// <summary>Diagnóstico exhaustivo de la lectura de derivas: lista tablas disponibles,
    /// resuelve nombres, selecciona output, y muestra columnas reales + filas crudas +
    /// análisis del filtro por caso. Imprescindible cuando los modos quedan vacíos para
    /// saber si el problema es nombre de tabla, nombre de columna o filtro por caso.</summary>
    private void DiagnosticarLecturaDerivas()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Diagnóstico de lectura de derivas ===");
        sb.AppendLine($"Generado: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Combo X: {_estado.ComboDerivaX ?? "(sin asignar)"}   Combo Y: {_estado.ComboDerivaY ?? "(sin asignar)"}");
        sb.AppendLine();

        try
        {
            _estado.Tablas.Helper.InvalidarCache();
            var todasLasTablas = _estado.Tablas.Helper.ListarTablasDisponibles();
            sb.AppendLine($"Total de tablas disponibles en ETABS: {todasLasTablas.Count}");
            sb.AppendLine();

            string[] substrings = { "Drift", "Displacement", "Center", "CM", "CoM", "Joint", "Story", "Diaphragm" };
            foreach (var sub in substrings)
            {
                sb.AppendLine($"── Tablas que contienen '{sub}':");
                var hits = todasLasTablas.Where(t => t.Contains(sub, StringComparison.OrdinalIgnoreCase)).ToList();
                if (hits.Count == 0) sb.AppendLine("     (ninguna)");
                else foreach (var h in hits) sb.AppendLine($"     · {h}");
                sb.AppendLine();
            }

            // Ahora intentamos leer las tablas candidatas con el combo X, si está asignado.
            string? comboPrueba = _estado.ComboDerivaX ?? _estado.ComboDerivaY;
            if (comboPrueba is not null)
            {
                bool esCombo = _estado.Combinaciones.Contains(comboPrueba, StringComparer.OrdinalIgnoreCase);
                sb.AppendLine($"── Prueba de lectura con '{comboPrueba}' (tipo: {(esCombo ? "combinación" : "caso")}):");
                sb.AppendLine();

                var candTablas = new[]
                {
                    ("Story Drifts (modo a)",  new[] { "Story Drifts", "Diaphragm Drifts", "Diaphragm Max Over Avg Drifts" }),
                    ("CM Displacements (modo b)", new[] { "Diaphragm CM Displacements", "Diaphragm CM Displacement", "Diaphragm Center Of Mass Displacements", "Diaphragm Center Of Mass Displacement", "Story Center Of Mass Displacement", "Diaphragm CoM Displacements" }),
                };

                foreach (var (titulo, nombres) in candTablas)
                {
                    sb.AppendLine($"● {titulo}:");
                    var clave = _estado.Tablas.Helper.ResolverClaveTabla(nombres);
                    if (clave is null)
                    {
                        sb.AppendLine($"   ⚠ Ninguna de estas tablas existe: {string.Join(", ", nombres)}");
                        sb.AppendLine();
                        continue;
                    }
                    sb.AppendLine($"   Tabla encontrada: '{clave}'");
                    try
                    {
                        // Seleccionamos output antes de leer. CRÍTICO: usar el método correcto
                        // según si es combo o caso, para no crashear ETABS nativamente.
                        _estado.Sesion.Modelo.Results.Setup.DeselectAllCasesAndCombosForOutput();
                        if (esCombo)
                            _estado.Sesion.Modelo.Results.Setup.SetComboSelectedForOutput(comboPrueba, true);
                        else
                            _estado.Sesion.Modelo.Results.Setup.SetCaseSelectedForOutput(comboPrueba, true);
                        // Y también para DatabaseTables display (flujo separado).
                        _estado.Tablas.Helper.SeleccionarParaDisplay(comboPrueba, esCombo);

                        var filas = _estado.Tablas.Helper.LeerTabla(clave);
                        sb.AppendLine($"   Filas crudas devueltas: {filas.Count}");
                        if (filas.Count > 0)
                        {
                            sb.AppendLine($"   Schema (columnas): {string.Join(" | ", filas[0].Keys)}");
                            sb.AppendLine();
                            sb.AppendLine("   Primeras 10 filas crudas:");
                            int n = 0;
                            foreach (var f in filas.Take(10))
                            {
                                sb.AppendLine($"     [fila {++n}] " + string.Join("  ·  ", f.Select(kv => $"{kv.Key}=\"{kv.Value}\"")));
                            }
                            sb.AppendLine();

                            // Analizamos el filtro por caso: qué valores únicos vienen y
                            // cuántos calzan con el combo buscado.
                            var caseCols = filas[0].Keys.Where(k =>
                                k.Contains("Case", StringComparison.OrdinalIgnoreCase)).ToList();
                            foreach (var colC in caseCols)
                            {
                                var distintos = filas
                                    .Select(f => f[colC])
                                    .Distinct(StringComparer.OrdinalIgnoreCase)
                                    .Take(15).ToList();
                                sb.AppendLine($"   Valores únicos de '{colC}' (hasta 15): {string.Join(" | ", distintos.Select(s => $"\"{s}\""))}");
                                int exactos = filas.Count(f => string.Equals(f[colC], comboPrueba, StringComparison.OrdinalIgnoreCase));
                                int prefijo = filas.Count(f => f[colC].StartsWith(comboPrueba + " ", StringComparison.OrdinalIgnoreCase)
                                                             || f[colC].StartsWith(comboPrueba + "(", StringComparison.OrdinalIgnoreCase));
                                sb.AppendLine($"       · match exacto '{comboPrueba}': {exactos} filas");
                                sb.AppendLine($"       · empieza con '{comboPrueba} ' o '{comboPrueba}(': {prefijo} filas");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        sb.AppendLine($"   ✗ Error al leer: {ex.Message}");
                    }
                    sb.AppendLine();
                }
            }
            else
            {
                sb.AppendLine("Selecciona un combo en X o Y para probar la lectura con un valor real.");
            }
        }
        catch (Exception ex)
        {
            sb.AppendLine("Falló el diagnóstico: " + ex.Message);
        }

        MostrarReporteEnDialogo("Diagnóstico de lectura de derivas", sb.ToString());
    }

    private void CopiarReporteDerivas()
    {
        if (_ultimoDerivas.Count == 0) { _btnDerCopiar.Text = "Sin datos"; return; }
        var sb = new StringBuilder();
        sb.AppendLine("=== Chequeo de derivas (NSR-10 A.6.4) ===");
        sb.AppendLine($"Generado: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Combo X: {_estado.ComboDerivaX ?? "(no asignado)"}   Combo Y: {_estado.ComboDerivaY ?? "(no asignado)"}");
        sb.AppendLine($"Límite Δ/h: {_nudLimiteDeriva.Value:F3} %");
        sb.AppendLine();
        sb.AppendLine("Piso           Dir   Modo         Δ/h (%)    Cumple");
        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;
        foreach (var e in _ultimoDerivas
            .OrderByDescending(e => Clave(e.Piso))
            .ThenBy(e => e.Direccion).ThenBy(e => e.Modo))
        {
            sb.AppendLine($"{e.Piso,-14} {e.Direccion,-5} {e.Modo,-12} {e.Razon * 100,9:F3} %  {(e.Cumple ? "✓" : "✗")}");
        }
        try { Clipboard.SetText(sb.ToString()); _btnDerCopiar.Text = "¡Copiado!"; }
        catch (Exception ex) { _btnDerCopiar.Text = "Error: " + ex.Message; }
    }
}
