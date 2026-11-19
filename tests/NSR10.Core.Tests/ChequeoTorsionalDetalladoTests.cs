using NSR10.Core;
using NSR10.Core.Modelos;

namespace NSR10.Core.Tests;

public class ChequeoTorsionalDetalladoTests
{
    // Planta rectangular 10 m × 20 m con 4 columnas en las esquinas.
    // Esquinas (X, Y):
    //   C1: (0, 0)     C2: (10, 0)     C3: (0, 20)     C4: (10, 20)
    //
    // Sismo X (desplazamientos UX):
    //   δ en el lado Y=0:  C1=10 mm, C2=10 mm  → promedio 10
    //   δ en el lado Y=20: C3=15 mm, C4=15 mm  → promedio 15 (torsión)
    //   δmax = 15, δprom_global = 12.5 → razón = 1.20 (justo en el umbral)
    private static JointDespl[] Planta4Esquinas_SismoX(
        double dY0, double dY20)
        => new[]
        {
            new JointDespl("Story1", "X", "C1", 0,  0,  dY0),
            new JointDespl("Story1", "X", "C2", 10, 0,  dY0),
            new JointDespl("Story1", "X", "C3", 0,  20, dY20),
            new JointDespl("Story1", "X", "C4", 10, 20, dY20),
        };

    [Fact]
    public void Razon_sobre_cuatro_esquinas_es_max_sobre_promedio()
    {
        var joints = Planta4Esquinas_SismoX(dY0: 10, dY20: 15);
        var razones = ChequeoTorsionalDetallado.CalcularRazones(joints);
        Assert.Single(razones);
        var r = razones[0];
        Assert.Equal("Story1", r.Piso);
        Assert.Equal("X", r.Direccion);
        // max = 15, prom = (10+10+15+15)/4 = 12.5 → 15/12.5 = 1.20
        Assert.Equal(1.20, r.RazonMaxSobrePromedio, 3);
        Assert.Equal(4, r.JointsUsados.Count);
        Assert.Contains(r.JointMaximo.JointId, new[] { "C3", "C4" });
    }

    [Fact]
    public void Planta_simetrica_da_razon_cercana_a_1()
    {
        var joints = Planta4Esquinas_SismoX(dY0: 10, dY20: 10);
        var razones = ChequeoTorsionalDetallado.CalcularRazones(joints);
        Assert.Equal(1.0, razones[0].RazonMaxSobrePromedio, 3);
    }

    [Fact]
    public void Razon_1_55_alimenta_detector_y_dispara_1bP()
    {
        // δ_Y=0 = 10, δ_Y=20 = 20 → prom = 15, max = 20 → razón = 1.333 (no llega a 1.4)
        // Ajustamos: δ_Y=20 = 25 → prom = 17.5, max = 25 → razón = 1.428 (sí llega a 1.4)
        var joints = Planta4Esquinas_SismoX(dY0: 10, dY20: 25);
        var razones = ChequeoTorsionalDetallado.CalcularRazones(joints);
        Assert.True(razones[0].RazonMaxSobrePromedio > 1.4);

        var drifts = ChequeoTorsionalDetallado.ADriftInputs(razones);
        var (r1a, r1b) = DetectorAutomatico.DetectarTorsionales(drifts);
        Assert.NotNull(r1a);
        Assert.NotNull(r1b);
    }

    [Fact]
    public void Razon_toma_valor_absoluto_del_desplazamiento()
    {
        // Sismo estático puede dar un extremo con desplazamiento positivo y el otro
        // con negativo si se mira respecto a una referencia. La razón debe usar
        // magnitudes, no signo.
        var joints = new[]
        {
            new JointDespl("Story1", "X", "A", 0,  0,  -10),
            new JointDespl("Story1", "X", "B", 10, 0,  -10),
            new JointDespl("Story1", "X", "C", 0,  20,  15),
            new JointDespl("Story1", "X", "D", 10, 20,  15),
        };
        var r = ChequeoTorsionalDetallado.CalcularRazones(joints)[0];
        Assert.Equal(1.20, r.RazonMaxSobrePromedio, 3);
    }

