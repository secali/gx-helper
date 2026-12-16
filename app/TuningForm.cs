using GHelper.Helpers;
using GHelper.Input;
using GHelper.Mode;
using GHelper.UI;
using GHelper.USB;
using System.Diagnostics;

namespace GHelper
{
    public class TuningForm : RForm
    {
        private readonly RCheckBox _chkOvershoot;
        private readonly RCheckBox _chkAutoLearning;
        private readonly RButton _btnClearLearning;
        private readonly RCheckBox _chkGameProfiles;
        private readonly RComboBox _comboCpuMax;
        private readonly Label _lblStatus;

        private readonly RCheckBox _chkFseDetection;
        private readonly RCheckBox _chkAllyNav;
        private readonly RCheckBox _chkNoActivate;

        private readonly RComboBox _comboTheme;
        private readonly RComboBox _comboBrightnessMode;

        private readonly RCheckBox _chkApiEnabled;
        private readonly RCheckBox _chkMcpEnabled;
        private readonly ToolTip _toolTip = new()
        {
            InitialDelay = 250,
            AutoPopDelay = 12000,
            ReshowDelay = 100,
            ShowAlways = true
        };

        private bool _loading = true;

        public TuningForm()
        {
            Text = "RC73XA Tuning";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.Dpi;
            TopMost = Program.settingsForm.TopMost;
            Padding = new Padding(12);

            var root = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Dock = DockStyle.Top
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            // 1. Optimizador
            root.Controls.Add(SectionLabel("Optimizador"));
            _chkOvershoot = MakeCheck("TDP Anti-Overshoot (EC/SMU)");
            root.Controls.Add(_chkOvershoot);

            var learnRow = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Dock = DockStyle.Top,
                Margin = new Padding(0)
            };
            learnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 75F));
            learnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            _chkAutoLearning = MakeCheck("AutoTDP con aprendizaje");
            _btnClearLearning = new RButton
            {
                Text = "Limpiar",
                Secondary = true,
                BorderRadius = 4,
                Dock = DockStyle.Fill,
                Margin = new Padding(6, 3, 0, 3),
                Height = 28
            };
            learnRow.Controls.Add(_chkAutoLearning, 0, 0);
            learnRow.Controls.Add(_btnClearLearning, 1, 0);
            root.Controls.Add(learnRow);

            _chkGameProfiles = MakeCheck("Perfiles por juego");
            root.Controls.Add(_chkGameProfiles);

            _comboCpuMax = MakeCombo();
            _comboCpuMax.Items.Add(new KeyValuePair<int, string>(0, "Sin límite (0 MHz)"));
            foreach (int mhz in new[] { 2400, 2800, 3200, 3600, 4000, 4500 })
                _comboCpuMax.Items.Add(new KeyValuePair<int, string>(mhz, $"{mhz} MHz"));
            root.Controls.Add(ComboRow("CPU Max MHz", _comboCpuMax, "Limita la frecuencia máxima de la CPU (Zen 5 y Zen 5c) mediante Windows PROCFREQMAX. Útil en juegos GPU-bound para ceder vatios a la Radeon 890M. 0 = sin límite."));

            _lblStatus = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 8F),
                ForeColor = colorGray,
                Margin = new Padding(2, 2, 2, 8)
            };
            root.Controls.Add(_lblStatus);

            // 2. Mando & Xbox FSE
            root.Controls.Add(SectionLabel("Mando & Xbox FSE"));
            _chkFseDetection = MakeCheck("Gamepad en Xbox FSE / Launchers");
            _chkAllyNav = MakeCheck("Navegación con mando (D-Pad / A / B)");
            _chkNoActivate = MakeCheck("No robar foco (Xbox FSE)");
            root.Controls.Add(_chkFseDetection);
            root.Controls.Add(_chkAllyNav);
            root.Controls.Add(_chkNoActivate);

            // 3. Tema & RGB
            root.Controls.Add(SectionLabel("Tema & RGB"));
            _comboTheme = MakeCombo();
            _comboTheme.Items.Add("violet");
            _comboTheme.Items.Add("stock");
            root.Controls.Add(ComboRow("Tema UI", _comboTheme, "Cambia entre el tema oscuro violeta personalizado ('violet') y los colores originales de G-Helper ('stock'). Requiere reabrir ventana o cambiar tema del sistema."));

            _comboBrightnessMode = MakeCombo();
            foreach (string m in new[] { "default", "post_apply", "write_5d", "feature_5a", "both_5a_5d" })
                _comboBrightnessMode.Items.Add(m);
            root.Controls.Add(ComboRow("Brillo aros (#6367)", _comboBrightnessMode, "Selecciona cómo se envía el brillo a los aros RGB en la ROG Xbox Ally X (útil para probar #6367 en modo Arcoíris/Ciclo de color). Se aplica al instante."));

            // 4. API & MCP
            root.Controls.Add(SectionLabel("API & MCP"));
            _chkApiEnabled = MakeCheck("API HTTP local (127.0.0.1)");
            _chkMcpEnabled = MakeCheck("Servidor MCP (/mcp)");
            root.Controls.Add(_chkApiEnabled);
            root.Controls.Add(_chkMcpEnabled);

            // Footer
            var footer = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 10, 0, 0)
            };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            var btnJson = new RButton
            {
                Text = "Abrir JSON",
                Secondary = true,
                BorderRadius = 4,
                Dock = DockStyle.Fill,
                Height = 32,
                Margin = new Padding(0, 0, 4, 0)
            };
            var btnClose = new RButton
            {
                Text = "Cerrar",
                Secondary = true,
                BorderRadius = 4,
                Dock = DockStyle.Fill,
                Height = 32,
                Margin = new Padding(4, 0, 0, 0)
            };

            btnJson.Click += (_, _) =>
            {
                try { Process.Start(new ProcessStartInfo(TuningConfig.FilePath) { UseShellExecute = true }); }
                catch (Exception ex) { Logger.WriteLine($"Open JSON error: {ex.Message}"); }
            };
            btnClose.Click += (_, _) => Close();

            footer.Controls.Add(btnJson, 0, 0);
            footer.Controls.Add(btnClose, 1, 0);
            root.Controls.Add(footer);

            Controls.Add(root);

            InitTheme(true);
            LoadValues();

            float dpiScale = DeviceDpi / 96f;
            int targetWidth = (int)Math.Round(390 * dpiScale);
            ClientSize = new Size(targetWidth, 100);
            root.Width = ClientSize.Width - Padding.Horizontal;
            _lblStatus.MaximumSize = new Size(Math.Max(200, root.Width - 4), 0);
            PerformLayout();
            int neededHeight = root.GetPreferredSize(new Size(root.Width, 0)).Height + Padding.Vertical + (int)Math.Round(12 * dpiScale);
            ClientSize = new Size(targetWidth, neededHeight);

            _toolTip.SetToolTip(_chkOvershoot, "Vigila la potencia real de la APU. Si el firmware ASUS ignora tu límite TDP, re-aplica SPL/sPPT/fPPT automáticamente.");
            _toolTip.SetToolTip(_chkAutoLearning, "Guarda el TDP estable aprendido por cada juego (.exe) para que AutoTDP arranque directamente en su consumo óptimo.");
            _toolTip.SetToolTip(_btnClearLearning, "Borra todas las muestras de TDP aprendidas por juego en autotdp_learning.json.");
            _toolTip.SetToolTip(_chkGameProfiles, "Aplica automáticamente el perfil configurado en game_profiles (TDP, FPS, CPU MHz, modo mando) al abrir un juego y restaura tu perfil al salir.");
            _toolTip.SetToolTip(_lblStatus, "Resumen en vivo: perfil de juego activo, recuperaciones anti-overshoot en esta sesión y número de juegos con TDP aprendido.");
            _toolTip.SetToolTip(_chkFseDetection, "Mantiene el mando en modo Gamepad automáticamente cuando estás en Xbox Full Screen Experience (XboxPcApp) o Playnite.");
            _toolTip.SetToolTip(_chkAllyNav, "Permite moverte por los botones de G-Helper con D-Pad/flechas, pulsar con A/Enter y cerrar con B/Esc.");
            _toolTip.SetToolTip(_chkNoActivate, "Activa WS_EX_NOACTIVATE para abrir G-Helper sin robar el foco ni provocar cambios de escritorio en Xbox FSE.");
            _toolTip.SetToolTip(_chkApiEnabled, "Activa o desactiva la API HTTP local en 127.0.0.1 para consultar estado y ajustar parámetros sin tocar código.");
            _toolTip.SetToolTip(_chkMcpEnabled, "Activa o desactiva el endpoint MCP JSON-RPC 2.0 (/mcp) para conectar agentes o herramientas externas.");
            _toolTip.SetToolTip(btnJson, "Abre ghelper_tuning.json en tu editor para editar umbrales avanzados o añadir game_profiles.");
            _toolTip.SetToolTip(btnClose, "Cierra esta ventana (los cambios ya se guardan automáticamente).");

            WireEvents();
            FormClosed += (_, _) => _toolTip.Dispose();
            Shown += (_, _) => PositionForm();
        }

        private static Label SectionLabel(string text) => new()
        {
            Text = text,
            UseMnemonic = false,
            AutoSize = true,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = colorStandard,
            Margin = new Padding(0, 8, 0, 4)
        };

        private static RCheckBox MakeCheck(string text) => new()
        {
            Text = text,
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(8, 4, 8, 4),
            Margin = new Padding(0, 2, 0, 2)
        };

        private static RComboBox MakeCombo() => new()
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 0, 2),
            Height = 28
        };

        private TableLayoutPanel ComboRow(string labelText, RComboBox combo, string tip)
        {
            var row = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 3, 0, 3)
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));

            var lbl = new Label
            {
                Text = labelText,
                AutoSize = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(2, 0, 4, 0)
            };
            _toolTip.SetToolTip(lbl, tip);
            _toolTip.SetToolTip(combo, tip);
            row.Controls.Add(lbl, 0, 0);
            row.Controls.Add(combo, 1, 0);
            return row;
        }

        private void PositionForm()
        {
            var main = Program.settingsForm;
            var area = Screen.FromControl(main).WorkingArea;
            int x = main.Left - Width - 10;
            if (x < area.Left + 8) x = Math.Max(area.Left + 8, (area.Width - Width) / 2);
            int y = Math.Clamp(main.Bottom - Height, area.Top + 8, Math.Max(area.Top + 8, area.Bottom - Height - 8));
            Location = new Point(x, y);
        }

        private void LoadValues()
        {
            _loading = true;
            var cfg = TuningConfig.Current;

            _chkOvershoot.Checked = cfg.Optimizer.AntiOvershootEnabled;
            _chkAutoLearning.Checked = cfg.Optimizer.AutoTdpLearningEnabled;
            _chkGameProfiles.Checked = cfg.Optimizer.GameProfilesEnabled;

            int curMhz = PowerNative.GetCPUMaxFreq();
            int selectedIdx = 0;
            for (int i = 0; i < _comboCpuMax.Items.Count; i++)
            {
                if (_comboCpuMax.Items[i] is KeyValuePair<int, string> kv && kv.Key == curMhz)
                {
                    selectedIdx = i;
                    break;
                }
            }
            _comboCpuMax.SelectedIndex = selectedIdx;

            _chkFseDetection.Checked = cfg.AllyAuto.EnableFseDetection;
            _chkAllyNav.Checked = cfg.Ui.AllyNavEnabled;
            _chkNoActivate.Checked = cfg.Ui.NoActivateWindow;

            _comboTheme.SelectedItem = string.Equals(cfg.Ui.ThemePreset, "stock", StringComparison.OrdinalIgnoreCase) ? "stock" : "violet";
            int bIdx = _comboBrightnessMode.Items.IndexOf(cfg.Aura.AllyBrightnessMode?.ToLowerInvariant() ?? "default");
            _comboBrightnessMode.SelectedIndex = bIdx >= 0 ? bIdx : 0;

            _chkApiEnabled.Text = $"API HTTP local (127.0.0.1:{cfg.Api.Port})";
            _chkApiEnabled.Checked = cfg.Api.Enabled;
            _chkMcpEnabled.Checked = cfg.Api.EnableMcp;

            RefreshStatus();
            _loading = false;
        }

        private void RefreshStatus()
        {
            string activeProf = string.IsNullOrEmpty(PowerOptimizer.ActiveGameProfile) ? "ninguno" : PowerOptimizer.ActiveGameProfile;
            int learnedCount = AutoTdpLearning.GetSnapshot().Count;
            _lblStatus.Text = $"Perfil: {activeProf}  ·  Overshoots: {PowerOptimizer.OvershootRecoveries}  ·  Aprendidos: {learnedCount}";
            _lblStatus.ForeColor = colorGray;
        }

        private void WireEvents()
        {
            _chkOvershoot.CheckedChanged += (_, _) => SaveFromUi();
            _chkAutoLearning.CheckedChanged += (_, _) => SaveFromUi();
            _chkGameProfiles.CheckedChanged += (_, _) => SaveFromUi();
            _chkFseDetection.CheckedChanged += (_, _) => SaveFromUi();
            _chkAllyNav.CheckedChanged += (_, _) => SaveFromUi();
            _chkNoActivate.CheckedChanged += (_, _) => SaveFromUi();
            _chkApiEnabled.CheckedChanged += (_, _) => SaveFromUi();
            _chkMcpEnabled.CheckedChanged += (_, _) => SaveFromUi();

            _btnClearLearning.Click += (_, _) =>
            {
                AutoTdpLearning.Clear();
                RefreshStatus();
            };

            _comboCpuMax.SelectedIndexChanged += (_, _) =>
            {
                if (_loading) return;
                if (_comboCpuMax.SelectedItem is KeyValuePair<int, string> kv)
                    PowerNative.SetCPUMaxFreq(kv.Key);
            };

            _comboTheme.SelectedIndexChanged += (_, _) =>
            {
                if (_loading) return;
                SaveFromUi();
            };

            _comboBrightnessMode.SelectedIndexChanged += (_, _) =>
            {
                if (_loading) return;
                SaveFromUi();
                Aura.ApplyBrightness(InputDispatcher.GetBacklight(), "TuningUI");
            };
        }

        private void SaveFromUi()
        {
            if (_loading) return;
            var cfg = TuningConfig.Current;

            cfg.Optimizer.AntiOvershootEnabled = _chkOvershoot.Checked;
            cfg.Optimizer.AutoTdpLearningEnabled = _chkAutoLearning.Checked;
            cfg.Optimizer.GameProfilesEnabled = _chkGameProfiles.Checked;

            cfg.AllyAuto.EnableFseDetection = _chkFseDetection.Checked;
            cfg.Ui.AllyNavEnabled = _chkAllyNav.Checked;
            cfg.Ui.NoActivateWindow = _chkNoActivate.Checked;

            cfg.Ui.ThemePreset = _comboTheme.SelectedItem?.ToString() ?? "violet";
            cfg.Aura.AllyBrightnessMode = _comboBrightnessMode.SelectedItem?.ToString() ?? "default";

            cfg.Api.Enabled = _chkApiEnabled.Checked;
            cfg.Api.EnableMcp = _chkMcpEnabled.Checked;

            TuningConfig.Save(cfg);
            RefreshStatus();
        }
    }
}
