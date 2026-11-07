using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

/// <summary>Carga del catálogo de municipios desde el recurso embebido.</summary>
public class MunicipiosTests
{
    [Fact]
    public void Catalogo_tiene_1118_filas()
    {
        Assert.Equal(1118, Municipios.Catalogo.Count);
    }

    [Fact]
    public void Medellin_Aa_0_15_Av_0_20_dane_5001()
    {
        var m = Municipios.PorCodigoDane(5001);
        Assert.Equal("MEDELLIN", m.Nombre);
        Assert.Equal(0.15, m.Aa, 6);
        Assert.Equal(0.20, m.Av, 6);
        Assert.Equal(ZonaAmenaza.INTERMEDIA, m.Zona);
    }

    [Fact]
    public void PorNombre_normaliza_tildes_y_mayusculas()
    {
        var m1 = Municipios.PorNombre("medellín");
        var m2 = Municipios.PorNombre("MEDELLIN");
        Assert.Equal(m1.CodigoDane, m2.CodigoDane);
    }

    [Fact]
    public void Codigo_desconocido_lanza()
    {
        Assert.Throws<KeyNotFoundException>(() => Municipios.PorCodigoDane(9999999));
    }
}
