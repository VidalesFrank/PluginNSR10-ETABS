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
}
