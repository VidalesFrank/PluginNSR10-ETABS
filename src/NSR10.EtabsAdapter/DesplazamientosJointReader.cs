using ETABSv1;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Api;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.EtabsAdapter;

/// <summary>Lee las derivas de piso (<c>JointDrifts</c>) filtradas a un subconjunto de
/// joints y las empaqueta como <see cref="JointDespl"/> listas para el chequeo torsional
/// detallado del Core. La API devuelve DriftX/DriftY por joint y piso; según la dirección
/// del caso sísmico se toma el componente correspondiente.</summary>
public sealed class DesplazamientosJointReader
{
    private readonly EtabsSession _sesion;

    public DesplazamientosJointReader(EtabsSession sesion) => _sesion = sesion;

    /// <summary>Lee las derivas (DriftX o DriftY según <paramref name="direccion"/>) del
    /// caso <paramref name="caso"/> solo para los joints cuyos IDs están en
    /// <paramref name="jointsVerticales"/>. La lista devuelta ya está en el formato del
    /// Core; incluye coordenadas X/Y para que <see cref="NSR10.Core.ChequeoTorsionalDetallado"/>
    /// pueda agrupar por extremos si el llamador lo pide.</summary>
    /// <param name="caso">Caso sísmico (estático Quake o RS) a seleccionar para output.</param>
    /// <param name="direccion">"X" o "Y" — qué componente de la deriva usar.</param>
    /// <param name="jointsVerticales">Mapa jointId → coordenadas (de
    /// <see cref="ElementosVerticalesReader"/>). Los joints que no aparezcan aquí se descartan.</param>
    public IReadOnlyList<JointDespl> LeerDerivasPorJoint(
        string caso,
        string direccion,
        IReadOnlyDictionary<string, JointVertical> jointsVerticales,
        bool esCombinacion = false)
    {
        if (string.IsNullOrWhiteSpace(caso))
            throw new ArgumentException("Caso vacío", nameof(caso));
        if (direccion != "X" && direccion != "Y")
            throw new ArgumentException("Dirección debe ser 'X' o 'Y'", nameof(direccion));

        SeleccionarOutput(caso, esCombinacion);

        int num = 0;
        string[] story = Array.Empty<string>(), label = Array.Empty<string>(), name = Array.Empty<string>();
        string[] lc = Array.Empty<string>(), stepType = Array.Empty<string>();
        double[] stepNum = Array.Empty<double>();
        double[] dispX = Array.Empty<double>(), dispY = Array.Empty<double>();
        double[] driftX = Array.Empty<double>(), driftY = Array.Empty<double>();

        Check.Ok(_sesion.Modelo.Results.JointDrifts(
            ref num, ref story, ref label, ref name, ref lc, ref stepType, ref stepNum,
            ref dispX, ref dispY, ref driftX, ref driftY),
            $"Results.JointDrifts({caso})");

        var salida = new List<JointDespl>(num);
        for (int i = 0; i < num; i++)
        {
            // JointDrifts puede devolver varias filas por joint (Max/Min). Tomamos todas
            // y luego el Core calcula el máximo absoluto por joint en el agrupamiento.
            if (!jointsVerticales.TryGetValue(name[i], out var jv)) continue;
            double drift = direccion == "X" ? driftX[i] : driftY[i];
            salida.Add(new JointDespl(
                Piso: story[i],
                Direccion: direccion,
                JointId: name[i],
                X: jv.X,
                Y: jv.Y,
                Desplazamiento: drift));
        }
        return salida;
    }

    /// <summary>Variante que lee derivas en ambas direcciones para un mismo caso. Útil
    /// cuando el usuario corrió un solo caso RS "SpecCombined" que carga en U1 y U2.
    /// En la práctica el flujo del plugin separa casos por dirección y se llama
    /// <see cref="LeerDerivasPorJoint"/> por caso-dirección.</summary>
    public IReadOnlyList<JointDespl> LeerDerivasAmbasDirecciones(
        string caso,
        IReadOnlyDictionary<string, JointVertical> jointsVerticales)
    {
        var x = LeerDerivasPorJoint(caso, "X", jointsVerticales);
        var y = LeerDerivasPorJoint(caso, "Y", jointsVerticales);
        return x.Concat(y).ToList();
    }

    /// <summary>CRÍTICO: distingue combinación de caso. Llamar
    /// <c>SetCaseSelectedForOutput</c> con un nombre de combo (o viceversa) puede crashear
    /// ETABS nativamente — el CLR no lo atrapa.</summary>
    private void SeleccionarOutput(string nombre, bool esCombinacion)
    {
        Check.Ok(_sesion.Modelo.Results.Setup.DeselectAllCasesAndCombosForOutput(),
            "Setup.DeselectAllCasesAndCombosForOutput");
        if (esCombinacion)
            Check.Ok(_sesion.Modelo.Results.Setup.SetComboSelectedForOutput(nombre, true),
                $"Setup.SetComboSelectedForOutput({nombre})");
        else
            Check.Ok(_sesion.Modelo.Results.Setup.SetCaseSelectedForOutput(nombre, true),
                $"Setup.SetCaseSelectedForOutput({nombre})");
    }
}
