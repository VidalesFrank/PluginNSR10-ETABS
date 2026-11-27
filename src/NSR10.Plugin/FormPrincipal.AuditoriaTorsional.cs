using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Modelos;
using NSR10.Plugin.UI;

namespace NSR10.Plugin;

/// <summary>Pestaña de auditoría torsional por pares (NSR-10 A.3.3.1.1). Pensada para
/// que el usuario pueda verificar <i>todo</i> el cálculo que llevó al veredicto de
/// 1aP/1bP: para cada piso y cada dirección sísmica, qué joints formaron el lado A y el
/// lado B, cuáles fueron sus desplazamientos individuales, el promedio por lado, el δmax,
/// y la razón δmax/δprom comparada contra el umbral.
///
/// Se diseña para ser capturable como insumo de informe:
///  · Header con contexto (piso objetivo, casos X/Y, esquinas elegidas).
///  · Tabla densa piso × dirección con todas las columnas del cálculo.
///  · Gráficos: perfil por piso (X y Y) y planta esquemática con las esquinas marcadas.
///  · Botón para exportar el reporte como texto al portapapeles.</summary>
public sealed partial class FormPrincipal
{
    private Label _lblAudTitulo = null!;
    private Label _lblAudContexto = null!;
    private Label _lblAudAviso = null!;
    private DataGridView _dgvAud = null!;
    private GraficoPerfil _graficoAudX = null!;
    private GraficoPerfil _graficoAudY = null!;
    private GraficoPlantaEsquinas _graficoAudPlanta = null!;
    private Button _btnAudRefrescar = null!;
    private Button _btnAudCopiar = null!;

    // Los tres SplitContainer se guardan para ajustarlos diferidos — WinForms lanza
    // ArgumentOutOfRangeException si SplitterDistance/Panel*MinSize se setean antes de
    // que el control tenga un tamaño realista (Dock=Fill en construcción tiene Width=150).
    private SplitContainer _splitAudRaiz = null!;
    private SplitContainer _splitAudDer  = null!;
    private SplitContainer _splitAudGraf = null!;
    private bool _audSplitsAjustados;

    // Últimas corridas para construir el reporte de portapapeles sin recalcular.
    private readonly List<RazonTorsionalPorPares> _ultimoAudX = new();
    private readonly List<RazonTorsionalPorPares> _ultimoAudY = new();
    private string _ultimoAudHeader = "";

    private void ConstruirPestañaAuditoriaTorsional()
    {
        _tabAuditoria.BackColor = Tema.Fondo;

        // Header: título + contexto + botones.
        var header = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = Tema.Fondo };
        _lblAudTitulo = new Label
        {
            Text = "Auditoría torsional (NSR-10 A.3.3.1.1)",
            Font = Tema.Titulo, ForeColor = Tema.TextoFuerte,
            AutoSize = true, Location = new Point(18, 12),
        };
        _lblAudContexto = new Label
        {
            Font = Tema.Pequeno, ForeColor = Tema.TextoSuave,
            AutoSize = false, Height = 40, Width = 900,
            Location = new Point(18, 40),
        };
        _btnAudRefrescar = new Button
        {
            Text = "Refrescar", FlatStyle = FlatStyle.Flat, BackColor = Tema.Primario,
            ForeColor = Color.White, Font = Tema.CuerpoNegrita, Height = 30, Width = 110,
            Anchor = AnchorStyles.Top | AnchorStyles.Right, Cursor = Cursors.Hand,
        };
        _btnAudRefrescar.FlatAppearance.BorderSize = 0;
        _btnAudRefrescar.Click += (_, _) => RefrescarPestaña_AuditoriaTorsional();
        _btnAudCopiar = new Button
        {
            Text = "Copiar al portapapeles", FlatStyle = FlatStyle.Flat, BackColor = Color.White,
            ForeColor = Tema.Primario, Font = Tema.CuerpoNegrita, Height = 30, Width = 180,
            Anchor = AnchorStyles.Top | AnchorStyles.Right, Cursor = Cursors.Hand,
        };
        _btnAudCopiar.FlatAppearance.BorderColor = Tema.Primario;
        _btnAudCopiar.Click += (_, _) => CopiarReporteAuditoria();
        header.Resize += (_, _) =>
        {
            _btnAudRefrescar.Location = new Point(header.Width - _btnAudRefrescar.Width - 18, 14);
            _btnAudCopiar.Location = new Point(header.Width - _btnAudRefrescar.Width - _btnAudCopiar.Width - 28, 14);
        };
        header.Controls.Add(_lblAudTitulo);
        header.Controls.Add(_lblAudContexto);
        header.Controls.Add(_btnAudRefrescar);
        header.Controls.Add(_btnAudCopiar);

