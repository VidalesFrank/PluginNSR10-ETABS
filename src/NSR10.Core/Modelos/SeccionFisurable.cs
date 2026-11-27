namespace NSR10.Core.Modelos;

/// <summary>Cómo se usa una sección en el modelo. Se detecta escaneando los objetos (FrameObj,
/// AreaObj) y agrupándolos por sección — una misma PropFrame podría usarse como columna en un
/// nivel y como viga en otro, aunque es raro; en ese caso aparece listada dos veces.</summary>
public enum TipoElementoFisurable
{
    Columna,
    Viga,
    Brace,
    MuroPier,
    MuroSpandrel,
    Losa,
    Otro,
}

/// <summary>Material detectado para la sección. Solo "Concreto" admite modificadores de
/// fisuración por NSR-10; acero y otros se listan pero quedan deshabilitados en la UI.</summary>
public enum MaterialFisurable { Concreto, Acero, Otro }

/// <summary>Una sección fisurable del modelo: PropFrame (columnas, vigas) o PropArea (muros,
/// losas) junto con su clasificación por uso detectado, su material y los modificadores ya
/// aplicados actualmente en el .EDB. La lista completa alimenta la tabla del tab Fisuración.
///
/// Los índices de <see cref="ModifiersActuales"/> siguen la convención de ETABS:
/// <list type="bullet">
/// <item><b>Frame</b> (8 valores): [0]=A, [1]=As2, [2]=As3, [3]=J, [4]=I22, [5]=I33, [6]=Mass, [7]=Weight.</item>
/// <item><b>Area</b> (10 valores): [0]=f11, [1]=f22, [2]=f12, [3]=m11, [4]=m22, [5]=m12,
///      [6]=v13, [7]=v23, [8]=Mass, [9]=Weight.</item>
/// </list></summary>
/// <param name="Nombre">Nombre de la PropFrame / PropArea en ETABS.</param>
/// <param name="EsFrame">true = PropFrame (col/viga/brace); false = PropArea (muro/losa).</param>
/// <param name="TipoUso">Clasificación obtenida al agregar los objetos que la usan.</param>
/// <param name="Material">Concreto / Acero / Otro, desde cPropMaterial.GetMaterial.</param>
/// <param name="MaterialNombre">Nombre literal del material en ETABS (para trazabilidad).</param>
/// <param name="ModifiersActuales">Valores actuales en el modelo (8 o 10 según el tipo).</param>
/// <param name="CantidadObjetos">Cuántos objetos usan esta sección en esta clasificación.</param>
public sealed record SeccionFisurable(
    string Nombre,
    bool EsFrame,
    TipoElementoFisurable TipoUso,
    MaterialFisurable Material,
    string MaterialNombre,
    IReadOnlyList<double> ModifiersActuales,
    int CantidadObjetos);
