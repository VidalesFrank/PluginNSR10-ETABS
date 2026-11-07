using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

/// <summary>Tests de período aproximado y Cu (A.4.2). Golden A y B del PROMPT.</summary>
public class PeriodoAproximadoTests
{
    [Fact]
    public void CasoA_Ta_y_CuTa()
    {
        // sistema "otros" → Ct=0.049, α=0.75; hn=61.62
        var ta = PeriodoAproximado.Ta(SistemasEstructurales.OtrosSistemas, 61.62);
        Assert.Equal(1.07767, ta, 4);

        // Fv(Av=0.20, D)=2.00. Cu = max(1.75 − 1.2·0.20·2.00; 1.20) = max(1.27; 1.20) = 1.27
        var cu = PeriodoAproximado.Cu(0.20, 2.00);
        Assert.Equal(1.27, cu, 4);

        Assert.Equal(1.36865, cu * ta, 4);
    }

    [Fact]
    public void CasoB_minimo_de_Cu_es_1_20()
    {
        // Av=0.30, suelo D → Fv=1.80. Cu = max(1.75 − 1.2·0.30·1.80; 1.20) = max(1.102; 1.20) = 1.20
        var fv = TablasFaFv.Fv(0.30, TipoSuelo.D);
        Assert.Equal(1.80, fv, 6);
        var cu = PeriodoAproximado.Cu(0.30, fv);
        Assert.Equal(1.20, cu, 6);
    }

    [Fact]
    public void TDef_es_minimo_de_tModal_y_CuTa()
    {
        // tModal (2.160) > CuTa (1.36865) → TDef = 1.36865
        Assert.Equal(1.36865, PeriodoAproximado.TDef(tModal: 2.160, cuTa: 1.36865), 6);
        // tModal pequeño gana
        Assert.Equal(0.8, PeriodoAproximado.TDef(tModal: 0.8, cuTa: 1.36865), 6);
    }

    [Theory]
    [InlineData(0.30, 1.0)]                                // T ≤ 0.5
    [InlineData(0.50, 1.0)]
    [InlineData(1.0, 1.25)]                                // 0.75 + 0.5·T
    [InlineData(1.36865, 1.43432)]                         // T_def de Caso A
    [InlineData(2.160, 1.830)]                             // T_modal X de Caso A
    [InlineData(2.482, 1.991)]                             // T_modal Y de Caso A
    [InlineData(2.50, 2.0)]
    [InlineData(3.0, 2.0)]                                 // T > 2.5
    public void K_tramos(double T, double kEsperado)
    {
        Assert.Equal(kEsperado, PeriodoAproximado.K(T), 4);
    }
}