    [Fact]
    public void Un_solo_joint_en_el_grupo_da_razon_1()
    {
        var joints = new[] { new JointDespl("Story1", "X", "A", 0, 0, 10) };
        var r = ChequeoTorsionalDetallado.CalcularRazones(joints)[0];
        Assert.Equal(1.0, r.RazonMaxSobrePromedio);
    }

    [Fact]
    public void Separa_grupos_por_piso_y_direccion()
    {
        var joints = new[]
        {
            new JointDespl("Story1", "X", "A", 0,  0, 10),
            new JointDespl("Story1", "X", "B", 0, 20, 12),
            new JointDespl("Story1", "Y", "A", 0,  0, 8),
            new JointDespl("Story1", "Y", "B", 20, 0, 10),
            new JointDespl("Story2", "X", "A", 0,  0, 5),
            new JointDespl("Story2", "X", "B", 0, 20, 7),
        };
        var razones = ChequeoTorsionalDetallado.CalcularRazones(joints);
        Assert.Equal(3, razones.Count);
        Assert.Contains(razones, r => r.Piso == "Story1" && r.Direccion == "X");
        Assert.Contains(razones, r => r.Piso == "Story1" && r.Direccion == "Y");
        Assert.Contains(razones, r => r.Piso == "Story2" && r.Direccion == "X");
    }

    // ---------- SeleccionarExtremos ----------

    [Fact]
    public void SeleccionarExtremos_sismoX_toma_joints_de_bordes_norte_y_sur()
    {
        // Sismo X → extremos perpendiculares son los bordes en Y (norte y sur).
        // Columnas intermedias en Y=10 no deberían entrar.
        var joints = new[]
        {
            new JointDespl("Story1", "X", "C1", 0,  0,  10),   // sur
            new JointDespl("Story1", "X", "C2", 10, 0,  10),   // sur
            new JointDespl("Story1", "X", "C3", 5, 10,  12),   // centro (no es extremo)
            new JointDespl("Story1", "X", "C4", 0,  20, 15),   // norte
            new JointDespl("Story1", "X", "C5", 10, 20, 15),   // norte
        };
        var seleccion = ChequeoTorsionalDetallado.SeleccionarExtremos(joints);
        Assert.Equal(4, seleccion.Count);
        Assert.DoesNotContain(seleccion, j => j.JointId == "C3");
    }

    [Fact]
    public void SeleccionarExtremos_sismoY_toma_joints_de_bordes_este_y_oeste()
    {
        var joints = new[]
        {
            new JointDespl("Story1", "Y", "C1", 0,  0,  10),
            new JointDespl("Story1", "Y", "C2", 5,  0,  12),   // centro
            new JointDespl("Story1", "Y", "C3", 10, 0,  15),
            new JointDespl("Story1", "Y", "C4", 0,  20, 10),
            new JointDespl("Story1", "Y", "C5", 10, 20, 15),
        };
        var seleccion = ChequeoTorsionalDetallado.SeleccionarExtremos(joints);
        Assert.DoesNotContain(seleccion, j => j.JointId == "C2");
        Assert.Equal(4, seleccion.Count);
    }

    [Fact]
    public void SeleccionarExtremos_degenerado_devuelve_min_y_max_literales()
    {
        // Planta de 0.3 m (más pequeña que la tolerancia por defecto): el filtro atraparía
        // todos los joints. La heurística cae a min/max literales.
        var joints = new[]
        {
            new JointDespl("Story1", "X", "A", 0, 0,   10),
            new JointDespl("Story1", "X", "B", 0, 0.1, 10),
            new JointDespl("Story1", "X", "C", 0, 0.3, 12),
        };
        var seleccion = ChequeoTorsionalDetallado.SeleccionarExtremos(joints);
        Assert.Equal(2, seleccion.Count);
    }

    // ---------- CalcularRazonesPorPares (metodología NSR-10 A.3.3.1.1 estricta) ----------
    //
    // Edificio rectangular 10 m × 20 m. Las 4 esquinas se llaman C1..C4 y las columnas
    // interiores C5..C7. En el chequeo por pares SOLO cuentan las esquinas; los interiores
    // deben ser ignorados aunque aparezcan con derivas grandes.
    //
    //   C3 (0,20) -------- C4 (10,20)
    //       |                |
    //       |   C7 (5,10)    |      <- joint interior intencionalmente con δ grande
    //       |                |
    //   C1 (0,0)  -------- C2 (10,0)

