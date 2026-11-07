using NSR10.Core;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Escritor del ajuste dinámico A.5.4.5. ÚNICA capa que escribe en el modelo.
///
/// Garantías (reglas del PROMPT):
///  - Nunca modifica sin respaldar primero el .EDB.
///  - Nunca borra archivos del usuario.
///  - Idempotente: si corre dos veces sobre un modelo ya ajustado, no hace nada.
///  - Si un caso RS tiene cargas en U1 y U2 simultáneamente, se escalan todas con
///    el mismo factor y se emite advertencia.</summary>
public sealed class AjusteWriter
{
    private readonly EtabsSession _sesion;
    private readonly AnalisisReader _analisis;
    private readonly CasosReader _casos;

    public AjusteWriter(EtabsSession sesion, AnalisisReader analisis, CasosReader casos)
    {
        _sesion = sesion;
        _analisis = analisis;
        _casos = casos;
    }

    /// <summary>Aplica el ajuste solo si al menos una dirección requiere incremento
    /// (factor &gt; 1). Si no, devuelve el resumen con la info de reducción posible y
    /// <see cref="ResumenAjuste.SeAplicoEscritura"/> = false.</summary>
    public ResumenAjuste AplicarIncremento(SolicitudAjuste solicitud)
        => Aplicar(solicitud, modo: ModoAjuste.SoloIncremento);

    /// <summary>Aplica una reducción de SF cuando el dinámico supera el objetivo. El
    /// usuario debe invocar este método EXPLÍCITAMENTE; no se dispara automáticamente
    /// desde el flujo de ajuste normal.</summary>
    public ResumenAjuste AplicarReduccion(SolicitudAjuste solicitud)
        => Aplicar(solicitud, modo: ModoAjuste.SoloReduccion);

    private enum ModoAjuste { SoloIncremento, SoloReduccion }

    private ResumenAjuste Aplicar(SolicitudAjuste s, ModoAjuste modo)
    {
        // 1. Leer V_din actual con el Adapter.
        var vdinX = _analisis.GetReaccionBase(s.CasoRsX).FxKn;
        var vdinY = _analisis.GetReaccionBase(s.CasoRsY).FyKn;

        // 2. Calcular factores con el Core.
        var calculo = AjusteDinamico.Calcular(
            vsXkn: s.VsXKn, vdinXkn: vdinX,
            vsYkn: s.VsYKn, vdinYkn: vdinY,
            esIrregular: s.EsIrregular,
            tolerancia: s.Tolerancia);

        // 3. Decidir si hay que escribir.
        bool esIncremento = modo == ModoAjuste.SoloIncremento;
        bool aplicaX = esIncremento ? calculo.X.RequiereIncremento : !calculo.X.RequiereIncremento && calculo.X.Factor < 1.0;
        bool aplicaY = esIncremento ? calculo.Y.RequiereIncremento : !calculo.Y.RequiereIncremento && calculo.Y.Factor < 1.0;
        if (!aplicaX && !aplicaY)
        {
            return new ResumenAjuste(
                Calculo: calculo,
                SeAplicoEscritura: false,
                RutaRespaldoEdb: null,
                CasosModificados: Array.Empty<CasoAjustado>(),
                VdinXKnDespues: null,
                VdinYKnDespues: null,
                Advertencias: Array.Empty<string>());
        }

        // 4. Construir factores a aplicar en cada caso (idempotencia: si una dirección
        // ya cumple, su factor queda en 1.0).
        double factorX = aplicaX ? AjusteDinamico.FactorAplicado(calculo.X, s.Tolerancia) : 1.0;
        double factorY = aplicaY ? AjusteDinamico.FactorAplicado(calculo.Y, s.Tolerancia) : 1.0;
        var factoresPorCaso = EscaladoSf.ConstruirFactoresPorCaso(
            s.CasoRsX, factorX, s.CasoRsY, factorY);

        // 5. Validar que el modelo tenga ruta (sin ruta no puedo respaldar).
        string ruta = _sesion.GetRutaModelo();
        if (string.IsNullOrWhiteSpace(ruta))
            throw new InvalidOperationException(
                "El modelo no está guardado en disco. Guárdalo antes de aplicar el ajuste " +
                "(File → Save) para que el plugin pueda crear el respaldo .EDB.");

        // 6. Guardar en la ruta actual para asegurar que el respaldo refleja el estado reciente.
        Check.Ok(_sesion.Modelo.File.Save(ruta), $"File.Save({ruta})");

        // 7. Respaldar .EDB.
        string respaldo = Respaldar(ruta);

        // 8. Desbloquear el modelo (ETABS borra los resultados; es inevitable).
        Check.Ok(_sesion.Modelo.SetModelIsLocked(false), "SetModelIsLocked(false)");

        // 9. Escalar los SF de cada caso.
        var advertencias = new List<string>();
        var modificados = new List<CasoAjustado>();
        foreach (var kv in factoresPorCaso)
        {
            string nombreCaso = kv.Key;
            double factor = kv.Value;
            if (Math.Abs(factor - 1.0) < 1e-9) continue; // nada que hacer para este caso

            var cargasActuales = LeerCargasEspectrales(nombreCaso);
            var (escaladas, tieneAmbas) = EscaladoSf.Escalar(cargasActuales, factor);

            EscribirCargasEspectrales(nombreCaso, escaladas);

            if (tieneAmbas)
                advertencias.Add(
                    $"El caso '{nombreCaso}' tiene cargas en U1 y U2 simultáneamente. " +
                    $"Se escalaron todas con el mismo factor {factor:F6}.");

            modificados.Add(new CasoAjustado(nombreCaso, factor, escaladas, tieneAmbas));
        }

        // 10. Guardar los cambios antes de correr (el usuario podría cerrar ETABS aquí).
        Check.Ok(_sesion.Modelo.File.Save(ruta), $"File.Save({ruta}) tras SetLoads");

        // 11. Re-analizar.
        Check.Ok(_sesion.Modelo.Analyze.RunAnalysis(), "Analyze.RunAnalysis");

        // 12. Verificar que los casos RS finalizaron OK y leer el nuevo V_din.
        var statusMap = GetStatusCasos();
        if (statusMap.TryGetValue(s.CasoRsX, out int stX) && stX != 4)
            advertencias.Add($"El caso '{s.CasoRsX}' no terminó con status 'Finished' (status={stX}).");
        if (statusMap.TryGetValue(s.CasoRsY, out int stY) && stY != 4)
            advertencias.Add($"El caso '{s.CasoRsY}' no terminó con status 'Finished' (status={stY}).");

        double vdinXNuevo = _analisis.GetReaccionBase(s.CasoRsX).FxKn;
        double vdinYNuevo = _analisis.GetReaccionBase(s.CasoRsY).FyKn;

        // 13. Verificación final del objetivo A.5.4.5.
        double objetivoX = calculo.X.VObjetivoKn;
        double objetivoY = calculo.Y.VObjetivoKn;
        if (aplicaX && vdinXNuevo + 1e-6 < objetivoX)
            advertencias.Add(
                $"Después del ajuste, |V_din X| = {vdinXNuevo:F2} kN sigue por debajo de " +
                $"{calculo.X.PorcentajeObjetivo:P0}·Vs = {objetivoX:F2} kN.");
        if (aplicaY && vdinYNuevo + 1e-6 < objetivoY)
            advertencias.Add(
                $"Después del ajuste, |V_din Y| = {vdinYNuevo:F2} kN sigue por debajo de " +
                $"{calculo.Y.PorcentajeObjetivo:P0}·Vs = {objetivoY:F2} kN.");

        return new ResumenAjuste(
            Calculo: calculo,
            SeAplicoEscritura: true,
            RutaRespaldoEdb: respaldo,
            CasosModificados: modificados,
            VdinXKnDespues: vdinXNuevo,
            VdinYKnDespues: vdinYNuevo,
            Advertencias: advertencias);
    }

