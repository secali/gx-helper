# GX-Helper — Fork para ASUS ROG Xbox Ally X (RC73XA)

> **Fork personalizado de [seerge/g-helper](https://github.com/seerge/g-helper)** optimizado específicamente para la **ASUS ROG Xbox Ally X (`RC73XA` — AMD Ryzen AI Z2 Extreme / Strix Point + Radeon 890M)** en **Windows 11 26H2**.
>
> Todo el mérito de la arquitectura base pertenece a **Sergey (`seerge`)** y a los colaboradores del proyecto original **G-Helper** (licencia GPL-3.0). La documentación original está disponible en [docs/README.md](docs/README.md).

---

## Qué añade GX-Helper sobre G-Helper

### Rendimiento, CPU y TDP
- **Límite real de frecuencia máxima de CPU por perfil (`CPU Max MHz`)**: selector integrado junto a *CPU Boost* en *Ventiladores + Energía* (guardado independientemente en Silencio, Equilibrado, Turbo y perfiles personalizados). Evita que los overlays de Modo Juego / energía de Windows 11 26H2 y los modos *Eficiente* de CPPC2 ignoren `PROCFREQMAX`.
- **Control anti-exceso de TDP (EC/SMU)**: detecta desviaciones de consumo sostenidas sobre el TDP configurado y reaplica los límites automáticamente.
- **AutoTDP con aprendizaje**: recuerda el TDP óptimo por juego en `autotdp_learning.json` para converger más rápido en sesiones futuras.
- **Perfiles por juego (CRUD integrado)**: pestaña *Ventiladores + Energía → Avanzado* con alta, edición (con selector de `.exe`) y borrado de perfiles por proceso (TDP, límite FPS, CPU Max MHz, CPU Boost y modo de mando), restaurando automáticamente tu perfil al cerrar el juego.
- **Soporte `StrixPoint` SMU**: corrección de mapa CCD/núcleos en `SetCoPer` y límites de ventiladores.

### VRAM y Memoria (0% riesgo con anti-cheats)
- **Pestaña dedicada `Adicional → VRAM`**:
  - **Diagnóstico DXGI / Commit en vivo** (auto-refresco cada 10 s solo cuando la pestaña está abierta): adaptador, modo BIOS (`Auto` / `Manual`), VRAM dedicada y compartida máxima, presupuestos `LOCAL`/`NON-LOCAL`, RAM libre, `% Commit` y estado del pagefile.
  - **Watchdog VRAM Auto (totalmente reversible)**: libera caché (`EmptyWorkingSet`) únicamente de apps en segundo plano de una lista blanca segura (navegadores, Discord, Spotify, etc.) al iniciar un juego o ante picos de commit. Nunca toca procesos de juegos ni anti-cheats.
  - **Memoria virtual óptima para AAA (reversible)**: calcula el tamaño óptimo según tu RAM y espacio libre en disco (16–32 GB en Ally X) para evitar crashes por commit en VRAM Auto, con aviso claro de *Reiniciar ahora* / *Reiniciar y aplicar más tarde*.
  - **Escáner determinista de compatibilidad de juegos (Steam)**: detecta juegos instalados, anti-cheats presentes (`EasyAntiCheat`, `BattlEye`, `EA AntiCheat`, `Ricochet`, `Vanguard`, etc.) y ofrece parámetros de lanzamiento oficiales y seguros por motor (`-dx12`, `-force-d3d12`, etc.).

### Mando, Xbox FSE y Estabilidad RC73XA
- **Botón Xbox libre para Steam**: interruptor reversible en *Adicional → Ajustes RC73XA* (`UseNexusForGameBarEnabled = 0`) para evitar que el botón Guide abra Windows Game Bar y choque con Steam.
- **Xbox Full Screen Experience (FSE)**: soporte de paquete HID `XboxExperience`, detección de `XboxPcApp` / `Playnite` en modo `Auto` y opción `WS_EX_NOACTIVATE` para no robar foco.
- **Mando y suspensión Modern Standby (S0)**: bindings por modo (`Todos` / `Gamepad` / `Mouse`), escritura HID por lotes, reinicio limpio del stream Aura al despertar y reintento de límite de carga de batería.

### Interfaz, Configuración y API
- **Identidad y tema**: nombre visible **GX-Helper**, icono violeta distintivo, tema oscuro violeta Windows 11 (conmutable a `stock`), interfaz 100% traducida al español y ventana *Adicional* organizada en 3 pestañas sin scroll (`General`, `Ajustes RC73XA`, `VRAM`).
- **Configuración en caliente y API/MCP opcionales**: archivo `%AppData%\GHelper\ghelper_tuning.json` con recarga en vivo, API HTTP local (`127.0.0.1:48484`, incluye `/api/status`, `/api/vram`, `/api/profiles`, `/api/tuning`, `/api/action`) y servidor MCP JSON-RPC 2.0 (`/mcp`), ambos desactivables desde la UI.

---

## Compilación local

Requiere **.NET 10 SDK** en Windows (`x64`):

```powershell
dotnet build app\GHelper.csproj -c Release -p:Platform=x64 -p:GITHUB_ACTIONS=true
```

El ejecutable se genera en `app\bin\x64\Release\net10.0-windows\GHelper.exe`.

## Notas técnicas y cambios detallados
Consulta [RC73XA_CUSTOM.md](RC73XA_CUSTOM.md) para el registro técnico detallado de fixes, arquitectura y endpoints de la API local.

## Créditos y licencia
Basado en **[seerge/g-helper](https://github.com/seerge/g-helper)** bajo licencia **GPL-3.0** ([LICENSE](LICENSE)).
