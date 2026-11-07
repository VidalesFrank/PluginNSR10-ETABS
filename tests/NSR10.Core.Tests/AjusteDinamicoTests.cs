using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

/// <summary>Tests del ajuste A.5.4.5. Caso F del PROMPT + idempotencia.</summary>
public class AjusteDinamicoTests
{
    [Fact]
    public void CasoF_regular_Vs10000_Vdin7000_factor_1_142857()
    {
        var r = AjusteDinamico.CalcularPorDireccion(vsKn: 10000, vdinKn: 7000, esIrregular: false);
        Assert.Equal(0.80, r.PorcentajeObjetivo, 6);
        Assert.Equal(8000, r.VObjetivoKn, 6);
        Assert.Equal(8000.0 / 7000.0, r.Factor, 6);
        Assert.True(r.RequiereIncremento);
    }

    [Fact]
    public void CasoF_regular_Vs10000_Vdin8500_no_requiere_incremento_y_reduccion_0_941()
    {
        var r = AjusteDinamico.CalcularPorDireccion(vsKn: 10000, vdinKn: 8500, esIrregular: false);
        Assert.False(r.RequiereIncremento);
        Assert.Equal(8000.0 / 8500.0, r.FactorReduccion, 6);
        Assert.InRange(r.FactorReduccion, 0.940, 0.942);
    }

    [Fact]
    public void Irregular_usa_porcentaje_0_90()
    {
        var r = AjusteDinamico.CalcularPorDireccion(vsKn: 10000, vdinKn: 7000, esIrregular: true);
        Assert.Equal(0.90, r.PorcentajeObjetivo, 6);
        Assert.Equal(9000, r.VObjetivoKn, 6);
        Assert.Equal(9000.0 / 7000.0, r.Factor, 6);
    }

    [Fact]
    public void Idempotencia_segunda_pasada_sobre_modelo_ya_ajustado_da_factor_aprox_1()
    {
        // Primera pasada: regular, Vs=10000, Vdin=7000 → factor 1.142857; se escala con tol 0.001.
        var r1 = AjusteDinamico.CalcularPorDireccion(10000, 7000, esIrregular: false);
        var factorAplicado = AjusteDinamico.FactorAplicado(r1); // = 1.142857·1.001
        // Simulación: el nuevo Vdin es el viejo · factorAplicado.
        var vdinNuevo = 7000.0 * factorAplicado;
        // Segunda pasada: factor = 8000 / vdinNuevo ≤ 1 → no requiere incremento.
        var r2 = AjusteDinamico.CalcularPorDireccion(10000, vdinNuevo, esIrregular: false);
        Assert.False(r2.RequiereIncremento);
        Assert.InRange(r2.Factor, 0.998, 1.000);
        Assert.Equal(1.0, AjusteDinamico.FactorAplicado(r2), 6); // no se aplica nada
    }

    [Fact]
    public void FactorAplicado_cuando_requiere_incluye_tolerancia()
    {
        var r = AjusteDinamico.CalcularPorDireccion(10000, 7000, esIrregular: false);
        Assert.Equal((8000.0 / 7000.0) * 1.001, AjusteDinamico.FactorAplicado(r), 6);
    }

    [Fact]
    public void Entradas_no_positivas_lanzan()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AjusteDinamico.CalcularPorDireccion(0, 1000, false));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AjusteDinamico.CalcularPorDireccion(1000, 0, false));
    }
}
