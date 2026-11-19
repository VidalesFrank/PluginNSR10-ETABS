using NSR10.Core.Modelos;
using NSR10.EtabsAdapter;
using NSR10.EtabsAdapter.Modelos;

namespace NSR10.Plugin;

/// <summary>Estado compartido entre pestañas del formulario principal. Simple y mutable:
/// cada pestaña lee lo que necesita y escribe sus salidas. El evento <see cref="Cambio"/>
/// permite a las pestañas refrescarse cuando un dato que les interesa cambia.</summary>
public sealed class EstadoPlugin
{
    public EtabsSession Sesion { get; }
    public ModeloReader Modelo { get; }
    public CasosReader Casos { get; }
    public AnalisisReader Analisis { get; }
    public TablasIrregularidadReader Tablas { get; }
    public AjusteWriter Ajuste { get; }
    public ElementosVerticalesReader Verticales { get; }
    public DesplazamientosJointReader Derivas { get; }
    public CortantesElementosVerticalesReader CortantesElem { get; }

    // Cache de joints verticales del modelo (nombre → datos). Se puebla la primera vez
    // que lo pide una pestaña y se refresca cuando el usuario fuerza recarga.
    public Dictionary<string, JointVertical> JointsVerticales { get; } = new(StringComparer.OrdinalIgnoreCase);

    // Preferencia de UI: cuando está activo, el chequeo torsional 1aP/1bP usa la ruta
    // detallada por joints de elementos verticales (ignorando la tabla agregada de ETABS).
    public bool UsarChequeoTorsionalDetallado { get; set; }

    // IDs de los 4 joints esquineros del edificio para el chequeo torsional por pares
    // (NSR-10 A.3.3.1.1). Se asume columnas pasantes: un mismo joint "esquinero" existe
    // en todos los pisos. El usuario puede sobrescribir manualmente.
    public List<string> EsquinasTorsionales { get; } = new();

    public IReadOnlyList<Piso> Pisos { get; set; } = Array.Empty<Piso>();
    public IReadOnlyList<CasoCarga> CasosDetectados { get; set; } = Array.Empty<CasoCarga>();
    public IReadOnlyList<string> Combinaciones { get; set; } = Array.Empty<string>();

    // Sitio
    public Municipio? Municipio { get; set; }
    public TipoSuelo Suelo { get; set; } = TipoSuelo.D;
    public GrupoUso Grupo { get; set; } = GrupoUso.I;
    public Sistema SistemaSismico { get; set; } = SistemasEstructurales.OtrosSistemas;
    public double R0 { get; set; } = 7.0;
    public string? PisoBase { get; set; }
    public double HnMetros { get; set; }

    // Casos
    public string? CasoModal { get; set; }
    public string? CasoRsX { get; set; }
    public string? CasoRsY { get; set; }

    // Modal → Fhe
    public double TModalX { get; set; }
    public double TModalY { get; set; }
    public double MasaKg { get; set; }
    public OpcionTParaCyK OpcionT { get; set; } = OpcionTParaCyK.TDef;

    // Fuente de masa (null = agregar automáticamente desde Mass Summary; si no, caso o combo).
    public string? FuenteMasaNombre { get; set; }
    public bool FuenteMasaEsCombo { get; set; }

    // Detalles por irregularidad para el panel drill-down (Fase 5 — mejora UX).
    public Dictionary<CodigoIrregularidad, DeteccionAutomatica> DeteccionesAuto { get; } = new();

    // Resultados calculados
    public ResultadoEspectro? Espectro { get; set; }
    public ResultadoPeriodo? Periodo { get; set; }
    public ResultadoFhe? Fhe { get; set; }
    public ResultadoIrregularidades? Irregularidades { get; set; }
    public ResumenAjuste? Ajustado { get; set; }

    public event Action? Cambio;
    public void Notificar() => Cambio?.Invoke();

    public EstadoPlugin(EtabsSession sesion)
    {
        Sesion = sesion;
        Modelo = new ModeloReader(sesion);
        Casos = new CasosReader(sesion);
        Analisis = new AnalisisReader(sesion);
        Tablas = new TablasIrregularidadReader(sesion);
        Ajuste = new AjusteWriter(sesion, Analisis, Casos);
        Verticales = new ElementosVerticalesReader(sesion);
        Derivas = new DesplazamientosJointReader(sesion);
        CortantesElem = new CortantesElementosVerticalesReader(sesion);
    }

    public DatosSitio? ConstruirSitio()
    {
        if (Municipio is null) return null;
        return new DatosSitio(Municipio, Suelo, Grupo, SistemaSismico, HnMetros);
    }
}
