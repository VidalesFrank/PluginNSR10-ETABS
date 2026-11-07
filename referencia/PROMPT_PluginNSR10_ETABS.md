# Plugin ETABS — Ajuste dinámico e irregularidades según NSR-10

> **Cómo usar este documento:** cópialo a la raíz de un repositorio nuevo junto con
> `municipios_nsr10.csv` y la hoja de referencia `AjusteFHE_V02.xlsx` (en `/referencia`).
> En Claude Code pide: *"Lee PROMPT_PluginNSR10_ETABS.md, crea el CLAUDE.md del proyecto
> a partir de él y arranca con la Fase 0."* Trabaja fase por fase y no avances sin
> cumplir los criterios de aceptación de cada una.

---

## 1. Contexto

Soy ingeniero estructural en Colombia. Modelo en **ETABS v23.2.0** (Windows). Después de
cada análisis repito un procedimiento manual (hoy en Excel, ver `/referencia/AjusteFHE_V02.xlsx`):

1. Calcular el espectro elástico NSR-10 (A.2.6) y el período aproximado Ta, CuTa (A.4.2).
2. Calcular el cortante basal de la Fuerza Horizontal Equivalente: Vs = Sa·g·M (A.4.3).
3. Revisar las irregularidades en planta y altura (A.3.3) y obtener φp, φa, φr → R = φa·φp·φr·R0.
4. Comparar el cortante basal dinámico con el 80 % (regular) o el 90 % (irregular) de Vs
   (A.5.4.5) y, si es menor, escalar los casos de espectro de respuesta.

**Objetivo:** un plugin de ETABS que haga todo esto, deje el modelo ajustado y listo para
continuar con el diseño, y genere una memoria en Excel.

## 2. Decisiones de diseño ya tomadas (no cambiar sin consultarme)

1. **Espectro elástico en ETABS; R se aplica en las combinaciones.** La función espectral del
   modelo es el espectro elástico (sin R). El ajuste compara cortantes elásticos con elásticos.
2. **Torsión accidental y Ax entran en el alcance** (fase 7): calcular Ax por piso y reportarlo,
   con opción de aplicarlo.
3. **Rigidez de piso:** se usa la que reporta ETABS (tabla *Story Stiffness*, cortante/deriva).
4. **Casos de carga:** el plugin los **detecta automáticamente** (estáticos tipo Quake,
   espectrales, modal) y **el usuario confirma** cuáles son X y Y antes de calcular.
5. **El ajuste solo se aplica automáticamente cuando hay que incrementar.** Si el dinámico ya
   supera el porcentaje requerido, se deja la nota con el factor que permitiría reducir, y un
   botón separado y explícito para que **el usuario decida** si reduce.

## 3. Stack y arquitectura

- **C# / .NET 8** (`net8.0-windows`), Visual Studio 2022 o `dotnet` CLI. ETABS v22+ admite
  plugins .NET 8.
