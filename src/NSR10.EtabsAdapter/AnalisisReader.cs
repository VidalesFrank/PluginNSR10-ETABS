using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Lectura de resultados del análisis: modos y participaciones, reacciones base y masa.
/// Fuerza al modelo a estar analizado antes de leer.</summary>
public sealed class AnalisisReader
{
    private readonly EtabsSession _sesion;

    public AnalisisReader(EtabsSession sesion) => _sesion = sesion;

    /// <summary>¿Hay al menos un caso que terminó el análisis con éxito?</summary>
    public bool HayResultados()
    {
        int num = 0;
        string[] casos = Array.Empty<string>();
        int[] status = Array.Empty<int>();
        Check.Ok(_sesion.Modelo.Analyze.GetCaseStatus(ref num, ref casos, ref status),
            "Analyze.GetCaseStatus");
        // Status 4 = Finished, 3 = Partial, 2 = Not Run, 1 = Not Analyzed.
        return status.Any(s => s == 4 || s == 3);
    }

    /// <summary>Participaciones modales de masa (tabla "Modal Participating Mass Ratios").
    /// Útil para identificar el modo fundamental en X y en Y.</summary>
    public IReadOnlyList<ModoVibracion> GetParticipacionesModales(string? casoModal = null)
    {
        if (!HayResultados())
            throw new InvalidOperationException(
                "El modelo no tiene resultados. Ejecute el análisis antes de leer los períodos.");

        SeleccionarCasoParaOutput(casoModal);

        int num = 0;
        string[] caso = Array.Empty<string>();
        string[] stepType = Array.Empty<string>();
        double[] stepNum = Array.Empty<double>();
        double[] periodo = Array.Empty<double>();
        double[] ux = Array.Empty<double>(), uy = Array.Empty<double>(), uz = Array.Empty<double>();
        double[] sumUX = Array.Empty<double>(), sumUY = Array.Empty<double>(), sumUZ = Array.Empty<double>();
        double[] rx = Array.Empty<double>(), ry = Array.Empty<double>(), rz = Array.Empty<double>();
        double[] sumRX = Array.Empty<double>(), sumRY = Array.Empty<double>(), sumRZ = Array.Empty<double>();

        Check.Ok(_sesion.Modelo.Results.ModalParticipatingMassRatios(
            ref num, ref caso, ref stepType, ref stepNum, ref periodo,
            ref ux, ref uy, ref uz, ref sumUX, ref sumUY, ref sumUZ,
            ref rx, ref ry, ref rz, ref sumRX, ref sumRY, ref sumRZ),
            "Results.ModalParticipatingMassRatios");

        var modos = new List<ModoVibracion>(num);
        for (int i = 0; i < num; i++)
        {
            modos.Add(new ModoVibracion(
                CasoModal: caso[i],
                NumeroModo: (int)Math.Round(stepNum[i]),
                PeriodoS: periodo[i],
                UX: ux[i], UY: uy[i], UZ: uz[i],
                SumUX: sumUX[i], SumUY: sumUY[i]));
        }
        return modos;
    }

    /// <summary>Encuentra el período modal fundamental por dirección: el modo con mayor
    /// participación UX (o UY).</summary>
    public (double TModalX, double TModalY) GetPeriodosFundamentales(string? casoModal = null)
    {
        var modos = GetParticipacionesModales(casoModal);
        if (modos.Count == 0)
            throw new InvalidOperationException("No hay modos de vibración en los resultados.");
        var mx = modos.MaxBy(m => m.UX) ?? modos[0];
        var my = modos.MaxBy(m => m.UY) ?? modos[0];
        return (mx.PeriodoS, my.PeriodoS);
    }

