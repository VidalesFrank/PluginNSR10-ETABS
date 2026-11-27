using NSR10.EtabsAdapter.Api;

namespace NSR10.EtabsAdapter;

/// <summary>Envuelve <c>cDatabaseTables.GetTableForDisplayArray</c> con:
///  - Tolerancia a diferencias de nombre entre versiones (busca coincidencia por substring).
///  - Acceso tipado por nombre de columna, nunca por índice (los esquemas cambian).
/// Jamás escribe en el modelo.</summary>
public sealed class DatabaseTablesHelper
{
    private readonly EtabsSession _sesion;
    private IReadOnlyList<string>? _tablasDisponibles;

    public DatabaseTablesHelper(EtabsSession sesion) => _sesion = sesion;

    /// <summary>Lista las tablas disponibles en el modelo (vista para visualización).
    /// Resultado cacheado; llama a <see cref="InvalidarCache"/> tras un análisis para
    /// refrescar la lista con las tablas de resultados.</summary>
    public IReadOnlyList<string> ListarTablasDisponibles()
    {
        if (_tablasDisponibles is not null) return _tablasDisponibles;

        int num = 0;
        string[] claves = Array.Empty<string>();
        string[] nombres = Array.Empty<string>();
        int[] importancia = Array.Empty<int>();
        Check.Ok(_sesion.Modelo.DatabaseTables.GetAvailableTables(
            ref num, ref claves, ref nombres, ref importancia),
            "DatabaseTables.GetAvailableTables");

        _tablasDisponibles = claves.ToList();
        return _tablasDisponibles;
    }

    /// <summary>Fuerza un re-listado de tablas la próxima vez. Llamar después de correr el
    /// análisis o de modificar el modelo, porque el set de tablas disponibles cambia.</summary>
    public void InvalidarCache() => _tablasDisponibles = null;

    /// <summary>Selecciona SOLO <paramref name="nombre"/> como caso o combo que debe
    /// aparecer en las tablas que devuelve <see cref="LeerTabla"/>. CRÍTICO: esto es un
    /// flujo SEPARADO del <c>Results.Setup.SetCaseSelectedForOutput</c>. Las tablas de
    /// <c>DatabaseTables</c> dependen de <c>SetLoadCases/CombinationsSelectedForDisplay</c>
    /// — sin esto, un combo recién elegido devuelve 0 filas.</summary>
    public void SeleccionarParaDisplay(string nombre, bool esCombinacion)
    {
        if (string.IsNullOrEmpty(nombre)) return;
        try
        {
            string[] arr = new[] { nombre };
            if (esCombinacion)
                _sesion.Modelo.DatabaseTables.SetLoadCombinationsSelectedForDisplay(ref arr);
            else
                _sesion.Modelo.DatabaseTables.SetLoadCasesSelectedForDisplay(ref arr);
        }
        catch { /* best-effort: si la API no existe o falla, seguimos */ }
    }

    /// <summary>¿Existe alguna de las tablas candidatas en el modelo actual? No lanza.</summary>
    public bool ExisteAlgunaTabla(params string[] candidatos)
        => ResolverClaveTabla(candidatos) is not null;

    /// <summary>Busca la clave exacta de una tabla, aceptando coincidencia por substring
    /// insensible a mayúsculas. Útil porque los nombres varían entre versiones (p. ej.
    /// "Story Max Over Avg Drifts" vs "Story Drifts Max Over Average").</summary>
    public string? ResolverClaveTabla(params string[] candidatos)
    {
        var disponibles = ListarTablasDisponibles();
        foreach (var c in candidatos)
        {
            var exact = disponibles.FirstOrDefault(
                t => string.Equals(t, c, StringComparison.OrdinalIgnoreCase));
            if (exact is not null) return exact;
        }
        foreach (var c in candidatos)
        {
            var partial = disponibles.FirstOrDefault(
                t => t.Contains(c, StringComparison.OrdinalIgnoreCase));
            if (partial is not null) return partial;
        }
        return null;
    }

    /// <summary>Lee una tabla y devuelve los registros como diccionarios columna → valor.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, string>> LeerTabla(string claveTabla)
    {
        int version = 0;
        string[] camposSolicitados = Array.Empty<string>();   // vacío = todos
        string[] camposDevueltos = Array.Empty<string>();
        int numRegistros = 0;
        string[] datos = Array.Empty<string>();
        Check.Ok(_sesion.Modelo.DatabaseTables.GetTableForDisplayArray(
            claveTabla, ref camposSolicitados, GroupName: string.Empty,
            ref version, ref camposDevueltos, ref numRegistros, ref datos),
            $"GetTableForDisplayArray({claveTabla})");

        int nCols = camposDevueltos.Length;
        var filas = new List<IReadOnlyDictionary<string, string>>(numRegistros);
        if (nCols == 0 || numRegistros == 0) return filas;
        if (datos.Length != numRegistros * nCols)
            throw new InvalidOperationException(
                $"Tamaño de datos inconsistente en tabla '{claveTabla}': " +
                $"{datos.Length} celdas vs {numRegistros} filas × {nCols} columnas.");

        for (int fila = 0; fila < numRegistros; fila++)
        {
            var dict = new Dictionary<string, string>(nCols, StringComparer.OrdinalIgnoreCase);
            for (int col = 0; col < nCols; col++)
                dict[camposDevueltos[col]] = datos[fila * nCols + col] ?? string.Empty;
            filas.Add(dict);
        }
        return filas;
    }

    /// <summary>Resuelve el nombre de columna aceptando substring insensible a mayúsculas.
    /// Lanza si no hay coincidencia.</summary>
    public static string ResolverColumna(
        IReadOnlyDictionary<string, string> fila,
        params string[] candidatos)
    {
        foreach (var c in candidatos)
        {
            if (fila.Keys.Any(k => string.Equals(k, c, StringComparison.OrdinalIgnoreCase)))
                return fila.Keys.First(k => string.Equals(k, c, StringComparison.OrdinalIgnoreCase));
        }
        foreach (var c in candidatos)
        {
            var match = fila.Keys.FirstOrDefault(
                k => k.Contains(c, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
        }
        throw new KeyNotFoundException(
            $"Ninguna columna con nombre {string.Join(" / ", candidatos)}. " +
            $"Disponibles: {string.Join(", ", fila.Keys)}.");
    }
}
