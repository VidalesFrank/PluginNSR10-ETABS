using ClosedXML.Excel;

namespace NSR10.Reporte;

/// <summary>Centraliza los estilos de la memoria para que todas las hojas se vean consistentes.
/// Fuente Arial 9 pt (según convención acordada con el usuario). Títulos en negrilla con fondo
/// RGB(242,242,242). Pintar siempre con estos helpers, no con estilos locales en cada hoja.</summary>
internal static class EstilosExcel
{
    public const string NombreFuente = "Arial";
    public const double TamañoFuenteBase = 9.0;
    public const double TamañoFuenteTitulo1 = 14.0;
    public const double TamañoFuenteTitulo2 = 11.0;

    /// <summary>Fondo gris claro para títulos y encabezados de tabla (RGB 242,242,242).</summary>
    public static readonly XLColor GrisTitulo = XLColor.FromArgb(242, 242, 242);
    /// <summary>Verde suave para veredictos "cumple".</summary>
    public static readonly XLColor VerdeOk = XLColor.FromArgb(226, 239, 218);
    /// <summary>Rojo suave para veredictos "no cumple" / crítico.</summary>
    public static readonly XLColor RojoFalla = XLColor.FromArgb(252, 228, 214);
    /// <summary>Amarillo suave para alerta intermedia (p. ej. P-Δ en zona amplificar).</summary>
    public static readonly XLColor AmarilloAlerta = XLColor.FromArgb(255, 242, 204);
    /// <summary>Gris medio para notas secundarias y pies de tabla.</summary>
    public static readonly XLColor GrisNota = XLColor.FromArgb(217, 217, 217);

    /// <summary>Aplica fuente base a toda la hoja antes de escribir contenido. Evita la fuente
    /// Calibri por defecto de ClosedXML.</summary>
    public static void AplicarFuenteBaseAHoja(IXLWorksheet ws)
    {
        ws.Style.Font.FontName = NombreFuente;
        ws.Style.Font.FontSize = TamañoFuenteBase;
    }

    /// <summary>Pinta un título de hoja (nivel 1) en la fila dada. Mergea el rango para ocupar
    /// toda la fila. Devuelve el rango pintado para encadenar.</summary>
    public static IXLRange PintarTitulo1(IXLWorksheet ws, int fila, int colInicio, int colFin, string texto)
    {
        var rango = ws.Range(fila, colInicio, fila, colFin);
        rango.Merge();
        var celda = ws.Cell(fila, colInicio);
        celda.Value = texto;
        celda.Style.Font.Bold = true;
        celda.Style.Font.FontSize = TamañoFuenteTitulo1;
        celda.Style.Fill.BackgroundColor = GrisTitulo;
        celda.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        celda.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        ws.Row(fila).Height = 22;
        return rango;
    }

    /// <summary>Título de sección dentro de una hoja (nivel 2).</summary>
    public static IXLRange PintarTitulo2(IXLWorksheet ws, int fila, int colInicio, int colFin, string texto)
    {
        var rango = ws.Range(fila, colInicio, fila, colFin);
        rango.Merge();
        var celda = ws.Cell(fila, colInicio);
        celda.Value = texto;
        celda.Style.Font.Bold = true;
        celda.Style.Font.FontSize = TamañoFuenteTitulo2;
        celda.Style.Fill.BackgroundColor = GrisTitulo;
        celda.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(fila).Height = 18;
        return rango;
    }

    /// <summary>Pinta un encabezado de tabla sobre un rango horizontal.</summary>
    public static void PintarEncabezadoTabla(IXLWorksheet ws, int fila, int colInicio, params string[] encabezados)
    {
        for (int i = 0; i < encabezados.Length; i++)
        {
            var celda = ws.Cell(fila, colInicio + i);
            celda.Value = encabezados[i];
            celda.Style.Font.Bold = true;
            celda.Style.Fill.BackgroundColor = GrisTitulo;
            celda.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            celda.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            celda.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        }
    }

    /// <summary>Dibuja bordes finos alrededor y entre celdas del rango.</summary>
    public static void DibujarBordesTabla(IXLRange rango)
    {
        rango.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        rango.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
    }

    /// <summary>Pinta una fila clave-valor (etiqueta negrilla, valor plano al lado).</summary>
    public static void PintarClaveValor(
        IXLWorksheet ws, int fila, int col, string etiqueta, object? valor, string? formato = null)
    {
        var etqCelda = ws.Cell(fila, col);
        etqCelda.Value = etiqueta;
        etqCelda.Style.Font.Bold = true;

        var valCelda = ws.Cell(fila, col + 1);
        if (valor is null)
        {
            valCelda.Value = "—";
        }
        else if (valor is double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) valCelda.Value = "—";
            else valCelda.Value = d;
        }
        else if (valor is int i) valCelda.Value = i;
        else if (valor is bool b) valCelda.Value = b ? "Sí" : "No";
        else valCelda.Value = valor.ToString();

        if (formato is not null)
            valCelda.Style.NumberFormat.Format = formato;
    }

    /// <summary>Pinta celda de veredicto coloreada (Cumple=verde, No cumple=rojo).</summary>
    public static void PintarVeredicto(IXLCell celda, bool cumple, string? textoPersonalizado = null)
    {
        celda.Value = textoPersonalizado ?? (cumple ? "Cumple" : "No cumple");
        celda.Style.Font.Bold = true;
        celda.Style.Fill.BackgroundColor = cumple ? VerdeOk : RojoFalla;
        celda.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        celda.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
    }

    /// <summary>Pie de página con cita normativa en gris pequeño.</summary>
    public static void PintarNotaPie(IXLWorksheet ws, int fila, int colInicio, int colFin, string texto)
    {
        var rango = ws.Range(fila, colInicio, fila, colFin);
        rango.Merge();
        var celda = ws.Cell(fila, colInicio);
        celda.Value = texto;
        celda.Style.Font.Italic = true;
        celda.Style.Font.FontColor = XLColor.FromArgb(89, 89, 89);
        celda.Style.Font.FontSize = 8;
    }

    /// <summary>Auto-ajusta columnas al contenido con un margen mínimo.</summary>
    public static void AjustarColumnas(IXLWorksheet ws, params int[] columnas)
    {
        foreach (var c in columnas) ws.Column(c).AdjustToContents();
    }
}
