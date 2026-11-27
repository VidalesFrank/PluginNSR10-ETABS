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
    public DerivasReader DerivasPorModo { get; }
    public CortantesPisoReader CortantesPiso { get; }
    public SeccionesReader Secciones { get; }
    public ModificadoresWriter Modificadores { get; }

    // Fisuración (Fase 8b): modificadores de sección capturados antes del primer apply.
    // Se usan para revertir al estado elástico exacto. Se persisten en el JSON del proyecto.
    public List<ModificadoresOriginal> ModificadoresOriginales { get; } = new();

    // Fisuración (Fase 8c): snapshots de comportamiento antes/después de fisurar. Permiten
    // comparar lado a lado los dos escenarios sin re-correr análisis. Se persisten al JSON.
    public SnapshotEscenario? SnapshotElastico { get; set; }
    public SnapshotEscenario? SnapshotFisurado { get; set; }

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

    // Esquinas pendientes de resolución (vienen del JSON como coordenadas X,Y porque los
    // Names pueden cambiar entre ediciones del modelo ETABS). Se convierten a Names cuando
    // el cache de JointsVerticales está disponible (al entrar a Irregularidades).
    public List<CoordEsquina> EsquinasPorCoords { get; } = new();

    // Historial lite de corridas de irregularidades para auditoría (3c). Se agrega snapshot
    // cuando el valor de R resultante cambia desde la última. Se persiste al JSON.
    public List<SnapshotCorrida> Historial { get; } = new();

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

    // Sistema resistente NSR-10 con categoría de disipación. Al setearlos, el R0 se recalcula
    // automáticamente desde el catálogo (salvo que R0OverrideManual esté activo).
    public SistemaResistente? SistemaResistente { get; set; }
    public CategoriaDisipacion Categoria { get; set; } = CategoriaDisipacion.DMO;
    public bool R0OverrideManual { get; set; }

    // Casos
    public string? CasoModal { get; set; }
    public string? CasoRsX { get; set; }
    public string? CasoRsY { get; set; }

    // Casos sísmicos (Quake o RS) para evaluar irregularidades direccionales. Se separan de
    // CasoRsX/CasoRsY (que están reservados para el ajuste dinámico de Fase 6/7 y deben ser
    // RS obligatoriamente) porque el usuario puede querer usar FHE estático para evaluar
    // torsión / piso flexible sin cambiar la configuración del ajuste.
    public string? CasoIrregX { get; set; }
    public string? CasoIrregY { get; set; }

    // Combinaciones (o casos) para el chequeo de derivas por dirección. Pueden ser combos
    // del modelo o casos sísmicos; se persisten al JSON del proyecto.
    public string? ComboDerivaX { get; set; }
    public string? ComboDerivaY { get; set; }

    // Modo de deriva que alimenta P-Δ. Default = Verticales (lo más conservador para
    // estabilidad). El usuario lo cambia con radio buttons en la pestaña P-Δ.
    public ModoDeriva ModoPDelta { get; set; } = ModoDeriva.Verticales;

    // Estado del modelo para evaluar derivas — afecta el límite por defecto en A.6.4:
    // Elástico → 1.0 %, Fisurado → 1.0/0.70 ≈ 1.4286 %. Persiste en el JSON del proyecto.
    public bool EsModeloFisurado { get; set; } = false;

    // Modo de deriva seleccionado para la pestaña Comparación (Elástico vs Fisurado).
    // Default = Entrepiso (tabla ETABS "Story Drifts").
    public ModoDeriva ModoDerivaComparacion { get; set; } = ModoDeriva.Entrepiso;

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
        DerivasPorModo = new DerivasReader(sesion, Tablas.Helper, Derivas);
        CortantesPiso = new CortantesPisoReader(sesion, Tablas.Helper);
        Secciones = new SeccionesReader(sesion);
        Modificadores = new ModificadoresWriter(sesion);
    }

    public DatosSitio? ConstruirSitio()
    {
        if (Municipio is null) return null;
        return new DatosSitio(Municipio, Suelo, Grupo, SistemaSismico, HnMetros);
    }
}
