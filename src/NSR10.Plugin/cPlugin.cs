using System;
using System.Windows.Forms;
using ETABSv1;

namespace NSR10.Plugin;

/// <summary>
/// Punto de entrada del plugin para ETABS v22+.
/// Implementa <see cref="cPluginContract"/>, que es la interfaz real expuesta por ETABSv1.dll
/// (verificado por reflexión en Fase 0; el PROMPT la llamaba "cPlugin" por tradición).
///
/// Secuencia de arranque de ETABS:
///   1. ETABS carga el ensamblado y busca una clase pública con el mismo nombre que el archivo.
///   2. Llama <see cref="Main"/> en el hilo de la UI de ETABS.
///   3. El plugin debe lanzar su propio formulario NO modal y devolver de inmediato.
///   4. El plugin es responsable de llamar <c>ISapPlugin.Finish(0)</c> cuando el usuario
///      cierra el formulario. Si no lo hace, ETABS queda colgado.
/// </summary>
public class cPlugin : cPluginContract
{
    public void Main(ref cSapModel SapModel, ref cPluginCallback ISapPlugin)
    {
        try
        {
            var form = new FormPrincipal(SapModel, ISapPlugin);
            form.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Error al iniciar el plugin NSR-10:\n\n{ex.Message}",
                "NSR-10 ETABS",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            // Si fallamos antes de mostrar el formulario, cerramos la sesión del plugin
            // para no dejar colgado a ETABS.
            try { ISapPlugin.Finish(1); } catch { /* best effort */ }
        }
    }

    public int Info(ref string Text)
    {
        Text = "Plugin NSR-10 para ETABS — ajuste dinámico e irregularidades (Fase 0).";
        return 0;
    }
}
