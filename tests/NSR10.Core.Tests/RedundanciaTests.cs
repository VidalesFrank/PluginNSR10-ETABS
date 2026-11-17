using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

public class RedundanciaTests
{
    // ---------- Detector automático ----------

    [Fact]
    public void Un_elemento_sobre_35_por_ciento_dispara_la_irregularidad()
    {
        // 3 elementos: uno toma 40 % del V basal → > 35 %.
        var cortantes = new[]
        {
            new CortanteElementoInput("P1", "Pier",    "X", 400),  // 40 %
            new CortanteElementoInput("C1", "Columna", "X", 300),  // 30 %
            new CortanteElementoInput("C2", "Columna", "X", 300),  // 30 %
        };
        var r = DetectorAutomatico.DetectarAusenciaRedundancia(cortantes);
        Assert.NotNull(r);
        Assert.Single(r!.Detalles);
        Assert.Equal("P1", r.Detalles[0].Piso);
        Assert.Equal(0.40, r.Detalles[0].Valor, 3);
    }

    [Fact]
    public void Ningun_elemento_sobre_umbral_no_marca()
    {
        var cortantes = new[]
        {
            new CortanteElementoInput("P1", "Pier",    "X", 340),  // 34 %
            new CortanteElementoInput("C1", "Columna", "X", 330),
            new CortanteElementoInput("C2", "Columna", "X", 330),
        };
        var r = DetectorAutomatico.DetectarAusenciaRedundancia(cortantes);
        Assert.Null(r);
    }

    [Fact]
    public void Evalua_cada_direccion_por_separado()
    {
        // En X todos cerca de 33 %. En Y, un pier concentra 50 %. Debe marcar solo en Y.
        var cortantes = new[]
        {
            new CortanteElementoInput("C1", "Columna", "X", 333),
            new CortanteElementoInput("C2", "Columna", "X", 333),
            new CortanteElementoInput("C3", "Columna", "X", 334),
            new CortanteElementoInput("P1", "Pier",    "Y", 500),  // 50 %
            new CortanteElementoInput("C1", "Columna", "Y", 250),
            new CortanteElementoInput("C2", "Columna", "Y", 250),
        };
        var r = DetectorAutomatico.DetectarAusenciaRedundancia(cortantes);
        Assert.NotNull(r);
        Assert.Single(r!.Detalles);
        Assert.Equal("Y", r.Detalles[0].Direccion);
    }

    [Fact]
    public void Toma_valor_absoluto_del_cortante()
    {
        var cortantes = new[]
        {
            new CortanteElementoInput("P1", "Pier",    "X", -400),
            new CortanteElementoInput("C1", "Columna", "X", 300),
            new CortanteElementoInput("C2", "Columna", "X", -300),
        };
        var r = DetectorAutomatico.DetectarAusenciaRedundancia(cortantes);
        Assert.NotNull(r);
        Assert.Equal(0.40, r!.Detalles[0].Valor, 3);
    }

    [Fact]
    public void Umbral_configurable()
    {
        // Elemento con 32 %: no dispara con 35 %, sí con 30 %.
        var cortantes = new[]
        {
            new CortanteElementoInput("P1", "Pier",    "X", 320),
            new CortanteElementoInput("C1", "Columna", "X", 340),
            new CortanteElementoInput("C2", "Columna", "X", 340),
        };
        Assert.Null(DetectorAutomatico.DetectarAusenciaRedundancia(cortantes, 0.35));

        // Con umbral 30 %, el pier y las columnas (todos > 30 %) disparan.
        var r = DetectorAutomatico.DetectarAusenciaRedundancia(cortantes, 0.30);
        Assert.NotNull(r);
        Assert.Equal(3, r!.Detalles.Count);
    }

    [Fact]
    public void Lista_vacia_devuelve_null()
    {
        var r = DetectorAutomatico.DetectarAusenciaRedundancia(Array.Empty<CortanteElementoInput>());
        Assert.Null(r);
    }

    // ---------- Integración con el motor de φ ----------

    [Fact]
    public void AusenciaRedundancia_sola_vuelve_la_estructura_irregular_y_baja_phi_r_a_0_75()
    {
        var evaluaciones = new[]
        {
            new EvaluacionIrregularidad(
                Irregularidades.Definicion(CodigoIrregularidad.AusenciaRedundancia), Presente: true),
        };
        var r = Irregularidades.Calcular(evaluaciones, R0: 7.0);
        Assert.Equal(1.0, r.PhiP);
        Assert.Equal(1.0, r.PhiA);
        Assert.Equal(0.75, r.PhiR);
        Assert.Equal(7.0 * 0.75, r.R, 6);
        // Bug histórico: antes de este arreglo, esIrregular ignoraba φr.
        Assert.True(r.EsIrregular, "Ausencia de redundancia debe marcar la estructura como irregular (ajuste 90 %)");
    }

    [Fact]
    public void Sin_ninguna_irregularidad_phi_r_es_1_0_y_estructura_regular()
    {
        var r = Irregularidades.Calcular(Array.Empty<EvaluacionIrregularidad>(), R0: 7.0);
        Assert.Equal(1.0, r.PhiR);
        Assert.Equal(7.0, r.R, 6);
        Assert.False(r.EsIrregular);
    }

    [Fact]
    public void AusenciaRedundancia_pasa_a_Auto_en_el_catalogo()
    {
        var def = Irregularidades.Definicion(CodigoIrregularidad.AusenciaRedundancia);
        Assert.Equal(ModoDeteccion.Auto, def.Modo);
        Assert.Equal(0.75, def.Phi);
    }
}
