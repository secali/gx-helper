using GHelper.Helpers;
using GHelper.UI;

namespace GHelper
{
    public class GameProfileDialog : RForm
    {
        private sealed record Choice<T>(T Value, string Label)
        {
            public override string ToString() => Label;
        }

        private readonly TextBox _txtProcess;
        private readonly RButton _btnBrowse;
        private readonly RComboBox _comboTdp;
        private readonly RComboBox _comboFps;
        private readonly RComboBox _comboCpuMax;
        private readonly RComboBox _comboBoost;
        private readonly RComboBox _comboController;
        private readonly Label _lblError;
        private readonly GameProfile? _existingProfile;
        private readonly ToolTip _toolTip = new()
        {
            InitialDelay = 250,
            AutoPopDelay = 10000,
            ShowAlways = true
        };

        public string ProcessName { get; private set; } = "";
        public GameProfile Profile { get; private set; } = new();

        public GameProfileDialog(string? existingProcess = null, GameProfile? existingProfile = null)
        {
            _existingProfile = existingProfile;

            bool isEdit = !string.IsNullOrWhiteSpace(existingProcess);
            Text = isEdit ? $"Editar perfil: {existingProcess}" : "Añadir perfil de juego";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            TopMost = Program.settingsForm.TopMost;

            float scale = DeviceDpi / 96f;
            int pad = (int)(14 * scale);
            int width = (int)(410 * scale);
            int rowH = (int)(36 * scale);

            Padding = new Padding(pad);

            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));

