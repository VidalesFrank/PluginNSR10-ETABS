# CLAUDE.md — Plugin NSR-10 para ETABS

> Este archivo es la guía de trabajo para Claude Code en este repositorio.
> La fuente de verdad detallada es `referencia/PROMPT_PluginNSR10_ETABS.md`.
> Lee ese documento antes de cualquier decisión de alcance o cálculo.

## Qué estamos construyendo

Plugin de ETABS v23.2 (Windows) que automatiza el flujo de ajuste dinámico e
irregularidades NSR-10: espectro elástico (A.2.6), período aproximado y Cu (A.4.2),
Vs por FHE (A.4.3), irregularidades (A.3.3), ajuste del cortante dinámico
(A.5.4.5) y torsión accidental Ax. Genera memoria en Excel.

## Stack y target

- **C# / .NET 8** (`net8.0-windows`). ETABS v22+ carga plugins .NET 8.
- Referencia a `C:\Program Files\Computers and Structures\ETABS 23\ETABSv1.dll`
  con `<Private>false</Private>` y `<ExcludeAssets>runtime</ExcludeAssets>`.
- Documentación API: `CSI API ETABS v1.chm` (misma carpeta). **Antes de usar
  cualquier método de la API, verifica la firma exacta en el CHM o con
  reflexión sobre la DLL.** No inventar métodos.
- `<EnableDynamicLoading>true</EnableDynamicLoading>` y
  `<UseWindowsForms>true</UseWindowsForms>` en el `.csproj` del plugin.
- UI: WinForms **no modal**. Obligatorio llamar `pluginCallback.Finish(errorCode)`
  en `FormClosed`; si no, ETABS queda colgado.

## Estructura de la solución

```
NSR10Etabs.sln
├─ src/NSR10.Core/          # Cálculo puro NSR-10. SIN dependencia de ETABS.
├─ src/NSR10.EtabsAdapter/  # Única capa que toca ETABSv1.
├─ src/NSR10.Plugin/        # cPlugin + WinForms. Orquesta Core + Adapter.
├─ src/NSR10.Reporte/       # Memoria Excel con ClosedXML.
├─ tools/DevHarness/        # Consola que se adjunta a ETABS abierto.
└─ tests/NSR10.Core.Tests/  # xUnit con los casos de la sección 9 del PROMPT.
```

**Regla dura:** toda la lógica normativa vive en `NSR10.Core`. El Adapter solo
traduce entre ETABS y los modelos del Core. Así se valida la norma sin abrir ETABS.

## Decisiones de diseño (no cambiar sin consultar al usuario)

1. El **espectro en ETABS es el elástico** (sin R). R se aplica en las combinaciones.
   El ajuste compara cortantes elásticos con elásticos.
2. Torsión accidental y Ax entran en el alcance (Fase 7).
3. Rigidez de piso: la que reporta ETABS en *Story Stiffness* (cortante/deriva).
4. Casos: detección automática + **el usuario confirma** cuáles son X y Y.
5. El ajuste **solo se aplica automáticamente cuando hay que incrementar**.
   Si el dinámico ya supera el porcentaje, se informa el factor de reducción y
   se expone un botón separado para que el usuario decida.

## Convenciones de código

- Código y comentarios **en español para conceptos de la norma** (Sa, Vs, φp, Ta,
  Cu…) y en inglés técnico para el resto. Consistente.
- Nombres de variables: coherentes con la NSR-10 (`Aa`, `Av`, `Fa`, `Fv`, `phi_p`,
  `phi_a`, `R0`).
- Cada valor que se muestre en UI o reporte debe poder rastrearse a su fórmula y
  a su numeral NSR-10 (deja el numeral como texto o en metadatos).
- UI: formato numérico con cultura del sistema (coma decimal en Colombia).
  JSON: siempre `CultureInfo.InvariantCulture`.
- Unidades internas: kN, m, C. Al abrir el modelo, guardar unidades previas y
  restaurarlas al cerrar el plugin.

## Reglas de trabajo

1. **Explicar el plan de cada fase antes de codificar.** Esperar visto bueno
   explícito en fases que escriben en el modelo (**3** y **7**).
2. **Nunca modificar un modelo sin respaldar el `.EDB`.** Secuencia obligatoria
   antes de escribir: guardar → copiar `.EDB` a
   `<nombre>_preAjusteNSR10_<fecha>.EDB` → desbloquear → escribir → re-analizar.
