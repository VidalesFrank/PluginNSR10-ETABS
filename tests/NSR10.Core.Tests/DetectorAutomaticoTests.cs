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

    // Reproduce el falso positivo reportado por el usuario: el nivel base en Mass Summary
    // trae solo el peso propio de arranque de columnas y muros, así que el primer piso aéreo
    // queda > 1.5× esa masa. Sin exclusión del nivel base, el chequeo marca irregular.
    [Fact]
    public void Masa_2A_marca_irregular_cuando_nivel_base_tiene_masa_residual_y_no_se_excluye()
    {
        var masas = new[]
        {
            new MasaInput("Base",   15_000),   // solo arranque de columnas/muros
            new MasaInput("Story1", 500_000),  // primer piso real
            new MasaInput("Story2", 500_000),
            new MasaInput("Story3", 500_000),
        };
        var r = DetectorAutomatico.DetectarMasaDispar(masas);
        Assert.NotNull(r);  // falso positivo esperado si NO se excluye la base
        Assert.Contains(r!.Detalles, d => d.Piso == "Story1");
    }

    [Fact]
    public void Masa_2A_excluye_nivel_base_y_evita_falso_positivo()
    {
        var masas = new[]
        {
            new MasaInput("Base",   15_000),   // se excluye por pisoBase
            new MasaInput("Story1", 500_000),
            new MasaInput("Story2", 500_000),
            new MasaInput("Story3", 500_000),
        };
        var r = DetectorAutomatico.DetectarMasaDispar(masas, pisoBase: "Base");
        Assert.Null(r);  // ya no se marca irregular: la base no entra al chequeo A.3.3
    }

    [Fact]
    public void Masa_2A_sigue_marcando_piso_intermedio_aun_excluyendo_nivel_base()
    {
        var masas = new[]
        {
            new MasaInput("Base",   15_000),
            new MasaInput("Story1", 100),
            new MasaInput("Story2", 200),      // 2.0× adyacentes → debe marcar
            new MasaInput("Story3", 100),
        };
        var r = DetectorAutomatico.DetectarMasaDispar(masas, pisoBase: "Base");
        Assert.NotNull(r);
        Assert.Contains(r!.Detalles, d => d.Piso == "Story2");
        Assert.DoesNotContain(r.Detalles, d => d.Piso == "Base");
    }

    [Fact]
    public void Masa_2A_pisoBase_no_encontrado_no_filtra_silenciosamente()
    {
        // Si el nombre del piso base no coincide con ninguna fila, el detector NO debe
        // esconder data (preferimos falsos positivos antes que falsos negativos silenciosos).
        var masas = new[]
        {
            new MasaInput("Base",   15_000),
            new MasaInput("Story1", 500_000),
        };
        var r = DetectorAutomatico.DetectarMasaDispar(masas, pisoBase: "PisoInexistente");
        Assert.NotNull(r);  // se comporta como si no se hubiera pasado pisoBase
    }

    [Fact]
    public void PisoFlexible_excluye_nivel_base_al_evaluar_rigideces()
    {
        // Escenario donde la base entra al algoritmo: se reporta con rigidez menor al
        // primer piso aéreo (p. ej. por resortes de suelo flexibles o por geometría del
        // piso base modelado). Sin exclusión del nivel base, 'Base' saldría marcada como
        // piso flexible — algo que no tiene sentido normativo porque A.3.3 se evalúa para
        // la estructura SOBRE el nivel base.
        var filas = new[]
        {
            new RigidezInput("Base",   "X",  10_000.0),   // base flexible (modelada así)
            new RigidezInput("Story1", "X", 100_000.0),
            new RigidezInput("Story2", "X", 100_000.0),
            new RigidezInput("Story3", "X", 100_000.0),
        };
        var (r1aSin, r1bSin) = DetectorAutomatico.DetectarPisoFlexible(filas);
        Assert.NotNull(r1aSin);
        Assert.NotNull(r1bSin);
        Assert.Equal("Base", r1aSin!.Detalles[0].Piso);

        var (r1aCon, r1bCon) = DetectorAutomatico.DetectarPisoFlexible(filas, pisoBase: "Base");
        Assert.Null(r1aCon);
        Assert.Null(r1bCon);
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