            // 1. Proceso
            _txtProcess = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5F),
                Text = existingProcess ?? ""
            };
            _btnBrowse = new RButton
            {
                Text = "...",
                Secondary = true,
                BorderRadius = 4,
                Dock = DockStyle.Right,
                Width = (int)(34 * scale),
                Margin = new Padding((int)(6 * scale), 0, 0, 0)
            };
            _toolTip.SetToolTip(_btnBrowse, "Buscar ejecutable (.exe)");
            _btnBrowse.Click += (_, _) => BrowseExecutable();

            var procHost = new Panel
            {
                Dock = DockStyle.Fill,
                Height = (int)(26 * scale),
                Margin = new Padding(0, (int)(4 * scale), 0, (int)(4 * scale))
            };
            procHost.Controls.Add(_txtProcess);
            procHost.Controls.Add(_btnBrowse);
            _txtProcess.BringToFront();

            AddRow(table, "Proceso (sin .exe)", procHost, rowH);

            // 2. TDP (SPL)
            _comboTdp = MakeCombo(
                [null, 8, 10, 12, 15, 17, 20, 22, 25, 28, 30, 35],
                existingProfile?.TdpTotal,
                v => v is null ? "Sin cambio" : $"{v} W"
            );
            AddRow(table, "TDP (SPL)", _comboTdp, rowH);

            // 3. Límite FPS
            _comboFps = MakeCombo(
                [null, 0, 30, 40, 45, 60, 90, 120],
                existingProfile?.FpsLimit,
                v => v switch
                {
                    null => "Sin cambio",
                    0 => "Sin límite (OFF)",
                    _ => $"{v} FPS"
                }
            );
            AddRow(table, "Límite FPS", _comboFps, rowH);

            // 4. CPU Max MHz
            _comboCpuMax = MakeCombo(
                [null, 0, 2000, 2500, 3000, 3500, 4000, 4500],
                existingProfile?.CpuMaxMhz,
                v => v switch
                {
                    null => "Sin cambio",
                    0 => "Sin límite (Auto)",
                    _ => $"{v} MHz"
                }
            );
            AddRow(table, "CPU Max MHz", _comboCpuMax, rowH);

            // 5. CPU Boost
            _comboBoost = MakeBoostCombo(existingProfile?.CpuBoost);
            AddRow(table, "CPU Boost", _comboBoost, rowH);

            // 6. Modo mando
            _comboController = MakeControllerCombo(existingProfile?.ControllerMode);
            AddRow(table, "Modo mando", _comboController, rowH);

            // Error label
            _lblError = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Top,
                ForeColor = Color.IndianRed,
                Font = new Font("Segoe UI", 8.5F),
                Padding = new Padding(0, (int)(6 * scale), 0, (int)(4 * scale)),
                Visible = false
            };

            // Buttons row
            var btnPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = (int)(38 * scale),
                ColumnCount = 2,
                Margin = new Padding(0, (int)(8 * scale), 0, 0)
            };
            btnPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            btnPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            var btnSave = new RButton
            {
                Text = "Guardar",
                BorderRadius = 4,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, (int)(6 * scale), 0)
            };
            btnSave.Click += (_, _) => OnSave();

            var btnCancel = new RButton
            {
                Text = "Cancelar",
                Secondary = true,
                BorderRadius = 4,
                Dock = DockStyle.Fill,
                Margin = new Padding((int)(6 * scale), 0, 0, 0)
            };
            btnCancel.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            btnPanel.Controls.Add(btnSave, 0, 0);
            btnPanel.Controls.Add(btnCancel, 1, 0);

            Controls.Add(_lblError);
            Controls.Add(table);
            Controls.Add(btnPanel);

            AcceptButton = btnSave;
            CancelButton = btnCancel;

            InitTheme(true);

            // Ensure dark readable styling on standard TextBox
            _txtProcess.BackColor = _comboTdp.BackColor;
            _txtProcess.ForeColor = ForeColor;
            _lblError.ForeColor = Color.IndianRed;

            int contentHeight = pad * 2 + rowH * 6 + (int)(72 * scale);
            ClientSize = new Size(width, contentHeight);

            FormClosed += (_, _) => _toolTip.Dispose();
        }

        private static void AddRow(TableLayoutPanel table, string title, Control control, int rowHeight)
        {
            int row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, rowHeight));

            var lbl = new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9F),
                AutoEllipsis = true
            };

            table.Controls.Add(lbl, 0, row);
            table.Controls.Add(control, 1, row);
        }

        private static RComboBox MakeCombo(int?[] presets, int? current, Func<int?, string> format)
        {
            var combo = new RComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 3, 0, 3)
            };

            var values = new List<int?>(presets);
            if (current.HasValue && !values.Contains(current.Value))
                values.Add(current.Value);

            int selected = 0;
            for (int i = 0; i < values.Count; i++)
            {
                combo.Items.Add(new Choice<int?>(values[i], format(values[i])));
                if (values[i] == current)
                    selected = i;
            }
            combo.SelectedIndex = selected;
            return combo;
        }

        private static RComboBox MakeBoostCombo(int? current)
        {
            var items = new Choice<int?>[]
            {
                new(null, "Sin cambio"),
                new(0, "Desactivado"),
                new(1, "Activado"),
                new(2, "Agresivo"),
                new(3, "Eficiente activado"),
                new(4, "Eficiente agresivo"),
                new(5, "Agresivo garantizado"),
                new(6, "Eficiente garantizado")
            };

            var combo = new RComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 3, 0, 3)
            };

            int selected = 0;
            for (int i = 0; i < items.Length; i++)
            {
                combo.Items.Add(items[i]);
                if (items[i].Value == current)
                    selected = i;
            }
            combo.SelectedIndex = selected;
            return combo;
        }

        private static RComboBox MakeControllerCombo(string? current)
        {
            var items = new Choice<string?>[]
            {
                new(null, "Sin cambio"),
                new("Auto", "Auto"),
                new("Gamepad", "Gamepad"),
                new("Mouse", "Mouse")
            };

            var combo = new RComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 3, 0, 3)
            };

            int selected = 0;
            for (int i = 0; i < items.Length; i++)
            {
                combo.Items.Add(items[i]);
                if (items[i].Value is not null && string.Equals(items[i].Value, current, StringComparison.OrdinalIgnoreCase))
                    selected = i;
            }
            combo.SelectedIndex = selected;
            return combo;
        }

        private void BrowseExecutable()
        {
            string? selected = null;
            bool wasTopMost = TopMost;
            try
            {
                TopMost = false;
                var t = new Thread(() =>
                {
                    try
                    {
                        using var ofd = new OpenFileDialog
                        {
                            Title = "Seleccionar ejecutable del juego",
                            Filter = "Ejecutables (*.exe)|*.exe|Todos los archivos (*.*)|*.*",
                            CheckFileExists = true
                        };
                        if (ofd.ShowDialog() == DialogResult.OK)
                            selected = ofd.FileName;
                    }
                    catch (Exception ex)
                    {
                        Logger.WriteLine($"GameProfileDialog file picker error: {ex.Message}");
                    }
                });
                t.SetApartmentState(ApartmentState.STA);
                t.Start();
                t.Join();
            }
            catch (Exception ex)
            {
                Logger.WriteLine($"GameProfileDialog thread error: {ex.Message}");
            }
            finally
            {
                TopMost = wasTopMost;
            }

            if (!string.IsNullOrWhiteSpace(selected))
                _txtProcess.Text = Path.GetFileNameWithoutExtension(selected);
        }

        private void OnSave()
        {
            string proc = _txtProcess.Text.Trim();
            if (proc.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                proc = proc[..^4].Trim();

            if (string.IsNullOrWhiteSpace(proc))
            {
                _lblError.Text = "Introduce el nombre del proceso (sin .exe)";
                _lblError.Visible = true;
                _txtProcess.Focus();
                return;
            }

            int? tdpTotal = (_comboTdp.SelectedItem as Choice<int?>)?.Value;
            int? fpsLimit = (_comboFps.SelectedItem as Choice<int?>)?.Value;
            int? cpuMaxMhz = (_comboCpuMax.SelectedItem as Choice<int?>)?.Value;
            int? cpuBoost = (_comboBoost.SelectedItem as Choice<int?>)?.Value;
            string? controllerMode = (_comboController.SelectedItem as Choice<string?>)?.Value;

            bool keepSlowFast = _existingProfile is not null && _existingProfile.TdpTotal == tdpTotal;

            ProcessName = proc;
            Profile = new GameProfile
            {
                TdpTotal = tdpTotal,
                TdpSlow = keepSlowFast ? _existingProfile!.TdpSlow : null,
                TdpFast = keepSlowFast ? _existingProfile!.TdpFast : null,
                FpsLimit = fpsLimit,
                CpuMaxMhz = cpuMaxMhz,
                CpuBoost = cpuBoost,
                ControllerMode = controllerMode
            };

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
