using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.Plugin.UI;

namespace NSR10.Plugin;

/// <summary>Pestaña 11 · Comparación — muestra lado a lado los snapshots capturados en la
/// pestaña Fisuración (Elástico vs Fisurado): resumen de métricas con variación porcentual,
/// perfiles de deriva por dirección con ambos escenarios superpuestos, y los límites NSR-10
/// ajustados para el modelo fisurado (×1/0.70 ≈ 1.4286).
///
/// La pestaña no re-calcula nada; solo lee los snapshots ya guardados en EstadoPlugin y los
/// renderiza. Si falta alguno de los dos escenarios se muestra una advertencia y los paneles
/// quedan vacíos.</summary>
public sealed partial class FormPrincipal
{
    /// <summary>Factor con que se relaja el límite de derivas cuando el análisis es con sección
    /// fisurada: 1/0.70 ≈ 1.4286. Si el elástico tiene límite 1 % el fisurado admite 1.43 %.
    ///
    /// Los límites en la Comparación son FIJOS e independientes del Límite Δ/h de la pestaña
    /// Derivas (ese es el límite de UNA condición; aquí mostramos las DOS para comparar).</summary>
    private const double FactorLimiteFisurado = 1.0 / 0.70;
    private const double LimiteElasticoFijo = ChequeoDerivas.LimiteRegular;         // 0.010
    private static readonly double LimiteFisuradoFijo = LimiteElasticoFijo / 0.70;  // ≈ 0.01429

    private Label _lblCmpTitulo = null!;
    private Label _lblCmpSubtitulo = null!;
    private ComboBox _cbCmpModo = null!;
    private DataGridView _dgvCmpResumen = null!;
    private GraficoLineaPerfil _grafCmpX = null!;
    private GraficoLineaPerfil _grafCmpY = null!;
    private DataGridView _dgvCmpDerivas = null!;
    private Label _lblCmpNota = null!;