        // Aviso naranja debajo del header (si falta contexto para correr la auditoría).
        _lblAudAviso = new Label
        {
            Dock = DockStyle.Top, Height = 28,
            Font = new Font("Segoe UI", 9f, FontStyle.Italic),
            ForeColor = Color.DarkOrange, BackColor = Tema.Fondo,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(20, 0, 20, 0),
        };

        // Contenedor principal: SplitContainer tabla | (gráficos arriba + planta abajo).
        // Los tamaños reales se fijan en AjustarSplitsAuditoriaSiFalta() tras el primer
        // dimensionamiento. Aquí dejamos defaults seguros.
        _splitAudRaiz = new SplitContainer
        {
            Dock = DockStyle.Fill, Orientation = Orientation.Vertical,
        };

        _dgvAud = new DataGridView
        {
            Dock = DockStyle.Fill, AutoGenerateColumns = false, ReadOnly = true,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        ConfigurarColumnasAuditoria();
        _splitAudRaiz.Panel1.Controls.Add(_dgvAud);

        _splitAudDer = new SplitContainer
        {
            Dock = DockStyle.Fill, Orientation = Orientation.Horizontal,
        };
        _splitAudGraf = new SplitContainer
        {
            Dock = DockStyle.Fill, Orientation = Orientation.Vertical,
        };
        _graficoAudX = new GraficoPerfil { Dock = DockStyle.Fill };
        _graficoAudY = new GraficoPerfil { Dock = DockStyle.Fill };
        _splitAudGraf.Panel1.Controls.Add(_graficoAudX);
        _splitAudGraf.Panel2.Controls.Add(_graficoAudY);
        _splitAudDer.Panel1.Controls.Add(_splitAudGraf);

        _graficoAudPlanta = new GraficoPlantaEsquinas { Dock = DockStyle.Fill };
        _splitAudDer.Panel2.Controls.Add(_graficoAudPlanta);

        _splitAudRaiz.Panel2.Controls.Add(_splitAudDer);

        _tabAuditoria.Controls.Add(_splitAudRaiz);
        _tabAuditoria.Controls.Add(_lblAudAviso);
        _tabAuditoria.Controls.Add(header);
    }

    /// <summary>Aplica los tamaños de los tres SplitContainer la primera vez que el tab
    /// está dimensionado (al abrirse por primera vez). Hacerlo en construcción falla
    /// porque los controles aún no tienen tamaño y WinForms valida SplitterDistance
    /// contra el tamaño actual.</summary>
    private void AjustarSplitsAuditoriaSiFalta()
    {
        if (_audSplitsAjustados) return;
        if (_splitAudRaiz.Width < 400 || _splitAudRaiz.Height < 200) return;

        try
        {
            // Raíz: panel izq (tabla) ~55% del ancho.
            int distRaiz = Math.Max(200, _splitAudRaiz.Width * 55 / 100);
            _splitAudRaiz.SplitterDistance = Math.Min(distRaiz, _splitAudRaiz.Width - 100);
            _splitAudRaiz.Panel1MinSize = 200;
            _splitAudRaiz.Panel2MinSize = 200;

            // Derecho: gráficos (arriba) 60%, planta (abajo) 40%.
            if (_splitAudDer.Height > 100)
            {
                int distDer = Math.Max(120, _splitAudDer.Height * 60 / 100);
                _splitAudDer.SplitterDistance = Math.Min(distDer, _splitAudDer.Height - 60);
                _splitAudDer.Panel1MinSize = 120;
                _splitAudDer.Panel2MinSize = 120;
            }

            // Perfiles X e Y: mitad y mitad.
            if (_splitAudGraf.Width > 100)
            {
                int distGraf = Math.Max(80, _splitAudGraf.Width / 2);
                _splitAudGraf.SplitterDistance = Math.Min(distGraf, _splitAudGraf.Width - 60);
                _splitAudGraf.Panel1MinSize = 80;
                _splitAudGraf.Panel2MinSize = 80;
            }

            _audSplitsAjustados = true;
        }
        catch
        {
            // Best-effort: si fallara, dejamos los defaults y el usuario puede arrastrar
            // el splitter manualmente. Peor caso: quedan muy angostos pero no crash.
        }
    }