3. **Nunca borrar archivos del usuario.**
4. Si una firma de la API no coincide con el CHM o falla, **detente y reporta**
   el error con lo que encontraste en el CHM. No inventes métodos.
5. Commits pequeños por fase, mensajes en español.
6. Los nombres de tablas y columnas pueden variar entre versiones. En el Adapter
   usa un helper `ListAvailableTables()` y **busca columnas por nombre de
   encabezado**, nunca por índice.
7. Todas las llamadas de la API devuelven `int` (0 = OK). Envuélvelas en
   `Check(ret, "contexto")` que lance excepción con mensaje legible.

## Fases (resumen del PROMPT sección 8)

| Fase | Entregable |
|---|---|
| 0 | Solución + plugin "Hola" no modal que muestra el nombre del modelo y cierra limpio. |
| 1 | `NSR10.Core` completo (5.1–5.6) + tests que pasan los casos de la sección 9. |
| 2 | Adapter de lectura + DevHarness: imprime pisos, casos, períodos, masas, V_RS. |
| 3 | **Escritura:** ajuste con respaldo, escalado RS, re-análisis, idempotente. |
| 4 | Irregularidades automáticas + checklist manual. |
| 5 | UI completa (flujo sección 4 del PROMPT). |
| 6 | Reporte Excel + JSON persistente (`<modelo>.nsr10.json`). |
| 7 | **Escritura:** Ax por piso y ajuste de combinaciones con confirmación. |

No avanzar a la siguiente fase sin cumplir los criterios de aceptación de la
fase actual (ver PROMPT sección 8).

## Casos golden (sección 9 del PROMPT, para los tests del Core)

- **Caso A — Medellín:** Aa=0.15, Av=0.20, suelo D, I=1.0, "otros sistemas"
  (Ct=0.049, α=0.75), hn=61.62 m. Fa=1.50, Fv=2.00, Tc=0.85333 s, TL=4.80 s,
  Cu=1.27, Ta=1.07767 s, CuTa=1.36865 s, Sa(T_def)=0.35071 g.
- **Caso B — mínimo de Cu:** Av=0.30, suelo D → Cu=1.20 (piso del mínimo).
- **Caso C — rama larga:** T=6.0 s con caso A → Sa=0.064 g.
- **Caso D — interpolación:** suelo D, Aa=0.175 → Fa=1.45.
- **Caso E — φ mínimo:** 1aP (0.9) y 4P (0.8) presentes → φp=0.8.
- **Caso F — ajuste:** Vs=10 000 kN regular, V_din=7 000 → factor=1.142857;
  V_din=8 500 → no ajusta, reporta factor de reducción 0.941.

## Correcciones conocidas a la hoja de Excel de referencia

- `Cu = max(1.75 − 1.2·Av·Fv ; 1.20)`. La hoja actual no aplica el piso 1.20.
- `φp = mínimo de los φ presentes` (la hoja actual puede dejar 0.9 cuando hay
  una irregularidad de 0.8).

## Datos de referencia

- `referencia/municipios_nsr10.csv`: Aa, Av, zona por municipio con código DANE
  (1 118 filas). Se **embebe** como recurso en `NSR10.Core`.
- `referencia/AjusteFHE_V02.xlsx`: **NO está** en el repo actualmente. Si se
  agrega, cruzar los números contra los casos golden.

## Referencias de la API (orientativas — verificar en el CHM)

| Necesidad | Método |
|---|---|
| Unidades | `SapModel.GetPresentUnits` / `SetPresentUnits(eUnits.kN_m_C)` |
| Ruta del modelo | `SapModel.GetModelFilename` |
| Pisos | `SapModel.Story.GetStories_2` |
| Casos | `LoadCases.GetNameList`, `LoadCases.GetTypeOAPI` |
| Cargas RS | `LoadCases.ResponseSpectrum.GetLoads` / `SetLoads` |
| Patrones Quake | `LoadPatterns.AutoSeismic.GetUserCoefficient` / `SetUserCoefficient` |
| Función espectral | `Func.GetValues` |
| Estado modelo | `SapModel.GetModelIsLocked` / `SetModelIsLocked(false)` |
| Análisis | `Analyze.RunAnalysis`, `Analyze.GetCaseStatus` |
| Resultados | `Results.Setup.*`, `Results.BaseReact`, `Results.ModalParticipatingMassRatios` |
| Tablas | `DatabaseTables.GetTableForDisplayArray` |
| Guardar | `SapModel.File.Save` |

**Advertencia:** desbloquear el modelo (`SetModelIsLocked(false)`) borra los
resultados. Hacer respaldo antes.
