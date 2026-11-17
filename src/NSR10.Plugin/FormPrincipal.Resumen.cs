using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Modelos;
using NSR10.Plugin.UI;

namespace NSR10.Plugin;

/// <summary>Pestaña 0 "Resumen": dashboard de arranque. Reúne en una sola vista el estado
/// del modelo, el sitio normativo, los números clave del ajuste y las banderas rojas que
/// el ingeniero debería revisar antes de dar por buena la estructura.</summary>
public sealed partial class FormPrincipal
{
    private Panel _panelResumen = null!;
    private Tarjeta _tarjModelo = null!, _tarjSitio = null!, _tarjAnalisis = null!,
                    _tarjAjuste = null!, _tarjIrreg = null!, _tarjRecom = null!;

    private IndicadorNumerico _kpiR = null!, _kpiPhiP = null!, _kpiPhiA = null!,
                              _kpiFactorX = null!, _kpiFactorY = null!, _kpiMasa = null!;

    private FlowLayoutPanel _listaRecomendaciones = null!, _listaAnalisis = null!;
    private Label _lblResumenModelo = null!, _lblResumenSitio = null!;
    private Button _btnActualizarResumen = null!, _btnAbrirFhe = null!, _btnAbrirIrreg = null!;
    private GraficoEspectro _graficoResumen = null!;

    private void ConstruirPestañaResumen()
    {
        _tabResumen.BackColor = Tema.Fondo;

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Tema.Fondo };

