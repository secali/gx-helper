using GHelper.Ally;
using GHelper.Battery;
using GHelper.Input;
using GHelper.Mode;
using GHelper.USB;
using System.Net;
using System.Text;
using System.Text.Json;

namespace GHelper.Helpers
{
    public static class LocalApiServer
    {
        private static HttpListener? _listener;
        private static CancellationTokenSource? _cts;
        private static int _activePort;
        private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

        public static void Start()
        {
            TuningConfig.OnChanged -= OnTuningChanged;
            TuningConfig.OnChanged += OnTuningChanged;
            RestartIfNeeded();
        }

        private static void OnTuningChanged()
        {
            RestartIfNeeded();
        }

        public static void RestartIfNeeded()
        {
            var api = TuningConfig.Current.Api;
            if (!api.Enabled)
            {
                Stop();
                return;
            }

            if (_listener != null && _listener.IsListening && _activePort == api.Port) return;
            Stop();
            StartInternal(api.Port);
        }

        private static void StartInternal(int port)
        {
            if (port <= 0 || port > 65535) port = 48484;
            try
            {
                var listener = new HttpListener();
                listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                listener.Start();
                _listener = listener;
                _activePort = port;
                _cts = new CancellationTokenSource();
                _ = Task.Run(() => ListenLoop(listener, _cts.Token));
                Logger.WriteLine($"LocalApiServer listening on http://127.0.0.1:{port}/");
            }
            catch (Exception ex)
            {
                Logger.WriteLine($"LocalApiServer failed to start on port {port}: {ex.Message}");
            }
        }

        public static void Stop()
        {
            try
            {
                _cts?.Cancel();
                _cts?.Dispose();
                _cts = null;
                _listener?.Stop();
                _listener?.Close();
                _listener = null;
                _activePort = 0;
            }
            catch { }
        }

        private static async Task ListenLoop(HttpListener listener, CancellationToken token)
        {
            while (!token.IsCancellationRequested && listener.IsListening)
            {
                HttpListenerContext? ctx = null;
                try
                {
                    ctx = await listener.GetContextAsync();
                    _ = Task.Run(() => HandleRequest(ctx), token);
                }
                catch (HttpListenerException) { break; }
                catch (ObjectDisposedException) { break; }
                catch (Exception ex)
                {
                    Logger.WriteLine($"LocalApiServer accept error: {ex.Message}");
                }
            }
        }

