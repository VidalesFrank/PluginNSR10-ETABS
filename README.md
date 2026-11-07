# Plugin NSR-10 para ETABS

Plugin de **ETABS v23.2** (Windows, .NET 8) que automatiza el ajuste dinámico y la
revisión de irregularidades según la NSR-10. La especificación completa está en
[`referencia/PROMPT_PluginNSR10_ETABS.md`](referencia/PROMPT_PluginNSR10_ETABS.md)
y el resumen operativo para Claude Code está en [`CLAUDE.md`](CLAUDE.md).

## Estado actual

**Fases 0, 1 y 2 completas.**

- **Fase 0:** plugin "Hola" registrable en ETABS (Tools → Add/Show Plug-Ins)
  que muestra el modelo y cierra limpio.
- **Fase 1:** `NSR10.Core` con toda la lógica NSR-10 (A.2.6, A.4.2, A.4.3,
  A.3.3, A.5.4.5), 46 tests golden verdes.
- **Fase 2:** `NSR10.EtabsAdapter` lectura + `DevHarness`. El Adapter lee
  pisos, casos (modal/RS/Quake), modos y participaciones, reacción base RS
  y las tablas que necesitan irregularidades (Max Over Avg Drifts, Story
  Stiffness, Mass Summary by Story). No escribe nada aún.

Próximo: Fase 3 (ajuste con escritura en el modelo — requiere visto bueno).

## Cómo usar el DevHarness (Fase 2)

El `DevHarness.exe` se adjunta a una instancia de ETABS abierta y vuelca
todo lo que lee el Adapter. Sirve para validar contra tu modelo real sin
tener que recargar el plugin.

```powershell
# Con ETABS v23 abierto y un modelo cargado (idealmente analizado):
dotnet run --project tools/DevHarness -c Release
```

## Requisitos

- Windows 10/11.
- **ETABS v23.2** (en `C:\Program Files\Computers and Structures\ETABS 23\`).
  Si tu instalación está en otra ruta, sobrescribe la variable
  `EtabsInstallDir` al compilar: `dotnet build -p:EtabsInstallDir="D:\ETABS 23"`.
- **.NET 8 SDK** (o superior con `dotnet-pack` de .NET 8 instalado).
  Funciona con SDK 10 porque los proyectos están fijados a `net8.0` / `net8.0-windows`.

## Compilar

```powershell
dotnet build NSR10Etabs.slnx -c Release
```

El DLL del plugin queda en:

```
src\NSR10.Plugin\bin\Release\net8.0-windows\NSR10.Plugin.dll
```

## Registrar el plugin en ETABS

ETABS espera que el **nombre de la clase pública** coincida con el **nombre del DLL**
(sin `.dll`). Aquí la clase es `NSR10.Plugin.cPlugin` dentro de `NSR10.Plugin.dll`,
que es el patrón estándar.

1. Abre ETABS v23.
2. Menú **Tools → Add/Show Plug-Ins…**
3. En *Plug-in Information*:
   - **Full Path to Plugin DLL:** `...\src\NSR10.Plugin\bin\Release\net8.0-windows\NSR10.Plugin.dll`
     (o la ubicación donde hayas publicado el DLL).
   - **Full Class Name Including Namespace:** `NSR10.Plugin.cPlugin`
   - **Menu Text:** *NSR-10 — Ajuste dinámico*
4. Clic en **Add**.
5. El plugin aparece en el menú **Tools**. Al ejecutarlo, debe abrir el formulario
   con el nombre del modelo abierto. Al cerrarlo, ETABS debe quedar responsive.

> Si ETABS queda colgado al cerrar el formulario, el plugin no llamó `Finish()`.
> Reportar el caso: es un bug crítico.

### Desinstalar

En el mismo diálogo *Add/Show Plug-Ins…*, seleccionar el plugin y clic en **Remove**.

## Estructura del repositorio

```
NSR10Etabs.slnx
├─ src/
│  ├─ NSR10.Core/           Cálculo puro NSR-10 (sin dependencia de ETABS). Fase 1.
│  ├─ NSR10.EtabsAdapter/   Única capa que toca ETABSv1.dll. Fase 2.
│  ├─ NSR10.Plugin/         cPlugin + WinForms. Delgado: orquesta Core + Adapter.
│  └─ NSR10.Reporte/        Memoria Excel (ClosedXML). Fase 6.
├─ tools/
│  └─ DevHarness/           Consola que se adjunta a ETABS abierto. Fase 2.
├─ tests/
│  └─ NSR10.Core.Tests/     xUnit; casos golden de la sección 9 del PROMPT.
├─ referencia/              PROMPT y datos (municipios_nsr10.csv).
├─ CLAUDE.md                Guía de trabajo para Claude Code.
└─ Directory.Build.props    LangVersion, Nullable, EtabsInstallDir.
```

## Notas técnicas

- `ETABSv1.dll` se referencia con `<Private>false</Private>` y
  `<ExcludeAssets>runtime</ExcludeAssets>`: no se copia al bin del plugin, ETABS la
  provee en tiempo de ejecución.
- La interfaz real expuesta por ETABSv1.dll es **`cPluginContract`** (verificado por
  reflexión, no `cPlugin` como aparece en algún material antiguo).
- Formato de solución: `.slnx` (XML), nativo del SDK 10. Si tu Visual Studio no lo
  reconoce, abre los `.csproj` individualmente.