        // Encabezado con logotipo textual + CTA de refrescar.
        var header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Tema.Fondo };
        var lblMarca = new Label
        {
            Text = "Análisis sísmico inicial · NSR-10",
            Font = Tema.Titulo, ForeColor = Tema.TextoFuerte,
            AutoSize = true, Location = new Point(18, 14),
        };
        var lblSub = new Label
        {
            Text = "Diagnóstico normativo del modelo + recomendaciones de modelación",
            Font = Tema.Pequeno, ForeColor = Tema.TextoSuave,
            AutoSize = true, Location = new Point(18, 40),
        };
        _btnActualizarResumen = new Button
        {
            Text = "Actualizar diagnóstico",
            FlatStyle = FlatStyle.Flat, BackColor = Tema.Primario, ForeColor = Color.White,
            Font = Tema.CuerpoNegrita, Height = 32, Width = 170,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Cursor = Cursors.Hand,
        };
        _btnActualizarResumen.FlatAppearance.BorderSize = 0;
        _btnActualizarResumen.Click += (_, _) => RefrescarPestaña_Resumen();
        header.Controls.Add(lblMarca);
        header.Controls.Add(lblSub);
        header.Controls.Add(_btnActualizarResumen);
        header.Resize += (_, _) =>
            _btnActualizarResumen.Location = new Point(header.Width - _btnActualizarResumen.Width - 18, 16);

        _panelResumen = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Fondo, Padding = new Padding(14, 6, 14, 14) };

        // Layout: dos columnas de tarjetas; cada tarjeta sabe redimensionarse en la columna.
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, BackColor = Tema.Fondo,
            Padding = new Padding(0),
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

        _tarjModelo    = NuevaTarjeta("Modelo ETABS",            "Estado del archivo abierto",         Tema.Primario);
        _tarjSitio     = NuevaTarjeta("Sitio normativo",         "Parámetros de A.2 (Aa, Av, Fa, Fv)", Tema.Primario);
        _tarjAnalisis  = NuevaTarjeta("Chequeo del análisis",    "Pre-vuelo antes del ajuste A.5.4.5", Tema.Alerta);
        _tarjIrreg     = NuevaTarjeta("Irregularidades (A.3.3)", "φp · φa · φr y R final",             Tema.Primario);
        _tarjAjuste    = NuevaTarjeta("Ajuste dinámico",         "Vs vs V_din en X e Y",               Tema.Primario);
        _tarjRecom     = NuevaTarjeta("Recomendaciones",         "Modelación y decisiones de diseño",  Tema.Alerta);

        // Cuerpos de cada tarjeta.
        _lblResumenModelo = NuevaEtiquetaDinamica();
        _tarjModelo.Controls.Add(_lblResumenModelo);

        var sitioStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent,
        };
        sitioStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        sitioStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _lblResumenSitio = NuevaEtiquetaDinamica();
        _lblResumenSitio.Dock = DockStyle.Top;
        _lblResumenSitio.Height = 86;
        sitioStack.Controls.Add(_lblResumenSitio, 0, 0);
        _graficoResumen = new GraficoEspectro { Dock = DockStyle.Fill };
        sitioStack.Controls.Add(_graficoResumen, 0, 1);
        _tarjSitio.Controls.Add(sitioStack);
        _tarjSitio.MinimumSize = new Size(0, 280);

        _listaAnalisis = NuevaListaVertical();
        _tarjAnalisis.Controls.Add(_listaAnalisis);

        var filaKpiIrreg = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight, AutoSize = true, Dock = DockStyle.Top,
            WrapContents = true,
        };
        _kpiR    = new IndicadorNumerico { Etiqueta = "R = φ·R₀", Valor = "—", Width = 160 };
        _kpiPhiP = new IndicadorNumerico { Etiqueta = "φp",       Valor = "—", Width = 110 };
        _kpiPhiA = new IndicadorNumerico { Etiqueta = "φa",       Valor = "—", Width = 110 };
        filaKpiIrreg.Controls.Add(_kpiR);
        filaKpiIrreg.Controls.Add(_kpiPhiP);
        filaKpiIrreg.Controls.Add(_kpiPhiA);
        _tarjIrreg.Controls.Add(filaKpiIrreg);
        _tarjIrreg.Controls.Add(BotonLink("Ver detalle de irregularidades →", () => _tabs.SelectedTab = _tabIrreg, out _btnAbrirIrreg));

        var filaKpiAjuste = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight, AutoSize = true, Dock = DockStyle.Top,
            WrapContents = true,
        };
        _kpiFactorX = new IndicadorNumerico { Etiqueta = "Factor en X", Valor = "—", Width = 140 };
        _kpiFactorY = new IndicadorNumerico { Etiqueta = "Factor en Y", Valor = "—", Width = 140 };
        _kpiMasa    = new IndicadorNumerico { Etiqueta = "W = M·g (kN)", Valor = "—", Width = 170 };
        filaKpiAjuste.Controls.Add(_kpiFactorX);
        filaKpiAjuste.Controls.Add(_kpiFactorY);
        filaKpiAjuste.Controls.Add(_kpiMasa);
        _tarjAjuste.Controls.Add(filaKpiAjuste);
        _tarjAjuste.Controls.Add(BotonLink("Ir a FHE y Ajuste →", () => _tabs.SelectedTab = _tabFhe, out _btnAbrirFhe));

        _listaRecomendaciones = NuevaListaVertical();
        _tarjRecom.Controls.Add(_listaRecomendaciones);

        // Las tarjetas se añaden al grid con Dock Fill — así se expanden al ancho de la columna.
        grid.Controls.Add(_tarjModelo,   0, 0);
        grid.Controls.Add(_tarjSitio,    1, 0);
        grid.Controls.Add(_tarjAnalisis, 0, 1);
        grid.Controls.Add(_tarjIrreg,    1, 1);
        grid.Controls.Add(_tarjAjuste,   0, 2);
        grid.Controls.Add(_tarjRecom,    1, 2);

        foreach (var c in new[] { _tarjModelo, _tarjSitio, _tarjAnalisis, _tarjIrreg, _tarjAjuste, _tarjRecom })
        {
            c.Dock = DockStyle.Top;
            c.MinimumSize = new Size(0, 170);
            c.Margin = new Padding(6);
        }

        _panelResumen.Controls.Add(grid);

        scroll.Controls.Add(_panelResumen);
        scroll.Controls.Add(header);
        _tabResumen.Controls.Add(scroll);
    }

    private static Tarjeta NuevaTarjeta(string titulo, string sub, Color acento) => new Tarjeta
    {
        Titulo = titulo, Subtitulo = sub, AcentoBarra = acento,
        AutoSize = false, Width = 420, Height = 180,
    };

    private static Label NuevaEtiquetaDinamica() => new Label
    {
        Dock = DockStyle.Fill, Font = Tema.Cuerpo, ForeColor = Tema.TextoFuerte,
        TextAlign = ContentAlignment.TopLeft,
    };

    private static FlowLayoutPanel NuevaListaVertical() => new FlowLayoutPanel
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
        AutoScroll = false, WrapContents = false, BackColor = Color.Transparent,
    };

    private static Panel BotonLink(string texto, Action onClick, out Button btn)
    {
        btn = new Button
        {
            Text = texto, FlatStyle = FlatStyle.Flat, BackColor = Color.Transparent,
            ForeColor = Tema.Primario, Font = Tema.CuerpoNegrita,
            Cursor = Cursors.Hand, AutoSize = true, Margin = new Padding(0, 8, 0, 0),
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.Click += (_, _) => onClick();
        var p = new Panel { Dock = DockStyle.Bottom, Height = 28, BackColor = Color.Transparent };
        p.Controls.Add(btn);
        return p;
    }

    private void RefrescarPestaña_Resumen()
    {
        try
        {
            RefrescarResumenModelo();
            RefrescarResumenSitio();
            RefrescarResumenAnalisis();
            RefrescarResumenIrreg();
            RefrescarResumenAjuste();
            RefrescarRecomendaciones();
            SetStatus("Diagnóstico actualizado.");
        }
        catch (Exception ex) { SetStatus("Error al refrescar el dashboard: " + ex.Message, esError: true); }
    }

    private void RefrescarResumenModelo()
    {
        string ruta = _estado.Sesion.GetRutaModelo();
        string version = TryGet(() => _estado.Sesion.GetVersionEtabs(), "?");
        bool bloqueado = TryGet(() => _estado.Sesion.EstaBloqueado(), false);

        _lblResumenModelo.Text =
            $"Archivo: {(string.IsNullOrWhiteSpace(ruta) ? "(no guardado)" : System.IO.Path.GetFileName(ruta))}\n" +
            $"ETABS: v{version}      Modelo {(bloqueado ? "BLOQUEADO (análisis vigente)" : "desbloqueado")}\n" +
            $"Pisos: {_estado.Pisos.Count}      hn = {_estado.HnMetros:F2} m\n" +
            $"Casos detectados: {_estado.CasosDetectados.Count}  (modal, espectrales, estáticos sísmicos, otros)";
    }

    private void RefrescarResumenSitio()
    {
        if (_estado.Municipio is null)
        {
            _lblResumenSitio.Text = "Selecciona el municipio en la pestaña 1 — Sitio.";
            _lblResumenSitio.ForeColor = Tema.Alerta;
            _graficoResumen.Configurar(null, null);
            return;
        }
        _lblResumenSitio.ForeColor = Tema.TextoFuerte;
        var m = _estado.Municipio;
        double fa = TryGet(() => TablasFaFv.Fa(m.Aa, _estado.Suelo), 0);
        double fv = TryGet(() => TablasFaFv.Fv(m.Av, _estado.Suelo), 0);
        _lblResumenSitio.Text =
            $"Municipio: {m.Nombre}  (DANE {m.CodigoDane})\n" +
            $"Aa = {m.Aa:F3}    Av = {m.Av:F3}    Zona: {m.Zona}\n" +
            $"Suelo: {_estado.Suelo}    Grupo: {_estado.Grupo} (I = {(int)_estado.Grupo switch { 0 => 1.00, 1 => 1.10, 2 => 1.25, 3 => 1.50, _ => 1.0 }:F2})\n" +
            (fa > 0 ? $"Fa = {fa:F3}    Fv = {fv:F3}" : "Fa/Fv: perfil F requiere A.2.10") +
            $"\nSistema: {_estado.SistemaSismico.Nombre}    R₀ = {_estado.R0:F2}";

        try
        {
            var sitio = _estado.ConstruirSitio();
            if (sitio is not null && _estado.Suelo != TipoSuelo.F)
                _graficoResumen.Configurar(Espectro.Calcular(sitio), _estado.Periodo);
            else
                _graficoResumen.Configurar(null, null);
        }
        catch { _graficoResumen.Configurar(null, null); }
    }

    private void RefrescarResumenAnalisis()
    {
        _listaAnalisis.Controls.Clear();
        bool hayAnalisis = TryGet(() => _estado.Analisis.HayResultados(), false);
        AgregarItem(_listaAnalisis,
            hayAnalisis ? Severidad.Ok : Severidad.Error,
            hayAnalisis ? "Análisis corrido" : "Análisis NO corrido",
            hayAnalisis
                ? "Hay al menos un caso con status Finished."
                : "Corre el análisis en ETABS. Sin resultados no se pueden detectar irregularidades.");

        int rs = _estado.CasosDetectados.Count(c => c.Tipo == TipoCaso.Espectral);
        AgregarItem(_listaAnalisis,
            rs >= 2 ? Severidad.Ok : (rs == 1 ? Severidad.Aviso : Severidad.Error),
            $"Casos espectrales (RS): {rs}",
            rs >= 2 ? "Se identificaron casos en X y Y."
                   : rs == 1 ? "Se identificó un único RS. Asegúrate de tener otro para la otra dirección."
                              : "Sin casos RS no se puede aplicar A.5.4.5.");

        bool modalPresente = _estado.CasosDetectados.Any(c => c.Tipo == TipoCaso.Modal);
        AgregarItem(_listaAnalisis,
            modalPresente ? Severidad.Ok : Severidad.Error,
            "Caso modal",
            modalPresente ? "Hay un caso modal para derivar T_modal."
                          : "No hay caso modal. Agrega uno (Ritz o eigen) con al menos 12 modos.");

        if (hayAnalisis && _estado.CasoModal is not null)
        {
            try
            {
                var modos = _estado.Analisis.GetParticipacionesModales(_estado.CasoModal);
                if (modos.Count > 0)
                {
                    double sumX = modos.Last().SumUX;
                    double sumY = modos.Last().SumUY;
                    bool ok = sumX >= 0.9 && sumY >= 0.9;
                    AgregarItem(_listaAnalisis,
                        ok ? Severidad.Ok : Severidad.Aviso,
                        $"ΣU acumulado: ΣUX = {sumX:P1}, ΣUY = {sumY:P1}",
                        ok ? "Cumple A.5.4.2 (≥ 90 % en cada dirección)."
                           : "A.5.4.2 pide ≥ 90 % en cada dirección. Aumenta modos o activa Ritz vectors.");
                }
            }
            catch { /* el aviso lo da la pestaña Modal */ }
        }
    }

    private void RefrescarResumenIrreg()
    {
        var r = _estado.Irregularidades;
        if (r is null)
        {
            _kpiR.Valor = "—"; _kpiPhiP.Valor = "—"; _kpiPhiA.Valor = "—";
            _kpiR.Subtitulo = "Visita la pestaña Irregularidades";
            return;
        }
        _kpiR.Valor = r.R.ToString("F2");
        _kpiR.Subtitulo = r.EsIrregular ? "IRREGULAR · p = 0.90" : "regular · p = 0.80";
        _kpiR.ColorValor = r.EsIrregular ? Tema.Alerta : Tema.Exito;

        _kpiPhiP.Valor = r.PhiP.ToString("F2");
        _kpiPhiP.ColorValor = r.PhiP < 1.0 ? Tema.Alerta : Tema.Exito;
        _kpiPhiA.Valor = r.PhiA.ToString("F2");
        _kpiPhiA.ColorValor = r.PhiA < 1.0 ? Tema.Alerta : Tema.Exito;
    }

    private void RefrescarResumenAjuste()
    {
        if (_estado.Fhe is null || _estado.Irregularidades is null
            || string.IsNullOrEmpty(_estado.CasoRsX) || string.IsNullOrEmpty(_estado.CasoRsY))
        {
            _kpiFactorX.Valor = "—"; _kpiFactorY.Valor = "—";
            _kpiFactorX.Subtitulo = ""; _kpiFactorY.Subtitulo = "";
            _kpiMasa.Valor = _estado.MasaKg > 0 ? (_estado.MasaKg * 9.81 / 1000.0).ToString("N1") : "—";
            _kpiMasa.Subtitulo = "Calcula FHE en pestaña 4";
            return;
        }
        try
        {
            var vdinX = _estado.Analisis.GetReaccionBase(_estado.CasoRsX).FxKn;
            var vdinY = _estado.Analisis.GetReaccionBase(_estado.CasoRsY).FyKn;
            var calc = AjusteDinamico.Calcular(
                _estado.Fhe.X.VsKn, vdinX, _estado.Fhe.Y.VsKn, vdinY, _estado.Irregularidades.EsIrregular);

            _kpiFactorX.Valor = calc.X.Factor.ToString("F3");
            _kpiFactorX.ColorValor = calc.X.RequiereIncremento ? Tema.Alerta : Tema.Exito;
            _kpiFactorX.Subtitulo = calc.X.RequiereIncremento ? "requiere incremento" : "cumple";

            _kpiFactorY.Valor = calc.Y.Factor.ToString("F3");
            _kpiFactorY.ColorValor = calc.Y.RequiereIncremento ? Tema.Alerta : Tema.Exito;
            _kpiFactorY.Subtitulo = calc.Y.RequiereIncremento ? "requiere incremento" : "cumple";

            double w = _estado.MasaKg * 9.81 / 1000.0;
            _kpiMasa.Valor = w.ToString("N1");
            _kpiMasa.Subtitulo = $"M = {_estado.MasaKg:N0} kg";
        }
        catch (Exception ex)
        {
            _kpiFactorX.Valor = "—"; _kpiFactorY.Valor = "—";
            _kpiFactorX.Subtitulo = "sin V_din"; _kpiFactorY.Subtitulo = ex.Message;
        }
    }

    private void RefrescarRecomendaciones()
    {
        _listaRecomendaciones.Controls.Clear();
        var recoms = Recomendador.Evaluar(_estado);
        if (recoms.Count == 0)
        {
            AgregarItem(_listaRecomendaciones, Severidad.Ok,
                "Sin hallazgos críticos", "El modelo cumple los prechequeos básicos de modelación NSR-10.");
            return;
        }
        // Mostrar top 6 en el dashboard; el detalle completo vive en su propia pestaña.
        foreach (var r in recoms.Take(6))
            AgregarItem(_listaRecomendaciones, r.Severidad, r.Titulo, r.Mensaje);
        if (recoms.Count > 6)
            AgregarItem(_listaRecomendaciones, Severidad.Info,
                $"… y {recoms.Count - 6} recomendaciones más",
                "Abre la pestaña 'Recomendaciones' para verlas todas.");
    }

    private static void AgregarItem(FlowLayoutPanel host, Severidad sev, string titulo, string desc)
    {
        host.Controls.Add(new ItemSemaforo { Severidad = sev, TituloItem = titulo, DescripcionItem = desc });
    }

    private static T TryGet<T>(Func<T> f, T fallback) { try { return f(); } catch { return fallback; } }
}
