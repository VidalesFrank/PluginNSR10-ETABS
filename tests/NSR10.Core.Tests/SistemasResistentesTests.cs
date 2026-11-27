using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

/// <summary>Verifica los R₀ por sistema × categoría y las zonas permitidas contra NSR-10
/// A.3-1, A.3-2 y A.3-3 para los tres sistemas de concreto más usados en Colombia.</summary>
public class SistemasResistentesTests
{
    [Theory]
    [InlineData("PORTICOS_CONCRETO", CategoriaDisipacion.DMI, 2.5)]
    [InlineData("PORTICOS_CONCRETO", CategoriaDisipacion.DMO, 5.0)]
    [InlineData("PORTICOS_CONCRETO", CategoriaDisipacion.DES, 7.0)]
    [InlineData("MUROS_CONCRETO",    CategoriaDisipacion.DMI, 2.5)]
    [InlineData("MUROS_CONCRETO",    CategoriaDisipacion.DMO, 4.0)]
    [InlineData("MUROS_CONCRETO",    CategoriaDisipacion.DES, 5.0)]
    [InlineData("COMBINADO_CONCRETO", CategoriaDisipacion.DMO, 5.0)]
    [InlineData("COMBINADO_CONCRETO", CategoriaDisipacion.DES, 7.0)]
    public void R0_por_sistema_y_categoria_sigue_NSR10(string clave, CategoriaDisipacion cat, double esperado)
    {
        var sistema = SistemasResistentes.PorClave(clave);
        Assert.NotNull(sistema);
        Assert.Equal(esperado, sistema!.ObtenerR0(cat));
    }

    [Fact]
    public void Combinado_no_tiene_DMI()
    {
        Assert.Null(SistemasResistentes.Combinado.ObtenerR0(CategoriaDisipacion.DMI));
    }

    [Theory]
    [InlineData(CategoriaDisipacion.DES, ZonaAmenaza.BAJA,       true)]
    [InlineData(CategoriaDisipacion.DES, ZonaAmenaza.INTERMEDIA, true)]
    [InlineData(CategoriaDisipacion.DES, ZonaAmenaza.ALTA,       true)]
    [InlineData(CategoriaDisipacion.DMO, ZonaAmenaza.BAJA,       true)]
    [InlineData(CategoriaDisipacion.DMO, ZonaAmenaza.INTERMEDIA, true)]
    [InlineData(CategoriaDisipacion.DMO, ZonaAmenaza.ALTA,       false)]  // DMO prohibida en alta
    [InlineData(CategoriaDisipacion.DMI, ZonaAmenaza.BAJA,       true)]
    [InlineData(CategoriaDisipacion.DMI, ZonaAmenaza.INTERMEDIA, false)]  // DMI solo en baja
    [InlineData(CategoriaDisipacion.DMI, ZonaAmenaza.ALTA,       false)]
    public void Porticos_zonas_permitidas_siguen_NSR10(CategoriaDisipacion cat, ZonaAmenaza zona, bool esperado)
    {
        Assert.Equal(esperado, SistemasResistentes.PorticosConcreto.EsCombinacionPermitida(cat, zona));
    }

    [Fact]
    public void Combinado_no_permite_DMI_en_ninguna_zona()
    {
        foreach (var z in new[] { ZonaAmenaza.BAJA, ZonaAmenaza.INTERMEDIA, ZonaAmenaza.ALTA })
            Assert.False(SistemasResistentes.Combinado.EsCombinacionPermitida(CategoriaDisipacion.DMI, z));
    }

    [Fact]
    public void PorClave_devuelve_null_si_no_existe()
    {
        Assert.Null(SistemasResistentes.PorClave("NO_EXISTE"));
        Assert.Null(SistemasResistentes.PorClave(null));
    }

    [Fact]
    public void ConSistemaClasico_construye_Sistema_con_R0_de_la_categoria()
    {
        var s = SistemasResistentes.PorticosConcreto.ConSistemaClasico(CategoriaDisipacion.DES);
        Assert.Equal(7.0, s.R0);
        Assert.Equal(0.047, s.Ct);
        Assert.Equal(0.90, s.Alpha);
    }

    [Fact]
    public void Hmax_DMI_en_baja_devuelve_20m()
    {
        // DMI tiene límite práctico de altura; en DMO/DES no suele haber límite declarado.
        Assert.Equal(20.0, SistemasResistentes.PorticosConcreto.ObtenerHmax(
            CategoriaDisipacion.DMI, ZonaAmenaza.BAJA));
        // Donde el valor es +infinity, el helper devuelve null (significa sin límite).
        Assert.Null(SistemasResistentes.PorticosConcreto.ObtenerHmax(
            CategoriaDisipacion.DES, ZonaAmenaza.ALTA));
    }
}
