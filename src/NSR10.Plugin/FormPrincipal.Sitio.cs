using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Plugin;

public sealed partial class FormPrincipal
{
    private ComboBox _cbMunicipio = null!;
    private Label _lblAaAv = null!, _lblFaFv = null!;
    private readonly Dictionary<string, Municipio> _indiceMunicipios =
        new(StringComparer.OrdinalIgnoreCase);
    private ComboBox _cbSuelo = null!;
    private ComboBox _cbGrupo = null!;
    private ComboBox _cbSistema = null!;
    private NumericUpDown _nudR0 = null!;
    private ComboBox _cbPisoBase = null!;
    private NumericUpDown _nudHn = null!;

    private void ConstruirPestañaSitio()
    {
        var tbl = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 10,
            AutoSize = true,
        };
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 10; i++) tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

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
        _lblAaAv = new Label
        {
            Dock = DockStyle.Left, Width = 520, AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
        };
        tbl.Controls.Add(_lblAaAv, 1, fila++);

        tbl.Controls.Add(Etiqueta("Perfil de suelo", "A.2.4"), 0, fila);
        _cbSuelo = new ComboBox { Dock = DockStyle.Left, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        _cbSuelo.Items.AddRange(new object[] { TipoSuelo.A, TipoSuelo.B, TipoSuelo.C, TipoSuelo.D, TipoSuelo.E });
        _cbSuelo.SelectedItem = TipoSuelo.D;
        _cbSuelo.SelectedIndexChanged += (_, _) => { _estado.Suelo = (TipoSuelo)_cbSuelo.SelectedItem!; CalcularFaFv(); };
        tbl.Controls.Add(_cbSuelo, 1, fila++);

        tbl.Controls.Add(Etiqueta("Fa / Fv", "A.2.4-3/4"), 0, fila);
        _lblFaFv = new Label { Dock = DockStyle.Left, Width = 420, AutoSize = false,
                               TextAlign = ContentAlignment.MiddleLeft };
        tbl.Controls.Add(_lblFaFv, 1, fila++);

        tbl.Controls.Add(Etiqueta("Grupo de uso → I", "A.2.5"), 0, fila);
        _cbGrupo = new ComboBox { Dock = DockStyle.Left, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        _cbGrupo.Items.AddRange(new object[] { "I (1.00)", "II (1.10)", "III (1.25)", "IV (1.50)" });
        _cbGrupo.SelectedIndex = 0;
        _cbGrupo.SelectedIndexChanged += (_, _) => _estado.Grupo = (GrupoUso)_cbGrupo.SelectedIndex;
        tbl.Controls.Add(_cbGrupo, 1, fila++);

        tbl.Controls.Add(Etiqueta("Sistema estructural → Ct, α", "A.4.2-1"), 0, fila);
        _cbSistema = new ComboBox { Dock = DockStyle.Left, Width = 420, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var s in SistemasEstructurales.Catalogo)
            _cbSistema.Items.Add($"{s.Nombre}  (Ct={s.Ct}, α={s.Alpha})");
        _cbSistema.SelectedIndex = 3; // Otros sistemas por defecto (Caso A del PROMPT)
        _cbSistema.SelectedIndexChanged += (_, _) =>
            _estado.SistemaSismico = SistemasEstructurales.Catalogo[_cbSistema.SelectedIndex];
        tbl.Controls.Add(_cbSistema, 1, fila++);

        tbl.Controls.Add(Etiqueta("R0 (coef. disipación básico)", "A.3.3.3"), 0, fila);
        _nudR0 = new NumericUpDown { Dock = DockStyle.Left, Width = 100, Minimum = 1m, Maximum = 20m,
                                     DecimalPlaces = 2, Increment = 0.5m, Value = 7.0m };
        _nudR0.ValueChanged += (_, _) => _estado.R0 = (double)_nudR0.Value;
        tbl.Controls.Add(_nudR0, 1, fila++);

        tbl.Controls.Add(Etiqueta("Nivel base", "A.4.2"), 0, fila);
        _cbPisoBase = new ComboBox { Dock = DockStyle.Left, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        _cbPisoBase.SelectedIndexChanged += (_, _) => PisoBaseCambio();
        tbl.Controls.Add(_cbPisoBase, 1, fila++);

        tbl.Controls.Add(Etiqueta("hn (altura desde base, m)", "A.4.2"), 0, fila);
        _nudHn = new NumericUpDown { Dock = DockStyle.Left, Width = 120, Minimum = 0.1m, Maximum = 1000m,
                                     DecimalPlaces = 3, Increment = 0.5m };
        _nudHn.ValueChanged += (_, _) => _estado.HnMetros = (double)_nudHn.Value;
        tbl.Controls.Add(_nudHn, 1, fila++);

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
        // Por defecto preseleccionamos el primero (Base si existe, es el más bajo).
        if (_cbPisoBase.Items.Count > 0) _cbPisoBase.SelectedIndex = 0;
        _cbPisoBase.EndUpdate();

        _nudHn.Value = (decimal)Math.Max(0.1, _estado.HnMetros);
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
        _lblAaAv.Text = $"DANE {m.CodigoDane} · {m.Nombre} · Aa = {m.Aa:F3} · Av = {m.Av:F3} · Zona: {m.Zona}";
        CalcularFaFv();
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

    private void PisoBaseCambio()
    {
        if (_cbPisoBase.SelectedItem is not string nombre) return;
        _estado.PisoBase = nombre;
        var baseElev = _estado.Pisos.First(p => p.Nombre == nombre).Elevacion;
        var topElev = _estado.Pisos.Last().Elevacion;
        _estado.HnMetros = Math.Max(0.1, topElev - baseElev);
        _nudHn.Value = (decimal)_estado.HnMetros;
    }
}
