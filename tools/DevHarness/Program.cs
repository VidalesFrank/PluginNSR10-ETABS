// DevHarness — Fase 2
//
// Se adjunta a una instancia de ETABS v23 abierta (vía cHelper.GetObject) y ejerce
// todos los readers del Adapter contra el modelo activo. Solo lectura.
//
// Uso:
//   1. Abrir ETABS v23 y cargar un modelo (preferiblemente analizado).
//   2. Ejecutar este .exe desde la consola del repo:
//        dotnet run --project tools/DevHarness -c Release
//      o directamente:
//        tools\DevHarness\bin\Release\net8.0-windows\DevHarness.exe

using System.Globalization;
using ETABSv1;
using NSR10.EtabsAdapter;

Console.OutputEncoding = System.Text.Encoding.UTF8;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine("=== NSR-10 ETABS DevHarness (Fase 2) ===\n");

cOAPI? etabs;
try
{
    cHelper helper = new Helper();
    etabs = helper.GetObject("CSI.ETABS.API.ETABSObject");
}
catch (Exception ex)
{
    Console.Error.WriteLine($"No se pudo adjuntar a ETABS: {ex.Message}");
    Console.Error.WriteLine("Verifica que ETABS v23 esté abierto con un modelo cargado.");
    return 1;
}

if (etabs is null)
{
    Console.Error.WriteLine("No hay una instancia de ETABS en ejecución.");
    return 1;
}

var sapModel = etabs.SapModel;
using var sesion = new EtabsSession(sapModel);

Seccion("MODELO");
Console.WriteLine($"  ETABS versión: {sesion.GetVersionEtabs()}");
Console.WriteLine($"  Ruta modelo:   {sesion.GetRutaModelo()}");
Console.WriteLine($"  Bloqueado:     {sesion.EstaBloqueado()}");
Console.WriteLine($"  Unid. previas: {sesion.UnidadesPrevias}");

Seccion("PISOS");
var pisos = new ModeloReader(sesion).ListarPisos();
Console.WriteLine($"  Total: {pisos.Count}");
foreach (var p in pisos)
    Console.WriteLine($"    {p.Nombre,-12} elev={p.Elevacion,8:F3}m  h={p.Altura,6:F3}m  master={p.EsMaestro}");

Seccion("CASOS Y PATRONES");
var casosReader = new CasosReader(sesion);
var casos = casosReader.ListarCasos();
Console.WriteLine($"  Casos: {casos.Count}");
foreach (var c in casos)
{
    Console.WriteLine($"    [{c.Tipo,-16}] {c.Nombre}  (api={c.TipoCrudoApi})");
    if (c.Cargas is null) continue;
    foreach (var l in c.Cargas)
        Console.WriteLine($"        · {l.Direccion} con función '{l.FuncionEspectral}' " +
                          $"SF={l.FactorEscala} CSys={l.SistemaCoord} ang={l.AnguloGrados}");
}
var patrones = casosReader.ListarPatronesSismicos();
Console.WriteLine($"  Patrones sísmicos (Quake): {patrones.Count}");
foreach (var pat in patrones)
    Console.WriteLine($"    {pat.Nombre}  código='{pat.Codigo}'");

Seccion("MODAL");
var analisis = new AnalisisReader(sesion);
if (!analisis.HayResultados())
{
    Console.WriteLine("  ⚠ El modelo no está analizado. Corre el análisis en ETABS para ver más datos.");
}
else
{
    var casoModal = casos.FirstOrDefault(c => c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.Modal);
    var modos = analisis.GetParticipacionesModales(casoModal?.Nombre);
    Console.WriteLine($"  Modos: {modos.Count}");
    foreach (var m in modos.Take(15))
        Console.WriteLine($"    #{m.NumeroModo,3} T={m.PeriodoS,7:F4}s " +
                          $"UX={m.UX,6:F3} UY={m.UY,6:F3} ΣUX={m.SumUX,6:F3} ΣUY={m.SumUY,6:F3}");
    if (modos.Count > 15) Console.WriteLine($"    ... (+{modos.Count - 15} más)");

    try
    {
        var (tx, ty) = analisis.GetPeriodosFundamentales(casoModal?.Nombre);
        Console.WriteLine($"  Fundamental X: {tx:F4} s");
        Console.WriteLine($"  Fundamental Y: {ty:F4} s");
    }
    catch (Exception ex) { Console.WriteLine($"  (No se pudo deducir fundamentales: {ex.Message})"); }
}

Seccion("CORTANTE RS EN LA BASE");
var casosRs = casos.Where(c => c.Tipo == NSR10.EtabsAdapter.Modelos.TipoCaso.Espectral).ToList();
if (casosRs.Count == 0)
{
    Console.WriteLine("  No hay casos de espectro de respuesta definidos.");
}
else if (!analisis.HayResultados())
{
    Console.WriteLine("  Modelo sin resultados; corre el análisis.");
}
else
{
    foreach (var c in casosRs)
    {
        try
        {
            var v = analisis.GetReaccionBase(c.Nombre);
            Console.WriteLine($"  {c.Nombre,-20} |FX|={v.FxKn,12:F2} kN   |FY|={v.FyKn,12:F2} kN   |FZ|={v.FzKn,12:F2} kN");
        }
        catch (Exception ex) { Console.WriteLine($"  {c.Nombre}: {ex.Message}"); }
    }
}

Seccion("TABLAS DE IRREGULARIDAD DISPONIBLES");
var tablas = new TablasIrregularidadReader(sesion);
Console.WriteLine($"  Max Over Avg Drifts: {tablas.GetMaxOverAvgDrifts().Count} filas");
Console.WriteLine($"  Story Stiffness:     {tablas.GetStoryStiffness().Count} filas");
Console.WriteLine($"  Mass Summary:        {tablas.GetMassSummaryByStory().Count} filas");

// Volcado opcional de una pocas filas de cada tabla, útil para verificar columnas:
var drifts = tablas.GetMaxOverAvgDrifts();
if (drifts.Count > 0)
{
    Console.WriteLine("  Muestra MaxOverAvgDrifts (primeras 6):");
    foreach (var d in drifts.Take(6))
        Console.WriteLine($"    {d.Piso,-10} {d.Caso,-15} {d.Direccion,-3} razon={d.Razon:F3}");
}

var stiff = tablas.GetStoryStiffness();
if (stiff.Count > 0)
{
    Console.WriteLine("  Muestra StoryStiffness (primeras 6):");
    foreach (var s in stiff.Take(6))
        Console.WriteLine($"    {s.Piso,-10} {s.Caso,-15} {s.Direccion,-3} K={s.RigidezKnPorM:E3} kN/m");
}

var masas = tablas.GetMassSummaryByStory();
if (masas.Count > 0)
{
    Console.WriteLine("  Muestra MassSummary (primeras 6):");
    foreach (var m in masas.Take(6))
        Console.WriteLine($"    {m.Piso,-10} mX={m.MasaXKg,10:F1} kg  mY={m.MasaYKg,10:F1} kg  mZ={m.MasaZKg,10:F1} kg");
    Console.WriteLine($"    (Masa total UX ~ {masas.Sum(m => m.MasaXKg):F1} kg)");
}

Console.WriteLine("\n=== Fin del diagnóstico. El Adapter funciona en modo solo-lectura. ===");
return 0;

static void Seccion(string titulo) => Console.WriteLine($"\n--- {titulo} ---");
