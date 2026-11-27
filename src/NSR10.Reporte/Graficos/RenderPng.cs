using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace NSR10.Reporte.Graficos;

/// <summary>Helpers de dibujo compartidos para generar PNGs que se embeben como imagen en el
/// Excel. Mantiene un estilo visual consistente para que las memorias se vean profesionales.
///
/// Decisión de diseño: usar <see cref="System.Drawing"/> y generar imágenes en vez de usar los
/// gráficos nativos de ClosedXML. Motivos: ClosedXML.Charts es limitado y rígido; con un PNG
/// controlamos fuente, colores, títulos y escalas con precisión.
///
/// Estilo basado en el gráfico de referencia del usuario (hoja "Espectro de Desplazamiento"):
/// líneas suaves sin marcadores, grilla sólida gris claro, títulos de eje en Arial bold grande,
/// ejes NEGROS marcados, tick marks principales en CRUZ (atraviesan el eje) y secundarios
/// INTERIORES (solo hacia dentro del plot), y paleta muted.</summary>
internal static class RenderPng
{
    public const string FuenteNombre = "Arial";

    // Tamaños de fuente — ajustados +3 ptos respecto a la primera iteración para que se lean
    // bien a tamaño impreso en una memoria de cálculo.
    public const float TamTitulo = 16f;
    public const float TamEjeTitulo = 15f;
    public const float TamEjeTick = 13f;
    public const float TamLeyenda = 12f;

    // Paleta — ejes NEGROS puros (según referencia), grilla muy clara, series muted.
    public static readonly Color ColorEje = Color.Black;
    public static readonly Color ColorGrilla = Color.FromArgb(217, 217, 217); // 15% negro
    public static readonly Color ColorTexto = Color.Black;
    public static readonly Color ColorTextoSuave = Color.FromArgb(64, 64, 64);

    // Series
    public static readonly Color ColorSerieX = Color.FromArgb(31, 73, 125);     // azul oscuro
    public static readonly Color ColorSerieY = Color.FromArgb(155, 45, 48);     // rojo muted
    public static readonly Color ColorSerieAux = Color.FromArgb(49, 109, 60);   // verde muted
    public static readonly Color ColorSerieSd = Color.FromArgb(89, 89, 89);     // gris oscuro
    public static readonly Color ColorUmbral = Color.FromArgb(197, 90, 17);     // naranja muted

    /// <summary>Longitud de los tick marks principales a cada lado del eje — forman una cruz
    /// que atraviesa el eje. Minor ticks solo van hacia adentro del plot.</summary>
    private const int TickPrincipalPx = 6;
    private const int TickSecundarioPx = 4;