    [Fact]
    public void PorPares_planta_simetrica_da_razon_1()
    {
        var derivas = new[]
        {
            new JointDespl("Story1", "X", "C1", 0,  0,  10),
            new JointDespl("Story1", "X", "C2", 10, 0,  10),
            new JointDespl("Story1", "X", "C3", 0,  20, 10),
            new JointDespl("Story1", "X", "C4", 10, 20, 10),
        };
        var r = ChequeoTorsionalDetallado.CalcularRazonesPorPares(
            new[] { "C1", "C2", "C3", "C4" }, derivas)[0];
        Assert.Equal(1.0, r.Razon, 3);
        Assert.Equal(10, r.DeltaMax, 3);
        Assert.Equal(10, r.DeltaProm, 3);
    }

    [Fact]
    public void PorPares_torsion_moderada_dispara_1aP_pero_no_1bP()
    {
        // Lado Y=0: prom = 10; Lado Y=20: prom = 14. Razón = 14 / 12 = 1.167. No dispara.
        // Subimos: Lado Y=20: prom = 16. Razón = 16 / 13 = 1.231. Dispara 1aP (>1.2) no 1bP.
        var derivas = new[]
        {
            new JointDespl("Story1", "X", "C1", 0,  0,  10),
            new JointDespl("Story1", "X", "C2", 10, 0,  10),
            new JointDespl("Story1", "X", "C3", 0,  20, 16),
            new JointDespl("Story1", "X", "C4", 10, 20, 16),
        };
        var r = ChequeoTorsionalDetallado.CalcularRazonesPorPares(
            new[] { "C1", "C2", "C3", "C4" }, derivas)[0];
        Assert.InRange(r.Razon, 1.20, 1.40);

        var (r1a, r1b) = DetectorAutomatico.DetectarTorsionales(
            ChequeoTorsionalDetallado.ADriftInputs(new[] { r }));
        Assert.NotNull(r1a);
        Assert.Null(r1b);
    }

    [Fact]
    public void PorPares_torsion_severa_dispara_1aP_y_1bP()
    {
        // Lado Y=0: 10; Lado Y=20: 25. Razón = 25 / 17.5 = 1.428.
        var derivas = new[]
        {
            new JointDespl("Story1", "X", "C1", 0,  0,  10),
            new JointDespl("Story1", "X", "C2", 10, 0,  10),
            new JointDespl("Story1", "X", "C3", 0,  20, 25),
            new JointDespl("Story1", "X", "C4", 10, 20, 25),
        };
        var r = ChequeoTorsionalDetallado.CalcularRazonesPorPares(
            new[] { "C1", "C2", "C3", "C4" }, derivas)[0];
        Assert.True(r.Razon > 1.4);

        var (r1a, r1b) = DetectorAutomatico.DetectarTorsionales(
            ChequeoTorsionalDetallado.ADriftInputs(new[] { r }));
        Assert.NotNull(r1a);
        Assert.NotNull(r1b);
    }

    [Fact]
    public void PorPares_ignora_joints_interiores_aunque_tengan_desplazamiento_grande()
    {
        // Las 4 esquinas son simétricas (razón 1.0). Un joint interior con δ enorme
        // NO debe ensuciar el cálculo cuando se lista solo las esquinas como input.
        var derivas = new[]
        {
            new JointDespl("Story1", "X", "C1", 0,  0,  10),
            new JointDespl("Story1", "X", "C2", 10, 0,  10),
            new JointDespl("Story1", "X", "C3", 0,  20, 10),
            new JointDespl("Story1", "X", "C4", 10, 20, 10),
            new JointDespl("Story1", "X", "C7", 5, 10,  50),  // interior "ruidoso"
        };
        var r = ChequeoTorsionalDetallado.CalcularRazonesPorPares(
            new[] { "C1", "C2", "C3", "C4" }, derivas)[0];
        Assert.Equal(1.0, r.Razon, 3);
        Assert.Equal(4, r.LadoA.Joints.Count + r.LadoB.Joints.Count);
    }

