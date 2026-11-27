using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.Plugin.UI;
using NSR10.Reporte;

namespace NSR10.Plugin;

/// <summary>Pestaña final: genera la memoria de cálculo en Excel (Fase 6B). El reporte vive
/// en el proyecto <c>NSR10.Reporte</c>, que es puro y no toca ETABS — este archivo solo mapea
/// el estado vivo del plugin al DTO del generador y abre el SaveFileDialog.
///
/// Antes de generar, se fuerza un refresh de las pestañas relevantes (Irregularidades,
/// Derivas, P-Δ, Auditoría torsional) para que los caches contengan la información más
/// reciente; así el Excel es un snapshot fiel de lo que ve el usuario en pantalla.</summary>
public sealed partial class FormPrincipal
{
    private Label _lblRepTitulo = null!;
    private Label _lblRepEstado = null!;
    private TextBox _txtRepMemo = null!;
    private Button _btnGenerarMemoriaExcel = null!;
    private Label _lblRepRecorrido = null!;

    private void ConstruirPestañaReporte()
    {
        _tabReporte.BackColor = Tema.Fondo;

        _lblRepTitulo = new Label
        {
            Text = "Memoria de cálculo",
            Font = Tema.Titulo, ForeColor = Tema.TextoFuerte,
            AutoSize = true, Location = new Point(18, 18),
        };
        _tabReporte.Controls.Add(_lblRepTitulo);

        var descripcion = new Label
        {
            Text = "Genera un libro Excel con 13 hojas: carátula, sitio, sistema R, espectro, " +
                   "modal, FHE, ajuste dinámico, derivas (3 modos), P-Δ, resumen de irregularidades, " +
                   "detalle 1aP/1bP (torsión + pares de 4 esquinas), detalle 1aA/1bA (piso flexible) " +
                   "y detalle 2A + ausencia de redundancia. Incluye gráficos de espectro, perfil de " +
                   "derivas por dirección y perfil de Q(P-Δ).",
            Location = new Point(18, 58), Width = 980, Height = 68,
            Font = Tema.Cuerpo, ForeColor = Tema.TextoSuave,
        };
        _tabReporte.Controls.Add(descripcion);

        var lblMemo = new Label
        {
            Text = "Notas del proyecto (opcional, se incluye en la carátula):",
            Location = new Point(18, 140), AutoSize = true,
            Font = Tema.Cuerpo, ForeColor = Tema.TextoFuerte,
        };
        _tabReporte.Controls.Add(lblMemo);

        _txtRepMemo = new TextBox
        {
            Location = new Point(18, 162), Width = 720, Height = 120,
            Multiline = true, ScrollBars = ScrollBars.Vertical,
            Font = Tema.Cuerpo,
            PlaceholderText = "Ej.: 'Se adopta sistema combinado DMO por restricción arquitectónica. " +
                              "Irregularidad 2P confirmada manualmente: 65 % de retrocesos en planta.'",
        };
        _tabReporte.Controls.Add(_txtRepMemo);

        _btnGenerarMemoriaExcel = new Button
        {
            Text = "Generar memoria Excel…",
            Location = new Point(18, 300), Width = 260, Height = 44,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            BackColor = Tema.Primario, ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
        };
        _btnGenerarMemoriaExcel.FlatAppearance.BorderSize = 0;
        _btnGenerarMemoriaExcel.Click += (_, _) => OnGenerarMemoriaExcel();
        _tabReporte.Controls.Add(_btnGenerarMemoriaExcel);

        _lblRepEstado = new Label
        {
            Location = new Point(18, 354), Width = 980, Height = 22,
            Font = Tema.Cuerpo, ForeColor = Tema.TextoSuave,
            Text = "",
        };
        _tabReporte.Controls.Add(_lblRepEstado);

        _lblRepRecorrido = new Label
        {
            Location = new Point(18, 384), Width = 980, Height = 44,
            Font = Tema.Pequeno, ForeColor = Tema.TextoSuave,
            Text = "El Excel se abre automáticamente tras guardar. La memoria en Word se agrega en una " +
                   "fase posterior cuando tengas listo el membrete / plantilla del documento.",
        };
        _tabReporte.Controls.Add(_lblRepRecorrido);
    }

    private void OnGenerarMemoriaExcel()
    {
        try
        {
            _btnGenerarMemoriaExcel.Enabled = false;
            _lblRepEstado.ForeColor = Tema.TextoSuave;
            _lblRepEstado.Text = "Refrescando datos…";
            Application.DoEvents();

            // Fuerza refresh de las pestañas para que los caches estén al día. Si alguna no se
            // ha visitado todavía (por ejemplo derivas), su cache estará vacío y el reporte
            // simplemente omitirá esa sección — el usuario puede regenerar luego.
            try { RefrescarPestaña_Irregularidades(); } catch { /* best-effort */ }
            try { RefrescarPestaña_AuditoriaTorsional(); } catch { /* best-effort */ }

            // Ruta sugerida: <modelo>_MemoriaNSR10_yyyy-MM-dd.xlsx
            var rutaModelo = _estado.Sesion.GetRutaModelo();
            var dir = !string.IsNullOrEmpty(rutaModelo) ? Path.GetDirectoryName(rutaModelo) : null;
            var nombreBase = !string.IsNullOrEmpty(rutaModelo)
                ? Path.GetFileNameWithoutExtension(rutaModelo)
                : "MemoriaNSR10";
            var sugerido = $"{nombreBase}_MemoriaNSR10_{DateTime.Now:yyyy-MM-dd}.xlsx";

            using var dlg = new SaveFileDialog
            {
                Title = "Guardar memoria de cálculo",
                Filter = "Libro Excel (*.xlsx)|*.xlsx",
                FileName = sugerido,
                DefaultExt = "xlsx",
                AddExtension = true,
                InitialDirectory = dir ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                OverwritePrompt = true,
            };
            if (dlg.ShowDialog(this) != DialogResult.OK)
            {
                _lblRepEstado.Text = "Cancelado por el usuario.";
                return;
            }

            _lblRepEstado.Text = "Construyendo libro…";
            Application.DoEvents();

            var limiteDeriva = (double)(_nudLimiteDeriva?.Value ?? (decimal)(ChequeoDerivas.LimiteRegular * 100.0)) / 100.0;

            var inputs = MemoriaExcelMapper.Construir(
                _estado,
                rutaModelo,
                _ultimoDerivas,
                _ultimoPDelta,
                _ultimoTorsionalPorPares,
                _razonesEtabsUltimas,
                _txtRepMemo.Text,
                limiteDeriva);

            var generador = new GeneradorMemoriaExcel();
            generador.Generar(inputs, dlg.FileName);

            _lblRepEstado.Text = $"Memoria generada: {Path.GetFileName(dlg.FileName)}";
            _lblRepEstado.ForeColor = Tema.Exito;

            // Abrir con Excel (o el visor por defecto)
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = dlg.FileName,
                    UseShellExecute = true,
                });
            }
            catch
            {
                // Si falla abrir, igual el archivo se guardó.
            }
        }
        catch (Exception ex)
        {
            _lblRepEstado.ForeColor = Tema.Error;
            _lblRepEstado.Text = "Error al generar la memoria: " + ex.Message;
        }
        finally
        {
            _btnGenerarMemoriaExcel.Enabled = true;
        }
    }
}
