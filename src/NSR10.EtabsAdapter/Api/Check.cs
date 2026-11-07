namespace NSR10.EtabsAdapter.Api;

/// <summary>Helper para envolver las llamadas a ETABSv1, que devuelven <c>int</c> (0 = OK).</summary>
public static class Check
{
    /// <summary>Lanza <see cref="ApiException"/> si <paramref name="ret"/> ≠ 0.
    /// Úsese como: <c>Check.Ok(sapModel.File.Save(path), "File.Save");</c></summary>
    public static void Ok(int ret, string contexto)
    {
        if (ret != 0) throw new ApiException(ret, contexto);
    }
}