- Referencia a `ETABSv1.dll` desde `C:\Program Files\Computers and Structures\ETABS 23\`
  con `<Private>false</Private>` y `<ExcludeAssets>runtime</ExcludeAssets>`.
  En el .csproj del plugin: `<EnableDynamicLoading>true</EnableDynamicLoading>` y `<UseWindowsForms>true</UseWindowsForms>`.
- **UI:** WinForms con formulario **no modal**. Es obligatorio llamar
  `pluginCallback.Finish(errorCode)` en el evento de cierre del formulario; si no, ETABS se cuelga.
- **Documentación de la API:** el archivo CHM de la API en la carpeta de instalación de ETABS
  (`CSI API ETABS v1.chm`). **Antes de usar cualquier método, verifica su firma exacta en esa
  documentación o con reflexión sobre la DLL.** Las firmas que cito abajo son orientativas.

### Estructura de la solución

```
NSR10Etabs.sln
├─ src/NSR10.Core/          # Cálculo puro NSR-10. SIN dependencia de ETABS. 100 % testeable.
│   ├─ Data/municipios_nsr10.csv (recurso embebido), tablas Fa/Fv, Ct/α
│   ├─ Espectro.cs, PeriodoAproximado.cs, Fhe.cs, Irregularidades.cs, AjusteDinamico.cs
│   └─ Modelos (records): DatosSitio, DatosPiso, ResultadoAjuste, ...
├─ src/NSR10.EtabsAdapter/  # Única capa que toca ETABSv1. Lee y escribe el modelo.
├─ src/NSR10.Plugin/        # cPlugin + formularios WinForms. Delgado: orquesta Core + Adapter.
├─ src/NSR10.Reporte/       # Memoria Excel con ClosedXML.
├─ tools/DevHarness/        # Consola que se ADJUNTA a un ETABS abierto (para depurar sin
│                           #   recargar el plugin). Usa el mismo Adapter.
└─ tests/NSR10.Core.Tests/  # xUnit con los casos de referencia de la sección 9.
```

**Regla:** toda la lógica normativa vive en `NSR10.Core`. El Adapter solo traduce entre
ETABS y los modelos del Core. Así se valida la norma sin abrir ETABS.

## 4. Flujo funcional del plugin

```
[1] Abrir plugin → leer modelo (unidades → kN, m, C; restaurar al cerrar)
[2] Cargar datos previos si existe <modelo>.nsr10.json junto al .EDB
[3] Pestaña "Sitio": municipio (combo con búsqueda) → Aa, Av, zona; suelo A–E (F bloqueado
    con aviso); grupo de uso → I; sistema estructural → Ct, α; R0 (entrada manual);
    nivel base (combo de pisos, por defecto Base); hn calculado (editable)
[4] Pestaña "Casos": detección automática + confirmación del usuario
       - Caso modal, casos RS X/Y, patrones estáticos Quake X/Y (con/sin excentricidad)
[5] Verificar que el modelo esté analizado; si no, ofrecer correr el análisis
[6] Pestaña "Modal": períodos, % de participación, T fundamental X/Y, chequeo ΣU ≥ 90 %
[7] Pestaña "FHE": Ta, Cu, CuTa, T def, Sa, masa, Vs, k  (con trazabilidad de cada valor)
[8] Pestaña "Irregularidades": automáticas + checklist manual → φp, φa, φr, R
[9] Pestaña "Ajuste": V dinámico vs %·Vs por dirección → factor → [Aplicar ajuste]
       → respaldo .EDB → desbloquear → escalar casos RS → re-analizar → verificar