        private static bool IsAuthorized(HttpListenerRequest req)
        {
            string expected = TuningConfig.Current.Api.Token;
            if (string.IsNullOrEmpty(expected)) return true;

            string? auth = req.Headers["Authorization"];
            if (!string.IsNullOrEmpty(auth) && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                return string.Equals(auth[7..].Trim(), expected, StringComparison.Ordinal);

            string? key = req.Headers["X-API-Key"];
            return string.Equals(key, expected, StringComparison.Ordinal);
        }

        private static async Task HandleRequest(HttpListenerContext ctx)
        {
            var req = ctx.Request;
            var res = ctx.Response;
            try
            {
                if (!IsAuthorized(req))
                {
                    await WriteJson(res, 401, new { error = "Unauthorized" });
                    return;
                }

                string path = (req.Url?.AbsolutePath ?? "/").TrimEnd('/').ToLowerInvariant();
                if (string.IsNullOrEmpty(path)) path = "/";
                string method = req.HttpMethod.ToUpperInvariant();

                if (path == "/mcp" && method == "POST")
                {
                    if (!TuningConfig.Current.Api.EnableMcp)
                    {
                        await WriteJson(res, 403, new { error = "MCP is disabled in ghelper_tuning.json" });
                        return;
                    }
                    string body = await ReadBody(req);
                    await HandleMcp(res, body);
                    return;
                }

                if (path == "/api/status" && method == "GET")
                {
                    bool refresh = req.QueryString["refresh"] is "1" or "true";
                    await WriteJson(res, 200, BuildStatus(refresh));
                    return;
                }

                if (path == "/api/tuning" && method == "GET")
                {
                    await WriteJson(res, 200, TuningConfig.Current);
                    return;
                }

                if (path == "/api/tuning" && method == "POST")
                {
                    string body = await ReadBody(req);
                    var updated = JsonSerializer.Deserialize<TuningData>(body, new JsonSerializerOptions
                    {
                        AllowTrailingCommas = true,
                        ReadCommentHandling = JsonCommentHandling.Skip,
                        PropertyNameCaseInsensitive = true
                    });
                    if (updated is null)
                    {
                        await WriteJson(res, 400, new { error = "Invalid tuning JSON" });
                        return;
                    }
                    TuningConfig.Save(updated);
                    await WriteJson(res, 200, TuningConfig.Current);
                    return;
                }

                if (path == "/api/config" && method == "GET")
                {
                    await WriteJson(res, 200, AppConfig.GetSnapshot());
                    return;
                }

                if (path == "/api/config" && method == "POST")
                {
                    string body = await ReadBody(req);
                    var doc = JsonDocument.Parse(body);
                    var updated = ApplyConfigPatch(doc.RootElement);
                    await WriteJson(res, 200, new { ok = true, updated });
                    return;
                }

                if (path == "/api/logs" && method == "GET")
                {
                    int lines = 50;
                    if (int.TryParse(req.QueryString["lines"], out int parsed)) lines = parsed;
                    await WriteJson(res, 200, new { lines = ReadLastLogs(lines) });
                    return;
                }

                if (path == "/api/profiles" && method == "GET")
                {
                    await WriteJson(res, 200, BuildProfiles());
                    return;
                }

                if (path == "/api/vram" && method == "GET")
                {
                    await WriteJson(res, 200, new
                    {
                        snapshot = GHelper.Gpu.VramDiagnostics.Capture(),
                        watchdog = new
                        {
                            enabled = TuningConfig.Current.VramAuto.Enabled,
                            only_in_auto_mode = TuningConfig.Current.VramAuto.OnlyInAutoMode,
                            trim_count = GHelper.Mode.PowerOptimizer.VramTrimCount,
                            last_freed_mb = GHelper.Mode.PowerOptimizer.VramLastFreedMb,
                            last_event = GHelper.Mode.PowerOptimizer.LastVramEvent
                        }
                    });
                    return;
                }

                if (path == "/api/action" && method == "POST")
                {
                    string body = await ReadBody(req);
                    var doc = JsonDocument.Parse(body);
                    var (statusCode, payload) = ExecuteAction(doc.RootElement);
                    await WriteJson(res, statusCode, payload);
                    return;
                }

                await WriteJson(res, 404, new { error = "Not found", path });
            }
            catch (Exception ex)
            {
                try { await WriteJson(res, 500, new { error = ex.Message }); } catch { }
            }
        }

        private static object BuildStatus(bool refresh = false)
        {
            int? cpuFanRpm = HardwareControl.cpuFanRPM;
            int? gpuFanRpm = HardwareControl.gpuFanRPM;
            int vramMb = -1;

            if (refresh)
            {
                try
                {
                    HardwareControl.ReadSensors(false);
                    HardwareControl.RefreshBatteryHealth();
                    cpuFanRpm = Program.acpi.GetFan(AsusFan.CPU) * 100;
                    gpuFanRpm = Program.acpi.GetFan(AsusFan.GPU) * 100;
                }
                catch { }
            }

            try { vramMb = Program.acpi.GetVramMem(); } catch { }

            var (bios, model) = AppConfig.GetBiosAndModel();
            return new
            {
                model,
                bios,
                performance_mode = Modes.GetCurrent(),
                performance_mode_name = Modes.GetCurrentName(),
                charge_limit = AppConfig.Get("charge_limit"),
                battery_capacity = HardwareControl.batteryCapacity,
                battery_health = HardwareControl.batteryHealth,
                battery_rate = HardwareControl.batteryRate,
                cpu_temp = HardwareControl.cpuTemp,
                gpu_temp = HardwareControl.gpuTemp,
                cpu_power = HardwareControl.cpuPower,
                gpu_power = HardwareControl.gpuPower,
                cpu_fan_rpm = cpuFanRpm,
                gpu_fan_rpm = gpuFanRpm,
                tdp_total = AppConfig.GetMode("limit_total"),
                tdp_slow = AppConfig.GetMode("limit_slow"),
                tdp_fast = AppConfig.GetMode("limit_fast"),
                cpu_temp_limit = AppConfig.GetMode("cpu_temp"),
                fps_limit = AutoTDPControl.CurrentFPSLimit,
                auto_tdp = AutoTDPControl.IsActive,
                autotdp_learned_tdp = AutoTdpLearning.GetLearnedTdp(AllyControl.LastForegroundApp),
                cpu_max_mhz = PowerNative.GetCPUMaxFreq(),
                active_game_profile = PowerOptimizer.ActiveGameProfile,
                overshoot_recoveries = PowerOptimizer.OvershootRecoveries,
                last_overshoot_event = PowerOptimizer.LastOvershootEvent,
                measured_igpu_power = PowerOptimizer.LastMeasuredPowerW,
                vram_mb = vramMb,
                controller_mode = AllyControl.CurrentMode.ToString(),
                controller_applied_mode = AllyControl.AppliedMode.ToString(),
                fps = AllyControl.LastFps,
                igpu_usage = AllyControl.LastGpuUsage,
                foreground_app = AllyControl.LastForegroundApp,
                aura_mode = Aura.Mode.ToString(),
                brightness = InputDispatcher.GetBacklight(),
                xbox_experience = AppConfig.Is("xbox_experience"),
                overlay = AppConfig.IsOverlay(),
                tuning_path = TuningConfig.FilePath,
                api_port = _activePort
            };
        }

        private static object BuildProfiles() => new
        {
            active_game_profile = PowerOptimizer.ActiveGameProfile,
            game_profiles = TuningConfig.Current.GameProfiles,
            autotdp_learning = AutoTdpLearning.GetSnapshot()
        };

        private static Dictionary<string, object?> ApplyConfigPatch(JsonElement root)
        {
            if (root.ValueKind != JsonValueKind.Object)
                throw new ArgumentException("JSON object expected");

            var updated = new Dictionary<string, object?>();
            foreach (var prop in root.EnumerateObject())
            {
                switch (prop.Value.ValueKind)
                {
                    case JsonValueKind.Null:
                        AppConfig.Remove(prop.Name);
                        updated[prop.Name] = null;
                        break;
                    case JsonValueKind.String:
                        string s = prop.Value.GetString() ?? "";
                        AppConfig.Set(prop.Name, s);
                        updated[prop.Name] = s;
                        break;
                    case JsonValueKind.Number:
                        if (prop.Value.TryGetInt32(out int iv))
                        {
                            AppConfig.Set(prop.Name, iv);
                            updated[prop.Name] = iv;
                        }
                        break;
                    case JsonValueKind.True:
                    case JsonValueKind.False:
                        int bv = prop.Value.GetBoolean() ? 1 : 0;
                        AppConfig.Set(prop.Name, bv);
                        updated[prop.Name] = bv;
                        break;
                }
            }
            return updated;
        }

        private static string[] ReadLastLogs(int lines)
        {
            lines = Math.Clamp(lines, 1, 500);
            if (!File.Exists(Logger.logFile)) return [];
            using var stream = new FileStream(Logger.logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            var all = new List<string>();
            while (reader.ReadLine() is string line) all.Add(line);
            return all.Skip(Math.Max(0, all.Count - lines)).ToArray();
        }

        private static void RunOnUi(Action action)
        {
            var form = Program.settingsForm;
            if (form is not null && form.IsHandleCreated && form.InvokeRequired)
                form.Invoke(action);
            else
                action();
        }

        private static (int status, object payload) ExecuteAction(JsonElement root)
        {
            string action = root.TryGetProperty("action", out var actEl) ? (actEl.GetString() ?? "").ToLowerInvariant() : "";
            root.TryGetProperty("value", out var valEl);

            switch (action)
            {
                case "set_controller_mode":
                {
                    ControllerMode mode = valEl.ValueKind == JsonValueKind.Number
                        ? (ControllerMode)valEl.GetInt32()
                        : Enum.Parse<ControllerMode>(valEl.GetString() ?? "Auto", true);
                    RunOnUi(() => Program.settingsForm.allyControl.SetControllerMode(mode));
                    return (200, new { ok = true, action, mode = mode.ToString() });
                }
                case "set_performance_mode":
                {
                    int mode = valEl.GetInt32();
                    RunOnUi(() => Program.modeControl.SetPerformanceMode(mode));
                    return (200, new { ok = true, action, mode });
                }
                case "set_brightness":
                {
                    int level = Math.Clamp(valEl.GetInt32(), 0, 3);
                    bool onBattery = SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Online;
                    AppConfig.Set(onBattery ? "keyboard_brightness_ac" : "keyboard_brightness", level);
                    Aura.ApplyBrightness(level, "API");
                    return (200, new { ok = true, action, level });
                }
                case "set_aura_mode":
                {
                    int auraMode = valEl.GetInt32();
                    AppConfig.Set("aura_mode", auraMode);
                    Aura.ApplyAura();
                    return (200, new { ok = true, action, aura_mode = auraMode });
                }
                case "set_xbox_experience":
                {
                    int xbox = valEl.ValueKind is JsonValueKind.True or JsonValueKind.False
                        ? (valEl.GetBoolean() ? 1 : 0)
                        : (valEl.GetInt32() != 0 ? 1 : 0);
                    AppConfig.Set("xbox_experience", xbox);
                    AllyControl.SetXboxExperience();
                    return (200, new { ok = true, action, xbox_experience = xbox });
                }
                case "set_charge_limit":
                {
                    int limit = Math.Clamp(valEl.GetInt32(), 40, 100);
                    RunOnUi(() => BatteryControl.SetBatteryChargeLimit(limit));
                    return (200, new { ok = true, action, limit });
                }
                case "set_tdp":
                {
                    int defVal = valEl.ValueKind == JsonValueKind.Number ? valEl.GetInt32() : 25;
                    int total = Math.Clamp(root.TryGetProperty("total", out var totEl) ? totEl.GetInt32() : defVal, AsusACPI.MinTotal, AsusACPI.MaxTotal);
                    int slow = Math.Clamp(root.TryGetProperty("slow", out var slowEl) ? slowEl.GetInt32() : total, AsusACPI.MinTotal, AsusACPI.MaxTotal);
                    int fast = Math.Clamp(root.TryGetProperty("fast", out var fastEl) ? fastEl.GetInt32() : slow, AsusACPI.MinTotal, AsusACPI.MaxTotal);

                    AppConfig.SetMode("limit_total", total);
                    AppConfig.SetMode("limit_slow", slow);
                    AppConfig.SetMode("limit_fast", fast);
                    AppConfig.SetMode("auto_apply_power", 1);
                    RunOnUi(() => Program.modeControl.SetPower());
                    return (200, new { ok = true, action, total, slow, fast });
                }
                case "set_fps_limit":
                {
                    int limit = valEl.ValueKind == JsonValueKind.Number ? valEl.GetInt32() : -1;
                    int result = 0;
                    RunOnUi(() => result = Program.settingsForm.autoTDPControl.SetFPSLimit(limit));
                    return (200, new { ok = result >= 0, action, fps_limit = AutoTDPControl.CurrentFPSLimit, result });
                }
                case "set_overlay":
                {
                    bool enable = valEl.ValueKind is JsonValueKind.True or JsonValueKind.False
                        ? valEl.GetBoolean()
                        : (valEl.ValueKind == JsonValueKind.Number ? valEl.GetInt32() != 0 : !AppConfig.IsOverlay());

                    if (root.TryGetProperty("mode", out var modeEl) && modeEl.ValueKind == JsonValueKind.Number)
                        AppConfig.Set("overlay_mode", Math.Clamp(modeEl.GetInt32(), 0, 2));

                    AppConfig.Set("overlay", enable ? 1 : 0);
                    RunOnUi(() =>
                    {
                        if (enable) Program.hardwareOverlay?.StartOverlay();
                        else Program.hardwareOverlay?.StopOverlay();
                        Program.settingsForm.VisualiseOverlay();
                    });
                    return (200, new { ok = true, action, overlay = enable });
                }
                case "toggle_autotdp":
                {
                    RunOnUi(() => Program.settingsForm.autoTDPControl.ToggleAutoTDP());
                    return (200, new { ok = true, action, auto_tdp = AutoTDPControl.IsActive });
                }
                case "set_cpu_max_mhz":
                {
                    int mhz = valEl.ValueKind == JsonValueKind.Number ? valEl.GetInt32() : 0;
                    PowerNative.SetCPUMaxFreq(mhz);
                    return (200, new { ok = true, action, cpu_max_mhz = PowerNative.GetCPUMaxFreq() });
                }
                case "upsert_game_profile":
                {
                    string proc = root.TryGetProperty("process", out var prEl) ? (prEl.GetString() ?? "").Trim() : "";
                    if (string.IsNullOrEmpty(proc) || !root.TryGetProperty("profile", out var profEl))
                        return (400, new { error = "process and profile are required" });

                    var prof = JsonSerializer.Deserialize<GameProfile>(profEl.GetRawText(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (prof is null) return (400, new { error = "Invalid profile object" });

                    var cur = TuningConfig.Current;
                    cur.GameProfiles[proc] = prof;
                    TuningConfig.Save(cur);
                    return (200, new { ok = true, action, process = proc, profile = prof });
                }
                case "delete_game_profile":
                {
                    string proc = root.TryGetProperty("process", out var prEl) ? (prEl.GetString() ?? "").Trim() : "";
                    if (string.IsNullOrEmpty(proc)) return (400, new { error = "process is required" });

                    var cur = TuningConfig.Current;
                    bool removed = cur.GameProfiles.Remove(proc);
                    if (removed) TuningConfig.Save(cur);
                    return (200, new { ok = removed, action, process = proc });
                }
                case "clear_autotdp_learning":
                {
                    AutoTdpLearning.Clear();
                    return (200, new { ok = true, action });
                }
                case "apply_ally_mode":
                    AllyControl.ApplyMode();
                    return (200, new { ok = true, action });
                case "reload_tuning":
                    bool reloaded = TuningConfig.Reload();
                    return (200, new { ok = reloaded, action, tuning = TuningConfig.Current });
                case "test_hid_brightness":
                {
                    if (!TuningConfig.Current.Api.AllowRawHid)
                        return (403, new { error = "allow_raw_hid is false in ghelper_tuning.json" });

                    string transport = root.TryGetProperty("transport", out var trEl) ? (trEl.GetString() ?? "5d_feature").ToLowerInvariant() : "5d_feature";
                    int level = root.TryGetProperty("level", out var lvEl) ? Math.Clamp(lvEl.GetInt32(), 0, 3) : 1;

                    switch (transport)
                    {
                        case "5d_feature":
                            AsusHid.SetFeatureAura([AsusHid.AURA_ID, 0xBA, 0xC5, 0xC4, (byte)level]);
                            break;
                        case "5d_write":
                            AsusHid.Write([AsusHid.AURA_ID, 0xBA, 0xC5, 0xC4, (byte)level], "Test5DWrite");
                            break;
                        case "5a_feature":
                            AsusHid.WriteInput([AsusHid.INPUT_ID, 0xBA, 0xC5, 0xC4, (byte)level], "Test5AFeature");
                            break;
                        default:
                            return (400, new { error = "Unknown transport; use 5d_feature, 5d_write, or 5a_feature" });
                    }
                    return (200, new { ok = true, action, transport, level });
                }
                default:
                    return (400, new { error = $"Unknown action: {action}" });
            }
        }

        private static async Task HandleMcp(HttpListenerResponse res, string body)
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            object? id = root.TryGetProperty("id", out var idEl) ? JsonSerializer.Deserialize<object>(idEl.GetRawText()) : null;
            string method = root.TryGetProperty("method", out var mEl) ? (mEl.GetString() ?? "") : "";

            if (method == "notifications/initialized")
            {
                res.StatusCode = 202;
                res.Close();
                return;
            }

            if (method == "initialize")
            {
                await WriteJson(res, 200, new
                {
                    jsonrpc = "2.0",
                    id,
                    result = new
                    {
                        protocolVersion = "2024-11-05",
                        capabilities = new { tools = new { } },
                        serverInfo = new { name = "g-helper-local", version = "1.0.0" }
                    }
                });
                return;
            }

            if (method == "tools/list")
            {
                await WriteJson(res, 200, new
                {
                    jsonrpc = "2.0",
                    id,
                    result = new { tools = GetMcpTools() }
                });
                return;
            }

            if (method == "tools/call")
            {
                var p = root.GetProperty("params");
                string name = p.GetProperty("name").GetString() ?? "";
                p.TryGetProperty("arguments", out var args);
                object resultObj = InvokeMcpTool(name, args);
                string text = JsonSerializer.Serialize(resultObj, _jsonOptions);
                await WriteJson(res, 200, new
                {
                    jsonrpc = "2.0",
                    id,
                    result = new
                    {
                        content = new[] { new { type = "text", text } }
                    }
                });
                return;
            }

            await WriteJson(res, 200, new
            {
                jsonrpc = "2.0",
                id,
                error = new { code = -32601, message = $"Method not found: {method}" }
            });
        }

        private static object InvokeMcpTool(string name, JsonElement args)
        {
            switch (name)
            {
                case "ghelper_status":
                {
                    bool refresh = args.ValueKind == JsonValueKind.Object && args.TryGetProperty("refresh", out var rf) && rf.ValueKind == JsonValueKind.True;
                    return BuildStatus(refresh);
                }
                case "ghelper_get_tuning":
                    return TuningConfig.Current;
                case "ghelper_set_tuning":
                {
                    var data = JsonSerializer.Deserialize<TuningData>(args.GetRawText(), new JsonSerializerOptions
                    {
                        AllowTrailingCommas = true,
                        PropertyNameCaseInsensitive = true
                    }) ?? new TuningData();
                    TuningConfig.Save(data);
                    return TuningConfig.Current;
                }
                case "ghelper_get_config":
                    return AppConfig.GetSnapshot();
                case "ghelper_set_config":
                    return new { ok = true, updated = ApplyConfigPatch(args) };
                case "ghelper_action":
                    return ExecuteAction(args).payload;
                case "ghelper_get_profiles":
                    return BuildProfiles();
                case "ghelper_get_logs":
                {
                    int lines = args.ValueKind == JsonValueKind.Object && args.TryGetProperty("lines", out var l) ? l.GetInt32() : 50;
                    return new { lines = ReadLastLogs(lines) };
                }
                default:
                    return new { error = $"Unknown tool: {name}" };
            }
        }

        private static object[] GetMcpTools() =>
        [
            new { name = "ghelper_status", description = "Get live ROG Ally / G-Helper hardware, controller mode, FPS, iGPU usage, and Aura status.", inputSchema = new { type = "object", properties = new { refresh = new { type = "boolean" } } } },
            new { name = "ghelper_get_tuning", description = "Get current hot-reloadable ghelper_tuning.json settings.", inputSchema = new { type = "object", properties = new { } } },
            new { name = "ghelper_set_tuning", description = "Update and persist ghelper_tuning.json settings live without restart.", inputSchema = new { type = "object", properties = new { api = new { type = "object" }, ally_auto = new { type = "object" }, aura = new { type = "object" }, ui = new { type = "object" }, auto_tdp = new { type = "object" }, optimizer = new { type = "object" }, game_profiles = new { type = "object" } } } },
            new { name = "ghelper_get_profiles", description = "Get configured per-game profiles and learned AutoTDP watts per game.", inputSchema = new { type = "object", properties = new { } } },
            new { name = "ghelper_get_config", description = "Read all G-Helper config.json keys.", inputSchema = new { type = "object", properties = new { } } },
            new { name = "ghelper_set_config", description = "Patch G-Helper config.json keys (set null to remove a key).", inputSchema = new { type = "object", additionalProperties = true } },
            new { name = "ghelper_action", description = "Execute a live action: set_controller_mode, set_performance_mode, set_tdp, set_fps_limit, set_cpu_max_mhz, set_overlay, toggle_autotdp, upsert_game_profile, delete_game_profile, clear_autotdp_learning, set_brightness, set_aura_mode, set_xbox_experience, set_charge_limit, apply_ally_mode, reload_tuning, test_hid_brightness.", inputSchema = new { type = "object", properties = new { action = new { type = "string" }, value = new { }, total = new { type = "integer" }, slow = new { type = "integer" }, fast = new { type = "integer" }, mode = new { type = "integer" }, process = new { type = "string" }, profile = new { type = "object" }, transport = new { type = "string" }, level = new { type = "integer" } }, required = new[] { "action" } } },
            new { name = "ghelper_get_logs", description = "Read recent lines from G-Helper log.txt.", inputSchema = new { type = "object", properties = new { lines = new { type = "integer" } } } }
        ];

        private static async Task<string> ReadBody(HttpListenerRequest req)
        {
            using var reader = new StreamReader(req.InputStream, req.ContentEncoding ?? Encoding.UTF8);
            return await reader.ReadToEndAsync();
        }

        private static async Task WriteJson(HttpListenerResponse res, int statusCode, object payload)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, _jsonOptions));
            res.StatusCode = statusCode;
            res.ContentType = "application/json; charset=utf-8";
            res.ContentLength64 = bytes.Length;
            await res.OutputStream.WriteAsync(bytes);
            res.Close();
        }
    }
}
