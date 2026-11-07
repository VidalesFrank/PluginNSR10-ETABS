using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

public class DetectorAutomaticoTests
{
    // ---------- Torsionales 1aP / 1bP ----------
    [Fact]
    public void Torsional_1aP_se_dispara_sobre_1_2_pero_no_1bP_si_esta_debajo_de_1_4()
    {
        var filas = new[]
        {
            new DriftInput("Story1", "X", 1.25),
            new DriftInput("Story1", "Y", 1.05),
        };
        var (r1a, r1b) = DetectorAutomatico.DetectarTorsionales(filas);
        Assert.NotNull(r1a);
        Assert.Null(r1b);
        Assert.Single(r1a!.Detalles);
        Assert.Equal("Story1", r1a.Evaluacion.Piso);
    }

    [Fact]
    public void Torsional_1bP_se_dispara_sobre_1_4_y_tambien_cuenta_1aP()
    {
        var filas = new[] { new DriftInput("Story3", "Y", 1.55) };
        var (r1a, r1b) = DetectorAutomatico.DetectarTorsionales(filas);
        Assert.NotNull(r1a);
        Assert.NotNull(r1b);
        Assert.Equal(0.9, r1a!.Evaluacion.Definicion.Phi);
        Assert.Equal(0.8, r1b!.Evaluacion.Definicion.Phi);
    }

    [Fact]
    public void Torsional_ninguna_fila_sobre_umbral_da_null()
    {
        var filas = new[] { new DriftInput("Story1", "X", 1.15) };
        var (r1a, r1b) = DetectorAutomatico.DetectarTorsionales(filas);
        Assert.Null(r1a);
        Assert.Null(r1b);
    }

    // ---------- Piso flexible 1aA / 1bA ----------
    [Fact]
    public void PisoFlexible_1aA_con_K_i_menor_a_0_70_K_i_mas_1()
    {
        // Rigideces (abajo→arriba): 50, 100 → relación 0.50 < 0.70 → 1aA (y además 1bA porque < 0.60)
        var filas = new[]
        {
            new RigidezInput("Story1", "X", 50.0),
            new RigidezInput("Story2", "X", 100.0),
        };
        var (r1a, r1b) = DetectorAutomatico.DetectarPisoFlexible(filas);
        Assert.NotNull(r1a);
        Assert.NotNull(r1b);
    }

    [Fact]
    public void PisoFlexible_no_dispara_con_rigideces_uniformes()
    {
        var filas = new[]
        {
            new RigidezInput("Story1", "X", 100.0),
            new RigidezInput("Story2", "X", 100.0),
            new RigidezInput("Story3", "X", 100.0),
            new RigidezInput("Story4", "X", 100.0),
        };
        var (r1a, r1b) = DetectorAutomatico.DetectarPisoFlexible(filas);
        Assert.Null(r1a);
        Assert.Null(r1b);
    }

    [Fact]
    public void PisoFlexible_regla_promedio_tres_superiores()
    {
        // Prom(sup3) = (100+100+100)/3 = 100; piso 1 con K=50 → 50/100 = 0.5 < 0.80 → 1aA (y < 0.70 → 1bA)
        var filas = new[]
        {
            new RigidezInput("Story1", "X", 50.0),
            new RigidezInput("Story2", "X", 100.0),
            new RigidezInput("Story3", "X", 100.0),
            new RigidezInput("Story4", "X", 100.0),
        };
        var (r1a, r1b) = DetectorAutomatico.DetectarPisoFlexible(filas);
        Assert.NotNull(r1a);
        Assert.NotNull(r1b);
        Assert.Equal("Story1", r1a!.Evaluacion.Piso);
    }

    [Fact]
    public void PisoFlexible_separa_direcciones_X_e_Y()
    {
        // X cumple uniforme, Y tiene piso flexible en Story1.
        var filas = new[]
        {
            new RigidezInput("Story1", "X", 100.0),
            new RigidezInput("Story2", "X", 100.0),
            new RigidezInput("Story1", "Y", 30.0),
            new RigidezInput("Story2", "Y", 100.0),
        };
        var (r1a, _) = DetectorAutomatico.DetectarPisoFlexible(filas);
        Assert.NotNull(r1a);
        Assert.Equal("Y", r1a!.Detalles[0].Direccion);
    }

    // ---------- Masa 2A ----------
    [Fact]
    public void Masa_2A_marca_piso_intermedio_mas_pesado_que_adyacentes()
    {
        var masas = new[]
        {
            new MasaInput("Story1", 100),
            new MasaInput("Story2", 200),  // > 1.5 · 100
            new MasaInput("Story3", 100),
        };
        var r = DetectorAutomatico.DetectarMasaDispar(masas);
        Assert.NotNull(r);
        Assert.Contains(r!.Detalles, d => d.Piso == "Story2");
    }

    [Fact]
    public void Masa_2A_excepcion_cubierta_liviana_no_marca()
    {
        // Cubierta con masa pequeña: no se evalúa aunque superase un m > 1.5·m_adyacente hipotético.
        var masas = new[]
        {
            new MasaInput("Story1", 100),
            new MasaInput("Story2", 100),
            new MasaInput("Cubierta", 20),   // mucho menor → excepción
        };
        var r = DetectorAutomatico.DetectarMasaDispar(masas);
        Assert.Null(r);
    }

    [Fact]
    public void Masa_2A_distribucion_regular_no_marca()
    {
        var masas = new[]
        {
            new MasaInput("Story1", 100),
            new MasaInput("Story2", 110),
            new MasaInput("Story3", 90),
        };
        var r = DetectorAutomatico.DetectarMasaDispar(masas);
        Assert.Null(r);
    }

    // ---------- Integración con el motor de φ ----------
    [Fact]
    public void Motor_phi_combina_detecciones_automaticas_y_manuales()
    {
        var torsionales = DetectorAutomatico.DetectarTorsionales(new[]
        {
            new DriftInput("Story1", "X", 1.55),  // dispara 1bP
        });
        var evalAuto = new[] { torsionales.Irreg1aP!.Evaluacion, torsionales.Irreg1bP!.Evaluacion };
        var evalManual = new[]
        {
            new EvaluacionIrregularidad(Irregularidades.Definicion(CodigoIrregularidad.Irreg_4P), true),
        };
        var r = Irregularidades.Calcular(evalAuto.Concat(evalManual), R0: 7.0);
        // 1aP (0.9), 1bP (0.8), 4P (0.8) → mínimo 0.8
        Assert.Equal(0.8, r.PhiP, 6);
        Assert.True(r.EsIrregular);
    }
}
