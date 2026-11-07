using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

/// <summary>Tests del espectro A.2.6 contra los golden del PROMPT (Casos A y C).</summary>
public class EspectroTests
{
    private static DatosSitio SitioMedellin() => new(
        Municipio: new Municipio("MEDELLIN", 5001, Aa: 0.15, Av: 0.20, ZonaAmenaza.INTERMEDIA),
        Suelo: TipoSuelo.D,
        GrupoUso: GrupoUso.I,
        Sistema: SistemasEstructurales.OtrosSistemas,
        HnMetros: 61.62);

    [Fact]
    public void CasoA_parametros_del_espectro()
    {
        var r = Espectro.Calcular(SitioMedellin());
        Assert.Equal(1.50, r.Fa, 6);
        Assert.Equal(2.00, r.Fv, 6);
        Assert.Equal(0.85333, r.Tc, 5);
        Assert.Equal(4.80, r.TL, 6);
        Assert.Equal(0.5625, r.MesetaSa, 6);  // 2.5·Aa·Fa·I
    }

    [Fact]
    public void CasoA_Sa_en_puntos_clave()
    {
        var r = Espectro.Calcular(SitioMedellin());

        // T_def = min(T_modal X, Cu·Ta) para Caso A es 1.36865 s → Sa = 1.2·0.2·2.0·1.0/1.36865
        Assert.Equal(0.35071, Espectro.Sa(1.36865, r), 4);

        // Sa en T_modal X = 2.160 s
        Assert.Equal(0.22222, Espectro.Sa(2.160, r), 4);
        // Sa en T_modal Y = 2.482 s
        Assert.Equal(0.19339, Espectro.Sa(2.482, r), 4);

        // Meseta
        Assert.Equal(0.5625, Espectro.Sa(0.1, r), 6);
        Assert.Equal(0.5625, Espectro.Sa(r.Tc - 1e-9, r), 5);
    }

    [Fact]
    public void CasoC_rama_larga_T_6s_da_0_064g()
    {
        var r = Espectro.Calcular(SitioMedellin());
        // T=6.0 > TL=4.80 → Sa = 1.2·0.2·2.0·4.8·1.0 / 36 = 0.064
        Assert.Equal(0.064, Espectro.Sa(6.0, r), 6);
    }

    [Fact]
    public void GenerarPuntos_incluye_Tc_y_TL_exactos()
    {
        var r = Espectro.Calcular(SitioMedellin());
        var pts = Espectro.GenerarPuntos(r);
        Assert.Contains(pts, p => Math.Abs(p.T - r.Tc) < 1e-9);
        Assert.Contains(pts, p => Math.Abs(p.T - r.TL) < 1e-9);
        // T=0 debe estar también para graficar desde el origen
        Assert.Contains(pts, p => p.T == 0.0);
    }

    [Fact]
    public void Sa_negativo_lanza()
    {
        var r = Espectro.Calcular(SitioMedellin());
        Assert.Throws<ArgumentOutOfRangeException>(() => Espectro.Sa(-0.1, r));
    }
}
