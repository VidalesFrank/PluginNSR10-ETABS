using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

/// <summary>Validaciones de Fa/Fv (tablas A.2.4-3/4) e interpolación lineal.
/// Incluye los casos golden A y D del PROMPT.</summary>
public class TablasFaFvTests
{
    [Fact]
    public void CasoA_Medellin_Fa_1_50_Fv_2_00()
    {
        // Aa=0.15, Av=0.20, suelo D.
        Assert.Equal(1.50, TablasFaFv.Fa(0.15, TipoSuelo.D), 6);
        Assert.Equal(2.00, TablasFaFv.Fv(0.20, TipoSuelo.D), 6);
    }

    [Fact]
    public void CasoD_InterpolacionFa_sueloD_Aa_0_175_da_1_45()
    {
        // Entre Aa=0.15 (Fa=1.5) y Aa=0.20 (Fa=1.4), Aa=0.175 → 1.45.
        Assert.Equal(1.45, TablasFaFv.Fa(0.175, TipoSuelo.D), 6);
    }

    [Theory]
    // Puntos de tabla exactos para suelo D
    [InlineData(0.10, TipoSuelo.D, 1.60)]
    [InlineData(0.15, TipoSuelo.D, 1.50)]
    [InlineData(0.20, TipoSuelo.D, 1.40)]
    [InlineData(0.50, TipoSuelo.D, 1.00)]
    // Fuera de rango: se clampa al extremo
    [InlineData(0.01, TipoSuelo.D, 1.60)]
    [InlineData(0.80, TipoSuelo.D, 1.00)]
    // Suelo B es constante en 1.0
    [InlineData(0.37, TipoSuelo.B, 1.00)]
    public void Fa_tabla_y_clamping(double Aa, TipoSuelo s, double esperado)
    {
        Assert.Equal(esperado, TablasFaFv.Fa(Aa, s), 6);
    }

    [Theory]
    [InlineData(0.30, TipoSuelo.D, 1.80)]  // usado en Caso B
    [InlineData(0.50, TipoSuelo.E, 2.40)]
    [InlineData(0.10, TipoSuelo.A, 0.80)]
    public void Fv_tabla(double Av, TipoSuelo s, double esperado)
    {
        Assert.Equal(esperado, TablasFaFv.Fv(Av, s), 6);
    }

    [Fact]
    public void PerfilF_lanza()
    {
        Assert.Throws<InvalidOperationException>(() => TablasFaFv.Fa(0.20, TipoSuelo.F));
        Assert.Throws<InvalidOperationException>(() => TablasFaFv.Fv(0.20, TipoSuelo.F));
    }
}