    private void ConfigurarColumnasAuditoria()
    {
        _dgvAud.Columns.Clear();
        _dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Piso", Width = 80, ReadOnly = true });
        _dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Dir", Width = 40, ReadOnly = true });
        _dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lado A", Width = 160, ReadOnly = true });
        _dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "δA", Width = 90, ReadOnly = true });
        _dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Lado B", Width = 160, ReadOnly = true });
        _dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "δB", Width = 90, ReadOnly = true });
        _dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "δmax", Width = 90, ReadOnly = true });
        _dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "δprom", Width = 90, ReadOnly = true });
        _dgvAud.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Razón", Width = 70, ReadOnly = true });
        _dgvAud.Columns.Add(new DataGridViewTextBoxColumn
            { HeaderText = "Veredicto", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true });
    }

    private void RefrescarPestaña_AuditoriaTorsional()
    {
        AjustarSplitsAuditoriaSiFalta();
        _dgvAud.Rows.Clear();
        _ultimoAudX.Clear();
        _ultimoAudY.Clear();
        _lblAudAviso.Text = "";

        // La auditoría usa primero los casos elegidos para irregularidades (combos de la
        // pestaña anterior); si están vacíos cae a los RS del ajuste dinámico como fallback.
        string? casoX = _estado.CasoIrregX ?? _estado.CasoRsX;
        string? casoY = _estado.CasoIrregY ?? _estado.CasoRsY;

        var pisoObj = DeterminarStoryCorte();
        string ctxLinea1 =
            $"Piso de referencia (esquinas): {(pisoObj ?? "(no determinado)")}   ·   " +
            $"Caso X: {(casoX ?? "(no asignado)")}   ·   " +
            $"Caso Y: {(casoY ?? "(no asignado)")}";

        // Esquinas: mostramos Labels (lo que el usuario ve en ETABS).
        var cacheJoints = _estado.JointsVerticales;
        string esquinasTxt = _estado.EsquinasTorsionales.Count == 0
            ? "(no definidas)"
            : string.Join(", ", _estado.EsquinasTorsionales.Select(n =>
                cacheJoints.TryGetValue(n, out var j) ? j.Label : n));
        string ctxLinea2 = $"Esquinas (labels del piso ref.): {esquinasTxt}  ·  " +
                           $"el chequeo se corre en TODOS los pisos (columnas pasantes por coord. X,Y).";
        _lblAudContexto.Text = ctxLinea1 + "\n" + ctxLinea2;

        // Precondiciones para poder correr auditoría.
        bool hayAnalisis = false;
        try { hayAnalisis = _estado.Analisis.HayResultados(); }
        catch { /* best-effort */ }
        if (!hayAnalisis)
        {
            _lblAudAviso.Text = "El modelo no tiene análisis vigente. Corre el análisis en ETABS y vuelve.";
            ActualizarGraficoPlanta(Array.Empty<RazonTorsionalPorPares>(), Array.Empty<RazonTorsionalPorPares>());
            return;
        }
        if (_estado.EsquinasTorsionales.Count < 2)
        {
            _lblAudAviso.Text = "Define al menos 2 esquinas en la pestaña Irregularidades (Detectar automáticamente).";
            ActualizarGraficoPlanta(Array.Empty<RazonTorsionalPorPares>(), Array.Empty<RazonTorsionalPorPares>());
            return;
        }
        if (string.IsNullOrEmpty(casoX) && string.IsNullOrEmpty(casoY))
        {
            _lblAudAviso.Text = "Selecciona casos sísmicos para X e Y en la pestaña Irregularidades.";
            ActualizarGraficoPlanta(Array.Empty<RazonTorsionalPorPares>(), Array.Empty<RazonTorsionalPorPares>());
            return;
        }

        // Correr para X y para Y si están asignados.
        if (!string.IsNullOrEmpty(casoX))
            TryAuditoriaDireccion(casoX!, "X", _ultimoAudX);
        if (!string.IsNullOrEmpty(casoY))
            TryAuditoriaDireccion(casoY!, "Y", _ultimoAudY);

        PoblarFilasAuditoria();
        ActualizarGraficosPerfiles();
        ActualizarGraficoPlanta(_ultimoAudX, _ultimoAudY);

        _ultimoAudHeader = ctxLinea1 + " | " + ctxLinea2;
    }

    private void TryAuditoriaDireccion(string caso, string dir, List<RazonTorsionalPorPares> dest)
    {
        try
        {
            var razones = CalcularRazonesPorPares(caso, dir);
            dest.AddRange(razones);
        }
        catch (Exception ex)
        {
            if (!string.IsNullOrEmpty(_lblAudAviso.Text)) _lblAudAviso.Text += "  •  ";
            _lblAudAviso.Text += $"Dir {dir}: {ex.Message}";
        }
    }

    private void PoblarFilasAuditoria()
    {
        // 1aP: umbral 1.2 (irregular > 1.2). 1bP: umbral 1.4 (irregular extrema > 1.4).
        // Marcamos la fila según el nivel alcanzado.
        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;

        // Ordenamos de arriba hacia abajo (piso superior primero) — es lo más
        // cómodo para auditar visualmente las derivas que suelen crecer con la altura.
        var todas = _ultimoAudX.Concat(_ultimoAudY)
            .OrderByDescending(r => Clave(r.Piso)).ThenBy(r => r.Direccion)
            .ToList();

        string FmtDelta(double d) => d.ToString("0.000000", CultureInfo.InvariantCulture);
        string FmtJoints(ParExtremo p)
            => $"{p.Etiqueta} [{string.Join(",", p.Joints.Select(j => LabelDeName(j.JointId)))}]";

        foreach (var r in todas)
        {
            string veredicto;
            Color fondo = Color.White, texto = Color.Black;
            if (r.Razon > 1.4)
            {
                veredicto = $"{r.Razon:F3} > 1.40  → 1bP irregular extrema";
                fondo = Tema.ErrorSuave; texto = Tema.Error;
            }
            else if (r.Razon > 1.2)
            {
                veredicto = $"{r.Razon:F3} > 1.20  → 1aP irregular";
                fondo = Tema.AlertaSuave; texto = Tema.Alerta;
            }
            else
            {
                veredicto = $"{r.Razon:F3} ≤ 1.20  → regular";
                fondo = Tema.ExitoSuave; texto = Tema.Exito;
            }
            int idx = _dgvAud.Rows.Add(
                r.Piso, r.Direccion,
                FmtJoints(r.LadoA), FmtDelta(r.LadoA.DeltaProm),
                FmtJoints(r.LadoB), FmtDelta(r.LadoB.DeltaProm),
                FmtDelta(r.DeltaMax), FmtDelta(r.DeltaProm),
                r.Razon.ToString("F3"),
                veredicto);
            _dgvAud.Rows[idx].DefaultCellStyle.BackColor = fondo;
            _dgvAud.Rows[idx].DefaultCellStyle.ForeColor = texto;
        }
    }

    private void ActualizarGraficosPerfiles()
    {
        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;

        var filasX = _ultimoAudX
            .OrderBy(r => Clave(r.Piso))
            .Select(r => new GraficoPerfil.FilaPerfil(r.Piso, r.Razon, Resaltada: r.Razon > 1.2))
            .ToList();
        var filasY = _ultimoAudY
            .OrderBy(r => Clave(r.Piso))
            .Select(r => new GraficoPerfil.FilaPerfil(r.Piso, r.Razon, Resaltada: r.Razon > 1.2))
            .ToList();
        _graficoAudX.Configurar(filasX, 1.2, "Razón δmax/δprom — Dir X");
        _graficoAudY.Configurar(filasY, 1.2, "Razón δmax/δprom — Dir Y");
    }

    private void ActualizarGraficoPlanta(
        IReadOnlyList<RazonTorsionalPorPares> audX,
        IReadOnlyList<RazonTorsionalPorPares> audY)
    {
        // Todos los joints verticales del piso objetivo dan contexto; las esquinas elegidas
        // se resaltan. Si no hay piso objetivo, tomamos la Z mínima del cache.
        var cache = _estado.JointsVerticales;
        if (cache.Count == 0)
        {
            _graficoAudPlanta.Configurar(Array.Empty<GraficoPlantaEsquinas.Punto>(),
                "Planta esquemática", "sin datos de joints");
            return;
        }

        var pisoObj = DeterminarStoryCorte();
        var pool = (string.IsNullOrEmpty(pisoObj)
            ? cache.Values
            : cache.Values.Where(j =>
                string.Equals(j.Story, pisoObj, StringComparison.OrdinalIgnoreCase))
          ).ToList();
        if (pool.Count == 0) pool = cache.Values.ToList(); // fallback

        var esquinasSet = new HashSet<string>(_estado.EsquinasTorsionales, StringComparer.OrdinalIgnoreCase);
        var puntos = pool
            .Select(j => new GraficoPlantaEsquinas.Punto(
                Label: j.Label,
                X: j.X,
                Y: j.Y,
                EsEsquina: esquinasSet.Contains(j.Name)))
            .ToList();

        string sub = pisoObj is null
            ? $"{pool.Count} joints del cache"
            : $"piso {pisoObj} · {pool.Count} joints · {esquinasSet.Count} esquinas resaltadas";
        _graficoAudPlanta.Configurar(puntos, "Planta esquemática", sub);
    }

    private void CopiarReporteAuditoria()
    {
        if (_ultimoAudX.Count == 0 && _ultimoAudY.Count == 0)
        {
            _btnAudCopiar.Text = "Sin datos — correr primero";
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("=== Auditoría torsional por pares (NSR-10 A.3.3.1.1) ===");
        sb.AppendLine($"Generado: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        if (!string.IsNullOrEmpty(_ultimoAudHeader)) sb.AppendLine(_ultimoAudHeader);
        sb.AppendLine();

        var pisoOrden = _estado.Pisos.Select((p, i) => (p.Nombre, i))
            .ToDictionary(x => x.Nombre, x => x.i, StringComparer.OrdinalIgnoreCase);
        int Clave(string p) => pisoOrden.TryGetValue(p, out var i) ? i : int.MaxValue;

        string Fmt(double d) => d.ToString("0.000000", CultureInfo.InvariantCulture);
        string Lab(IEnumerable<string> ns) => string.Join(",", ns.Select(LabelDeName));

        sb.AppendLine("Piso           Dir   Lado A (joints)              δA           " +
                      "Lado B (joints)              δB           δmax         δprom        Razón   Veredicto");
        foreach (var r in _ultimoAudX.Concat(_ultimoAudY)
            .OrderByDescending(r => Clave(r.Piso)).ThenBy(r => r.Direccion))
        {
            string vA = $"{r.LadoA.Etiqueta} [{Lab(r.LadoA.Joints.Select(j => j.JointId))}]";
            string vB = $"{r.LadoB.Etiqueta} [{Lab(r.LadoB.Joints.Select(j => j.JointId))}]";
            string veredicto = r.Razon > 1.4 ? "1bP irregular extrema"
                            : r.Razon > 1.2 ? "1aP irregular"
                            : "regular";
            sb.AppendLine($"{r.Piso,-14} {r.Direccion,-5} {vA,-28} {Fmt(r.LadoA.DeltaProm),-12} " +
                          $"{vB,-28} {Fmt(r.LadoB.DeltaProm),-12} {Fmt(r.DeltaMax),-12} " +
                          $"{Fmt(r.DeltaProm),-12} {r.Razon,6:F3}  {veredicto}");

            // Desglose por joint — útil para verificar manualmente en ETABS.
            sb.AppendLine("     Desglose δ por joint:");
            foreach (var j in r.LadoA.Joints.Concat(r.LadoB.Joints)
                .OrderBy(j => j.JointId))
            {
                string lado = r.LadoA.Joints.Any(x => x.JointId == j.JointId) ? r.LadoA.Etiqueta : r.LadoB.Etiqueta;
                sb.AppendLine($"       Label={LabelDeName(j.JointId),-6}  lado={lado,-4}  δ={Fmt(j.Desplazamiento)}");
            }
        }

        try
        {
            Clipboard.SetText(sb.ToString());
            _btnAudCopiar.Text = "¡Copiado!";
        }
        catch (Exception ex) { _btnAudCopiar.Text = "Error: " + ex.Message; }
    }
}
