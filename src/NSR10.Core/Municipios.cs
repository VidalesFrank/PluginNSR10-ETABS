using System.Globalization;
using System.Reflection;
using System.Text;
using NSR10.Core.Modelos;

namespace NSR10.Core;

/// <summary>Carga el catálogo NSR-10 de municipios (recurso embebido
/// <c>Data/municipios_nsr10.csv</c>) y permite buscar por nombre o código DANE.</summary>
public static class Municipios
{
    private const string NombreRecurso = "NSR10.Core.Data.municipios_nsr10.csv";

    private static readonly Lazy<IReadOnlyList<Municipio>> _catalogo = new(Cargar);

    public static IReadOnlyList<Municipio> Catalogo => _catalogo.Value;

    public static Municipio PorCodigoDane(int codigoDane)
    {
        var m = Catalogo.FirstOrDefault(x => x.CodigoDane == codigoDane);
        return m ?? throw new KeyNotFoundException(
            $"Municipio con código DANE {codigoDane} no encontrado en el catálogo NSR-10.");
    }

    /// <summary>Busca por nombre exacto (ignorando mayúsculas y tildes). Si hay varios con el
    /// mismo nombre en departamentos distintos, lanza y pide usar el código DANE para desambiguar.</summary>
    public static Municipio PorNombre(string nombre)
    {
        var normalizado = Normalizar(nombre);
        var hits = Catalogo.Where(x => Normalizar(x.Nombre) == normalizado).ToList();
        if (hits.Count == 0)
            throw new KeyNotFoundException($"No existe municipio llamado '{nombre}'.");
        if (hits.Count > 1)
            throw new InvalidOperationException(
                $"Hay {hits.Count} municipios llamados '{nombre}'. Use PorCodigoDane. " +
                $"Códigos DANE disponibles: {string.Join(", ", hits.Select(h => h.CodigoDane))}.");
        return hits[0];
    }

    private static IReadOnlyList<Municipio> Cargar()
    {
        var asm = typeof(Municipios).Assembly;
        using var stream = asm.GetManifestResourceStream(NombreRecurso)
            ?? throw new InvalidOperationException(
                $"Recurso embebido '{NombreRecurso}' no encontrado. Verifica el <EmbeddedResource> " +
                "en NSR10.Core.csproj y el nombre del archivo.");
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var filas = new List<Municipio>(1200);
        // Encabezado
        var header = reader.ReadLine()
            ?? throw new InvalidOperationException("CSV de municipios vacío.");
        if (!header.StartsWith("municipio,", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Encabezado inesperado en municipios_nsr10.csv: '{header}'.");

        int numero = 1;
        string? linea;
        while ((linea = reader.ReadLine()) is not null)
        {
            numero++;
            if (string.IsNullOrWhiteSpace(linea)) continue;
            var partes = linea.Split(',');
            if (partes.Length != 5)
                throw new InvalidOperationException(
                    $"Línea {numero}: esperaban 5 columnas, hay {partes.Length}. Línea: {linea}");

            try
            {
                var m = new Municipio(
                    Nombre: partes[0].Trim(),
                    CodigoDane: int.Parse(partes[1], CultureInfo.InvariantCulture),
                    Aa: double.Parse(partes[2], CultureInfo.InvariantCulture),
                    Av: double.Parse(partes[3], CultureInfo.InvariantCulture),
                    Zona: ParseZona(partes[4].Trim()));
                filas.Add(m);
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                throw new InvalidOperationException(
                    $"Línea {numero} no parseable: '{linea}'.", ex);
            }
        }
        return filas;
    }

    private static ZonaAmenaza ParseZona(string s) => s.ToUpperInvariant() switch
    {
        "BAJA" => ZonaAmenaza.BAJA,
        "INTERMEDIA" => ZonaAmenaza.INTERMEDIA,
        "ALTA" => ZonaAmenaza.ALTA,
        _ => throw new InvalidOperationException($"Zona de amenaza desconocida: '{s}'."),
    };

    private static string Normalizar(string s)
    {
        // Mayúsculas + descomposición Unicode + quitar diacríticos.
        var upper = s.Trim().ToUpperInvariant();
        var desc = upper.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(desc.Length);
        foreach (var c in desc)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat != UnicodeCategory.NonSpacingMark) sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
