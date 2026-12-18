using GHelper.Display;
using GHelper.Gpu;
using GHelper.Gpu.AMD;
using GHelper.Helpers;
using GHelper.Input;
using GHelper.Mode;
using GHelper.UI;
using GHelper.USB;
using System.Diagnostics;

namespace GHelper
{
    public partial class Extra : RForm
    {

        ClamshellModeControl clamshellControl = new ClamshellModeControl();

        int[] vramOptions = [];

        int coresMinP = AsusACPI.PCoreMin;
        int coresMinE = AsusACPI.ECoreMin;

        const string EMPTY = "--------------";

        private Panel? _panelGeneralTab;
        private Panel? _panelTuningTab;
        private Panel? _panelVramTab;
        private RButton? _btnTabGeneral;
        private RButton? _btnTabTuning;
        private RButton? _btnTabVram;
        private RCheckBox? _chkOvershoot;
        private RCheckBox? _chkAutoLearning;
        private RButton? _btnClearLearning;
        private RCheckBox? _chkGameProfiles;
        private Label? _lblTuningStatus;
        private RCheckBox? _chkFseDetection;
        private RCheckBox? _chkAllyNav;
        private RCheckBox? _chkNoActivate;
        private RCheckBox? _chkDisableXboxGameBar;
        private RComboBox? _comboTheme;
        private RComboBox? _comboBrightnessMode;
        private RCheckBox? _chkApiEnabled;
        private RCheckBox? _chkMcpEnabled;
        private Label? _lblVramAdapter;
        private Label? _lblVramMem;
        private Label? _lblVramBudget;
        private Label? _lblVramCommit;
        private Label? _lblVramHealth;
        private Label? _lblVramWatchdogStatus;
        private RCheckBox? _chkVramWatchdog;
        private RCheckBox? _chkVramOnlyAuto;
        private RCheckBox? _chkVramTrimGame;
        private RCheckBox? _chkVramToast;
        private RCheckBox? _chkVramAutoPagefile;
        private System.Windows.Forms.Timer? _vramTimer;
        private readonly List<Label> _tuningSectionLabels = new();
        private readonly ToolTip _tuningToolTip = new()
        {
            InitialDelay = 250,
            AutoPopDelay = 12000,
            ReshowDelay = 100,
            ShowAlways = true
        };
        private bool _loadingTuning = true;


        private void SetKeyCombo(ComboBox combo, TextBox txbox, string name)
        {
            if (combo is RComboBox rcombo) rcombo.NativeHeight = true;

            Dictionary<string, string> customActions = new Dictionary<string, string>
            {
              {"", EMPTY},
              {"volume_down", Properties.Strings.VolumeDown},
              {"volume_up", Properties.Strings.VolumeUp},
              {"backlight_down", Properties.Strings.BacklightDown},
              {"backlight_up", Properties.Strings.BacklightUp},
              {"mute", Properties.Strings.VolumeMute},
              {"screenshot", Properties.Strings.PrintScreen},
              {"play", Properties.Strings.PlayPause},
              {"aura", Properties.Strings.ToggleAura},
              {"performance", Properties.Strings.PerformanceMode},
              {"screen", Properties.Strings.ToggleScreen},
              {"lock", Properties.Strings.LockScreen},
              {"miniled", Properties.Strings.ToggleMiniled},
              {"fnlock", Properties.Strings.ToggleFnLock},
              {"brightness_down", Properties.Strings.BrightnessDown},
              {"brightness_up", Properties.Strings.BrightnessUp},
              {"visual", Properties.Strings.VisualMode},
              {"touchpad", Properties.Strings.ToggleTouchpad},
              {"touchscreen", Properties.Strings.ToggleTouchscreen },
              {"micmute", Properties.Strings.MuteMic},
              {"ghelper", Properties.Strings.OpenGHelper},
              {"overlay", Properties.Strings.Overlay},
              {"custom", Properties.Strings.Custom}
            };

            if (AppConfig.IsDUO())
            {
                customActions.Add("screenpad_down", Properties.Strings.ScreenPadDown);
                customActions.Add("screenpad_up", Properties.Strings.ScreenPadUp);
            }

            if (AppConfig.IsAlly())
            {
                customActions.Add("controller", "Controller Mode");
            }

            switch (name)
            {
                case "m1":
                    customActions[""] = Properties.Strings.VolumeDown;
                    customActions.Remove("volume_down");
                    customActions.Remove("volume_up");
                    break;
                case "m2":
                    customActions[""] = Properties.Strings.VolumeUp;
                    customActions.Remove("volume_up");
                    customActions.Remove("volume_down");
                    break;
                case "m3":
                    customActions[""] = Properties.Strings.MuteMic;
                    customActions.Remove("micmute");
                    break;
                case "m4":
                    customActions[""] = Properties.Strings.OpenGHelper;
                    customActions.Remove("ghelper");
                    break;
                case "m5":
                    customActions[""] = Properties.Strings.PerformanceMode;
                    customActions.Remove("performance");
                    break;
                case "fnf4":
                    customActions[""] = Properties.Strings.ToggleAura;
                    customActions.Remove("aura");
                    break;
                case "fnc":
                    customActions[""] = Properties.Strings.ToggleFnLock;
                    customActions.Remove("fnlock");
                    break;
                case "fnv":
                    customActions[""] = Properties.Strings.VisualMode;
                    customActions.Remove("visual");
                    break;
                case "fne":
                    customActions[""] = "Calculator";
                    break;
                case "paddle":
                    customActions[""] = EMPTY;
                    break;
                case "cc":
                    customActions[""] = EMPTY;
                    break;
            }

            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.DataSource = new BindingSource(customActions, null);
            combo.DisplayMember = "Value";
            combo.ValueMember = "Key";

            string action = AppConfig.GetString(name);

            combo.SelectedValue = (action is not null) ? action : "";
            if (combo.SelectedValue is null) combo.SelectedValue = "";

            combo.SelectedValueChanged += delegate
            {
                if (combo.SelectedValue is not null)
                    AppConfig.Set(name, combo.SelectedValue.ToString());

                if (name == "m1" || name == "m2" || name == "m3" || name == "m4" || name == "m5")
                {
                    MKeyControl.ApplyAll();
                    Program.inputDispatcher.RegisterKeys();
                }

            };

            txbox.Text = AppConfig.GetString(name + "_custom");
            txbox.TextChanged += delegate
            {
                AppConfig.Set(name + "_custom", txbox.Text);
            };
        }

