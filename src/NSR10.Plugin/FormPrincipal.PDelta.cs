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

/// <summary>Pestaña de chequeo P-Δ (NSR-10 A.6.5). Calcula el coeficiente de estabilidad
/// Qᵢ = (Pᵢ·Δᵢ)/(Vᵢ·hᵢ) por piso y dirección. El usuario elige la combinación por dirección
/// (reusa ComboDerivaX/Y si están, o puede definir propios) y el modo de deriva que alimenta
/// la Δᵢ absoluta (default Verticales, pero cambiable con radio buttons).</summary>
public sealed partial class FormPrincipal
{
    private Label _lblPDTitulo = null!;
    private Label _lblPDAviso = null!;
    private ComboBox _cbComboPDX = null!;
    private ComboBox _cbComboPDY = null!;
    private RadioButton _rbModoPDa = null!, _rbModoPDb = null!, _rbModoPDc = null!;
    private DataGridView _dgvPD = null!;
    private GraficoPerfil _grafPDx = null!;
    private GraficoPerfil _grafPDy = null!;
    private Button _btnPDRefrescar = null!, _btnPDCopiar = null!;
    private SplitContainer _splitPDRaiz = null!, _splitPDGrafs = null!;
    private bool _pdSplitsAjustados;
    private bool _suprimirHandlersPD;

    private readonly List<EvaluacionPDelta> _ultimoPDelta = new();