    /// <summary>Copia el .EDB original a &lt;nombre&gt;_preAjusteNSR10_&lt;yyyyMMdd_HHmmss&gt;.EDB
    /// en la misma carpeta. Nunca sobrescribe.</summary>
    private static string Respaldar(string rutaOriginal)
    {
        string dir = Path.GetDirectoryName(rutaOriginal)
            ?? throw new InvalidOperationException($"No se pudo determinar la carpeta de '{rutaOriginal}'.");
        string nombre = Path.GetFileNameWithoutExtension(rutaOriginal);
        string ext = Path.GetExtension(rutaOriginal);
        string ts = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string destino = Path.Combine(dir, $"{nombre}_preAjusteNSR10_{ts}{ext}");
        // overwrite=false: si por alguna razón ya existe uno con el mismo timestamp, agregamos sufijo.
        if (File.Exists(destino))
        {
            string sufijo = Guid.NewGuid().ToString("N")[..6];
            destino = Path.Combine(dir, $"{nombre}_preAjusteNSR10_{ts}_{sufijo}{ext}");
        }
        File.Copy(rutaOriginal, destino, overwrite: false);
        return destino;
    }

    private IReadOnlyList<CargaEspectral> LeerCargasEspectrales(string caso)
    {
        int n = 0;
        string[] direcciones = Array.Empty<string>();
        string[] funciones = Array.Empty<string>();
        double[] factores = Array.Empty<double>();
        string[] csys = Array.Empty<string>();
        double[] angulos = Array.Empty<double>();
        Check.Ok(_sesion.Modelo.LoadCases.ResponseSpectrum.GetLoads(
            caso, ref n, ref direcciones, ref funciones, ref factores, ref csys, ref angulos),
            $"ResponseSpectrum.GetLoads({caso})");
        var list = new List<CargaEspectral>(n);
        for (int i = 0; i < n; i++)
            list.Add(new CargaEspectral(direcciones[i], funciones[i], factores[i], csys[i], angulos[i]));
        return list;
    }

    private void EscribirCargasEspectrales(string caso, IReadOnlyList<CargaEspectralEscalada> cargas)
    {
        int n = cargas.Count;
        var direcciones = cargas.Select(c => c.Direccion).ToArray();
        var funciones = cargas.Select(c => c.Funcion).ToArray();
        var sfs = cargas.Select(c => c.SFDespues).ToArray();
        var csys = cargas.Select(c => c.Csys).ToArray();
        var angulos = cargas.Select(c => c.Angulo).ToArray();
        Check.Ok(_sesion.Modelo.LoadCases.ResponseSpectrum.SetLoads(
            caso, n, ref direcciones, ref funciones, ref sfs, ref csys, ref angulos),
            $"ResponseSpectrum.SetLoads({caso})");
    }

    private IReadOnlyDictionary<string, int> GetStatusCasos()
    {
        int num = 0;
        string[] casos = Array.Empty<string>();
        int[] status = Array.Empty<int>();
        Check.Ok(_sesion.Modelo.Analyze.GetCaseStatus(ref num, ref casos, ref status),
            "Analyze.GetCaseStatus");
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < num; i++) map[casos[i]] = status[i];
        return map;
    }
}
