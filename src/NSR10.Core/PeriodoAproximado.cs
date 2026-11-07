using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Período aproximado Ta, coeficiente Cu, y T de diseño (NSR-10 A.4.2).</summary>
public static class PeriodoAproximado
{
    /// <summary>Período aproximado Ta = Ct · hn^α (A.4.2-1).</summary>
    public static double Ta(Sistema sistema, double hnMetros)
    {
        if (hnMetros <= 0) throw new ArgumentOutOfRangeException(nameof(hnMetros),
            "hn debe ser positivo y medido desde el nivel base elegido.");
        return sistema.Ct * Math.Pow(hnMetros, sistema.Alpha);
    }

    /// <summary>Cu = max(1.75 − 1.2·Av·Fv ; 1.20). El piso de 1.20 es obligatorio por norma;
    /// la hoja Excel de referencia no lo aplica.</summary>
    public static double Cu(double Av, double Fv)
    {
        var tentativo = 1.75 - 1.2 * Av * Fv;
        return Math.Max(tentativo, 1.20);
    }

    /// <summary>T de diseño por dirección: min(T_modal, Cu·Ta).</summary>
    public static double TDef(double tModal, double cuTa)
    {
        if (tModal <= 0) throw new ArgumentOutOfRangeException(nameof(tModal));
        if (cuTa <= 0) throw new ArgumentOutOfRangeException(nameof(cuTa));
        return Math.Min(tModal, cuTa);
    }

    /// <summary>Exponente k para la distribución de la FHE en altura (A.4.3-3):
    /// k = 1 si T ≤ 0.5;  0.75 + 0.5·T si 0.5 &lt; T ≤ 2.5;  k = 2 si T &gt; 2.5.</summary>
    public static double K(double T)
    {
        if (T <= 0.5) return 1.0;
        if (T <= 2.5) return 0.75 + 0.5 * T;
        return 2.0;
    }

    /// <summary>Consolida todo el bloque de período para ambas direcciones.</summary>
    public static ResultadoPeriodo Calcular(
        DatosSitio sitio,
        ResultadoEspectro espectro,
        double tModalX,
        double tModalY)
    {
        var ta = Ta(sitio.Sistema, sitio.HnMetros);
        var cu = Cu(sitio.Municipio.Av, espectro.Fv);
        var cuTa = cu * ta;
        var tDefX = TDef(tModalX, cuTa);
        var tDefY = TDef(tModalY, cuTa);
        return new ResultadoPeriodo(ta, cu, cuTa, tModalX, tModalY, tDefX, tDefY);
    }
}
