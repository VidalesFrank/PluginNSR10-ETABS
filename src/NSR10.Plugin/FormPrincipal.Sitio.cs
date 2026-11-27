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

public sealed partial class FormPrincipal
{
    private ComboBox _cbMunicipio = null!;
    private Label _lblAaAv = null!, _lblFaFv = null!;
    private Label _lblBadgeZona = null!;
    private readonly Dictionary<string, Municipio> _indiceMunicipios =
        new(StringComparer.OrdinalIgnoreCase);
    private ComboBox _cbSuelo = null!;
    private ComboBox _cbGrupo = null!;
    private ComboBox _cbSistema = null!;
    private ComboBox _cbCategoria = null!;
    private Label _lblR0Calculado = null!;
    private CheckBox _chkR0Override = null!;
    private NumericUpDown _nudR0 = null!;
    private Label _lblBadgeAltura = null!;
    private ComboBox _cbPisoBase = null!;
    private NumericUpDown _nudHn = null!;
    private Button _btnResetConfig = null!;

    private void ConstruirPestañaSitio()
    {
        var tbl = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 12,
            AutoSize = true,
        };
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 12; i++) tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        int fila = 0;
        tbl.Controls.Add(Etiqueta("Municipio (DANE + nombre)", "A.2.3"), 0, fila);
        _cbMunicipio = new ComboBox
        {
            Dock = DockStyle.Left,
            Width = 520,
            DropDownStyle = ComboBoxStyle.DropDown,
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            AutoCompleteSource = AutoCompleteSource.ListItems,
        };
        _cbMunicipio.SelectedIndexChanged += (_, _) => MunicipioCambio();
        _cbMunicipio.Leave += (_, _) => MunicipioCambio();
        tbl.Controls.Add(_cbMunicipio, 1, fila++);

        tbl.Controls.Add(Etiqueta("Resumen del sitio", "A.2.3-2"), 0, fila);
        var panelResumen = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
        };
        _lblAaAv = new Label
        {
            AutoSize = true, Margin = new Padding(0, 6, 12, 0),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
        };
        _lblBadgeZona = new Label
        {
            AutoSize = false, Width = 160, Height = 24,
            Margin = new Padding(0, 4, 0, 0),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            BackColor = Color.LightGray, ForeColor = Color.White,
            Text = "",
        };
        panelResumen.Controls.Add(_lblAaAv);
        panelResumen.Controls.Add(_lblBadgeZona);
        tbl.Controls.Add(panelResumen, 1, fila++);

        tbl.Controls.Add(Etiqueta("Perfil de suelo", "A.2.4"), 0, fila);
        _cbSuelo = new ComboBox { Dock = DockStyle.Left, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        _cbSuelo.Items.AddRange(new object[] { TipoSuelo.A, TipoSuelo.B, TipoSuelo.C, TipoSuelo.D, TipoSuelo.E });
        _cbSuelo.SelectedItem = TipoSuelo.D;
        _cbSuelo.SelectedIndexChanged += (_, _) =>
        {
            _estado.Suelo = (TipoSuelo)_cbSuelo.SelectedItem!;
            CalcularFaFv();
            MarcarConfigSucia();
        };
        tbl.Controls.Add(_cbSuelo, 1, fila++);

        tbl.Controls.Add(Etiqueta("Fa / Fv", "A.2.4-3/4"), 0, fila);
        _lblFaFv = new Label { Dock = DockStyle.Left, Width = 420, AutoSize = false,
                               TextAlign = ContentAlignment.MiddleLeft };
        tbl.Controls.Add(_lblFaFv, 1, fila++);

        tbl.Controls.Add(Etiqueta("Grupo de uso → I", "A.2.5"), 0, fila);
        _cbGrupo = new ComboBox { Dock = DockStyle.Left, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        _cbGrupo.Items.AddRange(new object[] { "I (1.00)", "II (1.10)", "III (1.25)", "IV (1.50)" });
        _cbGrupo.SelectedIndex = 0;
        _cbGrupo.SelectedIndexChanged += (_, _) => { _estado.Grupo = (GrupoUso)_cbGrupo.SelectedIndex; MarcarConfigSucia(); };
        tbl.Controls.Add(_cbGrupo, 1, fila++);

        // Sistema estructural (NSR-10 A.3-1 / A.3-3): catálogo pórticos / muros / combinado.
        tbl.Controls.Add(Etiqueta("Sistema estructural", "A.3-1 / A.3-3"), 0, fila);
        _cbSistema = new ComboBox { Dock = DockStyle.Left, Width = 420, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var s in SistemasResistentes.Catalogo)
            _cbSistema.Items.Add(s.Nombre);
        _cbSistema.SelectedIndex = 0; // Pórticos concreto por defecto
        _cbSistema.SelectedIndexChanged += (_, _) => SistemaOCategoriaCambio();
        tbl.Controls.Add(_cbSistema, 1, fila++);

        // Categoría de disipación — determina R₀ junto con la zona del municipio.
        tbl.Controls.Add(Etiqueta("Categoría de disipación", "A.3.1"), 0, fila);
        var panelCat = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
        };
        _cbCategoria = new ComboBox { Width = 120, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 4, 16, 0) };
        _cbCategoria.Items.AddRange(new object[] { "DMI", "DMO", "DES" });
        _cbCategoria.SelectedIndex = 1; // DMO por defecto
        _cbCategoria.SelectedIndexChanged += (_, _) => SistemaOCategoriaCambio();
        panelCat.Controls.Add(_cbCategoria);
        _lblBadgeAltura = new Label
        {
            AutoSize = false, Width = 320, Height = 24,
            Margin = new Padding(0, 4, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Tema.Pequeno,
            ForeColor = Color.DimGray, Text = "",
        };
        panelCat.Controls.Add(_lblBadgeAltura);
        tbl.Controls.Add(panelCat, 1, fila++);

        // R₀ — mostrado como label (calculado) con checkbox para habilitar override manual.
        tbl.Controls.Add(Etiqueta("R₀ (coef. disipación)", "A.3.3.3"), 0, fila);
        var panelR0 = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        _lblR0Calculado = new Label
        {
            AutoSize = false, Width = 90, Height = 26,
            Margin = new Padding(0, 4, 8, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
        };
        panelR0.Controls.Add(_lblR0Calculado);
        _chkR0Override = new CheckBox { Text = "Sobreescribir", AutoSize = true, Margin = new Padding(0, 8, 8, 0) };
        _chkR0Override.CheckedChanged += (_, _) =>
        {
            _estado.R0OverrideManual = _chkR0Override.Checked;
            _nudR0.Enabled = _chkR0Override.Checked;
            if (!_chkR0Override.Checked) ActualizarR0Automatico();
            else _estado.R0 = (double)_nudR0.Value;
            MarcarConfigSucia();
        };
        panelR0.Controls.Add(_chkR0Override);
        _nudR0 = new NumericUpDown
        {
            Width = 100, Minimum = 1m, Maximum = 20m, DecimalPlaces = 2, Increment = 0.5m,
            Value = 5.0m, Enabled = false, Margin = new Padding(0, 4, 0, 0),
        };
        _nudR0.ValueChanged += (_, _) =>
        {
            if (_chkR0Override.Checked)
            {
                _estado.R0 = (double)_nudR0.Value;
                _lblR0Calculado.Text = $"R₀ = {_estado.R0:F2}";
                MarcarConfigSucia();
            }
        };
        panelR0.Controls.Add(_nudR0);
        tbl.Controls.Add(panelR0, 1, fila++);

        tbl.Controls.Add(Etiqueta("Nivel base", "A.4.2"), 0, fila);
        _cbPisoBase = new ComboBox { Dock = DockStyle.Left, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        _cbPisoBase.SelectedIndexChanged += (_, _) => { PisoBaseCambio(); MarcarConfigSucia(); };
        tbl.Controls.Add(_cbPisoBase, 1, fila++);

        tbl.Controls.Add(Etiqueta("hn (altura desde base, m)", "A.4.2"), 0, fila);
        _nudHn = new NumericUpDown { Dock = DockStyle.Left, Width = 120, Minimum = 0.1m, Maximum = 1000m,
                                     DecimalPlaces = 3, Increment = 0.5m };
        _nudHn.ValueChanged += (_, _) =>
        {
            _estado.HnMetros = (double)_nudHn.Value;
            ActualizarBadgeAltura();
            MarcarConfigSucia();
        };
        tbl.Controls.Add(_nudHn, 1, fila++);

        // Botón para resetear configuración del proyecto.
        tbl.Controls.Add(new Label { Text = "" }, 0, fila);
        _btnResetConfig = new Button
        {
            Text = "Resetear configuración de este proyecto",
            AutoSize = true, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 4, 0, 0),
            Cursor = Cursors.Hand,
        };
        _btnResetConfig.Click += (_, _) => ResetearConfigProyecto();
        tbl.Controls.Add(_btnResetConfig, 1, fila++);

        _tabSitio.Controls.Add(tbl);
    }

    private static Control Etiqueta(string texto, string numeral)
    {
        var p = new Panel { Dock = DockStyle.Fill };
        var l = new Label { Text = texto, AutoSize = false, Dock = DockStyle.Top, Height = 18 };
        var sub = new Label { Text = "NSR-10 " + numeral, AutoSize = false, Dock = DockStyle.Top,
                               Height = 14, ForeColor = Color.Gray, Font = new Font("Segoe UI", 8f) };
        p.Controls.Add(sub);
        p.Controls.Add(l);
        return p;
    }

    private void PoblarPestaña_Sitio()
    {
        _cbMunicipio.BeginUpdate();
        _cbMunicipio.Items.Clear();
        _indiceMunicipios.Clear();
        // El nombre va primero para que el autocomplete por "escritura" funcione:
        // el usuario teclea las primeras letras del municipio y aparece la sugerencia.
        foreach (var m in Municipios.Catalogo
            .OrderBy(x => x.Nombre, StringComparer.CurrentCultureIgnoreCase))
        {
            var texto = FormatoMunicipio(m);
            _cbMunicipio.Items.Add(texto);
            _indiceMunicipios[texto] = m;
        }
        _cbMunicipio.EndUpdate();

        _cbPisoBase.BeginUpdate();
        _cbPisoBase.Items.Clear();
        foreach (var p in _estado.Pisos) _cbPisoBase.Items.Add(p.Nombre);
        if (_cbPisoBase.Items.Count > 0) _cbPisoBase.SelectedIndex = 0;
        _cbPisoBase.EndUpdate();

        _nudHn.Value = (decimal)Math.Max(0.1, _estado.HnMetros);

        // Si venimos de un autocargado del JSON, reflejamos lo cargado en la UI.
        VolcarEstadoAUiSitio();
    }

    /// <summary>Refleja los valores del estado en los controles de la pestaña Sitio. Se llama
    /// al poblar la pestaña y después de autocargar un JSON de proyecto.</summary>
    private void VolcarEstadoAUiSitio()
    {
        _suprimirAutosave = true;
        try
        {
            // Municipio
            if (_estado.Municipio is Municipio muni)
            {
                var texto = FormatoMunicipio(muni);
                if (_cbMunicipio.Items.Contains(texto)) _cbMunicipio.SelectedItem = texto;
                _lblAaAv.Text = $"DANE {muni.CodigoDane} · Aa={muni.Aa:F3} · Av={muni.Av:F3}";
                ActualizarBadgeZona();
            }
            // Suelo
            if (_cbSuelo.Items.Contains(_estado.Suelo)) _cbSuelo.SelectedItem = _estado.Suelo;
            CalcularFaFv();
            // Grupo
            _cbGrupo.SelectedIndex = (int)_estado.Grupo;
            // Sistema + categoría
            if (_estado.SistemaResistente is SistemaResistente sr)
            {
                int idx = SistemasResistentes.Catalogo.ToList().FindIndex(s => s.Clave == sr.Clave);
                if (idx >= 0) _cbSistema.SelectedIndex = idx;
            }
            _cbCategoria.SelectedItem = _estado.Categoria.ToString();
            // R0
            _chkR0Override.Checked = _estado.R0OverrideManual;
            _nudR0.Enabled = _estado.R0OverrideManual;
            _nudR0.Value = (decimal)Math.Max(1.0, _estado.R0);
            if (_estado.R0OverrideManual)
                _lblR0Calculado.Text = $"R₀ = {_estado.R0:F2}";
            else
                ActualizarR0Automatico();
            // Piso base
            if (!string.IsNullOrEmpty(_estado.PisoBase) &&
                _cbPisoBase.Items.Cast<string>().Any(s => s == _estado.PisoBase))
                _cbPisoBase.SelectedItem = _estado.PisoBase;
            // Hn
            if (_estado.HnMetros > 0) _nudHn.Value = (decimal)_estado.HnMetros;
            ActualizarBadgeAltura();
        }
        finally { _suprimirAutosave = false; }
    }

    private static string FormatoMunicipio(Municipio m) =>
        $"{m.Nombre} — DANE {m.CodigoDane} — Aa={m.Aa:F3}, Av={m.Av:F3} ({m.Zona})";

    private void MunicipioCambio()
    {
        Municipio? m = null;
        if (_cbMunicipio.SelectedItem is string s && _indiceMunicipios.TryGetValue(s, out var byItem))
            m = byItem;
        else if (!string.IsNullOrWhiteSpace(_cbMunicipio.Text) &&
                 _indiceMunicipios.TryGetValue(_cbMunicipio.Text, out var byText))
            m = byText;

        if (m is null) return;
        _estado.Municipio = m;
        _lblAaAv.Text = $"DANE {m.CodigoDane} · Aa={m.Aa:F3} · Av={m.Av:F3}";
        ActualizarBadgeZona();
        CalcularFaFv();
        if (!_estado.R0OverrideManual) ActualizarR0Automatico();
        ActualizarBadgeAltura();
        MarcarConfigSucia();
    }

    /// <summary>Pinta el badge de zona sísmica con el color NSR-10 habitual: verde / amarillo /
    /// rojo según baja / intermedia / alta. Se actualiza al elegir municipio.</summary>
    private void ActualizarBadgeZona()
    {
        if (_estado.Municipio is not Municipio m)
        {
            _lblBadgeZona.Visible = false;
            return;
        }
        _lblBadgeZona.Visible = true;
        _lblBadgeZona.Text = $"ZONA {m.Zona}";
        (_lblBadgeZona.BackColor, _lblBadgeZona.ForeColor) = m.Zona switch
        {
            ZonaAmenaza.BAJA       => (Color.FromArgb(34, 139, 58), Color.White),
            ZonaAmenaza.INTERMEDIA => (Color.FromArgb(217, 119, 6), Color.White),
            ZonaAmenaza.ALTA       => (Color.FromArgb(185, 28, 28), Color.White),
            _ => (Color.LightGray, Color.White),
        };
    }

    private void CalcularFaFv()
    {
        if (_estado.Municipio is null || _estado.Suelo == TipoSuelo.F)
        {
            _lblFaFv.Text = _estado.Suelo == TipoSuelo.F
                ? "Perfil F: requiere estudio A.2.10 (no soportado automáticamente)."
                : "—";
            _lblFaFv.ForeColor = _estado.Suelo == TipoSuelo.F ? Color.Firebrick : SystemColors.ControlText;
            return;
        }
        try
        {
            var fa = TablasFaFv.Fa(_estado.Municipio.Aa, _estado.Suelo);
            var fv = TablasFaFv.Fv(_estado.Municipio.Av, _estado.Suelo);
            _lblFaFv.Text = $"Fa = {fa:F3}   Fv = {fv:F3}";
            _lblFaFv.ForeColor = SystemColors.ControlText;
        }
        catch (Exception ex)
        {
            _lblFaFv.Text = ex.Message;
            _lblFaFv.ForeColor = Color.Firebrick;
        }
    }

    /// <summary>Cuando cambia el combo de sistema o de categoría, actualiza el estado y
    /// recalcula R₀ automático (si el override no está activo), más el badge de altura.</summary>
    private void SistemaOCategoriaCambio()
    {
        if (_cbSistema.SelectedIndex < 0 || _cbCategoria.SelectedIndex < 0) return;

        _estado.SistemaResistente = SistemasResistentes.Catalogo[_cbSistema.SelectedIndex];
        _estado.Categoria = _cbCategoria.SelectedItem?.ToString() switch
        {
            "DMI" => CategoriaDisipacion.DMI,
            "DMO" => CategoriaDisipacion.DMO,
            "DES" => CategoriaDisipacion.DES,
            _     => _estado.Categoria,
        };

        // Propagamos Ct/α al sistema clásico para que el resto del motor (Espectro, Fhe)
        // trabaje con los parámetros del sistema elegido.
        _estado.SistemaSismico = _estado.SistemaResistente.ConSistemaClasico(_estado.Categoria);

        if (!_estado.R0OverrideManual) ActualizarR0Automatico();
        ActualizarBadgeAltura();
        MarcarConfigSucia();
    }

    /// <summary>Calcula R₀ desde el sistema × categoría (ignora la zona para el valor nominal;
    /// la validación de permitido se hace aparte, se refleja en el badge de altura). Si la
    /// categoría no aplica al sistema (p. ej. DMI en combinado), muestra "—" y marca el
    /// override como obligatorio.</summary>
    private void ActualizarR0Automatico()
    {
        if (_estado.SistemaResistente is not SistemaResistente sr)
        {
            _lblR0Calculado.Text = "R₀ = —";
            _lblR0Calculado.ForeColor = Color.DimGray;
            return;
        }
        var r0opt = sr.ObtenerR0(_estado.Categoria);
        if (r0opt is double r0)
        {
            _estado.R0 = r0;
            _lblR0Calculado.Text = $"R₀ = {r0:F2}";
            _lblR0Calculado.ForeColor = Color.FromArgb(29, 78, 216);
            _nudR0.Value = (decimal)r0;
        }
        else
        {
            _lblR0Calculado.Text = "R₀ = N/A";
            _lblR0Calculado.ForeColor = Color.Firebrick;
        }
    }

    /// <summary>Badge que reporta: si la combinación sistema × categoría × zona está
    /// permitida por NSR-10, si hay límite de altura aplicable, y si Hn lo cumple.</summary>
    private void ActualizarBadgeAltura()
    {
        if (_estado.SistemaResistente is not SistemaResistente sr || _estado.Municipio is not Municipio m)
        {
            _lblBadgeAltura.Text = "";
            return;
        }
        var zona = m.Zona;
        var cat = _estado.Categoria;
        bool permitida = sr.EsCombinacionPermitida(cat, zona);
        if (!permitida)
        {
            _lblBadgeAltura.Text = $"⚠ {cat} NO permitida en zona {zona} (NSR-10 A.3.1)";
            _lblBadgeAltura.ForeColor = Color.Firebrick;
            return;
        }
        var hmaxOpt = sr.ObtenerHmax(cat, zona);
        if (hmaxOpt is double hmax)
        {
            bool okHn = _estado.HnMetros <= hmax;
            _lblBadgeAltura.Text = okHn
                ? $"✓ Permitida · Hmáx = {hmax:F0} m (hn = {_estado.HnMetros:F2} m)"
                : $"⚠ hn = {_estado.HnMetros:F2} m SUPERA Hmáx = {hmax:F0} m";
            _lblBadgeAltura.ForeColor = okHn ? Color.FromArgb(22, 163, 74) : Color.Firebrick;
        }
        else
        {
            _lblBadgeAltura.Text = $"✓ Permitida · Hmáx sin límite declarado";
            _lblBadgeAltura.ForeColor = Color.FromArgb(22, 163, 74);
        }
    }

    private void PisoBaseCambio()
    {
        if (_cbPisoBase.SelectedItem is not string nombre) return;
        _estado.PisoBase = nombre;
        var baseElev = _estado.Pisos.First(p => p.Nombre == nombre).Elevacion;
        var topElev = _estado.Pisos.Last().Elevacion;
        _estado.HnMetros = Math.Max(0.1, topElev - baseElev);
        _nudHn.Value = (decimal)_estado.HnMetros;
        ActualizarBadgeAltura();
    }

    private void ResetearConfigProyecto()
    {
        var resp = MessageBox.Show(this,
            "Esto borra el archivo .nsr10.json junto al modelo (no toca el .EDB). " +
            "Al cerrar y reabrir el plugin volverás a ingresar municipio, sistema, casos, etc.\n\n" +
            "¿Continuar?",
            "Resetear configuración",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (resp != DialogResult.Yes) return;

        bool borrado = ProyectoConfigRepository.Borrar(_estado.Sesion.GetRutaModelo());
        SetStatus(borrado ? "Configuración del proyecto borrada." : "No había configuración guardada (o no se pudo borrar).",
            esError: !borrado);
    }
}
