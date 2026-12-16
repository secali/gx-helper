# G-Helper Custom — ROG Xbox Ally X (`RC73XA`) + Windows 11 26H2

Documentación de todos los cambios, correcciones y herramientas añadidas sobre `seerge/g-helper` (rama base `main` @ `ddece35f`) en la rama local **`rc73xa-custom`**.

- **Hardware objetivo**: ASUS ROG Xbox Ally X (`RC73XA_RC73XA`, BIOS `RC73XA.319`), AMD Ryzen AI Z2 Extreme (`StrixPoint`), AMD Radeon 890M, controlador HID `VID_0B05&PID_1B4C`.
- **Sistema operativo**: Windows 11 Home 26H2 (Build `26300.10251`, Modern Standby S0 + Hibernación, Xbox Full Screen Experience).

---

## 1. Estabilidad y corrección de bugs

| Cambio | Archivo(s) | Para qué sirve |
|---|---|---|
| **Cierre seguro de la ventana Updates** | `app/Updates.cs` | Evita el crash en segundo plano (`ObjectDisposedException` en `LoadUpdates` / `LoadTable`) cuando se cierra la ventana antes de que terminen las consultas a la API de ASUS. |
| **Thread-safety y reset de Aura HID** | `app/USB/AsusHid.cs`, `app/Settings.cs` | Protege `EnsureAuraStream()` y `DisposeAuraStream()` dentro de `lock (hidLock)` en `SetFeatureAura()` y resetea el stream HID al despertar de suspensión (`PBT_APMRESUMEAUTOMATIC`) o encender pantalla (`Monitor Power On`), evitando errores `SetFeature failed. 5D-BA-C5-C4-00`. |
| **Reaplicar límite de carga tras S0** | `app/Battery/BatteryControl.cs`, `app/Settings.cs` | Re-envía `BatteryLimit` 10 segundos después de reanudar desde Modern Standby S0 para evitar que el EC ignore el límite de carga (ej. 80%) y siga cargando al 100%. |
| **Validación segura de GUIDs (#6425)** | `app/Mode/PowerNative.cs` | Usa `Guid.TryParse()` en `SetPowerMode` y `SetPowerPlan` para evitar que un `scheme_<mode>` malformado en `config.json` cierre G-Helper al arrancar. |
| **Fix Left Stick (`"ll"` -> `"ls"`)** | `app/Handheld.cs` | Corrige el identificador de guardado del botón Left Stick en el mapeador del mando (en `main` se guardaba como `"ll"` en lugar de `"ls"`). |
| **Log de salud de batería** | `app/HardwareControl.cs` | Corrige el log de `RefreshBatteryHealth()` para registrar el porcentaje real (`94,6%` en lugar de `0,946%`). |

---

## 2. Mejoras específicas para ROG Xbox Ally X (`RC73XA`) y Windows 11 26H2

| Cambio | Archivo(s) | Para qué sirve |
|---|---|---|
| **Toggle *Xbox Experience* (#6369)** | `app/Ally/AllyControl.cs`, `app/Handheld.cs`, `app/Handheld.Designer.cs` | Añade el checkbox *Xbox Experience* en *Controller* y envía `5A-D1-24-01-{0\|1}` al MCU para alternar el comportamiento de pulsación larga de Command Center (Task View vs Ctrl+Alt+Del). |
| **Envío HID por lotes (`WriteInputBatch`)** | `app/USB/AsusHid.cs`, `app/Ally/AllyControl.cs` | Abre el endpoint HID `0x5A` una sola vez por cambio de modo y envía en ráfaga modo, 9 zonas de bindings, turbo, deadzones, vibración y Xbox Experience. Elimina la latencia de ~12 aperturas y el spam de `Input available:` en `log.txt`. |
| **Histéresis inteligente en `ControllerMode.Auto` + Xbox FSE** | `app/Ally/AllyControl.cs` | Detecta aplicaciones gamepad-first en primer plano (`XboxPcApp`, `XboxPcAppFT`, `Playnite.FullscreenApp`) y usa histéresis asimétrica (`usage > 15%` / 3 ticks para entrar en Gamepad; `usage > 5%` / 10 ticks para volver a Mouse) para no saltar a ratón en menús o pantallas de carga. |
| **Bindings por modo (#2549)** | `app/Handheld.cs`, `app/Handheld.Designer.cs`, `app/Ally/AllyControl.cs` | Añade el selector `All Modes / Gamepad / Mouse` para personalizar botones y turbo por modo sin perder los mapeos universales. |
| **Navegación de G-Helper con el mando** | `app/Ally/AllyNavigator.cs`, `app/UI/RButton.cs`, `app/Ally/AllyControl.cs`, `app/Settings.cs` | Permite moverse por los botones de G-Helper con D-Pad/flechas, pulsar con `Enter/A` y cerrar con `Esc` al abrir la ventana, restaurando el modo previo al cerrar. |
| **Per-core CO en `StrixPoint` (#6407)** | `app/Pawn/RyzenSmu.cs` | Corrige el selector `(core / 8 << 8 \| core % 8)` en `SetCoPer()` para `StrixPoint` (Ryzen AI Z2 Extreme) y `StrixHalo`. |
| **AutoTDP universal + defaults `RC73XA` + reset FPS** | `app/Mode/AutoTDPControl.cs`, `app/Gpu/AMD/AmdGpuControl.cs`, `app/AppConfig.cs`, `app/Input/InputDispatcher.cs`, `app/Program.cs` | Separa AutoTDP en `AutoTDPControl`, ajusta los topes por defecto para `RC73XA` (`35W / 17W / 13W`), añade `ResetFPSLimit()` vía ADL2 y permite ajustar su agresividad en caliente. |
| **Vigilante anti-overshoot de TDP** | `app/Mode/PowerOptimizer.cs` | Detecta si el EC/SMU ignora el TDP objetivo (`limit_total`) y re-aplica o hace *nudge* automáticamente sobre `PPT_APUA3/A0/C1`. |
| **Límite de frecuencia máxima de CPU (MHz)** | `app/Mode/PowerNative.cs`, `app/Mode/Modes.cs`, `app/Mode/ModeControl.cs`, `app/Fans.cs` | Expone `PROCFREQMAX`/`PROCFREQMAX1` nativo de Windows por modo de rendimiento (justo debajo de *CPU Boost* en *Ventiladores + Energía*) para limitar MHz de CPU (Zen 5 / Zen 5c) y liberar vatios hacia la Radeon 890M. |
| **AutoTDP con aprendizaje por juego** | `app/Mode/AutoTdpLearning.cs`, `app/Mode/AutoTDPControl.cs` | Guarda el TDP estable aprendido por `.exe` en `%AppData%\GHelper\autotdp_learning.json` (percentil 75 + 1W) para arrancar cada juego directamente en su punto óptimo. |
| **Perfiles automáticos por juego** | `app/Mode/PowerOptimizer.cs`, `app/Helpers/TuningConfig.cs` | Aplica automáticamente `tdp_total/slow/fast`, `fps_limit`, `cpu_max_mhz`, `cpu_boost` y `controller_mode` al detectar un `.exe` configurado en `game_profiles`, restaurando tu perfil base al salir. |
| **Curvas de ventilador y `FanFloor` (#6356)** | `app/Fans.cs`, `app/Mode/ModeControl.cs` | Añade validación de longitud en `GetFanFloor()` y mantiene consistente el checkbox *Apply Fan Curve* cuando los límites de potencia exigen curva activa. |
| **Detección de *Dynamic Lighting* en `RC73XA`** | `app/AppConfig.cs` | Incluye `IsXboxAlly()` en `IsDynamicLighting()` para detectar Windows 11 Dynamic Lighting en 26H2. |
| **Icono violeta/índigo personalizado** | `app/Resources/standard.ico`, `app/favicon.ico` | Desplaza el matiz azul original hacia violeta para distinguir visualmente esta compilación personalizada de la oficial. |
| **UX/UI moderna Windows 11 + paleta violeta** | `app/UI/RForm.cs`, `app/UI/ControlHelper.cs`, `app/UI/RButton.cs`, `app/Settings.cs`, `app/Program.cs` | Esquema oscuro refinado con acento violeta (`#866EF8`) a juego con el icono, esquinas redondeadas DWM de Windows 11, borde sutil violeta y barra de ayuda de mando (`D-Pad / A / B`). |
| **Ventana minimalista `RC73XA Tuning`** | `app/TuningForm.cs`, `app/Settings.cs` | Botón `Tuning` en el pie de la ventana principal y en el menú de bandeja para activar/ajustar en vivo Anti-Overshoot, AutoTDP Learning, Perfiles por juego, Xbox FSE, Navegación mando, Tema (`violet`/`stock`), Brillo aros (`#6367`) y API/MCP (con tooltips descriptivos). |

---

## 3. Archivo de configuración en caliente (`ghelper_tuning.json`)

Ubicación: `%AppData%\GHelper\ghelper_tuning.json` (se crea automáticamente al arrancar y se recarga al instante con `FileSystemWatcher` sin reiniciar G-Helper).

```json
{
  "api": {
    "enabled": true,
    "port": 48484,
    "enable_mcp": true,
    "allow_raw_hid": false,
    "token": ""
  },
  "ally_auto": {
    "enable_fse_detection": true,
    "gamepad_apps": ["XboxPcApp", "XboxPcAppFT", "Playnite.FullscreenApp"],
    "enter_gpu_usage": 15,
    "stay_gpu_usage": 5,
    "ticks_to_gamepad": 3,
    "ticks_to_mouse": 10
  },
  "aura": {
    "ally_brightness_mode": "default"
  },
  "ui": {
    "no_activate_window": false,
    "ally_nav_enabled": true,
    "ally_nav_dock_fullscreen": false,
    "theme_preset": "violet"
  },
  "auto_tdp": {
    "min_tdp": 6,
    "up_ticks": 1,
    "down_ticks": 8,
    "step_watts": 0
  }
}
```

### Para qué sirve cada sección
- **`api`**: activa/desactiva el servidor local (`127.0.0.1`), el puerto (`48484`), el endpoint `/mcp`, el permiso de pruebas HID crudas (`allow_raw_hid`) y un token opcional (`Authorization: Bearer <token>` / `X-API-Key`).
- **`ally_auto`**: afina el cambio automático Gamepad/Mouse y la lista de procesos que fuerzan modo Gamepad.
- **`aura.ally_brightness_mode`**: permite probar en vivo variantes del envío de brillo para **#6367** (`"default"`, `"post_apply"`, `"write_5d"`, `"feature_5a"`, `"both_5a_5d"`).
- **`ui`**:
  - `no_activate_window`: activa `WS_EX_NOACTIVATE` para evitar que Windows robe foco/cambie de escritorio en Xbox FSE (#3272).
  - `ally_nav_enabled`: activa o desactiva la navegación con mando en G-Helper.
  - `ally_nav_dock_fullscreen`: acopla la ventana a altura completa a la derecha cuando se navega con mando.
  - `theme_preset`: `"violet"` (tema oscuro moderno con acento violeta) o `"stock"` (colores originales de G-Helper).
- **`auto_tdp`**: controla el TDP mínimo (`min_tdp`), los ticks de subida/bajada (`up_ticks`, `down_ticks`) y el paso en vatios (`step_watts`, `0` = automático).

---

## 4. API HTTP local y servidor MCP (`http://127.0.0.1:48484/`)

Implementado en `app/Helpers/LocalApiServer.cs` (solo escucha en `127.0.0.1`, sin dependencias externas).

### Endpoints REST
- `GET /api/status` (y `GET /api/status?refresh=1` para forzar lectura de sensores, RPMs y salud de batería)
- `GET /api/profiles` (lista `game_profiles` configurados y TDPs aprendidos por juego en `autotdp_learning`)
- `GET /api/tuning` / `POST /api/tuning` (leer o guardar `ghelper_tuning.json` en vivo)
- `GET /api/config` / `POST /api/config` (leer o parchear claves de `config.json`; `null` elimina la clave)
- `GET /api/logs?lines=50` (últimas líneas de `log.txt`)
- `POST /api/action` con `{ "action": "...", ... }`:
  - `set_controller_mode` (`"Auto"`, `"Gamepad"`, `"Mouse"`, `"WASD"`, `"Skip"`)
  - `set_performance_mode` (`0` = Balanced, `1` = Turbo, `2` = Silent)
  - `set_tdp` (`{ "action": "set_tdp", "total": 25, "slow": 28, "fast": 30 }` o `"value": 25`)
  - `set_fps_limit` (`30..120`, o `-1`/`0` para desactivar)
  - `set_cpu_max_mhz` (`0` = sin límite, o `800..6000` MHz)
  - `upsert_game_profile` / `delete_game_profile` / `clear_autotdp_learning`
  - `set_overlay` (`value`: `true`/`false`, opcional `mode`: `0`/`1`/`2`)
  - `toggle_autotdp`
  - `set_brightness` (`0..3`)
  - `set_aura_mode` (int)
  - `set_xbox_experience` (`true`/`false` o `1`/`0`)
  - `set_charge_limit` (`40..100`)
  - `apply_ally_mode`, `reload_tuning`, `test_hid_brightness` (requiere `allow_raw_hid: true`)

### Ejemplos rápidos en PowerShell
```powershell
# Ver estado completo refrescando sensores y ventiladores
Invoke-RestMethod "http://127.0.0.1:48484/api/status?refresh=1"

# Cambiar TDP a 22W / 24W / 26W sin reiniciar
Invoke-RestMethod -Method Post -Uri "http://127.0.0.1:48484/api/action" `
  -ContentType "application/json" `
  -Body '{"action":"set_tdp","total":22,"slow":24,"fast":26}'

# Limitar FPS a 60 (o -1 para quitar límite)
Invoke-RestMethod -Method Post -Uri "http://127.0.0.1:48484/api/action" `
  -ContentType "application/json" `
  -Body '{"action":"set_fps_limit","value":60}'
```

### Endpoint MCP (JSON-RPC 2.0)
- **URL**: `POST http://127.0.0.1:48484/mcp`
- **Métodos**: `initialize`, `notifications/initialized`, `tools/list`, `tools/call`.
- **Herramientas expuestas**: `ghelper_status`, `ghelper_get_tuning`, `ghelper_set_tuning`, `ghelper_get_config`, `ghelper_set_config`, `ghelper_action`, `ghelper_get_logs`.

---

## 5. Compilación y actualización con upstream (`seerge/g-helper`)

```powershell
# Compilar en Release x64 (cierra automáticamente la instancia previa si se omite GITHUB_ACTIONS=true)
dotnet build C:\Users\PC\g-helper\app\GHelper.csproj -c Release -p:Platform=x64

# Traer cambios futuros de upstream y re-aplicar tus commits encima
git -C C:\Users\PC\g-helper fetch origin
git -C C:\Users\PC\g-helper rebase origin/main
```