    private void ConstruirPestañaComparacion()
    {
        _tabComparacion.BackColor = Tema.Fondo;

        _lblCmpTitulo = new Label
        {
            Text = "Comparación Elástico vs Fisurado",
            Font = Tema.Titulo, ForeColor = Tema.TextoFuerte,
            AutoSize = true, Location = new Point(18, 14),
        };
        _tabComparacion.Controls.Add(_lblCmpTitulo);

        _lblCmpSubtitulo = new Label
        {
            Location = new Point(18, 44), Width = 760, Height = 20,
            Font = Tema.Pequeno, ForeColor = Tema.TextoSuave,
            Text = "Carga los snapshots capturados en la pestaña Fisuración.",
        };
        _tabComparacion.Controls.Add(_lblCmpSubtitulo);

        // Selector de modo de deriva para la comparación
        var lblModo = new Label
        {
            Location = new Point(780, 44), Width = 100, Height = 20, AutoSize = true,
            Font = Tema.Pequeno, ForeColor = Tema.TextoFuerte, Text = "Modo de deriva:",
        };
        _tabComparacion.Controls.Add(lblModo);

        _cbCmpModo = new ComboBox
        {
            Location = new Point(886, 40), Width = 160,
            DropDownStyle = ComboBoxStyle.DropDownList, Font = Tema.Cuerpo,
        };
        _cbCmpModo.Items.AddRange(new object[] { "Máxima (Entrepiso)", "Centro de masa", "Elementos verticales" });
        _cbCmpModo.SelectedIndex = _estado.ModoDerivaComparacion switch
        {
            ModoDeriva.CentroMasa => 1,
            ModoDeriva.Verticales => 2,
            _                     => 0,
        };
        _cbCmpModo.SelectedIndexChanged += (_, _) =>
        {
            _estado.ModoDerivaComparacion = _cbCmpModo.SelectedIndex switch
            {
                1 => ModoDeriva.CentroMasa,
                2 => ModoDeriva.Verticales,
                _ => ModoDeriva.Entrepiso,
            };
            MarcarConfigSucia();
            RefrescarPestaña_Comparacion();
        };
        _tabComparacion.Controls.Add(_cbCmpModo);

        // Resumen por métrica — tabla compacta
        _dgvCmpResumen = new DataGridView
        {
            Location = new Point(18, 72), Width = 1060, Height = 230,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, ReadOnly = true,
            RowHeadersVisible = false, MultiSelect = false,
            Font = Tema.Cuerpo, BackgroundColor = Color.White,
        };
        _dgvCmpResumen.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Métrica", Width = 220 });
        _dgvCmpResumen.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Elástico", Width = 200 });
        _dgvCmpResumen.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Fisurado", Width = 200 });
        _dgvCmpResumen.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Variación", Width = 160 });
        _dgvCmpResumen.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Comentario", Width = 260 });
        foreach (DataGridViewColumn c in _dgvCmpResumen.Columns)
        {
            c.HeaderCell.Style.BackColor = Color.FromArgb(242, 242, 242);
            c.HeaderCell.Style.Font = new Font(Tema.Cuerpo, FontStyle.Bold);
        }
        _tabComparacion.Controls.Add(_dgvCmpResumen);

        // Charts lado a lado
        var panelCharts = new Panel
        {
            Location = new Point(18, 312), Width = 1060, Height = 260,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        _grafCmpX = new GraficoLineaPerfil
        {
            Location = new Point(0, 0), Width = 520, Height = 260,
        };
        _grafCmpY = new GraficoLineaPerfil
        {
            Location = new Point(540, 0), Width = 520, Height = 260,
        };
        panelCharts.Controls.Add(_grafCmpX);
        panelCharts.Controls.Add(_grafCmpY);
        _tabComparacion.Controls.Add(panelCharts);

        // Tabla detallada derivas piso×dir (Elástico vs Fisurado + veredicto ajustado)
        _dgvCmpDerivas = new DataGridView
        {
            Location = new Point(18, 580), Width = 1060, Height = 180,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, ReadOnly = true,
            RowHeadersVisible = false, MultiSelect = false,
            Font = Tema.Cuerpo, BackgroundColor = Color.White,
        };
        _dgvCmpDerivas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Piso", Width = 100 });
        _dgvCmpDerivas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dir", Width = 55 });
        _dgvCmpDerivas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Δ/h Elástico", Width = 110 });
        _dgvCmpDerivas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Δ/h Fisurado", Width = 110 });
        _dgvCmpDerivas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Variación", Width = 90 });
        _dgvCmpDerivas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Límite Elástico", Width = 110 });
        _dgvCmpDerivas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Límite Fisurado", Width = 110 });
        _dgvCmpDerivas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vered. Elástico", Width = 115 });
        _dgvCmpDerivas.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Vered. Fisurado", Width = 115 });
        foreach (DataGridViewColumn c in _dgvCmpDerivas.Columns)
        {
            c.HeaderCell.Style.BackColor = Color.FromArgb(242, 242, 242);
            c.HeaderCell.Style.Font = new Font(Tema.Cuerpo, FontStyle.Bold);
        }
        _tabComparacion.Controls.Add(_dgvCmpDerivas);

        _lblCmpNota = new Label
        {
            Location = new Point(18, 770), Width = 1060, Height = 24,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Font = Tema.Pequeno, ForeColor = Tema.TextoSuave,
            Text = $"Límites fijos: elástico {LimiteElasticoFijo:P1} · fisurado {LimiteFisuradoFijo:P2} " +
                   "(= 1/0.70 del elástico). Independientes del Límite Δ/h de la pestaña Derivas.",
        };
        _tabComparacion.Controls.Add(_lblCmpNota);
    }

    private void EntrarPestaña_Comparacion()
    {
        RefrescarPestaña_Comparacion();
    }

    private void RefrescarPestaña_Comparacion()
    {
        var e = _estado.SnapshotElastico;
        var f = _estado.SnapshotFisurado;

        if (e is null && f is null)
        {
            _lblCmpSubtitulo.Text = "Ambos snapshots vacíos. Captúralos en la pestaña 10 · Fisuración.";
            _lblCmpSubtitulo.ForeColor = Tema.Error;
            _dgvCmpResumen.Rows.Clear();
            _dgvCmpDerivas.Rows.Clear();
            _grafCmpX.Configurar(Array.Empty<GraficoLineaPerfil.Serie>(), Array.Empty<string>(), null, "Deriva X", "%");
            _grafCmpY.Configurar(Array.Empty<GraficoLineaPerfil.Serie>(), Array.Empty<string>(), null, "Deriva Y", "%");
            return;
        }

        if (e is null || f is null)
        {
            _lblCmpSubtitulo.Text = $"Falta capturar {(e is null ? "Elástico" : "Fisurado")}. Resumen parcial.";
            _lblCmpSubtitulo.ForeColor = Color.FromArgb(180, 100, 0);
        }
        else
        {
            _lblCmpSubtitulo.Text =
                $"Elástico: {e.Timestamp:yyyy-MM-dd HH:mm}  ·  Fisurado: {f.Timestamp:yyyy-MM-dd HH:mm}";
            _lblCmpSubtitulo.ForeColor = Tema.TextoSuave;
        }

        PoblarResumenComparacion(e, f);
        PoblarGraficoYDerivasComparacion(e, f);
    }

    private void PoblarResumenComparacion(SnapshotEscenario? e, SnapshotEscenario? f)
    {
        _dgvCmpResumen.Rows.Clear();
        Agregar("T modal X (s)", e?.TModalX, f?.TModalX, "F3", EsPeorMayor: false);
        Agregar("T modal Y (s)", e?.TModalY, f?.TModalY, "F3", EsPeorMayor: false);
        Agregar("Vs X (kN)",     e?.VsXKn,   f?.VsXKn,   "F2", EsPeorMayor: false);
        Agregar("Vs Y (kN)",     e?.VsYKn,   f?.VsYKn,   "F2", EsPeorMayor: false);
        Agregar("V_din X (kN)",  e?.VdinXKn, f?.VdinXKn, "F2", EsPeorMayor: false);
        Agregar("V_din Y (kN)",  e?.VdinYKn, f?.VdinYKn, "F2", EsPeorMayor: false);
        Agregar("Δ top X (m)",   e?.DesplazTopXm, f?.DesplazTopXm, "F4", EsPeorMayor: true);
        Agregar("Δ top Y (m)",   e?.DesplazTopYm, f?.DesplazTopYm, "F4", EsPeorMayor: true);
        Agregar("Δ/h máx X",     e?.DerivaMaxX, f?.DerivaMaxX, "P3", EsPeorMayor: true,
            comentario: e is null || f is null ? null : $"Peor piso E: {e.DerivaMaxPisoX ?? "—"}; F: {f.DerivaMaxPisoX ?? "—"}");
        Agregar("Δ/h máx Y",     e?.DerivaMaxY, f?.DerivaMaxY, "P3", EsPeorMayor: true,
            comentario: e is null || f is null ? null : $"Peor piso E: {e.DerivaMaxPisoY ?? "—"}; F: {f.DerivaMaxPisoY ?? "—"}");
        Agregar("Q máx X",       e?.QMaxX,    f?.QMaxX,    "F3", EsPeorMayor: true,
            comentario: e is null || f is null ? null : $"Peor piso E: {e.QMaxPisoX ?? "—"}; F: {f.QMaxPisoX ?? "—"}");
        Agregar("Q máx Y",       e?.QMaxY,    f?.QMaxY,    "F3", EsPeorMayor: true,
            comentario: e is null || f is null ? null : $"Peor piso E: {e.QMaxPisoY ?? "—"}; F: {f.QMaxPisoY ?? "—"}");

        void Agregar(string nombre, double? vE, double? vF, string fmt, bool EsPeorMayor,
            string? comentario = null)
        {
            string txtE = FormatearValor(vE, fmt);
            string txtF = FormatearValor(vF, fmt);
            string txtVar = "—";
            Color? colorVar = null;
            if (vE is double ve && vF is double vf && Math.Abs(ve) > 1e-12)
            {
                double pct = (vf - ve) / Math.Abs(ve);
                txtVar = pct.ToString("+0.0%;-0.0%;0.0%", CultureInfo.InvariantCulture);
                // "Peor mayor": Δ y Q — pasar de elástico a fisurado SUBE = peor (rojo suave)
                // "Peor menor": V — bajar V_din en fisurado es menos conservador
                bool empeora = EsPeorMayor ? pct > 0.02 : pct < -0.02;
                bool mejora = EsPeorMayor ? pct < -0.02 : pct > 0.02;
                if (empeora) colorVar = Color.FromArgb(252, 228, 214);
                else if (mejora) colorVar = Color.FromArgb(226, 239, 218);
            }

            int ir = _dgvCmpResumen.Rows.Add(nombre, txtE, txtF, txtVar, comentario ?? "");
            if (colorVar.HasValue)
                _dgvCmpResumen.Rows[ir].Cells[3].Style.BackColor = colorVar.Value;
        }
    }

    private void PoblarGraficoYDerivasComparacion(SnapshotEscenario? e, SnapshotEscenario? f)
    {
        _dgvCmpDerivas.Rows.Clear();

        // Límites fijos para la comparación — NO dependen de lo que haya en la pestaña Derivas.
        // Elástico 1.0 % y fisurado 1/0.70 ≈ 1.4286 % son las dos condiciones a chequear
        // siempre, independientemente de qué estado tenga configurado el usuario en Derivas.
        var limiteElastico = LimiteElasticoFijo;
        var limiteFisurado = LimiteFisuradoFijo;

        // Modo elegido por el usuario en el combo
        var modoElegido = _estado.ModoDerivaComparacion;
        var derivasE = e?.Derivas.Where(d => d.Modo == modoElegido).ToList()
                       ?? new List<DerivaEvaluacion>();
        var derivasF = f?.Derivas.Where(d => d.Modo == modoElegido).ToList()
                       ?? new List<DerivaEvaluacion>();

        // Orden por elevación ASC: Story1 abajo, techo arriba (así se lee la deformada bien).
        var ordenPisos = ObtenerOrdenPisos(derivasE, derivasF);

        // Gráficos — pasamos pisoBase para que el perfil arranque en (base, 0).
        ConfigurarGraficoDireccion(_grafCmpX, "Deriva por piso — dirección X",
            derivasE, derivasF, "X", ordenPisos, _estado.PisoBase, limiteElastico, limiteFisurado);
        ConfigurarGraficoDireccion(_grafCmpY, "Deriva por piso — dirección Y",
            derivasE, derivasF, "Y", ordenPisos, _estado.PisoBase, limiteElastico, limiteFisurado);

        // Tabla detallada piso × dir
        foreach (var dir in new[] { "X", "Y" })
        {
            foreach (var piso in ordenPisos)
            {
                double? razonE = derivasE.FirstOrDefault(d =>
                    string.Equals(d.Piso, piso, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(d.Direccion, dir, StringComparison.OrdinalIgnoreCase))?.Razon;
                double? razonF = derivasF.FirstOrDefault(d =>
                    string.Equals(d.Piso, piso, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(d.Direccion, dir, StringComparison.OrdinalIgnoreCase))?.Razon;
                if (razonE is null && razonF is null) continue;

                string txtVar = "—";
                if (razonE is double re && razonF is double rf && Math.Abs(re) > 1e-12)
                    txtVar = ((rf - re) / Math.Abs(re)).ToString("+0.0%;-0.0%;0.0%", CultureInfo.InvariantCulture);

                int ir = _dgvCmpDerivas.Rows.Add(
                    piso, dir,
                    FormatearValor(razonE, "P3"),
                    FormatearValor(razonF, "P3"),
                    txtVar,
                    limiteElastico.ToString("P2", CultureInfo.InvariantCulture),
                    limiteFisurado.ToString("P2", CultureInfo.InvariantCulture),
                    razonE is null ? "—" : razonE.Value <= limiteElastico ? "Cumple" : "No cumple",
                    razonF is null ? "—" : razonF.Value <= limiteFisurado ? "Cumple" : "No cumple");

                var row = _dgvCmpDerivas.Rows[ir];
                if (razonE is double reVal)
                    row.Cells[7].Style.BackColor = reVal <= limiteElastico
                        ? Color.FromArgb(226, 239, 218) : Color.FromArgb(252, 228, 214);
                if (razonF is double rfVal)
                    row.Cells[8].Style.BackColor = rfVal <= limiteFisurado
                        ? Color.FromArgb(226, 239, 218) : Color.FromArgb(252, 228, 214);
            }
        }
    }

    private List<string> ObtenerOrdenPisos(
        IReadOnlyList<DerivaEvaluacion> a, IReadOnlyList<DerivaEvaluacion> b)
    {
        // Orden por elevación ascendente desde la lista de pisos del modelo, filtrando solo
        // los que aparecen en los snapshots + el piso base (si está definido). Así "Story1"
        // queda abajo (idx 0 → plot.Bottom) y el nivel superior arriba, igual que se lee la
        // deformada del edificio. La base se agrega para que el gráfico arranque desde ella
        // con deriva 0 (se pinta en ConfigurarGraficoDireccion).
        var presentes = new HashSet<string>(
            a.Select(x => x.Piso).Concat(b.Select(x => x.Piso)),
            StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(_estado.PisoBase)) presentes.Add(_estado.PisoBase);
        var ordenados = _estado.Pisos
            .OrderBy(p => p.Elevacion)
            .Select(p => p.Nombre)
            .Where(n => presentes.Contains(n))
            .ToList();
        // Fallback: si los pisos del modelo no están disponibles, uso el orden de aparición.
        if (ordenados.Count == 0)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in a.Concat(b))
                if (set.Add(d.Piso)) ordenados.Add(d.Piso);
        }
        return ordenados;
    }

    private static void ConfigurarGraficoDireccion(
        GraficoLineaPerfil graf, string titulo,
        IReadOnlyList<DerivaEvaluacion> derivasE,
        IReadOnlyList<DerivaEvaluacion> derivasF,
        string dir, IReadOnlyList<string> ordenPisos,
        string? pisoBase,
        double limiteElastico, double limiteFisurado)
    {
        var series = new List<GraficoLineaPerfil.Serie>();
        var puntosE = derivasE
            .Where(d => string.Equals(d.Direccion, dir, StringComparison.OrdinalIgnoreCase))
            .Select(d => (d.Piso, Valor: d.Razon * 100.0))
            .ToList();
        var puntosF = derivasF
            .Where(d => string.Equals(d.Direccion, dir, StringComparison.OrdinalIgnoreCase))
            .Select(d => (d.Piso, Valor: d.Razon * 100.0))
            .ToList();

        // Piso base con deriva 0 — ancla visual al nivel 0. Se inserta al inicio de cada
        // serie si no está ya presente en los datos.
        if (!string.IsNullOrEmpty(pisoBase))
        {
            if (puntosE.Count > 0 && !puntosE.Any(p => string.Equals(p.Piso, pisoBase, StringComparison.OrdinalIgnoreCase)))
                puntosE.Insert(0, (pisoBase, 0.0));
            if (puntosF.Count > 0 && !puntosF.Any(p => string.Equals(p.Piso, pisoBase, StringComparison.OrdinalIgnoreCase)))
                puntosF.Insert(0, (pisoBase, 0.0));
        }

        if (puntosE.Count > 0)
            series.Add(new GraficoLineaPerfil.Serie("Elástico", Color.FromArgb(31, 73, 125), puntosE));
        if (puntosF.Count > 0)
            series.Add(new GraficoLineaPerfil.Serie("Fisurado", Color.FromArgb(155, 45, 48), puntosF));

        // Dos umbrales simultáneos: elástico y fisurado — con etiquetas que aparecen en la
        // leyenda (fuera del área del plot) para no congestionar la lectura.
        graf.Configurar(series, ordenPisos,
            umbral1: limiteElastico * 100.0, etiqueta1: $"límite elástico {limiteElastico:P1}",
            umbral2: limiteFisurado * 100.0, etiqueta2: $"límite fisurado {limiteFisurado:P2}",
            titulo: titulo,
            unidadValor: "%");
    }

    private static string FormatearValor(double? v, string fmt)
    {
        if (v is null) return "—";
        if (fmt == "P3") return v.Value.ToString("P3", CultureInfo.InvariantCulture);
        if (fmt == "P2") return v.Value.ToString("P2", CultureInfo.InvariantCulture);
        return v.Value.ToString(fmt, CultureInfo.InvariantCulture);
    }
}
