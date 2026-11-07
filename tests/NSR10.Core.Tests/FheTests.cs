using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

/// <summary>Tests de FHE: Vs = Sa·g·M y la opción TDef vs TModal para C y k.</summary>
public class FheTests
{
    private static (ResultadoEspectro, ResultadoPeriodo) SetupCasoA()
    {
        var sitio = new DatosSitio(
            Municipio: new Municipio("MEDELLIN", 5001, 0.15, 0.20, ZonaAmenaza.INTERMEDIA),
            Suelo: TipoSuelo.D,
            GrupoUso: GrupoUso.I,
            Sistema: SistemasEstructurales.OtrosSistemas,
            HnMetros: 61.62);
        var esp = Espectro.Calcular(sitio);
        var per = PeriodoAproximado.Calcular(sitio, esp, tModalX: 2.160, tModalY: 2.482);
        return (esp, per);
    }

    [Fact]
    public void Vs_formula_kN_desde_g_kg()
    {
        // Sa = 0.35071 g, M = 1 000 000 kg → Vs = 0.35071·9.81·1e6/1000 = 3440.47 kN aprox.
        var vs = Fhe.VsKn(0.35071, 1_000_000);
        Assert.Equal(0.35071 * 9.81 * 1_000_000 / 1000.0, vs, 4);
    }

    [Fact]
    public void CasoA_con_TDef_usa_misma_Sa_en_X_y_Y()
    {
        var (esp, per) = SetupCasoA();
        var r = Fhe.Calcular(esp, per, masaKg: 2_000_000, OpcionTParaCyK.TDef);

        Assert.Equal(OpcionTParaCyK.TDef, r.OpcionT);
        Assert.Equal(1.36865, r.X.T, 4);
        Assert.Equal(1.36865, r.Y.T, 4);
        Assert.Equal(0.35071, r.X.SaG, 4);
        Assert.Equal(0.35071, r.Y.SaG, 4);
        // k(T_def) = 1.43432
        Assert.Equal(1.43432, r.X.K, 4);
    }

    [Fact]
    public void CasoA_con_TModal_usa_Sa_distinta_en_X_y_Y()
    {
        var (esp, per) = SetupCasoA();
        var r = Fhe.Calcular(esp, per, masaKg: 2_000_000, OpcionTParaCyK.TModal);
        Assert.Equal(0.22222, r.X.SaG, 4);
        Assert.Equal(0.19339, r.Y.SaG, 4);
        Assert.Equal(1.830, r.X.K, 3);
        Assert.Equal(1.991, r.Y.K, 3);
    }
}