    private void ConstruirPestañaPDelta()
    {
        _tabPDelta.BackColor = Tema.Fondo;

        var header = new Panel { Dock = DockStyle.Top, Height = 118, BackColor = Tema.Fondo };
        _lblPDTitulo = new Label
        {
            Text = "Chequeo P-Δ · coeficiente de estabilidad Qᵢ (NSR-10 A.6.5)",
            Font = Tema.Titulo, ForeColor = Tema.TextoFuerte,
            AutoSize = true, Location = new Point(18, 10),
        };
        header.Controls.Add(_lblPDTitulo);

        // Fila 1: combos.
        var fila1 = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
            Location = new Point(18, 44), Width = 900, Height = 32,
        };
        fila1.Controls.Add(new Label { Text = "Combo dir X:", AutoSize = true, Margin = new Padding(0, 8, 4, 0) });
        _cbComboPDX = new ComboBox { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 4, 12, 0) };
        _cbComboPDX.SelectedIndexChanged += (_, _) =>
        {
            if (_suprimirHandlersPD) return;
            _estado.ComboDerivaX = _cbComboPDX.SelectedItem as string;
            MarcarConfigSucia();
            _lblPDAviso.Text = "Selección guardada — pulsa 'Refrescar' para evaluar.";
            _lblPDAviso.ForeColor = Color.FromArgb(29, 78, 216);
        };
        fila1.Controls.Add(_cbComboPDX);

        fila1.Controls.Add(new Label { Text = "Combo dir Y:", AutoSize = true, Margin = new Padding(0, 8, 4, 0) });
        _cbComboPDY = new ComboBox { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 4, 12, 0) };
        _cbComboPDY.SelectedIndexChanged += (_, _) =>
        {
            if (_suprimirHandlersPD) return;
            _estado.ComboDerivaY = _cbComboPDY.SelectedItem as string;
            MarcarConfigSucia();
            _lblPDAviso.Text = "Selección guardada — pulsa 'Refrescar' para evaluar.";
            _lblPDAviso.ForeColor = Color.FromArgb(29, 78, 216);
        };
        fila1.Controls.Add(_cbComboPDY);

        _btnPDRefrescar = new Button
        {
            Text = "Refrescar", FlatStyle = FlatStyle.Flat, BackColor = Tema.Primario,
            ForeColor = Color.White, Font = Tema.CuerpoNegrita, Width = 100, Height = 28,
            Margin = new Padding(0, 4, 8, 0), Cursor = Cursors.Hand,
        };
        _btnPDRefrescar.FlatAppearance.BorderSize = 0;
        _btnPDRefrescar.Click += (_, _) => RefrescarPestaña_PDelta();
        fila1.Controls.Add(_btnPDRefrescar);

        _btnPDCopiar = new Button
        {
            Text = "Copiar reporte", FlatStyle = FlatStyle.Flat, BackColor = Color.White,
            ForeColor = Tema.Primario, Font = Tema.CuerpoNegrita, Width = 130, Height = 28,
            Margin = new Padding(0, 4, 0, 0), Cursor = Cursors.Hand,
        };
        _btnPDCopiar.FlatAppearance.BorderColor = Tema.Primario;
        _btnPDCopiar.Click += (_, _) => CopiarReportePDelta();
        fila1.Controls.Add(_btnPDCopiar);
        header.Controls.Add(fila1);

        // Fila 2: radio buttons de modo de deriva.
        var fila2 = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
            Location = new Point(18, 80), Width = 900, Height = 28,
        };
        fila2.Controls.Add(new Label { Text = "Fuente de Δ:", AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
        _rbModoPDa = new RadioButton { Text = "a — Entrepiso", AutoSize = true, Margin = new Padding(0, 4, 12, 0) };
        _rbModoPDb = new RadioButton { Text = "b — Centro masa", AutoSize = true, Margin = new Padding(0, 4, 12, 0) };
        _rbModoPDc = new RadioButton { Text = "c — Verticales (recomendado)", AutoSize = true, Margin = new Padding(0, 4, 12, 0) };
        _rbModoPDa.CheckedChanged += (_, _) =>
        {
            if (_suprimirHandlersPD || !_rbModoPDa.Checked) return;
            _estado.ModoPDelta = ModoDeriva.Entrepiso;  MarcarConfigSucia();
            _lblPDAviso.Text = "Modo cambiado — pulsa 'Refrescar' para reevaluar.";
            _lblPDAviso.ForeColor = Color.FromArgb(29, 78, 216);
        };
        _rbModoPDb.CheckedChanged += (_, _) =>
        {
            if (_suprimirHandlersPD || !_rbModoPDb.Checked) return;
            _estado.ModoPDelta = ModoDeriva.CentroMasa; MarcarConfigSucia();
            _lblPDAviso.Text = "Modo cambiado — pulsa 'Refrescar' para reevaluar.";
            _lblPDAviso.ForeColor = Color.FromArgb(29, 78, 216);
        };
        _rbModoPDc.CheckedChanged += (_, _) =>
        {
            if (_suprimirHandlersPD || !_rbModoPDc.Checked) return;
            _estado.ModoPDelta = ModoDeriva.Verticales; MarcarConfigSucia();
            _lblPDAviso.Text = "Modo cambiado — pulsa 'Refrescar' para reevaluar.";
            _lblPDAviso.ForeColor = Color.FromArgb(29, 78, 216);
        };
        fila2.Controls.Add(_rbModoPDa);
        fila2.Controls.Add(_rbModoPDb);
        fila2.Controls.Add(_rbModoPDc);
        header.Controls.Add(fila2);

        _lblPDAviso = new Label
        {
            Dock = DockStyle.Top, Height = 28,
            Font = new Font("Segoe UI", 9f, FontStyle.Italic),
            ForeColor = Color.DarkOrange, BackColor = Tema.Fondo,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(20, 0, 20, 0),
        };

        _splitPDRaiz = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
        _dgvPD = new DataGridView
        {
            Dock = DockStyle.Fill, AutoGenerateColumns = false, ReadOnly = true,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        ConfigurarColumnasPDelta();
        _splitPDRaiz.Panel1.Controls.Add(_dgvPD);

        _splitPDGrafs = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };
        _grafPDx = new GraficoPerfil { Dock = DockStyle.Fill };
        _grafPDy = new GraficoPerfil { Dock = DockStyle.Fill };
        _splitPDGrafs.Panel1.Controls.Add(_grafPDx);
        _splitPDGrafs.Panel2.Controls.Add(_grafPDy);
        _splitPDRaiz.Panel2.Controls.Add(_splitPDGrafs);

        _tabPDelta.Controls.Add(_splitPDRaiz);
        _tabPDelta.Controls.Add(_lblPDAviso);
        _tabPDelta.Controls.Add(header);
    }

    private void ConfigurarColumnasPDelta()
    {
        _dgvPD.Columns.Clear();
        _dgvPD.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Piso",    Width = 90, ReadOnly = true });
        _dgvPD.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dir",     Width = 40, ReadOnly = true });
        _dgvPD.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "P (kN)",  Width = 100, ReadOnly = true });
        _dgvPD.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Δ (m)",   Width = 90, ReadOnly = true });
        _dgvPD.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "V (kN)",  Width = 100, ReadOnly = true });
        _dgvPD.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "h (m)",   Width = 80, ReadOnly = true });
        _dgvPD.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Qᵢ",      Width = 80, ReadOnly = true });
        _dgvPD.Columns.Add(new DataGridViewTextBoxColumn
            { HeaderText = "Veredicto NSR-10 A.6.5.1", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
    }

    private void AjustarSplitsPDeltaSiFalta()
    {
        if (_pdSplitsAjustados) return;
        if (_splitPDRaiz.Width < 400 || _splitPDRaiz.Height < 200) return;
        try
        {
            int dist = Math.Max(300, _splitPDRaiz.Width * 55 / 100);
            _splitPDRaiz.SplitterDistance = Math.Min(dist, _splitPDRaiz.Width - 100);
            _splitPDRaiz.Panel1MinSize = 200;
            _splitPDRaiz.Panel2MinSize = 200;
            if (_splitPDGrafs.Width > 100)
                _splitPDGrafs.SplitterDistance = Math.Max(80, _splitPDGrafs.Width / 2);
            _pdSplitsAjustados = true;
        }
        catch { }
    }

    /// <summary>Entrada a la pestaña: solo puebla combos y sincroniza radios. NO consulta
    /// resultados — eso va en el botón Refrescar (previene crashes nativos de ETABS).</summary>
    private void EntrarPestaña_PDelta()
    {
        AjustarSplitsPDeltaSiFalta();
        _suprimirHandlersPD = true;
        try
        {
            PoblarCombosPDelta();
            SincronizarRadiosConEstado();
        }
        finally { _suprimirHandlersPD = false; }
        if (_dgvPD.Rows.Count == 0)
        {
            _lblPDAviso.Text = "Selecciona combos X/Y + modo y pulsa 'Refrescar' para evaluar.";
            _lblPDAviso.ForeColor = Color.FromArgb(29, 78, 216);
        }
    }

    private void RefrescarPestaña_PDelta()
    {
        AjustarSplitsPDeltaSiFalta();
        _suprimirHandlersPD = true;
        try
        {
            PoblarCombosPDelta();
            SincronizarRadiosConEstado();
        }
        finally { _suprimirHandlersPD = false; }

        _lblPDAviso.Text = "";
        _dgvPD.Rows.Clear();
        _ultimoPDelta.Clear();

        bool hayAnalisis = false;
        try { hayAnalisis = _estado.Analisis.HayResultados(); } catch { }
        if (!hayAnalisis)
        {
            _lblPDAviso.Text = "El modelo no tiene análisis vigente. Corre el análisis en ETABS y vuelve.";
            _grafPDx.Configurar(Array.Empty<GraficoPerfil.FilaPerfil>(), 0.10, "Qᵢ dir X");
            _grafPDy.Configurar(Array.Empty<GraficoPerfil.FilaPerfil>(), 0.10, "Qᵢ dir Y");
            return;
        }

        var dirsAEvaluar = new List<(string Caso, string Dir)>();
        if (!string.IsNullOrEmpty(_estado.ComboDerivaX)) dirsAEvaluar.Add((_estado.ComboDerivaX!, "X"));
        else AnexarAvisoPD("No hay combinación para dir X.");
        if (!string.IsNullOrEmpty(_estado.ComboDerivaY)) dirsAEvaluar.Add((_estado.ComboDerivaY!, "Y"));
        else AnexarAvisoPD("No hay combinación para dir Y.");

        // Pesos acumulados por piso: masa * g, sumada de arriba hacia abajo.
        var pesosAcum = CalcularPesosAcumulados();
        var alturas = _estado.Pisos.ToDictionary(p => p.Nombre, p => p.Altura, StringComparer.OrdinalIgnoreCase);
        var jointsMap = GetJointsVerticalesCache();

        var inputs = new List<PDeltaInput>();
        foreach (var (caso, dir) in dirsAEvaluar)
        {
            // Distinguir combinación vs caso para usar el API de output correcto.
            bool esCombo = _estado.Combinaciones.Contains(caso, StringComparer.OrdinalIgnoreCase);
            bool esCaso  = _estado.CasosDetectados.Any(c => string.Equals(c.Nombre, caso, StringComparison.OrdinalIgnoreCase));
            if (!esCombo && !esCaso)
            {
                AnexarAvisoPD($"Dir {dir}: '{caso}' no está entre los casos ni combinaciones conocidos; se omite.");
                continue;
            }
            try
            {
                // Derivas absolutas Δ (en m) según el modo elegido.
                // Para modos a y c no tenemos Δ absoluto — solo razón; en ese caso
                // reconstruimos Δ = razón * altura entrepiso.
                var derivas = ObtenerDerivasSegunModo(caso, dir, jointsMap, esCombo);

                // Cortantes por piso.
                var cortantes = _estado.CortantesPiso.LeerCortantes(caso, dir, esCombo);
                var vPorPiso = cortantes.ToDictionary(c => c.Piso, c => c.Cortante, StringComparer.OrdinalIgnoreCase);
                if (vPorPiso.Count == 0)
                    AnexarAvisoPD($"Dir {dir}: no se leyeron cortantes de piso ('Story Forces' vacío o combo sin salida).");
                if (pesosAcum.Count == 0 || pesosAcum.Values.All(x => x == 0))
                    AnexarAvisoPD($"Dir {dir}: no se leyó Mass Summary — P sale 0 (revisá Mass Source en ETABS).");

                foreach (var d in derivas)
                {
                    double h = alturas.TryGetValue(d.Piso, out var hp) && hp > 0 ? hp :
                               (d.Altura ?? 0);
                    if (h <= 0) continue;
                    double delta = d.Delta ?? d.Razon * h;
                    if (!pesosAcum.TryGetValue(d.Piso, out var p)) continue;
                    if (!vPorPiso.TryGetValue(d.Piso, out var v) || v <= 0) continue;
                    inputs.Add(new PDeltaInput(d.Piso, dir, p, delta, v, h));
                }
            }
            catch (Exception ex)
            {
                AnexarAvisoPD($"Dir {dir}: {ex.Message}");
            }
        }

        var evals = ChequeoPDelta.Evaluar(inputs).ToList();
        _ultimoPDelta.AddRange(evals);
        PoblarFilasPDelta(evals);
        ActualizarGraficosPDelta(evals);
    }

    private IReadOnlyList<DerivaInput> ObtenerDerivasSegunModo(
        string caso, string dir,
        IReadOnlyDictionary<string, NSR10.EtabsAdapter.Modelos.JointVertical> jointsMap,
        bool esCombinacion)
    {
        return _estado.ModoPDelta switch
        {
            ModoDeriva.Entrepiso  => _estado.DerivasPorModo.GetDerivasEntrepiso(caso, dir, esCombinacion),
            ModoDeriva.CentroMasa => _estado.DerivasPorModo.GetDerivasCentroMasa(caso, dir, _estado.Pisos, esCombinacion),
            ModoDeriva.Verticales => _estado.DerivasPorModo.GetDerivasVerticales(caso, dir, jointsMap, esCombinacion),
            _ => Array.Empty<DerivaInput>(),
        };
    }

    /// <summary>Pesos acumulados sobre cada piso (en kN): suma hacia abajo de las masas de
    /// todos los pisos superiores multiplicada por g. Lee de Mass Summary by Story.</summary>
    private Dictionary<string, double> CalcularPesosAcumulados()
    {
        var resultado = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var masas = _estado.Tablas.GetMassSummaryByStory();
            // En unidades kN·m·C (las que usa la sesión del plugin), la "masa" en ETABS
            // está en kN·s²/m, que equivale a TONELADAS. El nombre MasaXKg del record es
            // engañoso — no es kg. Peso [kN] = masa [ton] × g = valor × 9.81, SIN /1000.
            var orden = _estado.Pisos.OrderByDescending(p => p.Elevacion).Select(p => p.Nombre).ToList();
            double acum = 0;
            foreach (var pisoNombre in orden)
            {
                var m = masas.FirstOrDefault(x => string.Equals(x.Piso, pisoNombre, StringComparison.OrdinalIgnoreCase));
                if (m is not null)
                    acum += (m.MasaXKg + m.MasaYKg) * 0.5 * 9.81; // promedio X/Y [ton] × g [m/s²] = [kN]
                resultado[pisoNombre] = acum;
            }
        }
        catch { /* best-effort */ }
        return resultado;
    }

    private void PoblarCombosPDelta()
    {
        if (_estado.Combinaciones.Count == 0)
            try { _estado.Combinaciones = _estado.Casos.ListarCombinaciones(); } catch { }
        var casosSismicos = _estado.CasosDetectados
            .Where(c => c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.Espectral ||
                        c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.EstaticoSismico)
            .Select(c => c.Nombre);
        var items = _estado.Combinaciones.Concat(casosSismicos)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        PoblarComboSi(items, _cbComboPDX, _estado.ComboDerivaX);
        PoblarComboSi(items, _cbComboPDY, _estado.ComboDerivaY);
    }

    private void SincronizarRadiosConEstado()
    {
        _rbModoPDa.Checked = _estado.ModoPDelta == ModoDeriva.Entrepiso;
        _rbModoPDb.Checked = _estado.ModoPDelta == ModoDeriva.CentroMasa;
        _rbModoPDc.Checked = _estado.ModoPDelta == ModoDeriva.Verticales;
    }

    private void PoblarFilasPDelta(IReadOnlyList<EvaluacionPDelta> evals)
    {
        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;

        foreach (var e in evals.OrderByDescending(e => Clave(e.Piso)).ThenBy(e => e.Direccion))
        {
            // Si Q es exactamente 0, el usuario quiere saber qué variable está en 0
            // (típicamente V o P no se lee de ETABS). Lo decimos explícitamente.
            string veredicto;
            if (e.Q == 0.0)
            {
                var ceros = new List<string>();
                if (e.P == 0) ceros.Add("P (peso)");
                if (e.Delta == 0) ceros.Add("Δ (deriva)");
                if (e.V == 0) ceros.Add("V (cortante)");
                if (e.Altura == 0) ceros.Add("h (altura)");
                veredicto = ceros.Count > 0
                    ? $"Q = 0 — faltan datos: {string.Join(", ", ceros)}"
                    : "Q = 0";
            }
            else
            {
                veredicto = e.Veredicto switch
                {
                    VeredictoPDelta.Ok          => $"Q = {e.Q:F4} ≤ 0.10 — despreciable",
                    VeredictoPDelta.Amplificar  => $"Q = {e.Q:F4} ∈ (0.10, 0.30] — amplificar ×{e.FactorAmplificacion:F3}",
                    VeredictoPDelta.Rediseñar   => $"Q = {e.Q:F4} > 0.30 — INESTABLE, rediseñar",
                    _ => $"Q = {e.Q:F4}",
                };
            }
            int idx = _dgvPD.Rows.Add(
                e.Piso, e.Direccion,
                e.P.ToString("F2", CultureInfo.InvariantCulture),
                e.Delta.ToString("F5", CultureInfo.InvariantCulture),
                e.V.ToString("F2", CultureInfo.InvariantCulture),
                e.Altura.ToString("F3", CultureInfo.InvariantCulture),
                e.Q.ToString("F4", CultureInfo.InvariantCulture),
                veredicto);
            (_dgvPD.Rows[idx].DefaultCellStyle.BackColor, _dgvPD.Rows[idx].DefaultCellStyle.ForeColor) = e.Veredicto switch
            {
                VeredictoPDelta.Ok         => (Color.White,         Tema.Exito),
                VeredictoPDelta.Amplificar => (Tema.AlertaSuave,    Tema.Alerta),
                VeredictoPDelta.Rediseñar  => (Tema.ErrorSuave,     Tema.Error),
                _ => (Color.White, Color.Black),
            };
        }
    }

    private void ActualizarGraficosPDelta(IReadOnlyList<EvaluacionPDelta> evals)
    {
        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;

        GraficoPerfil.FilaPerfil[] Filas(string dir)
            => evals.Where(e => e.Direccion == dir)
                    .OrderBy(e => Clave(e.Piso))
                    .Select(e => new GraficoPerfil.FilaPerfil(e.Piso, e.Q,
                        Resaltada: e.Veredicto != VeredictoPDelta.Ok))
                    .ToArray();

        _grafPDx.Configurar(Filas("X"), 0.10, "Qᵢ dir X");
        _grafPDy.Configurar(Filas("Y"), 0.10, "Qᵢ dir Y");
    }

    private void AnexarAvisoPD(string texto)
    {
        if (string.IsNullOrEmpty(_lblPDAviso.Text)) _lblPDAviso.Text = texto;
        else _lblPDAviso.Text += "  •  " + texto;
    }

    private void CopiarReportePDelta()
    {
        if (_ultimoPDelta.Count == 0) { _btnPDCopiar.Text = "Sin datos"; return; }
        var sb = new StringBuilder();
        sb.AppendLine("=== Chequeo P-Δ (NSR-10 A.6.5) ===");
        sb.AppendLine($"Generado: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Combo X: {_estado.ComboDerivaX ?? "(no asignado)"}   Combo Y: {_estado.ComboDerivaY ?? "(no asignado)"}");
        sb.AppendLine($"Fuente de Δ: {_estado.ModoPDelta}");
        sb.AppendLine();
        sb.AppendLine("Piso         Dir   P (kN)      Δ (m)        V (kN)       h (m)   Q      Veredicto");
        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;
        foreach (var e in _ultimoPDelta.OrderByDescending(e => Clave(e.Piso)).ThenBy(e => e.Direccion))
        {
            string ver = e.Veredicto switch
            {
                VeredictoPDelta.Ok         => "OK",
                VeredictoPDelta.Amplificar => $"Amplificar ×{e.FactorAmplificacion:F3}",
                VeredictoPDelta.Rediseñar  => "REDISEÑAR",
                _ => "—",
            };
            sb.AppendLine(
                $"{e.Piso,-12} {e.Direccion,-5} {e.P,10:F2}  {e.Delta,10:F5}  {e.V,10:F2}  {e.Altura,6:F3}  {e.Q,6:F4}  {ver}");
        }
        try { Clipboard.SetText(sb.ToString()); _btnPDCopiar.Text = "¡Copiado!"; }
        catch (Exception ex) { _btnPDCopiar.Text = "Error: " + ex.Message; }
    }
}
