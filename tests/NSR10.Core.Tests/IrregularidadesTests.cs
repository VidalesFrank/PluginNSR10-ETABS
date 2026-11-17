using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

/// <summary>Tests del cálculo de φp/φa/φr. Caso E del PROMPT.</summary>
public class IrregularidadesTests
{
    private static EvaluacionIrregularidad Ev(CodigoIrregularidad c, bool presente) =>
        new(Irregularidades.Definicion(c), presente);

    [Fact]
    public void CasoE_1aP_y_4P_dan_phiP_0_8()
    {
        var r = Irregularidades.Calcular(new[]
        {
            Ev(CodigoIrregularidad.Irreg_1aP, true),   // φ = 0.9
            Ev(CodigoIrregularidad.Irreg_4P,  true),   // φ = 0.8
        }, R0: 7.0);

        Assert.Equal(0.8, r.PhiP, 6);
        Assert.Equal(1.0, r.PhiA, 6);
        Assert.Equal(1.0, r.PhiR, 6);
        Assert.True(r.EsIrregular);
        Assert.Equal(0.8 * 1.0 * 1.0 * 7.0, r.R, 6);
    }

    [Fact]
    public void Sin_irregularidades_phi_todos_1_y_esIrregular_false()
    {
        var r = Irregularidades.Calcular(Array.Empty<EvaluacionIrregularidad>(), R0: 5.0);
        Assert.Equal(1.0, r.PhiP);
        Assert.Equal(1.0, r.PhiA);
        Assert.Equal(1.0, r.PhiR);
        Assert.Equal(5.0, r.R);
        Assert.False(r.EsIrregular);
    }

    [Fact]
    public void AusenciaRedundancia_baja_phiR_a_0_75()
    {
        var r = Irregularidades.Calcular(new[]
        {
            Ev(CodigoIrregularidad.AusenciaRedundancia, true),
        }, R0: 6.0);
        Assert.Equal(0.75, r.PhiR, 6);
        Assert.Equal(1.0, r.PhiP);
        Assert.Equal(1.0, r.PhiA);
        Assert.Equal(0.75 * 6.0, r.R, 6);
        // Ausencia de redundancia (A.3.3.8) es una irregularidad por sí sola: baja φr
        // y obliga al ajuste dinámico al 90 % según A.5.4.5.
        Assert.True(r.EsIrregular);
    }

    [Fact]
    public void Mezcla_planta_y_altura_toma_minimos_por_tipo()
    {
        var r = Irregularidades.Calcular(new[]
        {
            Ev(CodigoIrregularidad.Irreg_1aP, true),  // φp = 0.9
            Ev(CodigoIrregularidad.Irreg_1bA, true),  // φa = 0.8
            Ev(CodigoIrregularidad.Irreg_2A,  true),  // φa = 0.9 → mínimo 0.8
        }, R0: 7.0);

        Assert.Equal(0.9, r.PhiP, 6);
        Assert.Equal(0.8, r.PhiA, 6);
        Assert.True(r.EsIrregular);
    }
}