        public Extra()
        {
            InitializeComponent();

            labelBindings.Text = Properties.Strings.KeyBindings;
            buttonResetBindings.Text = Properties.Strings.Reset;
            labelBacklightTitle.Text = Properties.Strings.LaptopBacklight;
            labelSettings.Text = Properties.Strings.Other;

            checkAwake.Text = Properties.Strings.Awake;
            checkSleep.Text = Properties.Strings.Sleep;
            checkBoot.Text = checkBootLogo.Text = checkBootBar.Text = checkBootLid.Text = Properties.Strings.Boot + "/" + Properties.Strings.Shutdown;
            checkBattery.Text = checkBatteryLogo.Text = checkBatteryBar.Text = checkBatteryLid.Text = Properties.Strings.Battery;
            checkBootSound.Text = Properties.Strings.BootSound;
            checkKeystoneSound.Text = Properties.Strings.KeystoneSound;
            checkStatusLed.Text = Properties.Strings.LEDStatusIndicators;

            labelSpeed.Text = Properties.Strings.AnimationSpeed;
            //labelBrightness.Text = Properties.Strings.Brightness;

            labelBacklightTimeout.Text = Properties.Strings.BacklightTimeout;
            //labelBacklightTimeoutPlugged.Text = Properties.Strings.BacklightTimeoutPlugged;
            checkAmbient.Text = Properties.Strings.AmbientBacklight;

            checkNoOverdrive.Text = Properties.Strings.DisableOverdrive;
            checkELMB.Text = Properties.Strings.ExtremeLowMotionBlur;
            checkTopmost.Text = Properties.Strings.WindowTop;
            checkUSBC.Text = Properties.Strings.OptimizedUSBC;
            checkAutoToggleClamshellMode.Text = Properties.Strings.ToggleClamshellMode;

            labelBacklightKeyboard.Text = Properties.Strings.Keyboard;
            labelBacklightBar.Text = Properties.Strings.Lightbar;
            labelBacklightLid.Text = Properties.Strings.Lid;
            labelBacklightLogo.Text = Properties.Strings.Logo;

            checkGpuApps.Text = Properties.Strings.KillGpuApps;
            checkAspm.Text = Properties.Strings.DisablePCIeASPM;
            checkStandbyNetworking.Text = Properties.Strings.DisableStandbyNetworking;
            checkNVPlatform.Text = Properties.Strings.StopStartNVServices;
            labelHibernateAfter.Text = Properties.Strings.HibernateAfter;
            numericHibernateAfter.OffText = Properties.Strings.Off;
            numericBacklightTime.OffText = Properties.Strings.Off;
            numericBacklightPluggedTime.OffText = Properties.Strings.Off;

            labelAPUMem.Text = Properties.Strings.APUMemory;
            labelCores.Text = Properties.Strings.CPUCoresConfiguration;

            labelOptimalBrightness.Text = Properties.Strings.OptimalDisplayBrightness;
            comboOptimalBrightness.Items[0] = Properties.Strings.Off;
            comboOptimalBrightness.Items[1] = Properties.Strings.OnAlways;
            comboOptimalBrightness.Items[2] = Properties.Strings.OnBattery;

            Text = Properties.Strings.ExtraSettings;

            // Accessible Labels

            panelServices.AccessibleName = Properties.Strings.AsusServicesRunning;
            panelBindings.AccessibleName = Properties.Strings.KeyBindings;
            tableBindings.AccessibleName = Properties.Strings.KeyBindings;

            comboM1.AccessibleName = "M1 Action";
            comboM2.AccessibleName = "M2 Action";
            comboM3.AccessibleName = "M3 Action";
            comboM4.AccessibleName = "M4 Action";
            comboM5.AccessibleName = "M5 Action";

            labelM5.Visible = comboM5.Visible = textM5.Visible = false;
            comboFNF4.AccessibleName = "Fn+F4 Action";
            comboFNC.AccessibleName = "Fn+C Action";
            comboFNV.AccessibleName = "Fn+V Action";
            comboFNE.AccessibleName = "Fn+Numpad Action";

            numericBacklightPluggedTime.AccessibleName = Properties.Strings.BacklightTimeoutPlugged;
            numericBacklightTime.AccessibleName = Properties.Strings.BacklightTimeoutBattery;

            comboKeyboardSpeed.AccessibleName = Properties.Strings.LaptopBacklight + " " + Properties.Strings.AnimationSpeed;
            comboAPU.AccessibleName = Properties.Strings.LaptopBacklight + " " + Properties.Strings.AnimationSpeed;

            checkBoot.AccessibleName = Properties.Strings.Boot + "/" + Properties.Strings.Shutdown + " " + Properties.Strings.LaptopBacklight;
            checkAwake.AccessibleName = Properties.Strings.Awake + " " + Properties.Strings.LaptopBacklight;
            checkSleep.AccessibleName = Properties.Strings.Sleep + " " + Properties.Strings.LaptopBacklight;

            panelSettings.AccessibleName = Properties.Strings.ExtraSettings;
            numericHibernateAfter.AccessibleName = Properties.Strings.HibernateAfter;

            if (AppConfig.IsARCNM())
            {
                labelM3.Text = "FN+F6";
                labelM1.Visible = comboM1.Visible = textM1.Visible = false;
                labelM2.Visible = comboM2.Visible = textM2.Visible = false;
                labelM4.Visible = comboM4.Visible = textM4.Visible = false;
                labelFNF4.Visible = comboFNF4.Visible = textFNF4.Visible = false;
            }

            if (AppConfig.NoMKeys())
            {
                labelM1.Text = "FN+F2";
                labelM2.Text = "FN+F3";
                labelM3.Text = "FN+F4";
                labelM4.Visible = comboM4.Visible = textM4.Visible = AppConfig.IsM4Button();
                labelFNF4.Visible = comboFNF4.Visible = textFNF4.Visible = false;
            }

            if (AppConfig.IsVivoZenPro())
            {
                labelM1.Visible = comboM1.Visible = textM1.Visible = false;
                labelM2.Visible = comboM2.Visible = textM2.Visible = false;
                labelM3.Visible = comboM3.Visible = textM3.Visible = false;
                labelFNF4.Visible = comboFNF4.Visible = textFNF4.Visible = false;
                labelM4.Text = "FN+F12";
            }

            if (AppConfig.IsProArt())
            {
                labelFNC.Visible = comboFNC.Visible = textFNC.Visible = false;
                labelFNV.Text = "FN+C";
            }

            if (AppConfig.MediaKeys())
            {
                labelFNF4.Visible = comboFNF4.Visible = textFNF4.Visible = false;
            }

            if (!AppConfig.IsFNNumpad())
            {
                labelFNE.Visible = comboFNE.Visible = textFNE.Visible = false;
            }

            if (AppConfig.IsNoFNV())
            {
                labelFNV.Visible = comboFNV.Visible = textFNV.Visible = false;
            }

            if (!Program.acpi.IsSupported(AsusACPI.GPUEco))
            {
                checkGpuApps.Visible = false;
                checkUSBC.Visible = false;
            }

            checkNoOverdrive.Visible = Program.acpi.IsOverdriveSupported();

            // Change text and hide irrelevant options on the ROG Ally,
            // which is a bit of a special case piece of hardware.
            if (AppConfig.IsAlly())
            {
                labelM1.Visible = comboM1.Visible = textM1.Visible = false;
                labelM2.Visible = comboM2.Visible = textM2.Visible = false;

                // Re-label M3 and M4 and FNF4 to match the front labels.
                labelM3.Text = "Cmd Center";
                labelM4.Text = "ROG";
                labelFNF4.Text = "Back Paddles";

                // Hide all of the FN options, as the Ally has no special keyboard FN key.
                labelFNC.Visible = false;
                comboFNC.Visible = false;
                textFNC.Visible = false;

                labelFNV.Visible = false;
                comboFNV.Visible = false;
                textFNV.Visible = false;

                SetKeyCombo(comboM3, textM3, "cc");
                SetKeyCombo(comboM4, textM4, "m4");
                SetKeyCombo(comboFNF4, textFNF4, "paddle");

                checkGpuApps.Visible = false;
                checkUSBC.Visible = false;
                checkAutoToggleClamshellMode.Visible = false;
            }
            else
            {
                SetKeyCombo(comboM1, textM1, "m1");
                SetKeyCombo(comboM2, textM2, "m2");

                SetKeyCombo(comboM3, textM3, "m3");
                SetKeyCombo(comboM4, textM4, "m4");
                SetKeyCombo(comboFNF4, textFNF4, "fnf4");

                SetKeyCombo(comboFNC, textFNC, "fnc");
                SetKeyCombo(comboFNV, textFNV, "fnv");
                SetKeyCombo(comboFNE, textFNE, "fne");
            }

            if (AppConfig.IsStrix())
            {
                labelM4.Text = "M5/ROG";
                labelM5.Visible = comboM5.Visible = textM5.Visible = true;
                SetKeyCombo(comboM5, textM5, "m5");
            }


            InitTheme();
            Shown += Keyboard_Shown;

            comboKeyboardSpeed.DropDownStyle = ComboBoxStyle.DropDownList;
            comboKeyboardSpeed.DataSource = new BindingSource(Aura.GetSpeeds(), null);
            comboKeyboardSpeed.DisplayMember = "Value";
            comboKeyboardSpeed.ValueMember = "Key";
            comboKeyboardSpeed.SelectedValue = Aura.Speed;
            comboKeyboardSpeed.SelectedValueChanged += ComboKeyboardSpeed_SelectedValueChanged;

            // Keyboard
            checkAwake.Checked = AppConfig.IsNotFalse("keyboard_awake");
            checkBattery.Checked = AppConfig.IsOnBattery("keyboard_awake");
            checkBoot.Checked = AppConfig.IsNotFalse("keyboard_boot");
            checkSleep.Checked = AppConfig.IsNotFalse("keyboard_sleep");

            // Lightbar
            checkAwakeBar.Checked = AppConfig.IsNotFalse("keyboard_awake_bar");
            checkBatteryBar.Checked = AppConfig.IsOnBattery("keyboard_awake_bar");
            checkBootBar.Checked = AppConfig.IsNotFalse("keyboard_boot_bar");
            checkSleepBar.Checked = AppConfig.IsNotFalse("keyboard_sleep_bar");

            // Lid
            checkAwakeLid.Checked = AppConfig.IsNotFalse("keyboard_awake_lid");
            checkBatteryLid.Checked = AppConfig.IsOnBattery("keyboard_awake_lid");
            checkBootLid.Checked = AppConfig.IsNotFalse("keyboard_boot_lid");
            checkSleepLid.Checked = AppConfig.IsNotFalse("keyboard_sleep_lid");

            // Logo
            checkAwakeLogo.Checked = AppConfig.IsNotFalse("keyboard_awake_logo");
            checkBatteryLogo.Checked = AppConfig.IsOnBattery("keyboard_awake_logo");
            checkBootLogo.Checked = AppConfig.IsNotFalse("keyboard_boot_logo");
            checkSleepLogo.Checked = AppConfig.IsNotFalse("keyboard_sleep_logo");

            checkAwake.CheckedChanged += CheckPower_CheckedChanged;
            checkBattery.CheckedChanged += CheckPower_CheckedChanged;
            checkBoot.CheckedChanged += CheckPower_CheckedChanged;
            checkSleep.CheckedChanged += CheckPower_CheckedChanged;

            checkAwakeBar.CheckedChanged += CheckPower_CheckedChanged;
            checkBatteryBar.CheckedChanged += CheckPower_CheckedChanged;
            checkBootBar.CheckedChanged += CheckPower_CheckedChanged;
            checkSleepBar.CheckedChanged += CheckPower_CheckedChanged;

            checkAwakeLid.CheckedChanged += CheckPower_CheckedChanged;
            checkBatteryLid.CheckedChanged += CheckPower_CheckedChanged;
            checkBootLid.CheckedChanged += CheckPower_CheckedChanged;
            checkSleepLid.CheckedChanged += CheckPower_CheckedChanged;

            checkAwakeLogo.CheckedChanged += CheckPower_CheckedChanged;
            checkBatteryLogo.CheckedChanged += CheckPower_CheckedChanged;
            checkBootLogo.CheckedChanged += CheckPower_CheckedChanged;
            checkSleepLogo.CheckedChanged += CheckPower_CheckedChanged;

            if (!AppConfig.IsBacklightZones() || AppConfig.IsARCNM())
            {
                labelBacklightKeyboard.Visible = false;
                checkBattery.Visible = false;
            }

            if (!Aura.HasLightbar)
            {
                labelBacklightBar.Visible = false;
                checkAwakeBar.Visible = false;
                checkBatteryBar.Visible = false;
                checkBootBar.Visible = false;
                checkSleepBar.Visible = false;
            }

            if (!Aura.HasLogo)
            {
                labelBacklightLogo.Visible = false;
                checkAwakeLogo.Visible = false;
                checkBatteryLogo.Visible = false;
                checkBootLogo.Visible = false;
                checkSleepLogo.Visible = false;
            }

            if (!Aura.HasRearglow)
            {
                labelBacklightLid.Visible = false;
                checkAwakeLid.Visible = false;
                checkBatteryLid.Visible = false;
                checkBootLid.Visible = false;
                checkSleepLid.Visible = false;
            }

            //checkAutoToggleClamshellMode.Visible = clamshellControl.IsExternalDisplayConnected();
            checkAutoToggleClamshellMode.Checked = AppConfig.Is("toggle_clamshell_mode");
            checkAutoToggleClamshellMode.CheckedChanged += checkAutoToggleClamshellMode_CheckedChanged;

            checkTopmost.Checked = AppConfig.Is("topmost");
            checkTopmost.CheckedChanged += CheckTopmost_CheckedChanged; ;

            checkNoOverdrive.Checked = AppConfig.IsNoOverdrive();
            checkNoOverdrive.CheckedChanged += CheckNoOverdrive_CheckedChanged;

            int elmb = ScreenELMB.Get();
            checkELMB.Visible = elmb >= 0;
            checkELMB.Checked = elmb == 1;
            checkELMB.CheckedChanged += CheckELMB_CheckedChanged;

            checkUSBC.Checked = AppConfig.Is("optimized_usbc");
            checkUSBC.CheckedChanged += CheckUSBC_CheckedChanged;

            sliderBrightness.Value = InputDispatcher.GetBacklight();
            sliderBrightness.AccessibleName = Properties.Strings.LaptopBacklight + ": " + sliderBrightness.Value;
            sliderBrightness.ValueChanged += SliderBrightness_ValueChanged;

            panelXGM.Visible = XGM.IsConnected();
            checkXGM.Checked = !(AppConfig.Get("xmg_light") == 0);
            checkXGM.CheckedChanged += CheckXGM_CheckedChanged;

            numericBacklightTime.Value = AppConfig.Get("keyboard_timeout", 60);
            numericBacklightPluggedTime.Value = AppConfig.Get("keyboard_ac_timeout", 0);

            numericBacklightTime.ValueChanged += NumericBacklightTime_ValueChanged;
            numericBacklightPluggedTime.ValueChanged += NumericBacklightTime_ValueChanged;

            checkAmbient.Visible = AmbientLight.IsSupported();
            checkAmbient.Checked = AppConfig.Is("backlight_ambient");
            checkAmbient.CheckedChanged += CheckAmbient_CheckedChanged;

            checkGpuApps.Checked = AppConfig.Is("kill_gpu_apps");
            checkGpuApps.CheckedChanged += CheckGpuApps_CheckedChanged;

            int bootSound = Program.acpi.DeviceGet(AsusACPI.BootSound);
            checkBootSound.Visible = bootSound >= 0;
            if (bootSound < 0 || bootSound > UInt16.MaxValue) bootSound = AppConfig.Get("boot_sound", 0);

            checkBootSound.Checked = (bootSound == 1);
            checkBootSound.CheckedChanged += CheckBootSound_CheckedChanged;

            var statusLed = Program.acpi.DeviceGet(AsusACPI.StatusLed);
            checkStatusLed.Visible = statusLed >= 0;
            checkStatusLed.Checked = (statusLed > 0);
            checkStatusLed.CheckedChanged += CheckLEDStatus_CheckedChanged;

            int numberPad = AppConfig.IsNumberPad() ? NumberPad.Get() : -1;
            checkNumberPad.Visible = numberPad >= 0;
            checkNumberPad.Checked = numberPad == 1;
            checkNumberPad.CheckedChanged += CheckNumberPad_CheckedChanged;

            var optimalBrightness = ScreenControl.GetOptimalBrightness();
            if (optimalBrightness >= 0)
            {
                panelOptimalBrightness.Visible = true;
                comboOptimalBrightness.DropDownStyle = ComboBoxStyle.DropDownList;
                comboOptimalBrightness.SelectedIndex = AppConfig.Get("optimal_brightness", optimalBrightness);
                comboOptimalBrightness.SelectedIndexChanged += OptimalBrightness_Changed;
            }

            pictureHelp.Click += PictureHelp_Click;
            buttonResetBindings.Click += ButtonResetBindings_Click;
            buttonServices.Click += ButtonServices_Click;

            pictureLog.Click += PictureLog_Click;

            checkNVPlatform.Visible = Program.acpi.IsNVidiaGPU();
            checkNVPlatform.Checked = AppConfig.IsNVPlatform();
            checkNVPlatform.CheckedChanged += CheckNVPlatform_CheckedChanged;

            checkAspm.Checked = AppConfig.IsAutoASPM();
            checkAspm.CheckedChanged += CheckAspm_CheckedChanged;

            checkStandbyNetworking.Checked = AppConfig.IsAutoStandbyNetworking();
            checkStandbyNetworking.CheckedChanged += CheckStandbyNetworking_CheckedChanged;

            checkKeystoneSound.Visible = AppConfig.IsKeystone();
            checkKeystoneSound.Checked = Keystone.IsEnabled();
            checkKeystoneSound.CheckedChanged += CheckKeystoneSoundCheckedChanged;

            toolTip.SetToolTip(checkAutoToggleClamshellMode, Properties.Strings.ClamshellModeTooltip);
            toolTip.SetToolTip(checkNVPlatform, Properties.Strings.NVPlatformTooltip);
            toolTip.SetToolTip(checkAspm, Properties.Strings.DisablePCIeASPMTooltip);
            toolTip.SetToolTip(checkStandbyNetworking, Properties.Strings.DisableStandbyNetworkingTooltip);

            InitCores();
            InitHibernate();
            InitVramMem();

            InitACPITesting();

            InitRc73xaTuningUi();
            InitTheme();
            foreach (var lbl in _tuningSectionLabels)
                lbl.ForeColor = colorStandard;
            if (_lblTuningStatus is not null)
                _lblTuningStatus.ForeColor = colorGray;
        }

