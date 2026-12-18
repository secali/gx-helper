using GHelper.Gpu;
using GHelper.UI;

namespace GHelper
{
    public class VramGamesDialog : RForm
    {
        private readonly Label _lblSummary;
        private readonly RButton _btnAll;
        private readonly RButton _btnCompat;
        private readonly RButton _btnAntiCheat;
        private readonly ListBox _listGames;
        private readonly Label _lblDetailTitle;
        private readonly Label _lblDetailBody;
        private readonly RButton _btnCopyFlag;

        private List<GameVramEntry> _allGames = new();
        private List<GameVramEntry> _filtered = new();
        private int _filterMode; // 0 = all, 1 = compatible, 2 = anticheat

        public VramGamesDialog()
        {
            Text = "Compatibilidad VRAM por juego";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            TopMost = Program.settingsForm.TopMost;

            float scale = DeviceDpi / 96f;
            int pad = (int)(14 * scale);
            int width = (int)(540 * scale);
            int height = (int)(440 * scale);
            Padding = new Padding(pad);

            // Top summary + filter bar
            _lblSummary = new Label
            {
                Dock = DockStyle.Top,
                Height = (int)(22 * scale),
                Font = new Font("Segoe UI", 8.5F),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "Escaneando bibliotecas de Steam..."
            };

            var filterRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = (int)(32 * scale),
                ColumnCount = 3,
                Padding = new Padding(0, (int)(4 * scale), 0, (int)(4 * scale))
            };
            filterRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            filterRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
            filterRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));

            _btnAll = MakeFilterButton("Todos", true, 0, (int)(3 * scale));
            _btnCompat = MakeFilterButton("Compatibles VRAM", false, (int)(3 * scale), (int)(3 * scale));
            _btnAntiCheat = MakeFilterButton("Anti-Cheat", false, (int)(3 * scale), 0);

            _btnAll.Click += (_, _) => SetFilter(0);
            _btnCompat.Click += (_, _) => SetFilter(1);
            _btnAntiCheat.Click += (_, _) => SetFilter(2);

            filterRow.Controls.Add(_btnAll, 0, 0);
            filterRow.Controls.Add(_btnCompat, 1, 0);
            filterRow.Controls.Add(_btnAntiCheat, 2, 0);

            // Bottom detail + action panel
            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = (int)(102 * scale),
                Padding = new Padding(0, (int)(8 * scale), 0, 0)
            };

            _lblDetailTitle = new Label
            {
                Dock = DockStyle.Top,
                Height = (int)(20 * scale),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                AutoEllipsis = true,
                Text = "Selecciona un juego para ver detalles"
            };

            _lblDetailBody = new Label
            {
                Dock = DockStyle.Top,
                Height = (int)(36 * scale),
                Font = new Font("Segoe UI", 8.5F),
                Text = ""
            };

            var btnRow = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = (int)(32 * scale),
                ColumnCount = 3
            };
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27F));
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27F));

            _btnCopyFlag = new RButton
            {
                Text = "Copiar parámetro Steam",
                Secondary = true,
                BorderRadius = 4,
                Dock = DockStyle.Fill,
                Enabled = false,
                Margin = new Padding(0, 0, (int)(4 * scale), 0)
            };
            _btnCopyFlag.Click += (_, _) => CopySelectedFlag();

            var btnRescan = new RButton
            {
                Text = "Reescanear",
                Secondary = true,
                BorderRadius = 4,
                Dock = DockStyle.Fill,
                Margin = new Padding((int)(3 * scale), 0, (int)(3 * scale), 0)
            };
            btnRescan.Click += (_, _) => LoadGames();

            var btnClose = new RButton
            {
                Text = "Cerrar",
                Secondary = true,
                BorderRadius = 4,
                Dock = DockStyle.Fill,
                Margin = new Padding((int)(4 * scale), 0, 0, 0)
            };
            btnClose.Click += (_, _) => Close();

            btnRow.Controls.Add(_btnCopyFlag, 0, 0);
            btnRow.Controls.Add(btnRescan, 1, 0);
            btnRow.Controls.Add(btnClose, 2, 0);

            bottomPanel.Controls.Add(btnRow);
            bottomPanel.Controls.Add(_lblDetailBody);
            bottomPanel.Controls.Add(_lblDetailTitle);

            // Owner-drawn dark list
            _listGames = new ListBox
            {
                Dock = DockStyle.Fill,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = (int)(28 * scale),
                IntegralHeight = false,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9F)
            };
            _listGames.DrawItem += ListGames_DrawItem;
            _listGames.SelectedIndexChanged += (_, _) => UpdateSelectionDetail();

            // Add order for Dock: Fill first, then Bottom, then Top (reverse Z)
            Controls.Add(_listGames);
            Controls.Add(bottomPanel);
            Controls.Add(filterRow);
            Controls.Add(_lblSummary);

            CancelButton = btnClose;

            InitTheme(true);

            _lblSummary.ForeColor = colorGray;
            _lblDetailBody.ForeColor = colorGray;
            _listGames.BackColor = buttonSecond;
            _listGames.ForeColor = foreMain;

            ClientSize = new Size(width, height);
            Shown += (_, _) => LoadGames();
        }

        private RButton MakeFilterButton(string text, bool active, int leftMargin, int rightMargin)
        {
            return new RButton
            {
                Text = text,
                Secondary = true,
                BorderRadius = 4,
                BorderColor = colorStandard,
                Activated = active,
                Dock = DockStyle.Fill,
                Margin = new Padding(leftMargin, 0, rightMargin, 0)
            };
        }

        private void SetFilter(int mode)
        {
            _filterMode = mode;
            _btnAll.Activated = mode == 0;
            _btnCompat.Activated = mode == 1;
            _btnAntiCheat.Activated = mode == 2;
            ApplyFilter();
        }

        private void LoadGames()
        {
            _lblSummary.Text = "Escaneando bibliotecas de Steam...";
            _listGames.Items.Clear();

            Task.Run(() =>
            {
                var scanned = GameVramScanner.ScanInstalledSteamGames();
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke(() =>
                {
                    _allGames = scanned;
                    int compat = _allGames.Count(g => g.Status == VramCompatStatus.Compatible);
                    int acFlag = _allGames.Count(g => g.Status == VramCompatStatus.AntiCheatWithFlag);
                    int acNo = _allGames.Count(g => g.Status == VramCompatStatus.IncompatibleAntiCheat);
                    _lblSummary.Text = $"{_allGames.Count} juegos  ·  {compat} compatibles  ·  {acFlag} anti-cheat con flag  ·  {acNo} no compatibles";
                    ApplyFilter();
                });
            });
        }

        private void ApplyFilter()
        {
            _filtered = _filterMode switch
            {
                1 => _allGames.Where(g => g.Status == VramCompatStatus.Compatible).ToList(),
                2 => _allGames.Where(g => g.Status != VramCompatStatus.Compatible).ToList(),
                _ => _allGames.ToList()
            };

            _listGames.BeginUpdate();
            _listGames.Items.Clear();
            if (_filtered.Count == 0)
            {
                _listGames.Items.Add("No se encontraron juegos en esta categoría.");
            }
            else
            {
                foreach (var g in _filtered)
                    _listGames.Items.Add(g);
            }
            _listGames.EndUpdate();

            if (_filtered.Count > 0)
                _listGames.SelectedIndex = 0;
            else
                UpdateSelectionDetail();
        }

        private void ListGames_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _listGames.Items.Count) return;

            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color bg = selected ? Color.FromArgb(46, 42, 68) : _listGames.BackColor;
            using (var bgBrush = new SolidBrush(bg))
                e.Graphics.FillRectangle(bgBrush, e.Bounds);

            if (_listGames.Items[e.Index] is not GameVramEntry entry)
            {
                TextRenderer.DrawText(
                    e.Graphics,
                    _listGames.Items[e.Index]?.ToString() ?? "",
                    _listGames.Font,
                    new Rectangle(e.Bounds.Left + 8, e.Bounds.Top, e.Bounds.Width - 16, e.Bounds.Height),
                    colorGray,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                return;
            }

            (string badge, Color badgeColor) = entry.Status switch
            {
                VramCompatStatus.Compatible => ("✓ Compatible VRAM", colorEco),
                VramCompatStatus.AntiCheatWithFlag => ($"⚠ Anti-Cheat ({entry.AntiCheat})", colorCustom),
                _ => ($"✕ No compatible ({entry.AntiCheat})", colorTurbo)
            };

            int pad = 8;
            int badgeW = TextRenderer.MeasureText(e.Graphics, badge, _listGames.Font).Width + 12;
            var nameRect = new Rectangle(e.Bounds.Left + pad, e.Bounds.Top, Math.Max(60, e.Bounds.Width - badgeW - pad * 2), e.Bounds.Height);
            var badgeRect = new Rectangle(e.Bounds.Right - badgeW - pad, e.Bounds.Top, badgeW, e.Bounds.Height);

            TextRenderer.DrawText(e.Graphics, entry.Name, _listGames.Font, nameRect, foreMain,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(e.Graphics, badge, _listGames.Font, badgeRect, badgeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
        }

        private void UpdateSelectionDetail()
        {
            if (_listGames.SelectedItem is not GameVramEntry entry)
            {
                _lblDetailTitle.Text = "Sin selección";
                _lblDetailBody.Text = "Asegúrate de tener juegos instalados en Steam para analizar su compatibilidad.";
                _btnCopyFlag.Enabled = false;
                return;
            }

            _lblDetailTitle.Text = $"{entry.Name}  —  {entry.StatusLabel}";
            _lblDetailBody.Text = entry.Recommendation;
            _btnCopyFlag.Enabled = !string.IsNullOrEmpty(entry.SafeLaunchFlag);
            _btnCopyFlag.Text = string.IsNullOrEmpty(entry.SafeLaunchFlag)
                ? "Sin parámetro disponible"
                : $"Copiar: {entry.SafeLaunchFlag}";
        }

        private void CopySelectedFlag()
        {
            if (_listGames.SelectedItem is not GameVramEntry entry || string.IsNullOrEmpty(entry.SafeLaunchFlag))
                return;

            string flag = entry.SafeLaunchFlag;
            var t = new Thread(() =>
            {
                try { Clipboard.SetText(flag); } catch { }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();

            _lblDetailBody.Text = $"Copiado '{flag}'. Pégalo en Steam → Propiedades del juego → Parámetros de lanzamiento.";
        }
    }
}