[10] Exportar memoria Excel + guardar <modelo>.nsr10.json
```

## 5. Especificación de cálculo (NSR10.Core)

### 5.1 Parámetros de sitio
- Municipio → Aa, Av, zona, desde `municipios_nsr10.csv` (municipio, codigo_dane, Aa, Av,
  zona_amenaza; 1 118 filas). Hay nombres repetidos en distintos departamentos: mostrar el
  código DANE para distinguirlos.
- **Fa** (Tabla A.2.4-3) y **Fv** (Tabla A.2.4-4) por tipo de suelo, con **interpolación lineal**
  para valores intermedios de Aa/Av. Por debajo de 0.05 se toma la primera columna; por encima
  de 0.50, la última. Perfil F → error: requiere estudio de amplificación (A.2.10).

  | Fa | ≤0.1 | 0.15 | 0.2 | 0.25 | 0.3 | 0.35 | 0.4 | 0.45 | ≥0.5 |
  |---|---|---|---|---|---|---|---|---|---|
  | A | 0.8 | 0.8 | 0.8 | 0.8 | 0.8 | 0.8 | 0.8 | 0.8 | 0.8 |
  | B | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 |
  | C | 1.2 | 1.2 | 1.2 | 1.15 | 1.1 | 1.05 | 1.0 | 1.0 | 1.0 |
  | D | 1.6 | 1.5 | 1.4 | 1.3 | 1.2 | 1.15 | 1.1 | 1.05 | 1.0 |
  | E | 2.5 | 2.1 | 1.7 | 1.45 | 1.2 | 1.05 | 0.9 | 0.9 | 0.9 |

  | Fv | ≤0.1 | 0.15 | 0.2 | 0.25 | 0.3 | 0.35 | 0.4 | 0.45 | ≥0.5 |
  |---|---|---|---|---|---|---|---|---|---|
  | A | 0.8 | 0.8 | 0.8 | 0.8 | 0.8 | 0.8 | 0.8 | 0.8 | 0.8 |
  | B | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 | 1.0 |
  | C | 1.7 | 1.65 | 1.6 | 1.55 | 1.5 | 1.45 | 1.4 | 1.35 | 1.3 |
  | D | 2.4 | 2.2 | 2.0 | 1.9 | 1.8 | 1.7 | 1.6 | 1.55 | 1.5 |
  | E | 3.5 | 3.35 | 3.2 | 3.0 | 2.8 | 2.6 | 2.4 | 2.4 | 2.4 |

  (La columna 0.05 es igual a la de 0.1. Verifica contra `/referencia/AjusteFHE_V02.xlsx`, hoja `Fa-Fv`.)
- **I** por grupo de uso: I = 1.00, II = 1.10, III = 1.25, IV = 1.50.

### 5.2 Espectro elástico de aceleraciones (A.2.6), en g
- Tc = 0.48·Av·Fv / (Aa·Fa);  TL = 2.4·Fv
- T < Tc → Sa = 2.5·Aa·Fa·I
- Tc ≤ T ≤ TL → Sa = 1.2·Av·Fv·I / T
- T > TL → Sa = 1.2·Av·Fv·TL·I / T²
- Función `Sa(T)` y generador de puntos (discretización densa en la transición) para comparar
  con la función espectral del modelo.

### 5.3 Período (A.4.2)
- Ct, α por sistema (Tabla A.4.2-1):
  - Pórticos de concreto reforzado no limitados por elementos más rígidos: Ct = 0.047, α = 0.90
  - Pórticos de acero estructural no limitados: Ct = 0.072, α = 0.80
  - Pórticos arriostrados de acero con diagonales excéntricas restringidas a pandeo: Ct = 0.073, α = 0.75
  - Todos los otros sistemas: Ct = 0.049, α = 0.75
- Ta = Ct·hn^α (hn en m, medido desde el **nivel base elegido**)
- **Cu = max(1.75 − 1.2·Av·Fv ; 1.20)** ← la hoja Excel actual NO aplica el mínimo 1.20; corregirlo.
- T modal por dirección = modo con mayor participación de masa UX (o UY). Editable.
- T def = min(T modal, Cu·Ta)

### 5.4 FHE (A.4.3)
- M = masa por encima del nivel base (de la tabla *Mass Summary by Story*, usando la fuente de
  masa del modelo). Mostrarla y permitir sobrescribirla.
- Vs = Sa(T def)·g·M   (g = 9.81 m/s², M en kg → Vs en kN /1000; o trabajar en t/kN coherente)
- k = 1.0 si T ≤ 0.5 s;  0.75 + 0.5·T si 0.5 < T ≤ 2.5 s;  2.0 si T > 2.5 s
- **Opción configurable "T para el coeficiente estático (C) y k":** `TDef` (por defecto) o `TModal`.
  La hoja actual usa Sa(T modal) y k(T modal) para los datos de los patrones estáticos de ETABS,
  pero Sa(T def) para Vs. Reportar ambos valores siempre.

### 5.5 Irregularidades (A.3.3) → coeficientes
φp = mínimo de los φ de las irregularidades en planta presentes (1 si ninguna).
φa = ídem en altura. φr = 0.75 si hay ausencia de redundancia, 1.0 si no.
**← La hoja actual pone 0.9 aunque la irregularidad presente sea de 0.8; corregir con el mínimo.**
R = φa·φp·φr·R0. Estructura "irregular" para A.5.4.5 si φp < 1 o φa < 1 (sobrescribible).

| Código | Descripción | φ | Detección |
|---|---|---|---|
| 1aP | Torsional: deriva máx. en un extremo > 1.2 × promedio de los extremos | 0.9 | **Auto** (*Story Max Over Avg Drifts*), solo con diafragma rígido |
| 1bP | Torsional extrema: > 1.4 × promedio | 0.8 | **Auto** |
| 2P | Retrocesos excesivos en las esquinas | 0.9 | Manual |
| 3P | Discontinuidad en el diafragma | 0.9 | Manual |
| 4P | Desplazamiento del plano de acción de elementos verticales | 0.8 | Manual |
| 5P | Sistemas no paralelos | 0.9 | Manual |
| 1aA | Piso flexible: K_i < 0.70·K_i+1  o  < 0.80·prom(K de los 3 pisos superiores) | 0.9 | **Auto** (*Story Stiffness*) |
| 1bA | Piso flexible extremo: < 0.60·K_i+1  o  < 0.70·prom(3 superiores) | 0.8 | **Auto** |
| 2A | Distribución de masa: m_i > 1.5·m de un piso adyacente (excepto cubierta más liviana que el piso inferior) | 0.9 | **Auto** (*Mass Summary by Story*) |
| 3A | Geométrica: dimensión horizontal del sistema de resistencia > 1.3 × la de un piso adyacente | 0.9 | **Semiautomática**: extensión en planta por piso (bounding box de los objetos verticales); el usuario confirma |
| 4A | Desplazamiento dentro del plano de acción | 0.8 | Manual |
| 5aA | Piso débil: resistencia < 0.80 × la del piso superior | 0.9 | Manual |
| 5bA | Piso débil extremo: < 0.65 × la del piso superior | 0.8 | Manual |
| — | Ausencia de redundancia | φr = 0.75 | Manual |

- Las verificaciones automáticas se hacen **por dirección y por caso elegido** (estático con
  excentricidad +/− o dinámico) y se muestran **piso a piso** con el valor que las dispara.
- El usuario puede **sobrescribir** cualquier resultado automático, dejando una nota obligatoria.
- Mostrar una advertencia para que el usuario verifique las restricciones de las irregularidades
  extremas según la zona de amenaza sísmica (A.3.3). No bloquear.

### 5.6 Ajuste dinámico (A.5.4.5)
Por dirección d ∈ {X, Y}:
- p = 0.90 si es irregular; 0.80 si es regular
- V_obj = p·Vs_d
- V_din = cortante del caso RS en la dirección d **en el nivel base elegido**:
  - si el nivel base es *Base* → `Results.BaseReact` (|FX| o |FY|)
  - si no (sótanos) → tabla *Story Forces*, VX/VY en la parte inferior del piso inmediatamente
    superior al nivel base
- factor = V_obj / V_din
- **factor > 1** → requiere ajuste: SF_nuevo = SF_actual × factor × (1 + tol), tol = 0.001 configurable
- **factor ≤ 1** → no se modifica. Mostrar "El dinámico supera el mínimo; podría reducirse con
  factor = X". Botón separado **[Reducir al mínimo]** con confirmación explícita.
- El proceso es **idempotente**: si se corre otra vez sobre un modelo ya ajustado, el factor da ≈1
  y no se hace nada.
- Si un caso RS tiene cargas en ambas direcciones (U1 y U2), se escalan **todas** sus cargas con el
  mismo factor y se avisa.
- Derivas: reportar las derivas del caso RS antes y después del ajuste (las nuevas salen del
  re-análisis, no se extrapolan).

### 5.7 Torsión accidental (Fase 7)
- Ax = (δmax / (1.2·δprom))², con 1.0 ≤ Ax ≤ 3.0, por piso y dirección, solo si hay 1aP o 1bP.
- Reportar Ax por piso. Opción: aplicar excentricidad = 0.05·Ax en los patrones estáticos y en
  la excentricidad de diafragma de los casos RS (por piso si la API lo permite; si no, con el
  máximo Ax, que es conservador, y avisando).

## 6. Integración con ETABS (NSR10.EtabsAdapter)

> **Verifica cada firma en la documentación CHM de la API de ETABS v23 antes de usarla.**
> Todas las llamadas devuelven `int` (0 = OK): envuélvelas en un helper `Check(ret, "contexto")`
> que lance una excepción con un mensaje legible.

| Necesidad | API (orientativo) |
|---|---|
| Unidades | `SapModel.GetPresentUnits` / `SetPresentUnits(eUnits.kN_m_C)` y restaurar al final |
| Ruta del modelo | `SapModel.GetModelFilename` |
| Pisos y elevaciones | `SapModel.Story.GetStories_2` (o `GetStories`) |
| Lista y tipos de casos | `LoadCases.GetNameList`, `LoadCases.GetTypeOAPI` |
| Cargas de un caso RS | `LoadCases.ResponseSpectrum.GetLoads` / `SetLoads` |
| Excentricidad RS | `LoadCases.ResponseSpectrum.GetDiaphragmEccentricityOverride` / `GetEccentricity` / `SetEccentricity` |
| Patrones sísmicos | `LoadPatterns.GetNameList`, `LoadPatterns.GetLoadType` (eLoadPatternType.Quake) |
| Coeficiente de usuario | `LoadPatterns.AutoSeismic.GetUserCoefficient` / `SetUserCoefficient` (C, K, excentricidad) |
| Función espectral | `Func.GetValues` (para comparar con el espectro NSR-10) |
| Estado del análisis | `Analyze.GetCaseStatus`, `SapModel.GetModelIsLocked` / `SetModelIsLocked(false)` |
| Correr el análisis | `Analyze.RunAnalysis` |
| Selección de salida | `Results.Setup.DeselectAllCasesAndCombosForOutput`, `SetCaseSelectedForOutput` |
| Períodos y masas | `Results.ModalParticipatingMassRatios` (o la tabla *Modal Participating Mass Ratios*) |
| Reacciones en la base | `Results.BaseReact` |
| Tablas | `DatabaseTables.GetTableForDisplayArray(...)`: *Story Max Over Avg Drifts*, *Story Stiffness*, *Mass Summary by Story*, *Story Forces*, *Story Drifts* |
| Combinaciones | `RespCombo.GetNameList`, `RespCombo.GetCaseList` |
| Guardar | `SapModel.File.Save` |

**Notas importantes**
- Los nombres de tabla y de columna pueden variar entre versiones. Usa un método
  `ListAvailableTables()` en el DevHarness y **no supongas índices de columna**: busca las
  columnas por nombre de encabezado.
- Modificar un caso RS exige desbloquear el modelo, lo cual **borra los resultados**. Secuencia
  obligatoria: guardar → copiar el `.EDB` a `<nombre>_preAjusteNSR10_<fecha>.EDB` →
  desbloquear → `SetLoads` → `RunAnalysis` → releer resultados → verificar.
- Los valores RS de `BaseReact` son envolventes positivas: usar el valor absoluto.
- DevHarness: adjuntarse a la instancia abierta (en v23 revisa `cHelper.GetObject` /
  `GetObjectProcess` con "CSI.ETABS.API.ETABSObject").

## 7. Reporte y persistencia
- `<modelo>.nsr10.json` junto al `.EDB`: todos los datos de entrada, los casos elegidos, las
  decisiones manuales y sus notas, y el historial de ajustes (fecha, SF antes y después, factor).
- Memoria Excel (ClosedXML), en español, con las hojas: **Resumen**, **Espectro** (tabla y
  gráfico), **Modal**, **FHE**, **Irregularidades** (piso a piso, con el criterio que se usó),
  **Ajuste** (antes y después por dirección) y **Log**. Debe citar el numeral NSR-10 de cada
  verificación.
- Formato numérico colombiano en la UI (coma decimal según la cultura del sistema), pero el JSON
  siempre en cultura invariante.

## 8. Fases de desarrollo y criterios de aceptación

| Fase | Entregable | Criterio de aceptación |
|---|---|---|
| **0** | Solución creada; plugin "Hola" que abre un formulario no modal, muestra el nombre del modelo y cierra limpio | Se carga en ETABS v23.2 (Tools → Add/Show Plug-Ins), y al cerrar ETABS no queda colgado. Instrucciones de registro en el README |
| **1** | `NSR10.Core` completo (5.1 a 5.6) + tests | Pasan todos los casos de la sección 9 |
| **2** | Adapter de lectura + DevHarness | Contra un modelo real imprime: pisos, casos detectados, períodos, masas, cortante RS en la base y tablas de irregularidad |
| **3** | Ajuste (escritura) | Respaldo creado, casos RS escalados, re-análisis y relación final ≥ p en X y Y; si se corre dos veces, la segunda no hace nada |
| **4** | Irregularidades automáticas y checklist | Coinciden con las tablas de ETABS revisadas a mano en un modelo de prueba |
| **5** | UI completa del plugin | El flujo de la sección 4 de punta a punta, con la confirmación de casos |
| **6** | Reporte Excel + JSON | Al abrir de nuevo el plugin se recuperan los datos; la memoria es legible e imprimible |
| **7** | Ax y combinaciones | Ax por piso; listado de combinaciones que usan casos RS con su factor actual y el 1/R propuesto; aplicar solo con confirmación (las combinaciones pueden tener factores 1.0 y 0.3, así que se propone el factor nuevo = signo × fracción / R) |

## 9. Casos de prueba de referencia (golden tests)

**Caso A — Medellín** (de `AjusteFHE_V02.xlsx`): Aa = 0.15, Av = 0.20, suelo D, I = 1.0,
"Todos los otros sistemas" (Ct = 0.049, α = 0.75), hn = 61.62 m, T modal X = 2.160 s, Y = 2.482 s.

| Variable | Esperado |
|---|---|
| Fa / Fv | 1.50 / 2.00 |
| Tc / TL | 0.85333 s / 4.80 s |
| Cu | 1.27 |
| Ta | 1.07767 s |
| CuTa | 1.36865 s |
| Sa(Ta) | 0.44540 g |
| T def X = T def Y | 1.36865 s |
| Sa(T def) | 0.35071 g |
| Sa(T modal X) / Sa(T modal Y) | 0.22222 g / 0.19339 g |
| k(T modal X) / k(T modal Y) | 1.830 / 1.991 |
| k(T def) | 1.43432 |
| Meseta 2.5·Aa·Fa·I | 0.5625 g |

**Caso B — mínimo de Cu:** Av = 0.30, suelo D → Fv = 1.80; 1.75 − 1.2·0.30·1.80 = 1.102 → **Cu = 1.20**.

**Caso C — rama larga:** con el caso A y T = 6.0 s → Sa = 1.2·0.2·2.0·4.8·1.0/36 = 0.064 g.

**Caso D — interpolación:** suelo D, Aa = 0.175 → Fa = 1.45.

**Caso E — φ mínimo:** si se marcan 1aP (0.9) y 4P (0.8) → φp = 0.8.

**Caso F — ajuste:** Vs = 10 000 kN, regular, V_din = 7 000 kN → factor = 8 000/7 000 = 1.142857;
con V_din = 8 500 kN → no se ajusta y se reporta el factor de reducción 0.941.

## 10. Reglas de trabajo para Claude Code
- Explícame el plan de cada fase antes de codificar y espera mi visto bueno en las fases que
  escriben en el modelo (3, 7).
- Nunca modifiques un modelo sin el respaldo del `.EDB`. Nunca borres archivos del usuario.
- Haz commits pequeños por fase, con mensajes en español.
- Si una firma de la API no coincide con la documentación o falla, detente y muéstrame el error y
  lo que encontraste en el CHM. No inventes métodos.
- Código y comentarios en español para los conceptos de la norma (Sa, Vs, φp…) y en inglés
  técnico para el resto, de forma consistente.
- Cada valor que se muestre en la UI o en el reporte debe poder rastrearse a su fórmula y a su
  numeral de la NSR-10.
