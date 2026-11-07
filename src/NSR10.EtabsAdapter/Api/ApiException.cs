namespace NSR10.EtabsAdapter.Api;

/// <summary>Excepción lanzada cuando un método de la API de ETABS devuelve un código distinto de 0.
/// Incluye el contexto de la llamada para facilitar la depuración.</summary>
public sealed class ApiException : Exception
{
    public int CodigoRetorno { get; }
    public string Contexto { get; }

    public ApiException(int codigo, string contexto)
        : base($"ETABS API devolvió código {codigo} en: {contexto}")
    {
        CodigoRetorno = codigo;
        Contexto = contexto;
    }
}
