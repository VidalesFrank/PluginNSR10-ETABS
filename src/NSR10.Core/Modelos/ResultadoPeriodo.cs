namespace NSR10.Core.Modelos;

/// <summary>Resultados del cálculo de período NSR-10 A.4.2 por dirección.</summary>
/// <param name="Ta">Período aproximado Ta = Ct·hn^α.</param>
/// <param name="Cu">Coeficiente Cu con piso 1.20 (NSR-10 A.4.2-2; la hoja Excel original lo omite).</param>
/// <param name="CuTa">Ta multiplicado por Cu.</param>
/// <param name="TModalX">Período modal en X (modo con mayor participación UX).</param>
/// <param name="TModalY">Período modal en Y (modo con mayor participación UY).</param>
/// <param name="TDefX">T de diseño en X = min(TModalX, CuTa).</param>
/// <param name="TDefY">T de diseño en Y = min(TModalY, CuTa).</param>
public sealed record ResultadoPeriodo(
    double Ta, double Cu, double CuTa,
    double TModalX, double TModalY,
    double TDefX, double TDefY);