    [Fact]
    public void PorPares_sismoY_agrupa_por_X_no_por_Y()
    {
        // Esquinas en (0,0) (10,0) (0,20) (10,20). Sismo Y → lados perpendiculares son
        // X=0 (joints C1, C3) y X=10 (joints C2, C4).
        //   Lado X=0:  prom(10, 10) = 10
        //   Lado X=10: prom(15, 15) = 15
        //   razón = 15 / 12.5 = 1.20
        var derivas = new[]
        {
            new JointDespl("Story1", "Y", "C1", 0,  0,  10),
            new JointDespl("Story1", "Y", "C2", 10, 0,  15),
            new JointDespl("Story1", "Y", "C3", 0,  20, 10),
            new JointDespl("Story1", "Y", "C4", 10, 20, 15),
        };
        var r = ChequeoTorsionalDetallado.CalcularRazonesPorPares(
            new[] { "C1", "C2", "C3", "C4" }, derivas)[0];
        Assert.Equal(1.20, r.Razon, 3);
        // Lado A (X=0) tiene C1 y C3; Lado B (X=10) tiene C2 y C4.
        Assert.Contains(r.LadoA.Joints, j => j.JointId == "C1");
        Assert.Contains(r.LadoA.Joints, j => j.JointId == "C3");
        Assert.Contains(r.LadoB.Joints, j => j.JointId == "C2");
        Assert.Contains(r.LadoB.Joints, j => j.JointId == "C4");
    }

    [Fact]
    public void PorPares_trabaja_con_valor_absoluto_del_desplazamiento()
    {
        var derivas = new[]
        {
            new JointDespl("Story1", "X", "C1", 0,  0,  -10),
            new JointDespl("Story1", "X", "C2", 10, 0,  -10),
            new JointDespl("Story1", "X", "C3", 0,  20,  15),
            new JointDespl("Story1", "X", "C4", 10, 20,  15),
        };
        var r = ChequeoTorsionalDetallado.CalcularRazonesPorPares(
            new[] { "C1", "C2", "C3", "C4" }, derivas)[0];
        Assert.Equal(1.20, r.Razon, 3);
    }

    [Fact]
    public void PorPares_consolida_multiples_filas_del_mismo_joint_usando_max_abs()
    {
        // JointDrifts suele devolver dos filas (Max/Min) por joint. Comprobamos que
        // tomamos el |δ| máximo, no el promedio.
        var derivas = new[]
        {
            // C1: max = 12
            new JointDespl("Story1", "X", "C1", 0,  0,  10),
            new JointDespl("Story1", "X", "C1", 0,  0, -12),
            new JointDespl("Story1", "X", "C2", 10, 0,  10),
            new JointDespl("Story1", "X", "C3", 0,  20, 10),
            new JointDespl("Story1", "X", "C4", 10, 20, 10),
        };
        var r = ChequeoTorsionalDetallado.CalcularRazonesPorPares(
            new[] { "C1", "C2", "C3", "C4" }, derivas)[0];
        // Lado Y=0: prom(12, 10) = 11.  Lado Y=20: prom(10, 10) = 10.  prom global = 10.5.
        Assert.Equal(11.0 / 10.5, r.Razon, 3);
    }

    [Fact]
    public void PorPares_omite_piso_si_falta_alguna_esquina()
    {
        var derivas = new[]
        {
            // Story1 completo
            new JointDespl("Story1", "X", "C1", 0,  0,  10),
            new JointDespl("Story1", "X", "C2", 10, 0,  10),
            new JointDespl("Story1", "X", "C3", 0,  20, 10),
            new JointDespl("Story1", "X", "C4", 10, 20, 10),
            // Story2 solo con 2 joints en el mismo lado (perpendicular degenera)
            new JointDespl("Story2", "X", "C1", 0,  0,  12),
            new JointDespl("Story2", "X", "C2", 10, 0,  12),
        };
        var razones = ChequeoTorsionalDetallado.CalcularRazonesPorPares(
            new[] { "C1", "C2", "C3", "C4" }, derivas);
        Assert.Single(razones);
        Assert.Equal("Story1", razones[0].Piso);
    }

    [Fact]
    public void PorPares_requiere_al_menos_dos_esquinas()
    {
        Assert.Throws<ArgumentException>(() =>
            ChequeoTorsionalDetallado.CalcularRazonesPorPares(
                new[] { "C1" }, Array.Empty<JointDespl>()));
    }
}
