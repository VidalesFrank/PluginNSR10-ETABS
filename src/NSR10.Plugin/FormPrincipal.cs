using System;
using System.Drawing;
using System.Windows.Forms;
using ETABSv1;

namespace NSR10.Plugin;

/// <summary>
/// Formulario principal del plugin — Fase 0: solo muestra el nombre del modelo abierto.
/// Debe ser NO modal (usar Show, no ShowDialog) y, al cerrarse, llamar a
/// <see cref="cPluginCallback.Finish"/> para liberar a ETABS.
/// </summary>
public sealed class FormPrincipal : Form
{
    private readonly cSapModel _modelo;
    private readonly cPluginCallback _callback;
    private int _codigoSalida;

    public FormPrincipal(cSapModel modelo, cPluginCallback callback)
    {
        _modelo = modelo ?? throw new ArgumentNullException(nameof(modelo));
        _callback = callback ?? throw new ArgumentNullException(nameof(callback));
        _codigoSalida = 0;

        ConstruirInterfaz();
    }

    private void ConstruirInterfaz()
    {
        Text = "NSR-10 ETABS — Fase 0";
        // CenterParent no funciona sin Owner; con CenterScreen siempre queda visible.
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        ClientSize = new Size(520, 180);
        Padding = new Padding(16);
        Font = new Font("Segoe UI", 9f);

        // Sin esto, el formulario puede quedar detrás de la ventana de ETABS.
        // TopMost temporal → en Shown se apaga para que no incomode encima de otros.
        TopMost = true;
        Shown += (_, _) =>
        {
            TopMost = false;
            Activate();
            BringToFront();
        };

        var lblTitulo = new Label
        {
            Text = "Plugin NSR-10 cargado correctamente.",
            AutoSize = true,
            Location = new Point(16, 16),
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
        };

        var lblEtiqueta = new Label
        {
            Text = "Modelo abierto:",
            AutoSize = true,
            Location = new Point(16, 50),
        };

        var txtRuta = new TextBox
        {
            ReadOnly = true,
            Location = new Point(16, 72),
            Size = new Size(488, 23),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = SystemColors.Window,
            Text = ObtenerNombreModelo(),
        };

        var btnCerrar = new Button
        {
            Text = "Cerrar",
            Location = new Point(416, 112),
            Size = new Size(88, 28),
            DialogResult = DialogResult.OK,
        };
        btnCerrar.Click += (_, _) => Close();
        AcceptButton = btnCerrar;
        CancelButton = btnCerrar;

        Controls.Add(lblTitulo);
        Controls.Add(lblEtiqueta);
        Controls.Add(txtRuta);
        Controls.Add(btnCerrar);

        FormClosed += FormPrincipal_FormClosed;
    }

    private string ObtenerNombreModelo()
    {
        try
        {
            // true = incluye ruta completa. Si el modelo aún no tiene nombre, ETABS devuelve
            // una cadena vacía o similar.
            var ruta = _modelo.GetModelFilename(true);
            return string.IsNullOrWhiteSpace(ruta) ? "(modelo sin guardar)" : ruta;
        }
        catch (Exception ex)
        {
            _codigoSalida = 1;
            return $"(no se pudo leer el nombre: {ex.Message})";
        }
    }

    private void FormPrincipal_FormClosed(object? sender, FormClosedEventArgs e)
    {
        // OBLIGATORIO: avisar a ETABS que terminamos. Si no se llama, ETABS se cuelga.
        try
        {
            _callback.Finish(_codigoSalida);
        }
        catch
        {
            // Last-resort: no podemos hacer más desde aquí.
        }
    }
}