        private void CheckKeystoneSoundCheckedChanged(object? sender, EventArgs e)
        {
            Keystone.SetEnabled(checkKeystoneSound.Checked);
        }

        private void CheckAspm_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("aspm", (checkAspm.Checked ? 1 : 0));
            PowerNative.SetBalancedASPM(checkAspm.Checked ? 0 : 2);
        }

        private void CheckStandbyNetworking_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("standby_networking", (checkStandbyNetworking.Checked ? 1 : 0));
            if (checkStandbyNetworking.Checked) PowerNative.SetConnectivityInStandby(0, 0);
            else PowerNative.SetConnectivityInStandby(1, 2);
        }

        private void CheckNVPlatform_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("nv_platform", (checkNVPlatform.Checked ? 1 : 0));
        }

        private void OptimalBrightness_Changed(object? sender, EventArgs e)
        {
            ScreenControl.SetOptimalBrightness(comboOptimalBrightness.SelectedIndex);
        }

        private void CheckLEDStatus_CheckedChanged(object? sender, EventArgs e)
        {
            InputDispatcher.SetStatusLED(checkStatusLed.Checked);
        }

        private void CheckNumberPad_CheckedChanged(object? sender, EventArgs e)
        {
            NumberPad.Set(checkNumberPad.Checked);
        }

        private void InitACPITesting()
        {
            pictureScan.Visible = true;
            pictureScan.Click += PictureScan_Click;

            if (!AppConfig.Is("debug")) return;

            panelACPI.Visible = true;
            textACPICommand.Text = "110034";
            textACPIParam.Text = "0x0303";
            buttonACPISend.Click += ButtonACPISend_Click;
        }

        private void ButtonACPISend_Click(object? sender, EventArgs e)
        {
            try
            {
                int deviceID = Convert.ToInt32(textACPICommand.Text, 16);
                int status = Convert.ToInt32(textACPIParam.Text, textACPIParam.Text.Contains("x") ? 16 : 10);
                int result = Program.acpi.DeviceSet((uint)deviceID, status, "TestACPI " + deviceID.ToString("X8") + " " + status.ToString("X4"));
                labelACPITitle.Text = "ACPI DEVS Test : " + result.ToString();
            }
            catch (Exception ex)
            {
                Logger.WriteLine(ex.Message);
            }
        }

        private void InitCores()
        {
            (int eCores, int pCores) = Program.acpi.GetCores();
            (int eCoresMax, int pCoresMax) = Program.acpi.GetCores(AsusACPI.CORES_MAX);

            if (eCores < 0 || pCores < 0 || eCoresMax < 0 || pCoresMax < 0)
            {
                panelCores.Visible = false;
                return;
            }

            if (eCoresMax == 0) eCoresMax = 8;
            if (pCoresMax == 0) pCoresMax = 6;

            if (AppConfig.Is8Ecores()) eCoresMax = Math.Max(8, eCoresMax);

            eCoresMax = Math.Max(4, eCoresMax);

            (int eMin, int pMin) = Program.acpi.GetCores(AsusACPI.CORES_MIN);
            if (pMin >= 1)
            {
                coresMinP = Math.Min(pMin, pCoresMax);
                coresMinE = Math.Min(eMin, eCoresMax);
            }

            panelCores.Visible = true;

            comboCoresE.DropDownStyle = ComboBoxStyle.DropDownList;
            comboCoresP.DropDownStyle = ComboBoxStyle.DropDownList;

            for (int i = coresMinP; i <= pCoresMax; i++) comboCoresP.Items.Add(i.ToString() + " Pcores");
            for (int i = coresMinE; i <= eCoresMax; i++) comboCoresE.Items.Add(i.ToString() + " Ecores");

            comboCoresP.SelectedIndex = Math.Max(Math.Min(pCores - coresMinP, comboCoresP.Items.Count - 1), 0);
            comboCoresE.SelectedIndex = Math.Max(Math.Min(eCores - coresMinE, comboCoresE.Items.Count - 1), 0);

            buttonCores.Click += ButtonCores_Click;

        }

        private void ButtonCores_Click(object? sender, EventArgs e)
        {
            Program.acpi.SetCores(coresMinE + comboCoresE.SelectedIndex, coresMinP + comboCoresP.SelectedIndex);
            PromptRestart("La configuración de núcleos de CPU requiere reiniciar el equipo para aplicarse.");
        }


        private void PictureScan_Click(object? sender, EventArgs e)
        {
            string logFile = Program.acpi.ScanRange();
            new Process
            {
                StartInfo = new ProcessStartInfo(logFile)
                {
                    UseShellExecute = true
                }
            }.Start();
        }

        private void InitVramMem()
        {
            int unitMb = 0;
            if (PawnIO.CpuInfo.IsAMD) vramOptions = Program.acpi.GetVramOptions(out unitMb);

            if (vramOptions.Length > 0)
            {
                comboAPU.Items.Clear();
                foreach (int option in vramOptions)
                    comboAPU.Items.Add(option == 0 ? Properties.Strings.AutoMode : ((double)option * unitMb / 1024).ToString("0.#") + "G");

                int current = Program.acpi.GetVramMem();
                if (current == 0) current = AppConfig.Get("vram_mem", 0);

                comboAPU.SelectedIndex = Math.Max(0, Array.IndexOf(vramOptions, current));
            }
            else if (IntelVram.Init())
            {
                comboAPU.Items.Clear();
                comboAPU.Items.Add(Properties.Strings.AutoMode);
                foreach (int size in IntelVram.Sizes) comboAPU.Items.Add(size + "G");

                comboAPU.SelectedIndex = IntelVram.Index;
            }
            else
            {
                if (!AppConfig.IsAlly()) return;

                int apuMem = Program.acpi.GetAPUMem();
                if (apuMem < 0) return;

                comboAPU.SelectedIndex = apuMem;
            }

            panelAPU.Visible = true;
            comboAPU.DropDownStyle = ComboBoxStyle.DropDownList;
            comboAPU.SelectedIndexChanged += ComboAPU_SelectedIndexChanged;
        }

        private void ComboAPU_SelectedIndexChanged(object? sender, EventArgs e)
        {
            int mem = comboAPU.SelectedIndex;

            if (IntelVram.Supported && !ProcessHelper.IsUserAdministrator())
            {
                ProcessHelper.RunAsAdmin();
                return;
            }

            if (IntelVram.Supported) IntelVram.SetIndex(mem);
            else if (vramOptions.Length == 0) Program.acpi.SetAPUMem(mem);
            else
            {
                Program.acpi.SetVramMem(vramOptions[mem]);
                AppConfig.Set("vram_mem", vramOptions[mem]);
            }

            PromptRestart("El cambio de memoria asignada a la GPU (VRAM) requiere reiniciar el equipo para aplicarse.");

        }

        private void CheckBootSound_CheckedChanged(object? sender, EventArgs e)
        {
            int bootSound = checkBootSound.Checked ? 1 : 0;
            Program.acpi.DeviceSet(AsusACPI.BootSound, bootSound, "BootSound");
            AppConfig.Set("boot_sound", bootSound);
        }

        private void InitHibernate()
        {
            try
            {
                int hibernate = PowerNative.GetHibernateAfter();
                if (hibernate < 0 || hibernate > numericHibernateAfter.Maximum) hibernate = 0;
                numericHibernateAfter.Value = hibernate;
                numericHibernateAfter.ValueChanged += NumericHibernateAfter_ValueChanged;

            }
            catch (Exception ex)
            {
                panelPower.Visible = false;
                Logger.WriteLine(ex.ToString());
            }

        }

        private void NumericHibernateAfter_ValueChanged(object? sender, EventArgs e)
        {
            PowerNative.SetHibernateAfter((int)numericHibernateAfter.Value);
        }

        private void PictureLog_Click(object? sender, EventArgs e)
        {
            new Process
            {
                StartInfo = new ProcessStartInfo(Logger.logFile)
                {
                    UseShellExecute = true
                }
            }.Start();
        }

        private void SliderBrightness_ValueChanged(object? sender, EventArgs e)
        {
            bool onBattery = SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Online;

            if (onBattery)
                AppConfig.Set("keyboard_brightness_ac", sliderBrightness.Value);
            else
                AppConfig.Set("keyboard_brightness", sliderBrightness.Value);

            Aura.ApplyBrightness(sliderBrightness.Value, "Slider");
            sliderBrightness.AccessibleName = Properties.Strings.LaptopBacklight + ": " + sliderBrightness.Value;
        }

        public void VisualiseBacklight(int backlight)
        {
            if (InvokeRequired) { Invoke(() => VisualiseBacklight(backlight)); return; }
            sliderBrightness.ValueChanged -= SliderBrightness_ValueChanged;
            sliderBrightness.Value = backlight;
            sliderBrightness.AccessibleName = Properties.Strings.LaptopBacklight + ": " + sliderBrightness.Value;
            sliderBrightness.ValueChanged += SliderBrightness_ValueChanged;
        }

        private void InitServices()
        {
            buttonServices.Enabled = false;
            Task.Run(() =>
            {
                int servicesCount = AsusService.GetRunningCount();
                if (!IsDisposed) Invoke(() => VisualiseServices(servicesCount));
            });
        }

        private void VisualiseServices(int servicesCount)
        {
            if (servicesCount > 0)
            {
                buttonServices.Text = Properties.Strings.Stop;
                labelServices.ForeColor = colorTurbo;
            }
            else
            {
                buttonServices.Text = Properties.Strings.Start;
                labelServices.ForeColor = colorStandard;
            }

            labelServices.Text = Properties.Strings.AsusServicesRunning + ":  " + servicesCount;
            buttonServices.Enabled = true;

        }

        public void ServiesToggle()
        {
            buttonServices.Enabled = false;

            if (AsusService.GetRunningCount() > 0)
            {
                labelServices.Text = Properties.Strings.StoppingServices + " ...";
                Task.Run(() =>
                {
                    AsusService.StopAsusServices();
                    Program.inputDispatcher.Init();
                    BeginInvoke(delegate
                    {
                        InitServices();
                    });
                });
            }
            else
            {
                labelServices.Text = Properties.Strings.StartingServices + " ...";
                Task.Run(() =>
                {
                    AsusService.StartAsusServices();
                    BeginInvoke(delegate
                    {
                        InitServices();
                    });
                });
            }
        }

        private void ButtonServices_Click(object? sender, EventArgs e)
        {
            if (ProcessHelper.IsUserAdministrator())
                ServiesToggle();
            else
                ProcessHelper.RunAsAdmin("services");
        }

        private void CheckGpuApps_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("kill_gpu_apps", (checkGpuApps.Checked ? 1 : 0));
        }

        private void NumericBacklightTime_ValueChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("keyboard_timeout", (int)numericBacklightTime.Value);
            AppConfig.Set("keyboard_ac_timeout", (int)numericBacklightPluggedTime.Value);
            Program.inputDispatcher.InitBacklightTimer();
        }

        private void CheckAmbient_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("backlight_ambient", checkAmbient.Checked ? 1 : 0);
            AmbientLight.Init();
            if (!checkAmbient.Checked) InputDispatcher.SetBacklightAuto();
        }

        private void CheckXGM_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("xmg_light", (checkXGM.Checked ? 1 : 0));
            XGM.Light(checkXGM.Checked);
        }

        private void CheckELMB_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("elmb", checkELMB.Checked ? 1 : 0);
            ScreenELMB.Set(checkELMB.Checked ? 1 : 0);
        }

        private void CheckUSBC_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("optimized_usbc", (checkUSBC.Checked ? 1 : 0));
        }

        private void PictureHelp_Click(object? sender, EventArgs e)
        {
            Process.Start(new ProcessStartInfo("https://github.com/seerge/g-helper/wiki/Power-user-settings#custom-hotkey-actions") { UseShellExecute = true });
        }

        private void ButtonResetBindings_Click(object? sender, EventArgs e)
        {
            comboM1.SelectedValue = "";
            comboM2.SelectedValue = "";
            comboM3.SelectedValue = "";
            comboM4.SelectedValue = "";
            comboM5.SelectedValue = "";

            textM1.Text = textM2.Text = textM3.Text = textM4.Text = textM5.Text = "";

            MKeyControl.Reset();
            Program.inputDispatcher.RegisterKeys();
        }

        private void CheckNoOverdrive_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("no_overdrive", (checkNoOverdrive.Checked ? 1 : 0));
            ScreenControl.AutoScreen(true);
        }


        private void CheckTopmost_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("topmost", (checkTopmost.Checked ? 1 : 0));
            Program.settingsForm.TopMost = checkTopmost.Checked;
        }

        private void CheckPower_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("keyboard_awake", (checkAwake.Checked ? 1 : 0));
            AppConfig.Set("keyboard_boot", (checkBoot.Checked ? 1 : 0));
            AppConfig.Set("keyboard_sleep", (checkSleep.Checked ? 1 : 0));
            AppConfig.Set("keyboard_shutdown", (checkBoot.Checked ? 1 : 0));

            AppConfig.Set("keyboard_awake_bar", (checkAwakeBar.Checked ? 1 : 0));
            AppConfig.Set("keyboard_boot_bar", (checkBootBar.Checked ? 1 : 0));
            AppConfig.Set("keyboard_sleep_bar", (checkSleepBar.Checked ? 1 : 0));
            AppConfig.Set("keyboard_shutdown_bar", (checkBootBar.Checked ? 1 : 0));

            AppConfig.Set("keyboard_awake_lid", (checkAwakeLid.Checked ? 1 : 0));
            AppConfig.Set("keyboard_boot_lid", (checkBootLid.Checked ? 1 : 0));
            AppConfig.Set("keyboard_sleep_lid", (checkSleepLid.Checked ? 1 : 0));
            AppConfig.Set("keyboard_shutdown_lid", (checkBootLid.Checked ? 1 : 0));

            AppConfig.Set("keyboard_awake_logo", (checkAwakeLogo.Checked ? 1 : 0));
            AppConfig.Set("keyboard_boot_logo", (checkBootLogo.Checked ? 1 : 0));
            AppConfig.Set("keyboard_sleep_logo", (checkSleepLogo.Checked ? 1 : 0));
            AppConfig.Set("keyboard_shutdown_logo", (checkBootLogo.Checked ? 1 : 0));

            if (AppConfig.IsBacklightZones())
            {
                AppConfig.Set("keyboard_awake_bat", (checkBattery.Checked ? 1 : 0));
                AppConfig.Set("keyboard_awake_bar_bat", (checkBatteryBar.Checked ? 1 : 0));
                AppConfig.Set("keyboard_awake_lid_bat", (checkBatteryLid.Checked ? 1 : 0));
                AppConfig.Set("keyboard_awake_logo_bat", (checkBatteryLogo.Checked ? 1 : 0));
            }

            Aura.ApplyPower();
            if (Aura.IsOldStrix) Aura.ApplyAura();

        }

        private void ComboKeyboardSpeed_SelectedValueChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("aura_speed", (int)comboKeyboardSpeed.SelectedValue);
            Aura.ApplyAura();
        }


        private void Keyboard_Shown(object? sender, EventArgs e)
        {
            if (Height > Program.settingsForm.Height)
            {
                var top = Program.settingsForm.Top + Program.settingsForm.Height - Height;

                if (top < 0)
                {
                    MaximumSize = new Size(Width, Program.settingsForm.Height);
                    Top = Program.settingsForm.Top;
                }
                else
                {
                    Top = top;
                }

            }
            else
            {
                Top = Program.settingsForm.Top;
            }

            var area = Screen.FromControl(Program.settingsForm).WorkingArea;
            Left = Math.Max(area.Left + 4, Program.settingsForm.Left - Width - 5);
            InitServices();
        }


        private void checkAutoToggleClamshellMode_CheckedChanged(object? sender, EventArgs e)
        {
            AppConfig.Set("toggle_clamshell_mode", checkAutoToggleClamshellMode.Checked ? 1 : 0);

            if (checkAutoToggleClamshellMode.Checked)
            {
                clamshellControl.ToggleLidAction();
            }
            else
            {
                ClamshellModeControl.DisableClamshellMode();
            }

        }

        private void panelAPU_Paint(object sender, PaintEventArgs e)
        {

        }

        private void InitRc73xaTuningUi()
        {
            float scale = DeviceDpi / 96f;

            _panelGeneralTab = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top
            };

            var existing = Controls.Cast<Control>().ToList();
            Controls.Clear();
            foreach (var c in existing)
                _panelGeneralTab.Controls.Add(c);

            var panelTabs = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = (int)(36 * scale),
                ColumnCount = 3,
                Margin = new Padding(0, 0, 0, (int)(8 * scale)),
                Padding = new Padding(0, 0, 0, (int)(6 * scale))
            };
            panelTabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            panelTabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
            panelTabs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));

            _btnTabGeneral = new RButton
            {
                Text = "General",
                Secondary = true,
                BorderRadius = 4,
                BorderColor = colorStandard,
                Activated = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, (int)(3 * scale), 0)
            };
            _btnTabTuning = new RButton
            {
                Text = "Ajustes RC73XA",
                Secondary = true,
                BorderRadius = 4,
                BorderColor = colorStandard,
                Activated = false,
                Dock = DockStyle.Fill,
                Margin = new Padding((int)(3 * scale), 0, (int)(3 * scale), 0)
            };
            _btnTabVram = new RButton
            {
                Text = "VRAM",
                Secondary = true,
                BorderRadius = 4,
                BorderColor = colorStandard,
                Activated = false,
                Dock = DockStyle.Fill,
                Margin = new Padding((int)(3 * scale), 0, 0, 0)
            };
            _btnTabGeneral.Click += (_, _) => ShowTab(0);
            _btnTabTuning.Click += (_, _) => ShowTab(1);
            _btnTabVram.Click += (_, _) => ShowTab(2);

            panelTabs.Controls.Add(_btnTabGeneral, 0, 0);
            panelTabs.Controls.Add(_btnTabTuning, 1, 0);
            panelTabs.Controls.Add(_btnTabVram, 2, 0);

            _panelTuningTab = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Visible = false,
                Padding = new Padding((int)(10 * scale), (int)(4 * scale), (int)(10 * scale), (int)(6 * scale))
            };

            var root = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Dock = DockStyle.Top
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            // 1. Optimizador
            root.Controls.Add(MakeTuningSection("Optimizador"));
            _chkOvershoot = MakeTuningCheck("Control anti-exceso TDP (EC/SMU)");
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
            _chkAutoLearning = MakeTuningCheck("AutoTDP con aprendizaje");
            _btnClearLearning = new RButton
            {
                Text = "Limpiar",
                Secondary = true,
                BorderRadius = 4,
                Dock = DockStyle.Fill,
                Margin = new Padding(6, 2, 0, 2),
                Height = (int)(26 * scale)
            };
            learnRow.Controls.Add(_chkAutoLearning, 0, 0);
            learnRow.Controls.Add(_btnClearLearning, 1, 0);
            root.Controls.Add(learnRow);

            _chkGameProfiles = MakeTuningCheck("Perfiles por juego");
            root.Controls.Add(_chkGameProfiles);

            _lblTuningStatus = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 8F),
                Margin = new Padding(2, 2, 2, 4)
            };
            root.Controls.Add(_lblTuningStatus);

            // 2. Mando & Xbox FSE
            root.Controls.Add(MakeTuningSection("Mando & Xbox FSE"));
            _chkFseDetection = MakeTuningCheck("Gamepad en Xbox FSE / Launchers");
            _chkAllyNav = MakeTuningCheck("Navegación con mando (D-Pad / A / B)");
            _chkNoActivate = MakeTuningCheck("No robar foco (Xbox FSE)");
            _chkDisableXboxGameBar = MakeTuningCheck("Botón Xbox libre para Steam (sin Game Bar)");
            root.Controls.Add(_chkFseDetection);
            root.Controls.Add(_chkAllyNav);
            root.Controls.Add(_chkNoActivate);
            root.Controls.Add(_chkDisableXboxGameBar);

            // 3. Tema & RGB
            root.Controls.Add(MakeTuningSection("Tema & RGB"));
            _comboTheme = MakeTuningCombo();
            _comboTheme.Items.Add("violet");
            _comboTheme.Items.Add("stock");
            root.Controls.Add(MakeTuningComboRow("Tema UI", _comboTheme, "Cambia entre el tema oscuro violeta personalizado ('violet') y los colores originales de GX-Helper ('stock'). Requiere reabrir ventana o cambiar tema del sistema."));

            _comboBrightnessMode = MakeTuningCombo();
            foreach (string m in new[] { "default", "post_apply", "write_5d", "feature_5a", "both_5a_5d" })
                _comboBrightnessMode.Items.Add(m);
            root.Controls.Add(MakeTuningComboRow("Brillo aros (#6367)", _comboBrightnessMode, "Selecciona cómo se envía el brillo a los aros RGB en la ROG Xbox Ally X (útil para probar #6367 en modo Arcoíris/Ciclo de color). Se aplica al instante."));

            // 4. API & MCP
            root.Controls.Add(MakeTuningSection("API & MCP"));
            _chkApiEnabled = MakeTuningCheck("API HTTP local (127.0.0.1)");
            _chkMcpEnabled = MakeTuningCheck("Servidor MCP (/mcp)");
            root.Controls.Add(_chkApiEnabled);
            root.Controls.Add(_chkMcpEnabled);

            var btnJson = new RButton
            {
                Text = "Abrir JSON",
                Secondary = true,
                BorderRadius = 4,
                Dock = DockStyle.Top,
                Height = (int)(30 * scale),
                Margin = new Padding(0, 6, 0, 0)
            };
            btnJson.Click += (_, _) =>
            {
                if (!string.IsNullOrEmpty(TuningConfig.FilePath) && File.Exists(TuningConfig.FilePath))
                    Process.Start(new ProcessStartInfo(TuningConfig.FilePath) { UseShellExecute = true });
            };
            root.Controls.Add(btnJson);

            // Tooltips
            _tuningToolTip.SetToolTip(_chkOvershoot, "Detecta si el consumo real supera el TDP fijado (tras despertar o cambios de modo) y reaplica automáticamente los límites EC/SMU.");
            _tuningToolTip.SetToolTip(_chkAutoLearning, "Recuerda el TDP óptimo por juego/proceso cuando usas AutoTDP para arrancar más rápido la próxima vez.");
            _tuningToolTip.SetToolTip(_btnClearLearning, "Borra todas las muestras de TDP aprendidas por juego en autotdp_learning.json.");
            _tuningToolTip.SetToolTip(_chkGameProfiles, "Aplica automáticamente el perfil configurado en game_profiles (TDP, FPS, CPU MHz, modo mando) al abrir un juego y restaura tu perfil al salir.");
            _tuningToolTip.SetToolTip(_lblTuningStatus, "Resumen en vivo: perfil de juego activo, recuperaciones anti-overshoot en esta sesión y número de juegos con TDP aprendido.");
            _tuningToolTip.SetToolTip(_chkFseDetection, "Mantiene el mando en modo Gamepad automáticamente cuando estás en Xbox Full Screen Experience (XboxPcApp) o Playnite.");
            _tuningToolTip.SetToolTip(_chkAllyNav, "Permite moverte por los botones de GX-Helper con D-Pad/flechas, pulsar con A/Enter y cerrar con B/Esc.");
            _tuningToolTip.SetToolTip(_chkNoActivate, "Activa WS_EX_NOACTIVATE para abrir GX-Helper sin robar el foco ni provocar cambios de escritorio en Xbox FSE.");
            _tuningToolTip.SetToolTip(_chkDisableXboxGameBar, "Evita que el botón Xbox del mando abra Windows Game Bar / widgets (UseNexusForGameBarEnabled=0), dejándolo libre para el overlay y atajos de Steam.");
            _tuningToolTip.SetToolTip(_chkApiEnabled, "Activa o desactiva la API HTTP local en 127.0.0.1 para consultar estado y ajustar parámetros sin tocar código.");
            _tuningToolTip.SetToolTip(_chkMcpEnabled, "Activa o desactiva el endpoint MCP JSON-RPC 2.0 (/mcp) para conectar agentes o herramientas externas.");
            _tuningToolTip.SetToolTip(btnJson, "Abre ghelper_tuning.json en tu editor para editar umbrales avanzados o añadir game_profiles.");

            _panelTuningTab.Controls.Add(root);

            BuildVramTab(scale);

            Controls.Add(_panelVramTab!);
            Controls.Add(_panelTuningTab);
            Controls.Add(_panelGeneralTab);
            Controls.Add(panelTabs);

            LoadTuningValues();
            WireTuningEvents();
            RefreshVramDiagnostics();

            TuningConfig.OnChanged += OnTuningConfigChangedInExtra;
            FormClosed += (_, _) =>
            {
                TuningConfig.OnChanged -= OnTuningConfigChangedInExtra;
                _vramTimer?.Stop();
                _vramTimer?.Dispose();
                _vramTimer = null;
                _tuningToolTip.Dispose();
            };
        }

        private void BuildVramTab(float scale)
        {
            _panelVramTab = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Visible = false,
                Padding = new Padding((int)(10 * scale), (int)(4 * scale), (int)(10 * scale), (int)(6 * scale))
            };

            var root = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Dock = DockStyle.Top
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            // 1. Diagnóstico en vivo (auto-refresco cada 10s solo cuando esta pestaña está abierta)
            root.Controls.Add(MakeTuningSection("Diagnóstico VRAM / Memoria (auto 10s)"));
            _lblVramAdapter = MakeVramInfoLabel();
            _lblVramMem = MakeVramInfoLabel();
            _lblVramBudget = MakeVramInfoLabel();
            _lblVramCommit = MakeVramInfoLabel();
            _lblVramHealth = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Margin = new Padding(2, 4, 2, 6)
            };
            root.Controls.Add(_lblVramAdapter);
            root.Controls.Add(_lblVramMem);
            root.Controls.Add(_lblVramBudget);
            root.Controls.Add(_lblVramCommit);
            root.Controls.Add(_lblVramHealth);

            _vramTimer = new System.Windows.Forms.Timer { Interval = 10000 };
            _vramTimer.Tick += (_, _) =>
            {
                if (!IsDisposed && Visible && _panelVramTab is not null && _panelVramTab.Visible)
                    RefreshVramDiagnostics();
            };

            // 2. Watchdog VRAM Auto y Memoria Virtual óptima (100% revertible, seguro con anti-cheats)
            root.Controls.Add(MakeTuningSection("Optimización VRAM Auto (reversible · sin anti-cheat)"));
            _chkVramAutoPagefile = MakeTuningCheck("Memoria virtual óptima automática (16–32 GB)");
            _chkVramWatchdog = MakeTuningCheck("Activar Watchdog VRAM Auto");
            _chkVramOnlyAuto = MakeTuningCheck("Actuar solo cuando BIOS VRAM esté en Auto");
            _chkVramTrimGame = MakeTuningCheck("Liberar apps en 2.º plano al iniciar juego");
            _chkVramToast = MakeTuningCheck("Avisar si el commit supera el 90%");
            root.Controls.Add(_chkVramAutoPagefile);
            root.Controls.Add(_chkVramWatchdog);
            root.Controls.Add(_chkVramOnlyAuto);
            root.Controls.Add(_chkVramTrimGame);
            root.Controls.Add(_chkVramToast);

            _lblVramWatchdogStatus = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 8F),
                Margin = new Padding(2, 3, 2, 6)
            };
            root.Controls.Add(_lblVramWatchdogStatus);

            var actionBtns = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = (int)(30 * scale),
                ColumnCount = 3,
                Margin = new Padding(0)
            };
            actionBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            actionBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
            actionBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26F));

            var btnGameCompat = new RButton { Text = "Compatibilidad juegos", Secondary = true, BorderRadius = 4, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 3, 0) };
            var btnTrimNow = new RButton { Text = "Liberar 2.º plano", Secondary = true, BorderRadius = 4, Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 0) };
            var btnResetVram = new RButton { Text = "Restablecer", Secondary = true, BorderRadius = 4, Dock = DockStyle.Fill, Margin = new Padding(3, 0, 0, 0) };

            btnGameCompat.Click += (_, _) =>
            {
                using var dlg = new VramGamesDialog();
                dlg.ShowDialog(this);
            };
            btnTrimNow.Click += (_, _) =>
            {
                var cfg = TuningConfig.Current.VramAuto;
                var (count, freedMb) = VramDiagnostics.TrimBackgroundProcesses(cfg.BackgroundWhitelist, PowerOptimizer.GetForegroundProcessName());
                RefreshVramDiagnostics();
                if (_lblVramWatchdogStatus is not null)
                    _lblVramWatchdogStatus.Text = $"Manual: liberados {freedMb} MB ({count} apps en 2.º plano)";
            };
            btnResetVram.Click += (_, _) =>
            {
                var snap = VramDiagnostics.Capture();
                bool revertedPagefile = !snap.PagefileSystemManaged && VramDiagnostics.RevertPagefileToAuto();

                var cfg = TuningConfig.Current;
                cfg.VramAuto = new VramAutoSettings();
                TuningConfig.Save(cfg);
                LoadTuningValues();
                RefreshVramDiagnostics();

                if (revertedPagefile)
                    PromptRestart("Se ha revertido la memoria virtual a 'Administrado por el sistema'. Requiere reiniciar el equipo para aplicarse.");
            };

            actionBtns.Controls.Add(btnGameCompat, 0, 0);
            actionBtns.Controls.Add(btnTrimNow, 1, 0);
            actionBtns.Controls.Add(btnResetVram, 2, 0);
            root.Controls.Add(actionBtns);

            // Tooltips
            _tuningToolTip.SetToolTip(_chkVramAutoPagefile, "Configura el archivo de paginación de Windows al tamaño óptimo calculado para los juegos AAA más exigentes (evita errores de commit en VRAM Auto). Al desmarcarlo revierte a 'Administrado por el sistema'. Requiere reinicio.");
            _tuningToolTip.SetToolTip(_chkVramWatchdog, "Vigila el commit y la RAM disponible para evitar crashes en modo VRAM Auto. Totalmente reversible al desmarcarlo.");
            _tuningToolTip.SetToolTip(_chkVramOnlyAuto, "Si está marcado, el Watchdog solo interviene cuando la BIOS está en VRAM Auto (≤2 GB dedicados).");
            _tuningToolTip.SetToolTip(_chkVramTrimGame, "Al abrir un juego recorta memoria en caché únicamente de apps en 2.º plano de lista blanca (navegadores, Discord, Spotify...). Nunca toca el juego ni anti-cheats.");
            _tuningToolTip.SetToolTip(_chkVramToast, "Muestra una notificación breve si el commit del sistema supera el umbral crítico.");
            _tuningToolTip.SetToolTip(btnGameCompat, "Escanea tus juegos instalados de Steam y muestra cuáles son compatibles con VRAM Auto, cuáles tienen anti-cheat y qué parámetro oficial de lanzamiento aceptan.");
            _tuningToolTip.SetToolTip(btnTrimNow, "Ejecuta una liberación segura sobre apps en 2.º plano de la lista blanca para dejar más RAM compartida libre.");
            _tuningToolTip.SetToolTip(btnResetVram, "Restaura los valores por defecto de VRAM Auto y revierte la memoria virtual a 'Administrado por el sistema'.");

            _panelVramTab.Controls.Add(root);
        }

        private static Label MakeVramInfoLabel()
        {
            return new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F),
                Margin = new Padding(2, 1, 2, 1)
            };
        }

        private void RefreshVramDiagnostics()
        {
            if (_lblVramAdapter is null || _lblVramMem is null || _lblVramBudget is null ||
                _lblVramCommit is null || _lblVramHealth is null || _lblVramWatchdogStatus is null)
                return;

            var s = VramDiagnostics.Capture();
            _lblVramAdapter.Text = $"GPU: {s.AdapterName}  ·  BIOS: {s.BiosVramSetting}";
            _lblVramMem.Text = $"DXGI Dedicada: {s.DedicatedMb} MB  ·  Compartida máx: {s.SharedMaxMb} MB";
            _lblVramBudget.Text = $"LOCAL: {s.LocalUsageMb} / {s.LocalBudgetMb} MB  ·  NON-LOCAL: {s.NonLocalUsageMb} / {s.NonLocalBudgetMb} MB";
            _lblVramCommit.Text = $"RAM libre: {s.RamAvailMb} / {s.RamTotalMb} MB  ·  Commit: {s.CommitUsedPct}% ({s.CommitUsedMb}/{s.CommitTotalMb} MB)  ·  Pagefile: {s.PagefileDetail}";
            _lblVramHealth.Text = s.HealthSummary;
            _lblVramHealth.ForeColor = s.IsHealthy ? colorEco : colorCustom;

            if (_chkVramAutoPagefile is not null)
            {
                _chkVramAutoPagefile.Text = $"Memoria virtual óptima ({s.RecommendedPagefileInitMb / 1024}–{s.RecommendedPagefileMaxMb / 1024} GB para AAA)";
                bool prevLoading = _loadingTuning;
                _loadingTuning = true;
                _chkVramAutoPagefile.Checked = s.IsPagefileOptimal;
                _loadingTuning = prevLoading;
            }

            string lastEv = string.IsNullOrEmpty(PowerOptimizer.LastVramEvent) ? "ninguno" : PowerOptimizer.LastVramEvent;
            _lblVramWatchdogStatus.Text = $"Watchdog · Recortes: {PowerOptimizer.VramTrimCount} · Último: {lastEv}";
            _lblVramWatchdogStatus.ForeColor = colorGray;
        }

        public void ShowTab(int index)
        {
            if (_panelGeneralTab is null || _panelTuningTab is null || _panelVramTab is null ||
                _btnTabGeneral is null || _btnTabTuning is null || _btnTabVram is null)
                return;

            SuspendLayout();
            _panelGeneralTab.Visible = index == 0;
            _panelTuningTab.Visible = index == 1;
            _panelVramTab.Visible = index == 2;
            _btnTabGeneral.Activated = index == 0;
            _btnTabTuning.Activated = index == 1;
            _btnTabVram.Activated = index == 2;
            if (index == 1) RefreshTuningStatus();
            if (index == 2)
            {
                RefreshVramDiagnostics();
                _vramTimer?.Start();
            }
            else
            {
                _vramTimer?.Stop();
            }
            ResumeLayout(true);
            PerformLayout();

            var area = Screen.FromControl(this).WorkingArea;
            if (Bottom > area.Bottom - 8)
                Top = Math.Max(area.Top + 4, area.Bottom - Height - 8);
        }

        private void OnTuningConfigChangedInExtra()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(LoadTuningValues); } catch { }
        }

        private Label MakeTuningSection(string title)
        {
            var lbl = new Label
            {
                AutoSize = true,
                Text = title,
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Margin = new Padding(0, 6, 0, 4)
            };
            _tuningSectionLabels.Add(lbl);
            return lbl;
        }

        private static RCheckBox MakeTuningCheck(string text)
        {
            return new RCheckBox
            {
                AutoSize = true,
                Text = text,
                Font = new Font("Segoe UI", 9F),
                Margin = new Padding(2, 3, 2, 3)
            };
        }

        private static RComboBox MakeTuningCombo()
        {
            return new RComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 0, 2)
            };
        }

        private TableLayoutPanel MakeTuningComboRow(string title, RComboBox combo, string tip)
        {
            var row = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Dock = DockStyle.Top,
                Margin = new Padding(2, 3, 0, 3)
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));

            var lbl = new Label
            {
                AutoSize = true,
                Text = title,
                UseMnemonic = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9F)
            };

            _tuningToolTip.SetToolTip(lbl, tip);
            _tuningToolTip.SetToolTip(combo, tip);
            row.Controls.Add(lbl, 0, 0);
            row.Controls.Add(combo, 1, 0);
            return row;
        }

        private void LoadTuningValues()
        {
            if (_chkOvershoot is null || _chkAutoLearning is null || _chkGameProfiles is null ||
                _chkFseDetection is null || _chkAllyNav is null || _chkNoActivate is null ||
                _comboTheme is null || _comboBrightnessMode is null ||
                _chkApiEnabled is null || _chkMcpEnabled is null)
                return;

            _loadingTuning = true;
            var cfg = TuningConfig.Current;

            _chkOvershoot.Checked = cfg.Optimizer.AntiOvershootEnabled;
            _chkAutoLearning.Checked = cfg.Optimizer.AutoTdpLearningEnabled;
            _chkGameProfiles.Checked = cfg.Optimizer.GameProfilesEnabled;

            _chkFseDetection.Checked = cfg.AllyAuto.EnableFseDetection;
            _chkAllyNav.Checked = cfg.Ui.AllyNavEnabled;
            _chkNoActivate.Checked = cfg.Ui.NoActivateWindow;
            if (_chkDisableXboxGameBar is not null)
                _chkDisableXboxGameBar.Checked = Ally.AllyControl.IsXboxButtonGameBarDisabled();

            _comboTheme.SelectedItem = string.Equals(cfg.Ui.ThemePreset, "stock", StringComparison.OrdinalIgnoreCase) ? "stock" : "violet";
            int bIdx = _comboBrightnessMode.Items.IndexOf(cfg.Aura.AllyBrightnessMode?.ToLowerInvariant() ?? "default");
            _comboBrightnessMode.SelectedIndex = bIdx >= 0 ? bIdx : 0;

            _chkApiEnabled.Text = $"API HTTP local (127.0.0.1:{cfg.Api.Port})";
            _chkApiEnabled.Checked = cfg.Api.Enabled;
            _chkMcpEnabled.Checked = cfg.Api.EnableMcp;

            if (_chkVramWatchdog is not null) _chkVramWatchdog.Checked = cfg.VramAuto.Enabled;
            if (_chkVramOnlyAuto is not null) _chkVramOnlyAuto.Checked = cfg.VramAuto.OnlyInAutoMode;
            if (_chkVramTrimGame is not null) _chkVramTrimGame.Checked = cfg.VramAuto.TrimOnGameStart;
            if (_chkVramToast is not null) _chkVramToast.Checked = cfg.VramAuto.ToastOnHighCommit;

            RefreshTuningStatus();
            _loadingTuning = false;
        }

        private void RefreshTuningStatus()
        {
            if (_lblTuningStatus is null) return;
            string activeProf = string.IsNullOrEmpty(PowerOptimizer.ActiveGameProfile) ? "ninguno" : PowerOptimizer.ActiveGameProfile;
            int learnedCount = AutoTdpLearning.GetSnapshot().Count;
            _lblTuningStatus.Text = $"Perfil: {activeProf}  ·  Correcciones TDP: {PowerOptimizer.OvershootRecoveries}  ·  Aprendidos: {learnedCount}";
            _lblTuningStatus.ForeColor = colorGray;
        }

        private void WireTuningEvents()
        {
            if (_chkOvershoot is null || _chkAutoLearning is null || _btnClearLearning is null ||
                _chkGameProfiles is null || _chkFseDetection is null || _chkAllyNav is null ||
                _chkNoActivate is null || _comboTheme is null || _comboBrightnessMode is null ||
                _chkApiEnabled is null || _chkMcpEnabled is null)
                return;

            _chkOvershoot.CheckedChanged += (_, _) => SaveTuningFromUi();
            _chkAutoLearning.CheckedChanged += (_, _) => SaveTuningFromUi();
            _chkGameProfiles.CheckedChanged += (_, _) => SaveTuningFromUi();
            _chkFseDetection.CheckedChanged += (_, _) => SaveTuningFromUi();
            _chkAllyNav.CheckedChanged += (_, _) => SaveTuningFromUi();
            _chkNoActivate.CheckedChanged += (_, _) => SaveTuningFromUi();
            if (_chkDisableXboxGameBar is not null)
                _chkDisableXboxGameBar.CheckedChanged += (_, _) =>
                {
                    if (_loadingTuning) return;
                    Ally.AllyControl.SetXboxButtonGameBarDisabled(_chkDisableXboxGameBar.Checked);
                };
            _chkApiEnabled.CheckedChanged += (_, _) => SaveTuningFromUi();
            _chkMcpEnabled.CheckedChanged += (_, _) => SaveTuningFromUi();
            if (_chkVramWatchdog is not null) _chkVramWatchdog.CheckedChanged += (_, _) => SaveTuningFromUi();
            if (_chkVramOnlyAuto is not null) _chkVramOnlyAuto.CheckedChanged += (_, _) => SaveTuningFromUi();
            if (_chkVramTrimGame is not null) _chkVramTrimGame.CheckedChanged += (_, _) => SaveTuningFromUi();
            if (_chkVramToast is not null) _chkVramToast.CheckedChanged += (_, _) => SaveTuningFromUi();
            if (_chkVramAutoPagefile is not null)
                _chkVramAutoPagefile.CheckedChanged += (_, _) =>
                {
                    if (_loadingTuning) return;
                    var snap = VramDiagnostics.Capture();
                    bool wantOptimal = _chkVramAutoPagefile.Checked;
                    bool ok = wantOptimal
                        ? VramDiagnostics.ApplyOptimalPagefile(snap.RecommendedPagefileInitMb, snap.RecommendedPagefileMaxMb)
                        : VramDiagnostics.RevertPagefileToAuto();

                    if (ok)
                    {
                        var cfg = TuningConfig.Current;
                        cfg.VramAuto.AutoPagefileEnabled = wantOptimal;
                        TuningConfig.Save(cfg);
                        RefreshVramDiagnostics();
                        string msg = wantOptimal
                            ? $"Se ha configurado la memoria virtual óptima ({snap.RecommendedPagefileInitMb / 1024}–{snap.RecommendedPagefileMaxMb / 1024} GB). Requiere reiniciar el equipo para aplicarse."
                            : "Se ha revertido la memoria virtual a 'Administrado por el sistema'. Requiere reiniciar el equipo para aplicarse.";
                        PromptRestart(msg);
                    }
                    else
                    {
                        _loadingTuning = true;
                        _chkVramAutoPagefile.Checked = !wantOptimal;
                        _loadingTuning = false;
                    }
                };

            _btnClearLearning.Click += (_, _) =>
            {
                AutoTdpLearning.Clear();
                RefreshTuningStatus();
            };

            _comboTheme.SelectedIndexChanged += (_, _) =>
            {
                if (_loadingTuning) return;
                SaveTuningFromUi();
            };

            _comboBrightnessMode.SelectedIndexChanged += (_, _) =>
            {
                if (_loadingTuning) return;
                SaveTuningFromUi();
                Aura.ApplyBrightness(InputDispatcher.GetBacklight(), "ExtraTuningUI");
            };
        }

        private void SaveTuningFromUi()
        {
            if (_loadingTuning) return;
            if (_chkOvershoot is null || _chkAutoLearning is null || _chkGameProfiles is null ||
                _chkFseDetection is null || _chkAllyNav is null || _chkNoActivate is null ||
                _comboTheme is null || _comboBrightnessMode is null ||
                _chkApiEnabled is null || _chkMcpEnabled is null)
                return;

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

            if (_chkVramWatchdog is not null) cfg.VramAuto.Enabled = _chkVramWatchdog.Checked;
            if (_chkVramOnlyAuto is not null) cfg.VramAuto.OnlyInAutoMode = _chkVramOnlyAuto.Checked;
            if (_chkVramTrimGame is not null) cfg.VramAuto.TrimOnGameStart = _chkVramTrimGame.Checked;
            if (_chkVramToast is not null) cfg.VramAuto.ToastOnHighCommit = _chkVramToast.Checked;

            TuningConfig.Save(cfg);
            RefreshTuningStatus();
        }

        private void PromptRestart(string message)
        {
            var btnNow = new TaskDialogButton("Reiniciar ahora");
            var btnLater = new TaskDialogButton("Reiniciar y aplicar más tarde");

            var page = new TaskDialogPage
            {
                Caption = "Reinicio necesario",
                Heading = "Es necesario reiniciar Windows",
                Text = message,
                Icon = TaskDialogIcon.Warning,
                DefaultButton = btnLater,
                Buttons = { btnNow, btnLater }
            };

            var clicked = TaskDialog.ShowDialog(this, page);
            if (clicked == btnNow)
            {
                Process.Start("shutdown", "/r /t 1");
            }
        }
    }
}
