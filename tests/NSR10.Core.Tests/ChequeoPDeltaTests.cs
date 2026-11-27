using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

public class ChequeoPDeltaTests
{
    // P=1000 kN, Δ=0.01 m, V=500 kN, h=3 m → Q = (1000·0.01)/(500·3) = 10/1500 ≈ 0.00667
    [Fact]
    public void Q_bajo_umbral_marca_Ok()
    {
        var r = ChequeoPDelta.Evaluar(new[] {
            new PDeltaInput("S1", "X", P: 1000, Delta: 0.01, V: 500, Altura: 3.0)
        });
        Assert.Equal(VeredictoPDelta.Ok, r[0].Veredicto);
        Assert.Equal(1.0, r[0].FactorAmplificacion);
        Assert.InRange(r[0].Q, 0.006, 0.007);
    }

    // P=10000, Δ=0.03, V=500, h=3 → Q = 300/1500 = 0.20 → Amplificar · 1/(1-0.20) = 1.25
    [Fact]
    public void Q_entre_umbrales_marca_Amplificar_con_factor()
    {
        var r = ChequeoPDelta.Evaluar(new[] {
            new PDeltaInput("S1", "X", P: 10000, Delta: 0.03, V: 500, Altura: 3.0)
        });
        Assert.Equal(VeredictoPDelta.Amplificar, r[0].Veredicto);
        Assert.Equal(0.20, r[0].Q, 6);
        Assert.Equal(1.25, r[0].FactorAmplificacion, 4);
    }

    // P=20000, Δ=0.03, V=500, h=3 → Q = 600/1500 = 0.40 → Rediseñar
    [Fact]
    public void Q_sobre_030_marca_Rediseñar_con_factor_infinito()
    {
        var r = ChequeoPDelta.Evaluar(new[] {
            new PDeltaInput("S1", "X", P: 20000, Delta: 0.03, V: 500, Altura: 3.0)
        });
        Assert.Equal(VeredictoPDelta.Rediseñar, r[0].Veredicto);
        Assert.True(double.IsPositiveInfinity(r[0].FactorAmplificacion));
    }

    [Fact]
    public void V_o_altura_cero_no_rompe_devuelve_Q_cero()
    {
        var r = ChequeoPDelta.Evaluar(new[] {
            new PDeltaInput("S1", "X", P: 1000, Delta: 0.01, V: 0, Altura: 3.0),
            new PDeltaInput("S2", "X", P: 1000, Delta: 0.01, V: 500, Altura: 0),
        });
        Assert.Equal(0, r[0].Q);
        Assert.Equal(VeredictoPDelta.Ok, r[0].Veredicto);
        Assert.Equal(0, r[1].Q);
    }

    [Fact]
    public void Resumir_devuelve_peor_Q_por_direccion()
    {
        var evals = ChequeoPDelta.Evaluar(new[] {
            new PDeltaInput("S1", "X", 1000, 0.01, 500, 3),
            new PDeltaInput("S2", "X", 10000, 0.03, 500, 3),  // Q=0.20
            new PDeltaInput("S1", "Y", 500,  0.01, 500, 3),
        });
        var resumen = ChequeoPDelta.Resumir(evals);
        Assert.Contains(resumen, r => r.Direccion == "X" && r.PeorPiso == "S2" && r.Veredicto == VeredictoPDelta.Amplificar);
        Assert.Contains(resumen, r => r.Direccion == "Y" && r.Veredicto == VeredictoPDelta.Ok);
    }
}