    /// <summary>Convierte un Bitmap a byte[] PNG para embeberlo en Excel vía
    /// <c>Worksheet.AddPicture(stream)</c>.</summary>
    public static byte[] ABytesPng(Bitmap bmp)
    {
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    public static Bitmap NuevoLienzo(int ancho, int alto, Color? fondo = null)
    {
        var bmp = new Bitmap(ancho, alto, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(fondo ?? Color.White);
        return bmp;
    }

    /// <summary>Dibuja un plot XY con eje de abscisas y ordenadas lineales. Series continuas
    /// (línea suave sin marcadores por defecto).
    ///
    /// <paramref name="unidadPrincipalX"/> y <paramref name="unidadPrincipalY"/>: si se indican,
    /// los ticks principales se colocan a esos pasos (p. ej. 0.1 para el espectro). Si son null,
    /// se usan 6 divisiones automáticas. Los minor ticks caen a la mitad de cada paso principal.
    ///
    /// Ticks: Principal en CRUZ (atraviesa el eje) · Secundario INTERIOR (solo hacia el plot).</summary>
    public static void DibujarXY(
        Graphics g,
        Rectangle area,
        IReadOnlyList<SerieXY> series,
        string tituloEjeX,
        string tituloEjeY,
        string? titulo = null,
        double? umbralY = null,
        string? etiquetaUmbral = null,
        double? xMinFijo = null, double? xMaxFijo = null,
        double? yMinFijo = null, double? yMaxFijo = null,
        double? unidadPrincipalX = null,
        double? unidadPrincipalY = null,
        string? tituloEjeYSecundario = null,
        double? yMinSecundario = null, double? yMaxSecundario = null,
        double? unidadPrincipalYSecundario = null)
    {
        using var fuenteTitulo = new Font(FuenteNombre, TamTitulo, FontStyle.Bold);
        using var fuenteEjeTitulo = new Font(FuenteNombre, TamEjeTitulo, FontStyle.Bold);
        using var fuenteEjeTick = new Font(FuenteNombre, TamEjeTick, FontStyle.Regular);
        using var fuenteLeyenda = new Font(FuenteNombre, TamLeyenda, FontStyle.Regular);
        using var brushTexto = new SolidBrush(ColorTexto);
        using var penEje = new Pen(ColorEje, 1.6f);
        using var penGrilla = new Pen(ColorGrilla, 0.9f);
        using var penTick = new Pen(ColorEje, 1.4f);

        // Márgenes reservados para labels/títulos. Ampliamos para acomodar las fuentes más
        // grandes y evitar superposición con los tick labels.
        int marIzq = 96, marDer = (tituloEjeYSecundario is not null) ? 96 : 32;
        int marArr = (titulo is null) ? 24 : 54;
        int marAbj = 86;
        var plot = new Rectangle(
            area.Left + marIzq, area.Top + marArr,
            area.Width - marIzq - marDer, area.Height - marArr - marAbj);

        // Rangos del eje primario
        var puntosPrimarios = series.Where(s => !s.UsaEjeSecundario).SelectMany(s => s.Puntos).ToList();
        double xMin = xMinFijo ?? puntosPrimarios.Select(p => p.X).DefaultIfEmpty(0).Min();
        double xMax = xMaxFijo ?? puntosPrimarios.Select(p => p.X).DefaultIfEmpty(1).Max();
        double yMin = yMinFijo ?? puntosPrimarios.Select(p => p.Y).DefaultIfEmpty(0).Min();
        double yMax = yMaxFijo ?? puntosPrimarios.Select(p => p.Y).DefaultIfEmpty(1).Max();
        if (umbralY.HasValue) { yMax = Math.Max(yMax, umbralY.Value); yMin = Math.Min(yMin, 0); }
        if (xMin == xMax) xMax = xMin + 1;
        if (yMin == yMax) yMax = yMin + 1;

        // Si se fija unidad principal Y, extendemos yMax al siguiente múltiplo para que el
        // último tick quede sobre el borde superior del plot (misma lógica para X).
        if (unidadPrincipalY.HasValue && !yMaxFijo.HasValue)
            yMax = Math.Ceiling(yMax / unidadPrincipalY.Value) * unidadPrincipalY.Value;
        if (unidadPrincipalX.HasValue && !xMaxFijo.HasValue)
            xMax = Math.Ceiling(xMax / unidadPrincipalX.Value) * unidadPrincipalX.Value;

        // Padding solo si no hay unidad principal fija (ya extendemos con ceiling arriba).
        if (!unidadPrincipalY.HasValue)
        {
            double padY = (yMax - yMin) * 0.05;
            yMin -= padY; yMax += padY;
        }

        // Rango Y secundario (si aplica)
        double y2Min = yMinSecundario ?? 0, y2Max = yMaxSecundario ?? 1;
        if (tituloEjeYSecundario is not null)
        {
            var sec = series.Where(s => s.UsaEjeSecundario).SelectMany(s => s.Puntos).ToList();
            y2Min = yMinSecundario ?? sec.Select(p => p.Y).DefaultIfEmpty(0).Min();
            y2Max = yMaxSecundario ?? sec.Select(p => p.Y).DefaultIfEmpty(1).Max();
            if (y2Min == y2Max) y2Max = y2Min + 1;
            if (unidadPrincipalYSecundario.HasValue && !yMaxSecundario.HasValue)
                y2Max = Math.Ceiling(y2Max / unidadPrincipalYSecundario.Value) * unidadPrincipalYSecundario.Value;
            if (!unidadPrincipalYSecundario.HasValue)
            {
                double padY2 = (y2Max - y2Min) * 0.05;
                y2Min -= padY2; y2Max += padY2;
            }
        }

        // Calcular posiciones de ticks principales y secundarios
        var ticksXMain = GenerarTicks(xMin, xMax, unidadPrincipalX);
        var ticksYMain = GenerarTicks(yMin, yMax, unidadPrincipalY);
        var ticksXMinor = GenerarTicksMenores(ticksXMain);
        var ticksYMinor = GenerarTicksMenores(ticksYMain);

        // Grilla principal + tick labels X
        foreach (var xv in ticksXMain)
        {
            float xp = Mapear(xv, xMin, xMax, plot.Left, plot.Right);
            g.DrawLine(penGrilla, xp, plot.Top, xp, plot.Bottom);
            // Tick principal en CRUZ: atraviesa el eje (hacia adentro Y hacia afuera)
            g.DrawLine(penTick, xp, plot.Bottom - TickPrincipalPx, xp, plot.Bottom + TickPrincipalPx);
            string etq = FormatoTick(xv, xMax - xMin, unidadPrincipalX);
            var size = g.MeasureString(etq, fuenteEjeTick);
            g.DrawString(etq, fuenteEjeTick, brushTexto, xp - size.Width / 2, plot.Bottom + TickPrincipalPx + 4);
        }
        // Minor ticks X — solo INTERIOR
        foreach (var xv in ticksXMinor)
        {
            float xp = Mapear(xv, xMin, xMax, plot.Left, plot.Right);
            g.DrawLine(penTick, xp, plot.Bottom, xp, plot.Bottom - TickSecundarioPx);
        }

        // Grilla principal + tick labels Y
        foreach (var yv in ticksYMain)
        {
            float yp = Mapear(yv, yMin, yMax, plot.Bottom, plot.Top);
            g.DrawLine(penGrilla, plot.Left, yp, plot.Right, yp);
            // Tick principal en CRUZ
            g.DrawLine(penTick, plot.Left - TickPrincipalPx, yp, plot.Left + TickPrincipalPx, yp);
            string etq = FormatoTick(yv, yMax - yMin, unidadPrincipalY);
            var size = g.MeasureString(etq, fuenteEjeTick);
            g.DrawString(etq, fuenteEjeTick, brushTexto, plot.Left - size.Width - TickPrincipalPx - 5, yp - size.Height / 2);
        }
        // Minor ticks Y — INTERIOR
        foreach (var yv in ticksYMinor)
        {
            float yp = Mapear(yv, yMin, yMax, plot.Bottom, plot.Top);
            g.DrawLine(penTick, plot.Left, yp, plot.Left + TickSecundarioPx, yp);
        }

        // Eje Y secundario (derecha)
        if (tituloEjeYSecundario is not null)
        {
            var ticksY2Main = GenerarTicks(y2Min, y2Max, unidadPrincipalYSecundario);
            var ticksY2Minor = GenerarTicksMenores(ticksY2Main);
            foreach (var yv in ticksY2Main)
            {
                float yp = Mapear(yv, y2Min, y2Max, plot.Bottom, plot.Top);
                g.DrawLine(penTick, plot.Right - TickPrincipalPx, yp, plot.Right + TickPrincipalPx, yp);
                string etq = FormatoTick(yv, y2Max - y2Min, unidadPrincipalYSecundario);
                g.DrawString(etq, fuenteEjeTick, brushTexto, plot.Right + TickPrincipalPx + 5,
                    yp - g.MeasureString(etq, fuenteEjeTick).Height / 2);
            }
            foreach (var yv in ticksY2Minor)
            {
                float yp = Mapear(yv, y2Min, y2Max, plot.Bottom, plot.Top);
                g.DrawLine(penTick, plot.Right, yp, plot.Right - TickSecundarioPx, yp);
            }
        }

        // Caja del plot (ejes negros marcados)
        g.DrawRectangle(penEje, plot);

        // Umbral horizontal
        if (umbralY.HasValue)
        {
            using var penUmbral = new Pen(ColorUmbral, 1.8f) { DashStyle = DashStyle.Dash };
            float yp = Mapear(umbralY.Value, yMin, yMax, plot.Bottom, plot.Top);
            g.DrawLine(penUmbral, plot.Left, yp, plot.Right, yp);
            if (etiquetaUmbral is not null)
            {
                using var brushUmbral = new SolidBrush(ColorUmbral);
                var size = g.MeasureString(etiquetaUmbral, fuenteLeyenda);
                g.DrawString(etiquetaUmbral, fuenteLeyenda, brushUmbral,
                    plot.Right - size.Width - 10, yp - size.Height - 3);
            }
        }

        // Series — línea suave sin marcadores
        foreach (var serie in series)
        {
            if (serie.Puntos.Count == 0) continue;
            using var pen = new Pen(serie.Color, serie.Grosor)
            {
                LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round,
            };
            if (serie.Dashed) pen.DashStyle = DashStyle.Dash;

            double yMinS = serie.UsaEjeSecundario ? y2Min : yMin;
            double yMaxS = serie.UsaEjeSecundario ? y2Max : yMax;

            var puntos = serie.Puntos.Select(p => new PointF(
                Mapear(p.X, xMin, xMax, plot.Left, plot.Right),
                Mapear(p.Y, yMinS, yMaxS, plot.Bottom, plot.Top))).ToArray();

            if (puntos.Length > 1)
            {
                if (serie.Suave && puntos.Length >= 3)
                    g.DrawCurve(pen, puntos, 0.5f);
                else
                    g.DrawLines(pen, puntos);
            }

            if (serie.ConMarcadores)
            {
                using var brushPunto = new SolidBrush(serie.Color);
                foreach (var p in puntos) g.FillEllipse(brushPunto, p.X - 3f, p.Y - 3f, 6, 6);
            }
        }

        // Leyenda — recuadro traslúcido arriba-derecha dentro del plot
        var seriesConLeyenda = series.Where(s => !string.IsNullOrEmpty(s.Etiqueta)).ToList();
        if (seriesConLeyenda.Count > 0)
        {
            float anchoMax = seriesConLeyenda.Max(s => g.MeasureString(s.Etiqueta, fuenteLeyenda).Width);
            int ancho = (int)anchoMax + 40;
            int alto = seriesConLeyenda.Count * 22 + 10;
            int lx = plot.Right - ancho - 10;
            int ly = plot.Top + 10;
            using var brushFondo = new SolidBrush(Color.FromArgb(235, 255, 255, 255));
            using var penBorde = new Pen(ColorGrilla, 1f);
            g.FillRectangle(brushFondo, lx, ly, ancho, alto);
            g.DrawRectangle(penBorde, lx, ly, ancho, alto);
            int iy = ly + 7;
            foreach (var s in seriesConLeyenda)
            {
                using var p = new Pen(s.Color, s.Grosor);
                if (s.Dashed) p.DashStyle = DashStyle.Dash;
                g.DrawLine(p, lx + 8, iy + 9, lx + 28, iy + 9);
                g.DrawString(s.Etiqueta, fuenteLeyenda, brushTexto, lx + 34, iy);
                iy += 22;
            }
        }

        // Títulos de ejes + general
        var sizeX = g.MeasureString(tituloEjeX, fuenteEjeTitulo);
        g.DrawString(tituloEjeX, fuenteEjeTitulo, brushTexto,
            plot.Left + (plot.Width - sizeX.Width) / 2, plot.Bottom + TickPrincipalPx + TamEjeTick * 1.4f + 10);

        g.TranslateTransform(area.Left + 22, plot.Top + plot.Height / 2);
        g.RotateTransform(-90);
        var sizeY = g.MeasureString(tituloEjeY, fuenteEjeTitulo);
        g.DrawString(tituloEjeY, fuenteEjeTitulo, brushTexto, -sizeY.Width / 2, 0);
        g.ResetTransform();

        if (tituloEjeYSecundario is not null)
        {
            g.TranslateTransform(area.Right - 16, plot.Top + plot.Height / 2);
            g.RotateTransform(90);
            var sizeY2 = g.MeasureString(tituloEjeYSecundario, fuenteEjeTitulo);
            g.DrawString(tituloEjeYSecundario, fuenteEjeTitulo, brushTexto, -sizeY2.Width / 2, -22);
            g.ResetTransform();
        }

        if (titulo is not null)
        {
            var size = g.MeasureString(titulo, fuenteTitulo);
            g.DrawString(titulo, fuenteTitulo, brushTexto,
                area.Left + (area.Width - size.Width) / 2, area.Top + 14);
        }
    }

    /// <summary>Plot "perfil": pisos en eje Y (categóricos, ordenados de abajo hacia arriba),
    /// una o más series con valores en eje X. Ideal para derivas/rigidez/Q por piso.</summary>
    public static void DibujarPerfilPisos(
        Graphics g, Rectangle area,
        IReadOnlyList<string> pisosDeAbajoHaciaArriba,
        IReadOnlyList<SeriePerfil> series,
        string tituloEjeX,
        string? titulo = null,
        double? umbralX = null,
        string? etiquetaUmbral = null,
        double? unidadPrincipalX = null)
    {
        using var fuenteTitulo = new Font(FuenteNombre, TamTitulo, FontStyle.Bold);
        using var fuenteEjeTitulo = new Font(FuenteNombre, TamEjeTitulo, FontStyle.Bold);
        using var fuenteEjeTick = new Font(FuenteNombre, TamEjeTick, FontStyle.Regular);
        using var fuenteLeyenda = new Font(FuenteNombre, TamLeyenda, FontStyle.Regular);
        using var brushTexto = new SolidBrush(ColorTexto);
        using var penEje = new Pen(ColorEje, 1.6f);
        using var penGrilla = new Pen(ColorGrilla, 0.9f);
        using var penTick = new Pen(ColorEje, 1.4f);

        int marIzq = 110, marDer = 32, marArr = titulo is null ? 24 : 54, marAbj = 86;
        var plot = new Rectangle(
            area.Left + marIzq, area.Top + marArr,
            area.Width - marIzq - marDer, area.Height - marArr - marAbj);

        int n = pisosDeAbajoHaciaArriba.Count;
        if (n == 0) return;

        double xMin = 0;
        double xMax = series.SelectMany(s => s.Valores).DefaultIfEmpty(0).Max();
        if (umbralX.HasValue) xMax = Math.Max(xMax, umbralX.Value);
        if (xMax <= 0) xMax = 1;
        if (unidadPrincipalX.HasValue)
            xMax = Math.Ceiling(xMax / unidadPrincipalX.Value) * unidadPrincipalX.Value;
        else
            xMax *= 1.10;

        var ticksXMain = GenerarTicks(xMin, xMax, unidadPrincipalX);
        var ticksXMinor = GenerarTicksMenores(ticksXMain);

        foreach (var xv in ticksXMain)
        {
            float xp = Mapear(xv, xMin, xMax, plot.Left, plot.Right);
            g.DrawLine(penGrilla, xp, plot.Top, xp, plot.Bottom);
            g.DrawLine(penTick, xp, plot.Bottom - TickPrincipalPx, xp, plot.Bottom + TickPrincipalPx);
            string etq = FormatoTick(xv, xMax - xMin, unidadPrincipalX);
            var size = g.MeasureString(etq, fuenteEjeTick);
            g.DrawString(etq, fuenteEjeTick, brushTexto, xp - size.Width / 2, plot.Bottom + TickPrincipalPx + 4);
        }
        foreach (var xv in ticksXMinor)
        {
            float xp = Mapear(xv, xMin, xMax, plot.Left, plot.Right);
            g.DrawLine(penTick, xp, plot.Bottom, xp, plot.Bottom - TickSecundarioPx);
        }

        // Pisos: ticks en cruz
        for (int i = 0; i < n; i++)
        {
            float yp = Mapear(i, 0, Math.Max(1, n - 1), plot.Bottom, plot.Top);
            g.DrawLine(penGrilla, plot.Left, yp, plot.Right, yp);
            g.DrawLine(penTick, plot.Left - TickPrincipalPx, yp, plot.Left + TickPrincipalPx, yp);
            var size = g.MeasureString(pisosDeAbajoHaciaArriba[i], fuenteEjeTick);
            g.DrawString(pisosDeAbajoHaciaArriba[i], fuenteEjeTick, brushTexto,
                plot.Left - size.Width - TickPrincipalPx - 5, yp - size.Height / 2);
        }

        g.DrawRectangle(penEje, plot);

        if (umbralX.HasValue)
        {
            using var penUmbral = new Pen(ColorUmbral, 1.8f) { DashStyle = DashStyle.Dash };
            float xp = Mapear(umbralX.Value, xMin, xMax, plot.Left, plot.Right);
            g.DrawLine(penUmbral, xp, plot.Top, xp, plot.Bottom);
            if (etiquetaUmbral is not null)
            {
                using var brushUmbral = new SolidBrush(ColorUmbral);
                g.DrawString(etiquetaUmbral, fuenteLeyenda, brushUmbral, xp + 6, plot.Top + 6);
            }
        }

        foreach (var s in series)
        {
            if (s.Valores.Count != n) continue;
            using var pen = new Pen(s.Color, 2.5f)
            {
                LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round,
            };
            var puntos = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                puntos[i] = new PointF(
                    Mapear(s.Valores[i], xMin, xMax, plot.Left, plot.Right),
                    Mapear(i, 0, Math.Max(1, n - 1), plot.Bottom, plot.Top));
            }
            if (puntos.Length > 1) g.DrawLines(pen, puntos);
            using var brushPunto = new SolidBrush(s.Color);
            foreach (var p in puntos) g.FillEllipse(brushPunto, p.X - 3.5f, p.Y - 3.5f, 7, 7);
        }

        // Leyenda
        if (series.Count > 0)
        {
            float anchoMax = series.Max(s => g.MeasureString(s.Etiqueta, fuenteLeyenda).Width);
            int ancho = (int)anchoMax + 44;
            int alto = series.Count * 22 + 10;
            int lx = plot.Right - ancho - 10;
            int ly = plot.Top + 10;
            using var brushFondo = new SolidBrush(Color.FromArgb(235, 255, 255, 255));
            using var penBorde = new Pen(ColorGrilla, 1f);
            g.FillRectangle(brushFondo, lx, ly, ancho, alto);
            g.DrawRectangle(penBorde, lx, ly, ancho, alto);
            int iy = ly + 7;
            foreach (var s in series)
            {
                using var p = new Pen(s.Color, 2.5f);
                g.DrawLine(p, lx + 8, iy + 9, lx + 28, iy + 9);
                using var br = new SolidBrush(s.Color);
                g.FillEllipse(br, lx + 15, iy + 6, 6, 6);
                g.DrawString(s.Etiqueta, fuenteLeyenda, brushTexto, lx + 34, iy);
                iy += 22;
            }
        }

        var sizeX = g.MeasureString(tituloEjeX, fuenteEjeTitulo);
        g.DrawString(tituloEjeX, fuenteEjeTitulo, brushTexto,
            plot.Left + (plot.Width - sizeX.Width) / 2, plot.Bottom + TickPrincipalPx + TamEjeTick * 1.4f + 10);

        g.TranslateTransform(area.Left + 22, plot.Top + plot.Height / 2);
        g.RotateTransform(-90);
        var sizeY = g.MeasureString("Piso", fuenteEjeTitulo);
        g.DrawString("Piso", fuenteEjeTitulo, brushTexto, -sizeY.Width / 2, 0);
        g.ResetTransform();

        if (titulo is not null)
        {
            var size = g.MeasureString(titulo, fuenteTitulo);
            g.DrawString(titulo, fuenteTitulo, brushTexto,
                area.Left + (area.Width - size.Width) / 2, area.Top + 14);
        }
    }

    /// <summary>Genera posiciones de ticks principales entre min y max. Si <paramref name="paso"/>
    /// está dado, usa ese paso exacto; si no, divide el rango en 6 tramos iguales.</summary>
    private static List<double> GenerarTicks(double min, double max, double? paso)
    {
        var lista = new List<double>();
        if (paso.HasValue && paso.Value > 0)
        {
            // Iniciar en el primer múltiplo de paso >= min
            double inicio = Math.Ceiling(min / paso.Value) * paso.Value;
            // Tolerancia para floating point (puede quedar un tick fuera por epsilon)
            for (double v = inicio; v <= max + paso.Value * 1e-6; v += paso.Value)
                lista.Add(Math.Round(v, 9));
        }
        else
        {
            const int nTicks = 6;
            for (int i = 0; i <= nTicks; i++)
                lista.Add(min + (max - min) * i / nTicks);
        }
        return lista;
    }

    /// <summary>Ticks secundarios a mitad de cada intervalo principal.</summary>
    private static List<double> GenerarTicksMenores(List<double> principales)
    {
        var lista = new List<double>();
        for (int i = 0; i < principales.Count - 1; i++)
            lista.Add((principales[i] + principales[i + 1]) / 2.0);
        return lista;
    }

    private static float Mapear(double v, double min, double max, float px0, float px1)
    {
        if (max == min) return (px0 + px1) / 2f;
        return (float)(px0 + (v - min) / (max - min) * (px1 - px0));
    }

    /// <summary>Formatea un tick label escogiendo el número de decimales según el paso principal
    /// (si está fijo) o el rango del eje.</summary>
    private static string FormatoTick(double v, double rango, double? paso)
    {
        string fmt;
        double escala = paso ?? rango;
        if (escala >= 1000) fmt = "F0";
        else if (escala >= 10) fmt = "F1";
        else if (escala >= 1) fmt = "F2";
        else if (escala >= 0.1) fmt = "F2";    // ej. 0.10, 0.20 — dos decimales (usuario pidió empezar en 0.00)
        else if (escala >= 0.01) fmt = "F3";
        else fmt = "F4";
        return v.ToString(fmt, CultureInfo.InvariantCulture);
    }
}

/// <summary>Serie para plot XY (p. ej. espectro Sa vs T).</summary>
internal sealed record SerieXY(
    string Etiqueta,
    Color Color,
    IReadOnlyList<PuntoXY> Puntos,
    bool Suave = true,
    bool Dashed = false,
    bool ConMarcadores = false,
    float Grosor = 2.6f,
    bool UsaEjeSecundario = false);

internal readonly record struct PuntoXY(double X, double Y);

/// <summary>Serie para plot perfil (pisos en Y, valores en X).</summary>
internal sealed record SeriePerfil(string Etiqueta, Color Color, IReadOnlyList<double> Valores);
