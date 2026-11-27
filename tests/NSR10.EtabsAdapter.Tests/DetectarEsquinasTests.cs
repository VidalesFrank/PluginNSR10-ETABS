using NSR10.EtabsAdapter;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter.Tests;

/// <summary>Tests de <see cref="ElementosVerticalesReader.DetectarEsquinas"/>, la
/// heurística que propone las 4 esquinas del edificio para el chequeo torsional por
/// pares (NSR-10 A.3.3.1.1). El llamador pre-filtra los joints al piso objetivo
/// (típicamente el primer piso aéreo).</summary>
public class DetectarEsquinasTests
{
    private static JointVertical J(string name, double x, double y,
        bool enCol = true, bool enMuro = false, double z = 0, string story = "Story1",
        string? label = null)
        => new(name, label ?? name, story, x, y, z, enCol, enMuro);

    [Fact]
    public void Devuelve_4_esquinas_para_planta_rectangular_simple()
    {
        // 4 columnas en las 4 esquinas de 10x20 + 2 interiores.
        var pool = new[]
        {
            J("C1", 0, 0),
            J("C2", 10, 0),
            J("C3", 0, 20),
            J("C4", 10, 20),
            J("I1", 5, 10),
            J("I2", 5, 5),
        };
        var r = ElementosVerticalesReader.DetectarEsquinas(pool);
        Assert.Equal(4, r.JointIds.Count);
        Assert.Contains("C1", r.JointIds);
        Assert.Contains("C2", r.JointIds);
        Assert.Contains("C3", r.JointIds);
        Assert.Contains("C4", r.JointIds);
        Assert.True(r.SoloColumnas);
    }

    [Fact]
    public void Prioriza_columnas_sobre_joints_de_muro()
    {
        // Las columnas están EXACTO en las esquinas; los joints de muro están
        // ligeramente adentro. Sin prioridad, el muro intermedio ganaría a la columna
        // real. Con prioridad, las 4 columnas siempre se escogen.
        var pool = new[]
        {
            J("C1", 0,  0,  enCol: true,  enMuro: false),
            J("C2", 10, 0,  enCol: true,  enMuro: false),
            J("C3", 0,  20, enCol: true,  enMuro: false),
            J("C4", 10, 20, enCol: true,  enMuro: false),
            J("M1", 0.1, 0.1, enCol: false, enMuro: true),
            J("M2", 0.2, 0.2, enCol: false, enMuro: true),
        };
        var r = ElementosVerticalesReader.DetectarEsquinas(pool);
        Assert.DoesNotContain("M1", r.JointIds);
        Assert.DoesNotContain("M2", r.JointIds);
        Assert.True(r.SoloColumnas);
        Assert.Equal(4, r.Candidatos); // el pool interno fue solo las 4 columnas
    }

    [Fact]
    public void Cae_a_pool_completo_si_hay_menos_de_4_columnas()
    {
        // Edificio con 3 columnas y un muro: no hay 4 columnas, así que incluimos
        // los joints de muro como candidatos.
        var pool = new[]
        {
            J("C1", 0,  0,  enCol: true,  enMuro: false),
            J("C2", 10, 0,  enCol: true,  enMuro: false),
            J("C3", 0,  20, enCol: true,  enMuro: false),
            J("M1", 10, 20, enCol: false, enMuro: true),
        };
        var r = ElementosVerticalesReader.DetectarEsquinas(pool);
        Assert.False(r.SoloColumnas);
        Assert.Contains("M1", r.JointIds);
    }

    [Fact]
    public void Reporta_distancias_a_bbox_para_diagnostico()
    {
        // Planta en "L": la esquina (10, 20) está en el vacío. El joint más cercano
        // es C3 en (0, 20); la distancia a esa esquina debería ser 10.
        var pool = new[]
        {
            J("C1", 0,  0),   // Xmin Ymin
            J("C2", 10, 0),   // Xmax Ymin
            J("C3", 0,  20),  // Xmin Ymax
            J("C4", 0,  10),  // columna interior
            J("C5", 5,  10),  // columna interior
        };
        var r = ElementosVerticalesReader.DetectarEsquinas(pool);
        Assert.Equal(4, r.DistanciasBbox.Count);
        // Las tres primeras esquinas coinciden exactamente con joints.
        Assert.Equal(0.0, r.DistanciasBbox[0], 3);
        Assert.Equal(0.0, r.DistanciasBbox[1], 3);
        Assert.Equal(0.0, r.DistanciasBbox[2], 3);
        // La cuarta (Xmax Ymax = 10, 20) queda huérfana — distancia > 0.
        Assert.True(r.DistanciasBbox[3] > 5);
    }

    [Fact]
    public void Lista_vacia_devuelve_resultado_vacio_sin_fallar()
    {
        var r = ElementosVerticalesReader.DetectarEsquinas(Array.Empty<JointVertical>());
        Assert.Empty(r.JointIds);
        Assert.Equal(0, r.Candidatos);
    }

    [Fact]
    public void Pool_con_4_o_menos_joints_se_devuelve_tal_cual()
    {
        var pool = new[] { J("C1", 0, 0), J("C2", 10, 0) };
        var r = ElementosVerticalesReader.DetectarEsquinas(pool);
        Assert.Equal(2, r.JointIds.Count);
        Assert.Empty(r.DistanciasBbox); // no se calcula bbox con tan pocas
    }

    [Fact]
    public void Deduplica_joints_cuando_bbox_colapsa_a_uno_solo()
    {
        // Planta estrecha: todas las esquinas de la bbox pueden mapear al mismo joint
        // extremo si hay pocos candidatos lejos de la línea.
        var pool = new[]
        {
            J("A", 0, 0),
            J("B", 1, 0),
            J("C", 2, 0),
            J("D", 3, 0),
            J("E", 4, 0),
        };
        var r = ElementosVerticalesReader.DetectarEsquinas(pool);
        // Solo 2 Xs distintos (0 y 4) → 2 esquinas únicas.
        Assert.True(r.JointIds.Count <= 2);
    }
}
