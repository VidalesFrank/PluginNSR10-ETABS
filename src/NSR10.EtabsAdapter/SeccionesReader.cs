using ETABSv1;
using NSR10.Core.Modelos;
using NSR10.EtabsAdapter.Api;

namespace NSR10.EtabsAdapter;

/// <summary>Lee las secciones fisurables del modelo (PropFrame y PropArea), clasifica cada
/// una por el uso real que se le da en los objetos del modelo (columna / viga / brace / muro /
/// losa), detecta el material (concreto / acero / otro) y devuelve una lista con sus
/// modificadores actuales para que el usuario pueda editarlos y aplicar fisuración.
///
/// Solo lectura: no toca el modelo. La escritura va a <c>ModificadoresWriter</c> (Fase 8b).
/// </summary>
public sealed class SeccionesReader
{
    private readonly EtabsSession _sesion;

    public SeccionesReader(EtabsSession sesion) => _sesion = sesion;

    /// <summary>Devuelve todas las secciones del modelo clasificadas y con sus modifiers.
    /// Una misma PropFrame que se use tanto como columna como viga aparece dos veces
    /// (una por tipo de uso) para que el usuario pueda aplicar factores distintos.</summary>
    public IReadOnlyList<SeccionFisurable> ListarSecciones()
    {
        var m = _sesion.Modelo;

        var usoFrameSecciones = ContarUsoPorSeccionFrame(m);
        var usoAreaSecciones = ContarUsoPorSeccionArea(m);

        // Cache de material por nombre, para evitar llamadas repetidas al COM
        var cacheMaterial = new Dictionary<string, (MaterialFisurable, string)>(StringComparer.OrdinalIgnoreCase);
        MaterialFisurable TipoMaterial(string matName, out string nombreReal)
        {
            if (cacheMaterial.TryGetValue(matName, out var tup))
            { nombreReal = tup.Item2; return tup.Item1; }
            eMatType tipo = eMatType.NoDesign;
            int color = 0; string notas = string.Empty; string guid = string.Empty;
            int ret = m.PropMaterial.GetMaterial(matName, ref tipo, ref color, ref notas, ref guid);
            var mapped = ret != 0 ? MaterialFisurable.Otro
                       : tipo == eMatType.Concrete ? MaterialFisurable.Concreto
                       : tipo is eMatType.Steel or eMatType.ColdFormed ? MaterialFisurable.Acero
                       : MaterialFisurable.Otro;
            cacheMaterial[matName] = (mapped, matName);
            nombreReal = matName;
            return mapped;
        }

        var resultado = new List<SeccionFisurable>();

        // Frames: PropFrame. En ETABS v23 el enum eFramePropType no tiene "NotDefined";
        // pasar 0 devuelve todas las secciones definidas en el modelo (convención COM).
        int nFrame = 0; string[] nombresFrame = Array.Empty<string>();
        Check.Ok(m.PropFrame.GetNameList(ref nFrame, ref nombresFrame, (eFramePropType)0),
            "PropFrame.GetNameList");
        foreach (var nombre in nombresFrame)
        {
            string mat = string.Empty;
            m.PropFrame.GetMaterial(nombre, ref mat);
            var material = TipoMaterial(mat, out var matNombre);

            double[] mods = new double[8];
            if (m.PropFrame.GetModifiers(nombre, ref mods) != 0 || mods.Length != 8)
                mods = new double[] { 1, 1, 1, 1, 1, 1, 1, 1 };

            // Si la sección se usa en varios roles (col y viga), una fila por rol; si no
            // aparece en los objetos, la listamos como "Otro" con cantidad 0.
            if (!usoFrameSecciones.TryGetValue(nombre, out var usos) || usos.Count == 0)
            {
                resultado.Add(new SeccionFisurable(
                    nombre, EsFrame: true,
                    TipoUso: TipoElementoFisurable.Otro,
                    Material: material, MaterialNombre: matNombre,
                    ModifiersActuales: mods,
                    CantidadObjetos: 0));
                continue;
            }
            foreach (var kv in usos)
                resultado.Add(new SeccionFisurable(
                    nombre, EsFrame: true,
                    TipoUso: kv.Key,
                    Material: material, MaterialNombre: matNombre,
                    ModifiersActuales: mods,
                    CantidadObjetos: kv.Value));
        }

        // Areas: PropArea — tipos 1 wall, 2 slab, 3 deck (consultamos los 3)
        foreach (var propType in new[] { 1, 2, 3 })
        {
            int nArea = 0; string[] nombresArea = Array.Empty<string>();
            int retLista = m.PropArea.GetNameList(ref nArea, ref nombresArea, propType);
            if (retLista != 0) continue;
            foreach (var nombre in nombresArea)
            {
                string matNombre = DetectarMaterialArea(m, nombre, propType);
                var material = TipoMaterial(matNombre, out var matReal);

                double[] mods = new double[10];
                if (m.PropArea.GetModifiers(nombre, ref mods) != 0 || mods.Length != 10)
                    mods = new double[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };

                if (!usoAreaSecciones.TryGetValue(nombre, out var usos) || usos.Count == 0)
                {
                    var tipoDefecto = propType == 1 ? TipoElementoFisurable.MuroPier
                                    : propType is 2 or 3 ? TipoElementoFisurable.Losa
                                    : TipoElementoFisurable.Otro;
                    resultado.Add(new SeccionFisurable(
                        nombre, EsFrame: false,
                        TipoUso: tipoDefecto,
                        Material: material, MaterialNombre: matReal,
                        ModifiersActuales: mods,
                        CantidadObjetos: 0));
                    continue;
                }
                foreach (var kv in usos)
                    resultado.Add(new SeccionFisurable(
                        nombre, EsFrame: false,
                        TipoUso: kv.Key,
                        Material: material, MaterialNombre: matReal,
                        ModifiersActuales: mods,
                        CantidadObjetos: kv.Value));
            }
        }

        return resultado
            .OrderBy(s => s.EsFrame ? 0 : 1)
            .ThenBy(s => s.TipoUso)
            .ThenBy(s => s.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Recorre todos los FrameObj y agrega: sección → (tipoUso → cantidad).</summary>
    private static Dictionary<string, Dictionary<TipoElementoFisurable, int>> ContarUsoPorSeccionFrame(cSapModel m)
    {
        var res = new Dictionary<string, Dictionary<TipoElementoFisurable, int>>(StringComparer.OrdinalIgnoreCase);
        int n = 0; string[] nombres = Array.Empty<string>();
        if (m.FrameObj.GetNameList(ref n, ref nombres) != 0) return res;

        foreach (var frame in nombres)
        {
            string prop = string.Empty, sAuto = string.Empty;
            if (m.FrameObj.GetSection(frame, ref prop, ref sAuto) != 0 || string.IsNullOrEmpty(prop))
                continue;

            eFrameDesignOrientation orient = eFrameDesignOrientation.Null;
            if (m.FrameObj.GetDesignOrientation(frame, ref orient) != 0) continue;

            var tipo = orient switch
            {
                eFrameDesignOrientation.Column => TipoElementoFisurable.Columna,
                eFrameDesignOrientation.Beam   => TipoElementoFisurable.Viga,
                eFrameDesignOrientation.Brace  => TipoElementoFisurable.Brace,
                _                              => TipoElementoFisurable.Otro,
            };

            if (!res.TryGetValue(prop, out var inner))
                res[prop] = inner = new Dictionary<TipoElementoFisurable, int>();
            inner[tipo] = inner.GetValueOrDefault(tipo) + 1;
        }
        return res;
    }

    /// <summary>Recorre todos los AreaObj y agrega: sección → (tipoUso → cantidad). Distingue
    /// muro pier / muro spandrel / losa consultando <c>AreaObj.GetPier</c>, <c>GetSpandrel</c>
    /// y <c>GetDesignOrientation</c>.</summary>
    private static Dictionary<string, Dictionary<TipoElementoFisurable, int>> ContarUsoPorSeccionArea(cSapModel m)
    {
        var res = new Dictionary<string, Dictionary<TipoElementoFisurable, int>>(StringComparer.OrdinalIgnoreCase);
        int n = 0; string[] nombres = Array.Empty<string>();
        if (m.AreaObj.GetNameList(ref n, ref nombres) != 0) return res;

        foreach (var area in nombres)
        {
            string prop = string.Empty;
            if (m.AreaObj.GetProperty(area, ref prop) != 0 || string.IsNullOrEmpty(prop))
                continue;

            eAreaDesignOrientation orient = eAreaDesignOrientation.Null;
            m.AreaObj.GetDesignOrientation(area, ref orient);

            TipoElementoFisurable tipo;
            if (orient == eAreaDesignOrientation.Wall)
            {
                string pier = string.Empty, spandrel = string.Empty;
                m.AreaObj.GetPier(area, ref pier);
                m.AreaObj.GetSpandrel(area, ref spandrel);
                // Si el muro tiene spandrel asignado (y no pier), lo tratamos como spandrel;
                // si tiene pier o nada, como muro pier (el default y lo más común).
                tipo = !string.IsNullOrEmpty(spandrel) && string.IsNullOrEmpty(pier)
                    ? TipoElementoFisurable.MuroSpandrel
                    : TipoElementoFisurable.MuroPier;
            }
            else
            {
                tipo = orient switch
                {
                    eAreaDesignOrientation.Floor => TipoElementoFisurable.Losa,
                    _                            => TipoElementoFisurable.Otro,
                };
            }

            if (!res.TryGetValue(prop, out var inner))
                res[prop] = inner = new Dictionary<TipoElementoFisurable, int>();
            inner[tipo] = inner.GetValueOrDefault(tipo) + 1;
        }
        return res;
    }

    /// <summary>Lee el material de una PropArea escogiendo el getter adecuado al tipo.
    /// Devuelve string vacío si no se puede identificar.</summary>
    private static string DetectarMaterialArea(cSapModel m, string nombre, int propType)
    {
        string mat = string.Empty;
        if (propType == 1) // wall
        {
            eWallPropType wallType = default;
            eShellType shellType = default;
            double thickness = 0; int color = 0; string notes = string.Empty; string guid = string.Empty;
            m.PropArea.GetWall(nombre, ref wallType, ref shellType, ref mat, ref thickness, ref color, ref notes, ref guid);
        }
        else if (propType is 2 or 3) // slab o deck
        {
            eSlabType slabType = default;
            eShellType shellType = default;
            double thickness = 0; int color = 0; string notes = string.Empty; string guid = string.Empty;
            m.PropArea.GetSlab(nombre, ref slabType, ref shellType, ref mat, ref thickness, ref color, ref notes, ref guid);
        }
        return mat;
    }
}
