using ETABSv1;
using NSR10.EtabsAdapter.Api;

namespace NSR10.EtabsAdapter;

/// <summary>Envuelve un <see cref="cSapModel"/> vivo y gestiona el ciclo de unidades.
/// Al construirse guarda las unidades actuales y pasa a kN·m·°C (unidades internas del plugin).
/// Al hacer <see cref="Dispose"/> restaura las unidades previas. Nunca escribe en el modelo.</summary>
public sealed class EtabsSession : IDisposable
{
    private readonly eUnits _unidadesPrevias;
    private bool _dispuesto;

    public cSapModel Modelo { get; }

    public EtabsSession(cSapModel modelo, bool cambiarAKnM = true)
    {
        Modelo = modelo ?? throw new ArgumentNullException(nameof(modelo));
        _unidadesPrevias = Modelo.GetPresentUnits();
        if (cambiarAKnM && _unidadesPrevias != eUnits.kN_m_C)
            Check.Ok(Modelo.SetPresentUnits(eUnits.kN_m_C), "SetPresentUnits(kN_m_C)");
    }

    public eUnits UnidadesPrevias => _unidadesPrevias;

    /// <summary>Ruta completa del modelo abierto. "" si el modelo aún no se guardó.</summary>
    public string GetRutaModelo() => Modelo.GetModelFilename(true) ?? string.Empty;

    /// <summary>Versión de ETABS (ej.: "23.2.0").</summary>
    public string GetVersionEtabs()
    {
        string version = string.Empty; double _ = 0;
        Check.Ok(Modelo.GetVersion(ref version, ref _), "GetVersion");
        return version;
    }

    /// <summary>¿El modelo está bloqueado (análisis vigente)?</summary>
    public bool EstaBloqueado() => Modelo.GetModelIsLocked();

    public void Dispose()
    {
        if (_dispuesto) return;
        _dispuesto = true;
        try
        {
            if (Modelo.GetPresentUnits() != _unidadesPrevias)
                Modelo.SetPresentUnits(_unidadesPrevias);
        }
        catch
        {
            // best-effort: si al cerrar ETABS ya no responde, no propagamos.
        }
    }
}
