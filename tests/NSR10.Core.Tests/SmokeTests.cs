namespace NSR10.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void Fase0_SolucionCompila()
    {
        // En Fase 1 este archivo se reemplaza por los tests golden de la sección 9 del PROMPT.
        Assert.Equal("0", NSR10.Core.VersionInfo.Fase);
    }
}