    /// <summary>Reacción base (resultante) para un caso. Toma envolventes positivas (|·|).</summary>
    public CortanteRsBase GetReaccionBase(string caso)
    {
        if (!HayResultados())
            throw new InvalidOperationException("Modelo no analizado.");
        SeleccionarCasoParaOutput(caso);

        int num = 0;
        string[] casos = Array.Empty<string>();
        string[] stepType = Array.Empty<string>();
        double[] fx = Array.Empty<double>(), fy = Array.Empty<double>(), fz = Array.Empty<double>();
        double[] mx = Array.Empty<double>(), my = Array.Empty<double>(), mz = Array.Empty<double>();
        double[] stepNum = Array.Empty<double>();
        double gx = 0, gy = 0, gz = 0;

        Check.Ok(_sesion.Modelo.Results.BaseReact(
            ref num, ref casos, ref stepType, ref stepNum,
            ref fx, ref fy, ref fz, ref mx, ref my, ref mz,
            ref gx, ref gy, ref gz),
            $"Results.BaseReact({caso})");

        if (num == 0)
            throw new InvalidOperationException(
                $"No hay reacción base reportada para el caso '{caso}'. ¿Está seleccionado para output?");

        // Para casos RS, ETABS devuelve una envolvente (positiva). Si se entregan varias filas
        // (step types "Max"/"Min"), tomamos el máximo absoluto por componente.
        double maxFx = fx.Select(Math.Abs).Max();
        double maxFy = fy.Select(Math.Abs).Max();
        double maxFz = fz.Select(Math.Abs).Max();
        return new CortanteRsBase(caso, maxFx, maxFy, maxFz);
    }

    private void SeleccionarCasoParaOutput(string? caso)
    {
        if (string.IsNullOrEmpty(caso)) return;
        Check.Ok(_sesion.Modelo.Results.Setup.DeselectAllCasesAndCombosForOutput(),
            "Setup.DeselectAllCasesAndCombosForOutput");
        Check.Ok(_sesion.Modelo.Results.Setup.SetCaseSelectedForOutput(caso, true),
            $"Setup.SetCaseSelectedForOutput({caso})");
    }

    /// <summary>Masa sísmica M en kg obtenida a partir de la reacción vertical FZ de un caso
    /// de carga o una combinación: M = |FZ| / g.
    /// Útil cuando el usuario definió una combinación tipo "D + 0.25·L" que representa el
    /// peso sísmico del edificio (Ws); dividida por g da la masa en kg para A.4.3.</summary>
    public double GetMasaKgDesdeCasoOCombo(string nombre, bool esCombo)
    {
        if (!HayResultados())
            throw new InvalidOperationException("Modelo sin resultados; corre el análisis en ETABS.");

        Check.Ok(_sesion.Modelo.Results.Setup.DeselectAllCasesAndCombosForOutput(),
            "Setup.DeselectAllCasesAndCombosForOutput");
        if (esCombo)
            Check.Ok(_sesion.Modelo.Results.Setup.SetComboSelectedForOutput(nombre, true),
                $"Setup.SetComboSelectedForOutput({nombre})");
        else
            Check.Ok(_sesion.Modelo.Results.Setup.SetCaseSelectedForOutput(nombre, true),
                $"Setup.SetCaseSelectedForOutput({nombre})");

        int num = 0;
        string[] casos = Array.Empty<string>();
        string[] stepType = Array.Empty<string>();
        double[] fx = Array.Empty<double>(), fy = Array.Empty<double>(), fz = Array.Empty<double>();
        double[] mx = Array.Empty<double>(), my = Array.Empty<double>(), mz = Array.Empty<double>();
        double[] stepNum = Array.Empty<double>();
        double gx = 0, gy = 0, gz = 0;

        Check.Ok(_sesion.Modelo.Results.BaseReact(
            ref num, ref casos, ref stepType, ref stepNum,
            ref fx, ref fy, ref fz, ref mx, ref my, ref mz,
            ref gx, ref gy, ref gz),
            $"Results.BaseReact({nombre})");

        if (num == 0)
            throw new InvalidOperationException(
                $"No hay reacción base para '{nombre}'. ¿Está analizado / seleccionado para output?");

        double maxFzKn = fz.Select(Math.Abs).Max();
        // FZ en kN → N (·1000) → kg (/g).
        return maxFzKn * 1000.0 / NSR10.Core.Fhe.GravedadMs2;
    }
}
