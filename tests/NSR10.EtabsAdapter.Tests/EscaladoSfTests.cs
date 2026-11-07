using NSR10.EtabsAdapter;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter.Tests;

/// <summary>Tests puros del escalado de SF — no requieren ETABS corriendo.</summary>
public class EscaladoSfTests
{
    private static CargaEspectral Carga(string dir, double sf) =>
        new(Direccion: dir, FuncionEspectral: "ESP_NSR10", FactorEscala: sf,
            SistemaCoord: "Global", AnguloGrados: 0);

    [Fact]
    public void Escalar_multiplica_todas_las_SF_por_el_factor()
    {
        var cargas = new[]
        {
            Carga("U1", 9.81),
            Carga("U2", 9.81 * 0.3),
        };
        var (escaladas, tieneAmbas) = EscaladoSf.Escalar(cargas, factor: 1.25);

        Assert.True(tieneAmbas);
        Assert.Equal(2, escaladas.Count);
        Assert.Equal(9.81,       escaladas[0].SFAntes, 6);
        Assert.Equal(9.81 * 1.25, escaladas[0].SFDespues, 6);
        Assert.Equal(9.81 * 0.3, escaladas[1].SFAntes, 6);
        Assert.Equal(9.81 * 0.3 * 1.25, escaladas[1].SFDespues, 6);
        Assert.Equal("U1", escaladas[0].Direccion);
        Assert.Equal("U2", escaladas[1].Direccion);
    }

    [Fact]
    public void Escalar_detecta_cuando_solo_hay_U1()
    {
        var cargas = new[] { Carga("U1", 9.81) };
        var (_, tieneAmbas) = EscaladoSf.Escalar(cargas, 1.1);
        Assert.False(tieneAmbas);
    }

    [Fact]
    public void Escalar_con_factor_1_no_cambia_SF()
    {
        var cargas = new[] { Carga("U1", 9.81) };
        var (escaladas, _) = EscaladoSf.Escalar(cargas, 1.0);
        Assert.Equal(9.81, escaladas[0].SFDespues, 6);
    }

    [Fact]
    public void Escalar_con_factor_no_positivo_lanza()
    {
        var cargas = new[] { Carga("U1", 9.81) };
        Assert.Throws<ArgumentOutOfRangeException>(() => EscaladoSf.Escalar(cargas, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => EscaladoSf.Escalar(cargas, -1));
    }

    [Fact]
    public void ConstruirFactoresPorCaso_casos_distintos_uno_factor_cada_uno()
    {
        var map = EscaladoSf.ConstruirFactoresPorCaso("SPEC-X", 1.20, "SPEC-Y", 1.08);
        Assert.Equal(2, map.Count);
        Assert.Equal(1.20, map["SPEC-X"], 6);
        Assert.Equal(1.08, map["SPEC-Y"], 6);
    }

    [Fact]
    public void ConstruirFactoresPorCaso_mismo_caso_en_ambas_direcciones_usa_el_maximo()
    {
        // Mismo caso para X y Y: el escalado debe cubrir la dirección que más pide.
        var map = EscaladoSf.ConstruirFactoresPorCaso("SPEC", 1.20, "SPEC", 1.08);
        Assert.Single(map);
        Assert.Equal(1.20, map["SPEC"], 6);
    }

    [Fact]
    public void ConstruirFactoresPorCaso_insensible_a_mayusculas()
    {
        var map = EscaladoSf.ConstruirFactoresPorCaso("Spec-X", 1.1, "spec-x", 1.2);
        Assert.Single(map);
        Assert.Equal(1.2, map.First().Value, 6);
    }
}
