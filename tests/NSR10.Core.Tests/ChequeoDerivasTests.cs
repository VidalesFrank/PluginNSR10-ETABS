using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

public class ChequeoDerivasTests
{
    [Fact]
    public void Deriva_por_debajo_del_limite_cumple()
    {
        var inputs = new[] { new DerivaInput("S1", "X", 0.005) };
        var r = ChequeoDerivas.Evaluar(inputs);
        Assert.True(r[0].Cumple);
        Assert.Equal(0.010, r[0].Limite);
    }

    [Fact]
    public void Deriva_por_encima_del_limite_no_cumple()
    {
        var inputs = new[] { new DerivaInput("S1", "X", 0.012) };
        var r = ChequeoDerivas.Evaluar(inputs);
        Assert.False(r[0].Cumple);
    }

    [Fact]
    public void Limite_reducido_para_irregular_extremo()
    {
        var inputs = new[] { new DerivaInput("S1", "X", 0.0055) };
        var r = ChequeoDerivas.Evaluar(inputs, ChequeoDerivas.LimiteExtremo);
        Assert.False(r[0].Cumple); // 0.0055 > 0.005
    }

    [Fact]
    public void Resumen_devuelve_peor_piso_por_direccion_y_modo()
    {
        var inputs = new[]
        {
            new DerivaInput("S1", "X", 0.008, Modo: ModoDeriva.Entrepiso),
            new DerivaInput("S2", "X", 0.012, Modo: ModoDeriva.Entrepiso),
            new DerivaInput("S1", "Y", 0.005, Modo: ModoDeriva.Entrepiso),
        };
        var evals = ChequeoDerivas.Evaluar(inputs);
        var resumen = ChequeoDerivas.Resumir(evals);
        Assert.Contains(resumen, r => r.Direccion == "X" && r.PeorPiso == "S2" && r.PeorRazon == 0.012 && !r.CumpleGlobal);
        Assert.Contains(resumen, r => r.Direccion == "Y" && r.CumpleGlobal);
    }

    [Fact]
    public void Limite_invalido_lanza()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ChequeoDerivas.Evaluar(Array.Empty<DerivaInput>(), 0));
    }

    [Fact]
    public void Preserva_modo_en_evaluacion()
    {
        var inputs = new[]
        {
            new DerivaInput("S1", "X", 0.008, Modo: ModoDeriva.Verticales),
            new DerivaInput("S1", "X", 0.007, Modo: ModoDeriva.CentroMasa),
        };
        var r = ChequeoDerivas.Evaluar(inputs);
        Assert.Equal(ModoDeriva.Verticales, r[0].Modo);
        Assert.Equal(ModoDeriva.CentroMasa, r[1].Modo);
    }
}
