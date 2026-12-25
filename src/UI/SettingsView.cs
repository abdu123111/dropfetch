using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using DropFetch.Core;
using DropFetch.Services;

namespace DropFetch.UI
{
    public sealed class SettingsView : UserControl
    {
        private sealed class ToggleRowEntry
        {
            public Panel RowPanel;
            public Label TitleLabel;
            public Label DescLabel;
            public ToggleSwitch Toggle;
        }

        private static readonly BrowserCookieSource[] CookieSources = new BrowserCookieSource[]
        {
            BrowserCookieSource.None,
            BrowserCookieSource.Chrome,
            BrowserCookieSource.Edge,
            BrowserCookieSource.Brave,
            BrowserCookieSource.Firefox
        };

        private static readonly string[] CookieLabels = new string[]
        {
            "None",
            "Chrome",
            "Edge",
            "Brave",
            "Firefox"
        };

        private readonly SettingsStore _settingsStore;
        private readonly EngineManager _engineManager;
        private AppSettings _currentSettings;

        private readonly object _statusLock;
        private EngineStatus _lastEngineStatus;
        private bool _hasPendingStatus;
        private bool _isInspecting;
        private bool _isInstalling;
        private bool _isPopulating;

        private ToolTip _toolTip;

        // Scrollable root container
        private Panel _scrollPanel;
        private Panel _contentHost;
        private Label _lblPageTitle;
        private Label _lblPageSubtitle;

        // Engine Manager Card
        private DarkCardPanel _engineCard;
        private Label _lblEngineHeading;
        private PillBadge _badgeEngineOverall;

        private DarkCardPanel _ytDlpTile;
        private PillBadge _badgeYtDlp;
        private Label _lblYtDlpVersion;
        private Label _lblYtDlpPath;

        private DarkCardPanel _ffmpegTile;
        private PillBadge _badgeFfmpeg;
        private Label _lblFfmpegVersion;
        private Label _lblFfmpegPath;

        private AccentButton _btnInstallAll;
        private AccentButton _btnInstallYtDlp;
        private AccentButton _btnInstallFfmpeg;
        private AccentButton _btnOpenBin;
        private AccentButton _btnRecheck;
        private AccentButton _btnCancelInstall;

        private ModernProgressBar _engineProgress;
        private Label _lblEngineStatus;

        // Preferences Card
        private DarkCardPanel _settingsCard;
        private Label _lblSettingsHeading;

        private Panel _divStorageTop;
        private Label _lblSectionStorage;
        private Label _lblOutputDir;
        private ModernInput _txtOutputDir;
        private AccentButton _btnBrowseOutput;
        private AccentButton _btnOpenOutput;

        private Label _lblFilenameTemplate;
        private Label _lblFilenameHint;
        private ModernInput _txtFilenameTemplate;

        private Panel _divStorageToggle;
        private ToggleRowEntry _rowAutoSort;

        private Panel _divQueueTop;
        private Label _lblSectionDownloads;
        private Label _lblMaxConcurrent;
        private ModernStepper _stpMaxConcurrent;
        private Label _lblSpeedLimit;
        private ModernStepper _stpSpeedLimit;
        private Label _lblDiscordLimit;
        private ModernStepper _stpDiscordTargetMb;
        private Label _lblCookies;
        private ModernDropdown _cmbCookies;
        private Panel _divEncodingToggle;
        private ToggleRowEntry _rowHardwareEncoding;

        private Panel _divAutomationTop;
        private Label _lblSectionAutomation;
        private ToggleRowEntry _rowSponsorBlock;
        private ToggleRowEntry _rowClipboardWatcher;
        private ToggleRowEntry _rowCopyOnComplete;
        private ToggleRowEntry _rowOpenOnFinish;
        private ToggleRowEntry _rowMinimizeToTray;
        private ToggleRowEntry _rowTrayNotifications;
        private ToggleRowEntry[] _automationRows;
        private Panel[] _automationDividers;

        private Panel _settingsDivider;
        private AccentButton _btnSaveSettings;
        private AccentButton _btnResetDefaults;
        private Label _lblSaveFeedback;

        public event Action<AppSettings> SettingsSaved;
        public event Action<EngineStatus> EngineStatusChanged;
        public event Action<string> StatusNotification;

        public SettingsView(SettingsStore settingsStore, EngineManager engineManager, AppSettings currentSettings)
        {
            _settingsStore = settingsStore;
            _engineManager = engineManager;
            _statusLock = new object();

            if (currentSettings != null)
            {
                _currentSettings = currentSettings.Clone();
            }
            else if (_settingsStore != null)
            {
                _currentSettings = _settingsStore.LoadSettings();
            }
            else
            {
                _currentSettings = new AppSettings();
            }

            DoubleBuffered = true;
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBody;
            Dock = DockStyle.Fill;

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 300;
            _toolTip.ReshowDelay = 120;
            _toolTip.AutoPopDelay = 8000;

            BuildUi();
            PopulateSettings(_currentSettings);
            LayoutContent();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_toolTip != null)
                {
                    _toolTip.Dispose();
                    _toolTip = null;
                }
            }
            base.Dispose(disposing);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            EngineStatus pending = null;
            lock (_statusLock)
            {
                if (_hasPendingStatus && _lastEngineStatus != null)
                {
                    pending = _lastEngineStatus;
                    _hasPendingStatus = false;
                }
            }

            if (pending != null)
            {
                ApplyEngineStatus(pending, true);
            }
            else
            {
                RefreshEngineStatus();
            }
        }

        public void RefreshEngineStatus()
        {
            if (_engineManager == null || IsDisposed || Disposing)
            {
                return;
            }

            lock (_statusLock)
            {
                if (_isInspecting)
                {
                    return;
                }
                _isInspecting = true;
            }

            SafeUiInvoke(delegate
            {
                if (!_isInstalling)
                {
                    _lblEngineStatus.Text = "Checking yt-dlp and FFmpeg binaries...";
                    _lblEngineStatus.ForeColor = Theme.TextSecondary;
                    _btnRecheck.Enabled = false;
                }
            });

            ThreadPool.QueueUserWorkItem(delegate
            {
                EngineStatus inspected = null;
                string inspectError = null;

                try
                {
                    inspected = _engineManager.Inspect();
                }
                catch (Exception ex)
                {
                    inspectError = ex.Message;
                    inspected = new EngineStatus();
                }

                bool shouldInvoke = false;
                lock (_statusLock)
                {
                    _isInspecting = false;
                    _lastEngineStatus = inspected;
                    if (!IsDisposed && !Disposing)
                    {
                        if (IsHandleCreated)
                        {
                            shouldInvoke = true;
                        }
                        else
                        {
                            _hasPendingStatus = true;
                        }
                    }
                }

                if (shouldInvoke)
                {
                    SafeUiInvoke(delegate
                    {
                        _btnRecheck.Enabled = !_isInstalling;
                        ApplyEngineStatus(inspected, true);
                        if (!string.IsNullOrEmpty(inspectError) && !_isInstalling)
                        {
                            _lblEngineStatus.Text = string.Format("Engine check warning: {0}", inspectError);
                            _lblEngineStatus.ForeColor = Theme.Warning;
                        }
                    });
                }
            });
        }

        private void BuildUi()
        {
            SuspendLayout();

            _scrollPanel = new Panel();
            _scrollPanel.Dock = DockStyle.Fill;
            _scrollPanel.AutoScroll = true;
            _scrollPanel.BackColor = Theme.BgWindow;
            ControlStyler.StylePanelScroll(_scrollPanel);
            _scrollPanel.Resize += OnScrollPanelResize;
            Controls.Add(_scrollPanel);

            _contentHost = new Panel();
            _contentHost.Location = new Point(0, 0);
            _contentHost.BackColor = Theme.BgWindow;
            _scrollPanel.Controls.Add(_contentHost);

            _lblPageTitle = new Label();
            _lblPageTitle.Text = "Settings";
            _lblPageTitle.Font = Theme.FontHero;
            _lblPageTitle.ForeColor = Theme.TextPrimary;
            _lblPageTitle.BackColor = Theme.BgWindow;
            _lblPageTitle.UseMnemonic = false;
            _lblPageTitle.AutoSize = true;
            _contentHost.Controls.Add(_lblPageTitle);

            _lblPageSubtitle = new Label();
            _lblPageSubtitle.Text = "Manage media engines, storage paths, queue limits, and desktop preferences.";
            _lblPageSubtitle.Font = Theme.FontSmall;
            _lblPageSubtitle.ForeColor = Theme.TextMuted;
            _lblPageSubtitle.BackColor = Theme.BgWindow;
            _lblPageSubtitle.UseMnemonic = false;
            _lblPageSubtitle.AutoSize = true;
            _contentHost.Controls.Add(_lblPageSubtitle);

            BuildEngineCard();
            BuildSettingsCard();

            ResumeLayout(false);
        }

        private void BuildEngineCard()
        {
            _engineCard = CreateCardPanel();
            _contentHost.Controls.Add(_engineCard);

            _lblEngineHeading = new Label();
            _lblEngineHeading.Text = "Media Engines";
            _lblEngineHeading.Font = Theme.FontHeading;
            _lblEngineHeading.ForeColor = Theme.TextPrimary;
            _lblEngineHeading.BackColor = Theme.BgSurface;
            _lblEngineHeading.UseMnemonic = false;
            _lblEngineHeading.AutoSize = true;
            _engineCard.Controls.Add(_lblEngineHeading);

            _badgeEngineOverall = new PillBadge();
            _badgeEngineOverall.ShowDot = true;
            _badgeEngineOverall.BadgeText = "Checking";
            _badgeEngineOverall.BadgeColor = Theme.TextMuted;
            _badgeEngineOverall.Size = new Size(126, 24);
            _engineCard.Controls.Add(_badgeEngineOverall);

            // Side-by-side 2-column Bento tiles
            _ytDlpTile = CreateEngineBentoTile(
                "yt-dlp",
                out _badgeYtDlp,
                out _lblYtDlpVersion,
                out _lblYtDlpPath);
            _engineCard.Controls.Add(_ytDlpTile);

            _ffmpegTile = CreateEngineBentoTile(
                "FFmpeg",
                out _badgeFfmpeg,
                out _lblFfmpegVersion,
                out _lblFfmpegPath);
            _engineCard.Controls.Add(_ffmpegTile);

            // Action Buttons
            _btnInstallAll = CreatePrimaryWhiteButton("Install All Missing", "download", 184, 34);
            _btnInstallAll.Click += OnInstallAllClicked;
            _toolTip.SetToolTip(_btnInstallAll, "Install any missing media engines in one click, or update yt-dlp when ready");
            _engineCard.Controls.Add(_btnInstallAll);

            _btnInstallYtDlp = CreateOutlineButton("Install yt-dlp", "download", 136, 34);
            _btnInstallYtDlp.Click += OnInstallYtDlpClicked;
            _toolTip.SetToolTip(_btnInstallYtDlp, "Install or update yt-dlp only");
            _engineCard.Controls.Add(_btnInstallYtDlp);

            _btnInstallFfmpeg = CreateOutlineButton("Install FFmpeg", "download", 142, 34);
            _btnInstallFfmpeg.Click += OnInstallFfmpegClicked;
            _toolTip.SetToolTip(_btnInstallFfmpeg, "Install FFmpeg only");
            _engineCard.Controls.Add(_btnInstallFfmpeg);

            _btnOpenBin = CreateOutlineButton("Open Bin", "folder", 110, 34);
            _btnOpenBin.Click += OnOpenBinFolderClicked;
            _engineCard.Controls.Add(_btnOpenBin);

            _btnRecheck = CreateOutlineButton("Recheck", "retry", 104, 34);
            _btnRecheck.Click += OnRecheckClicked;
            _engineCard.Controls.Add(_btnRecheck);

            _btnCancelInstall = CreateOutlineButton("Cancel", "cancel", 96, 34);
            _btnCancelInstall.BaseColor = Theme.Danger;
            _btnCancelInstall.HoverColor = Theme.Danger;
            _btnCancelInstall.ForeColor = Theme.Danger;
            _btnCancelInstall.Enabled = false;
            _btnCancelInstall.Visible = false;
            _btnCancelInstall.Click += OnCancelInstallClicked;
            _engineCard.Controls.Add(_btnCancelInstall);

            // Sleek slim progress bar + clean status line
            _engineProgress = new ModernProgressBar();
            _engineProgress.Height = 8;
            _engineProgress.Value = 0;
            _engineProgress.FillColor = Theme.Accent;
            _engineProgress.OverlayText = "";
            _engineCard.Controls.Add(_engineProgress);

            _lblEngineStatus = new Label();
            _lblEngineStatus.Text = "Use one-click install to fetch or update binaries in your local bin folder.";
            _lblEngineStatus.Font = Theme.FontSmall;
            _lblEngineStatus.ForeColor = Theme.TextSecondary;
            _lblEngineStatus.BackColor = Theme.BgSurface;
            _lblEngineStatus.UseMnemonic = false;
            _lblEngineStatus.AutoEllipsis = true;
            _lblEngineStatus.Height = 18;
            _engineCard.Controls.Add(_lblEngineStatus);
        }

        private DarkCardPanel CreateEngineBentoTile(
            string componentName,
            out PillBadge badge,
            out Label versionLabel,
            out Label pathLabel)
        {
            DarkCardPanel tile = new DarkCardPanel();
            tile.CornerRadius = 10;
            tile.CardColor = Theme.BgSurfaceAlt;
            tile.BackColor = Theme.BgSurfaceAlt;
            tile.BorderColor = Theme.BorderSubtle;
            tile.ShowTopHighlight = true;
            tile.Height = 94;

            Label nameLabel = new Label();
            nameLabel.Text = componentName;
            nameLabel.Font = Theme.FontBodyBold;
            nameLabel.ForeColor = Theme.TextPrimary;
            nameLabel.BackColor = Theme.BgSurfaceAlt;
            nameLabel.UseMnemonic = false;
            nameLabel.AutoSize = true;
            nameLabel.Location = new Point(14, 14);
            tile.Controls.Add(nameLabel);

            badge = new PillBadge();
            badge.ShowDot = true;
            badge.BadgeText = "Checking";
            badge.BadgeColor = Theme.TextMuted;
            badge.Size = new Size(92, 22);
            tile.Controls.Add(badge);

            versionLabel = new Label();
            versionLabel.Text = "Version: --";
            versionLabel.Font = Theme.FontSmall;
            versionLabel.ForeColor = Theme.TextSecondary;
            versionLabel.BackColor = Theme.BgSurfaceAlt;
            versionLabel.UseMnemonic = false;
            versionLabel.Location = new Point(14, 43);
            versionLabel.Height = 18;
            versionLabel.AutoEllipsis = true;
            tile.Controls.Add(versionLabel);

            pathLabel = new Label();
            pathLabel.Text = "Not detected";
            pathLabel.Font = Theme.FontMono;
            pathLabel.ForeColor = Theme.TextMuted;
            pathLabel.BackColor = Theme.BgSurfaceAlt;
            pathLabel.UseMnemonic = false;
            pathLabel.Location = new Point(14, 65);
            pathLabel.Height = 18;
            pathLabel.AutoEllipsis = true;
            tile.Controls.Add(pathLabel);

            return tile;
        }

        private void BuildSettingsCard()
        {
            _settingsCard = CreateCardPanel();
            _contentHost.Controls.Add(_settingsCard);

            _lblSettingsHeading = new Label();
            _lblSettingsHeading.Text = "Preferences";
            _lblSettingsHeading.Font = Theme.FontHeading;
            _lblSettingsHeading.ForeColor = Theme.TextPrimary;
            _lblSettingsHeading.BackColor = Theme.BgSurface;
            _lblSettingsHeading.UseMnemonic = false;
            _lblSettingsHeading.AutoSize = true;
            _settingsCard.Controls.Add(_lblSettingsHeading);

            // Section 1: Storage
            _divStorageTop = CreateHairlineDivider();
            _settingsCard.Controls.Add(_divStorageTop);

            _lblSectionStorage = CreateGroupHeader("Storage");
            _settingsCard.Controls.Add(_lblSectionStorage);

            _lblOutputDir = CreateFieldLabel("Output Folder");
            _settingsCard.Controls.Add(_lblOutputDir);

            _txtOutputDir = new ModernInput();
            _txtOutputDir.IconKey = "folder";
            _txtOutputDir.Placeholder = "Select download output folder...";
            _txtOutputDir.InputFont = Theme.FontBody;
            _txtOutputDir.CornerRadius = 8;
            _txtOutputDir.Height = 36;
            _txtOutputDir.TextChanged += OnAnySettingEdited;
            _settingsCard.Controls.Add(_txtOutputDir);

            _btnBrowseOutput = CreateOutlineButton("Browse", null, 88, 36);
            _btnBrowseOutput.Click += OnBrowseOutputClicked;
            _settingsCard.Controls.Add(_btnBrowseOutput);

            _btnOpenOutput = CreateOutlineButton("Open", "folder", 88, 36);
            _btnOpenOutput.Click += OnOpenOutputClicked;
            _settingsCard.Controls.Add(_btnOpenOutput);

            _lblFilenameTemplate = CreateFieldLabel("Filename Template");
            _settingsCard.Controls.Add(_lblFilenameTemplate);

            _lblFilenameHint = new Label();
            _lblFilenameHint.Text = "Tokens: %(title)s, %(uploader)s, %(id)s, %(ext)s";
            _lblFilenameHint.Font = Theme.FontSmall;
            _lblFilenameHint.ForeColor = Theme.TextMuted;
            _lblFilenameHint.BackColor = Theme.BgSurface;
            _lblFilenameHint.UseMnemonic = false;
            _lblFilenameHint.AutoSize = true;
            _settingsCard.Controls.Add(_lblFilenameHint);

            _txtFilenameTemplate = new ModernInput();
            _txtFilenameTemplate.Placeholder = "%(title)s.%(ext)s";
            _txtFilenameTemplate.InputFont = Theme.FontMono;
            _txtFilenameTemplate.CornerRadius = 8;
            _txtFilenameTemplate.Height = 36;
            _txtFilenameTemplate.TextChanged += OnAnySettingEdited;
            _settingsCard.Controls.Add(_txtFilenameTemplate);

            _divStorageToggle = CreateHairlineDivider();
            _settingsCard.Controls.Add(_divStorageToggle);

            _rowAutoSort = CreateToggleRow(
                "Auto-sort by platform",
                "Place downloaded files into subfolders such as YouTube, TikTok, and X.");
            _settingsCard.Controls.Add(_rowAutoSort.RowPanel);

            // Section 2: Queue, Limits & Encoding
            _divQueueTop = CreateHairlineDivider();
            _settingsCard.Controls.Add(_divQueueTop);

            _lblSectionDownloads = CreateGroupHeader("Queue, Limits & Encoding");
            _settingsCard.Controls.Add(_lblSectionDownloads);

            _lblMaxConcurrent = CreateFieldLabel("Max Concurrent");
            _settingsCard.Controls.Add(_lblMaxConcurrent);

            _stpMaxConcurrent = new ModernStepper();
            _stpMaxConcurrent.Minimum = 1m;
            _stpMaxConcurrent.Maximum = 4m;
            _stpMaxConcurrent.Increment = 1m;
            _stpMaxConcurrent.DecimalPlaces = 0;
            _stpMaxConcurrent.Suffix = "";
            _stpMaxConcurrent.ZeroLabel = "";
            _stpMaxConcurrent.Value = 2m;
            _stpMaxConcurrent.Height = 36;
            _stpMaxConcurrent.ValueChanged += OnAnySettingEdited;
            _settingsCard.Controls.Add(_stpMaxConcurrent);

            _lblSpeedLimit = CreateFieldLabel("Speed Limit");
            _settingsCard.Controls.Add(_lblSpeedLimit);

            _stpSpeedLimit = new ModernStepper();
            _stpSpeedLimit.Minimum = 0m;
            _stpSpeedLimit.Maximum = 500m;
            _stpSpeedLimit.Increment = 0.5m;
            _stpSpeedLimit.DecimalPlaces = 1;
            _stpSpeedLimit.Suffix = " MB/s";
            _stpSpeedLimit.ZeroLabel = "Unlimited";
            _stpSpeedLimit.Value = 0m;
            _stpSpeedLimit.Height = 36;
            _stpSpeedLimit.ValueChanged += OnAnySettingEdited;
            _settingsCard.Controls.Add(_stpSpeedLimit);

            _lblDiscordLimit = CreateFieldLabel("Default Discord Limit");
            _settingsCard.Controls.Add(_lblDiscordLimit);

            _stpDiscordTargetMb = new ModernStepper();
            _stpDiscordTargetMb.Minimum = 1.0m;
            _stpDiscordTargetMb.Maximum = 500.0m;
            _stpDiscordTargetMb.Increment = 0.5m;
            _stpDiscordTargetMb.DecimalPlaces = 1;
            _stpDiscordTargetMb.Suffix = " MB";
            _stpDiscordTargetMb.ZeroLabel = "";
            _stpDiscordTargetMb.Value = (decimal)AppMeta.DefaultDiscordTargetMb;
            _stpDiscordTargetMb.Height = 36;
            _stpDiscordTargetMb.ValueChanged += OnAnySettingEdited;
            _settingsCard.Controls.Add(_stpDiscordTargetMb);

            _lblCookies = CreateFieldLabel("Default Browser Cookies");
            _settingsCard.Controls.Add(_lblCookies);

            _cmbCookies = new ModernDropdown();
            _cmbCookies.CornerRadius = 8;
            _cmbCookies.Height = 36;
            _cmbCookies.SetItems(CookieLabels, 0);
            _cmbCookies.SelectedIndexChanged += OnAnySettingEdited;
            _settingsCard.Controls.Add(_cmbCookies);

            _divEncodingToggle = CreateHairlineDivider();
            _settingsCard.Controls.Add(_divEncodingToggle);

            _rowHardwareEncoding = CreateToggleRow(
                "Hardware GPU Encoding (NVENC / AMF / QSV)",
                "Accelerate Discord compression and MP4 re-encodes on your GPU with automatic CPU fallback.");
            _settingsCard.Controls.Add(_rowHardwareEncoding.RowPanel);

            // Section 3: Automation & Tray
            _divAutomationTop = CreateHairlineDivider();
            _settingsCard.Controls.Add(_divAutomationTop);

            _lblSectionAutomation = CreateGroupHeader("Automation & Tray");
            _settingsCard.Controls.Add(_lblSectionAutomation);

            _rowSponsorBlock = CreateToggleRow(
                "SponsorBlock default",
                "Automatically skip sponsor segments on YouTube downloads by default.");

            _rowClipboardWatcher = CreateToggleRow(
                "Clipboard auto-detect",
                "Watch clipboard for supported media links and offer one-click loading.");

            _rowCopyOnComplete = CreateToggleRow(
                "Copy file on complete",
                "Copy completed media files to the Windows clipboard for instant pasting.");

            _rowOpenOnFinish = CreateToggleRow(
                "Open folder when queue finishes",
                "Open the download output folder once all queued jobs complete.");

            _rowMinimizeToTray = CreateToggleRow(
                "Minimize to tray",
                "Keep DropFetch running quietly in the taskbar notification area when minimized.");

            _rowTrayNotifications = CreateToggleRow(
                "Tray notifications",
                "Show desktop notifications when downloads finish or fail.");

            _automationRows = new ToggleRowEntry[]
            {
                _rowSponsorBlock,
                _rowClipboardWatcher,
                _rowCopyOnComplete,
                _rowOpenOnFinish,
                _rowMinimizeToTray,
                _rowTrayNotifications
            };

            _automationDividers = new Panel[_automationRows.Length - 1];
            for (int i = 0; i < _automationRows.Length; i++)
            {
                _settingsCard.Controls.Add(_automationRows[i].RowPanel);
                if (i < _automationDividers.Length)
                {
                    _automationDividers[i] = CreateHairlineDivider();
                    _settingsCard.Controls.Add(_automationDividers[i]);
                }
            }

            // Footer Actions
            _settingsDivider = CreateHairlineDivider();
            _settingsCard.Controls.Add(_settingsDivider);

            _btnSaveSettings = CreatePrimaryWhiteButton("Save Settings", "check", 150, 36);
            _btnSaveSettings.Click += OnSaveSettingsClicked;
            _settingsCard.Controls.Add(_btnSaveSettings);

            _btnResetDefaults = CreateOutlineButton("Reset Defaults", null, 128, 36);
            _btnResetDefaults.ForeColor = Theme.TextSecondary;
            _btnResetDefaults.Click += OnResetDefaultsClicked;
            _settingsCard.Controls.Add(_btnResetDefaults);

            _lblSaveFeedback = new Label();
            _lblSaveFeedback.Text = "";
            _lblSaveFeedback.Font = Theme.FontSmall;
            _lblSaveFeedback.ForeColor = Theme.Success;
            _lblSaveFeedback.BackColor = Theme.BgSurface;
            _lblSaveFeedback.UseMnemonic = false;
            _lblSaveFeedback.AutoSize = true;
            _settingsCard.Controls.Add(_lblSaveFeedback);
        }

        private DarkCardPanel CreateCardPanel()
        {
            DarkCardPanel card = new DarkCardPanel();
            card.CornerRadius = 12;
            card.CardColor = Theme.BgSurface;
            card.BackColor = Theme.BgSurface;
            card.BorderColor = Theme.BorderSubtle;
            card.ShowTopHighlight = true;
            return card;
        }

        private Panel CreateHairlineDivider()
        {
            Panel line = new Panel();
            line.BackColor = Theme.BorderSubtle;
            line.Height = 1;
            return line;
        }

        private AccentButton CreatePrimaryWhiteButton(string text, string iconKey, int width, int height)
        {
            AccentButton btn = new AccentButton();
            btn.Text = text;
            btn.IconKey = iconKey;
            btn.IsPrimaryWhite = true;
            btn.IsOutline = false;
            btn.BaseColor = Theme.CtaPrimary;
            btn.HoverColor = Theme.CtaPrimaryHover;
            btn.ForeColor = Theme.CtaPrimaryText;
            btn.CornerRadius = 8;
            btn.Size = new Size(width, height);
            btn.Font = Theme.FontBodyBold;
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private AccentButton CreateOutlineButton(string text, string iconKey, int width, int height)
        {
            AccentButton btn = new AccentButton();
            btn.Text = text;
            btn.IconKey = iconKey;
            btn.IsPrimaryWhite = false;
            btn.IsOutline = true;
            btn.BaseColor = Theme.BorderSubtle;
            btn.HoverColor = Theme.BorderStrong;
            btn.ForeColor = Theme.TextPrimary;
            btn.CornerRadius = 8;
            btn.Size = new Size(width, height);
            btn.Font = Theme.FontBody;
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private Label CreateGroupHeader(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = Theme.FontBodyBold;
            lbl.ForeColor = Theme.TextSecondary;
            lbl.BackColor = Theme.BgSurface;
            lbl.UseMnemonic = false;
            lbl.AutoSize = true;
            return lbl;
        }

        private Label CreateFieldLabel(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = Theme.FontSmall;
            lbl.ForeColor = Theme.TextSecondary;
            lbl.BackColor = Theme.BgSurface;
            lbl.UseMnemonic = false;
            lbl.AutoSize = true;
            return lbl;
        }

        private ToggleRowEntry CreateToggleRow(string title, string description)
        {
            ToggleRowEntry entry = new ToggleRowEntry();

            Panel row = new Panel();
            row.BackColor = Theme.BgSurface;
            row.Height = 54;
            row.Cursor = Cursors.Hand;

            Label lblTitle = new Label();
            lblTitle.Text = title;
            lblTitle.Font = Theme.FontBodyBold;
            lblTitle.ForeColor = Theme.TextPrimary;
            lblTitle.BackColor = Theme.BgSurface;
            lblTitle.UseMnemonic = false;
            lblTitle.Location = new Point(8, 8);
            lblTitle.Height = 19;
            lblTitle.AutoEllipsis = true;
            lblTitle.Cursor = Cursors.Hand;

            Label lblDesc = new Label();
            lblDesc.Text = description;
            lblDesc.Font = Theme.FontSmall;
            lblDesc.ForeColor = Theme.TextMuted;
            lblDesc.BackColor = Theme.BgSurface;
            lblDesc.UseMnemonic = false;
            lblDesc.Location = new Point(8, 28);
            lblDesc.Height = 18;
            lblDesc.AutoEllipsis = true;
            lblDesc.Cursor = Cursors.Hand;

            ToggleSwitch toggle = new ToggleSwitch();
            toggle.Text = "";
            toggle.Size = new Size(46, 24);
            toggle.Cursor = Cursors.Hand;
            toggle.CheckedChanged += OnAnySettingEdited;

            EventHandler toggleClick = delegate
            {
                toggle.Checked = !toggle.Checked;
            };
            row.Click += toggleClick;
            lblTitle.Click += toggleClick;
            lblDesc.Click += toggleClick;

            EventHandler onHoverEnter = delegate
            {
                if (row.BackColor != Theme.BgSurfaceAlt)
                {
                    row.BackColor = Theme.BgSurfaceAlt;
                    lblTitle.BackColor = Theme.BgSurfaceAlt;
                    lblDesc.BackColor = Theme.BgSurfaceAlt;
                    toggle.Invalidate();
                }
            };

            EventHandler onHoverLeave = delegate
            {
                if (!row.IsDisposed && row.IsHandleCreated)
                {
                    Point cursorPos = row.PointToClient(Cursor.Position);
                    if (!row.ClientRectangle.Contains(cursorPos) && row.BackColor != Theme.BgSurface)
                    {
                        row.BackColor = Theme.BgSurface;
                        lblTitle.BackColor = Theme.BgSurface;
                        lblDesc.BackColor = Theme.BgSurface;
                        toggle.Invalidate();
                    }
                }
            };

            row.MouseEnter += onHoverEnter;
            lblTitle.MouseEnter += onHoverEnter;
            lblDesc.MouseEnter += onHoverEnter;
            toggle.MouseEnter += onHoverEnter;

            row.MouseLeave += onHoverLeave;
            lblTitle.MouseLeave += onHoverLeave;
            lblDesc.MouseLeave += onHoverLeave;
            toggle.MouseLeave += onHoverLeave;

            row.Controls.Add(lblTitle);
            row.Controls.Add(lblDesc);
            row.Controls.Add(toggle);

            entry.RowPanel = row;
            entry.TitleLabel = lblTitle;
            entry.DescLabel = lblDesc;
            entry.Toggle = toggle;
            return entry;
        }

        private void OnAnySettingEdited(object sender, EventArgs e)
        {
            if (!_isPopulating && _lblSaveFeedback != null && _lblSaveFeedback.Text.Length > 0)
            {
                _lblSaveFeedback.Text = "";
            }
        }

        private void OnScrollPanelResize(object sender, EventArgs e)
        {
            LayoutContent();
        }

        private void LayoutContent()
        {
            if (_scrollPanel == null || _contentHost == null || _engineCard == null || _settingsCard == null)
            {
                return;
            }

            _scrollPanel.SuspendLayout();
            _contentHost.SuspendLayout();
            _engineCard.SuspendLayout();
            _settingsCard.SuspendLayout();

            int marginX = 28;
            int clientWidth = _scrollPanel.ClientSize.Width;
            int available = clientWidth - (marginX * 2);
            int cardWidth = Math.Max(580, Math.Min(960, available));
            int cardX = marginX;
            if (available > cardWidth)
            {
                cardX = marginX + ((available - cardWidth) / 2);
            }

            int innerPad = 24;
            int innerWidth = cardWidth - (innerPad * 2);

            int y = 22;
            _lblPageTitle.Location = new Point(cardX, y);
            y += 34;
            _lblPageSubtitle.Location = new Point(cardX, y);
            y += 28;

            // Layout Engine Manager Card
            int ey = 20;
            _lblEngineHeading.Location = new Point(innerPad, ey);
            _badgeEngineOverall.Location = new Point(cardWidth - innerPad - _badgeEngineOverall.Width, ey - 1);
            ey += 36;

            int tileGap = 12;
            int tileW1 = (innerWidth - tileGap) / 2;
            int tileW2 = innerWidth - tileGap - tileW1;

            LayoutEngineTile(_ytDlpTile, _badgeYtDlp, _lblYtDlpVersion, _lblYtDlpPath, innerPad, ey, tileW1);
            LayoutEngineTile(_ffmpegTile, _badgeFfmpeg, _lblFfmpegVersion, _lblFfmpegPath, innerPad + tileW1 + tileGap, ey, tileW2);
            ey += _ytDlpTile.Height + 16;

            int bx = innerPad;
            int btnRowY = ey;
            AccentButton[] engineButtons = new AccentButton[]
            {
                _btnInstallAll,
                _btnInstallYtDlp,
                _btnInstallFfmpeg,
                _btnOpenBin,
                _btnRecheck,
                _btnCancelInstall
            };

            for (int i = 0; i < engineButtons.Length; i++)
            {
                AccentButton btn = engineButtons[i];
                if (btn == _btnCancelInstall && !_isInstalling)
                {
                    continue;
                }
                if (bx > innerPad && bx + btn.Width > cardWidth - innerPad)
                {
                    btnRowY += 44;
                    bx = innerPad;
                }
                btn.Location = new Point(bx, btnRowY);
                bx += btn.Width + 10;
            }
            ey = btnRowY + 34 + 16;

            _engineProgress.Location = new Point(innerPad, ey);
            _engineProgress.Size = new Size(innerWidth, 8);
            ey += _engineProgress.Height + 10;

            _lblEngineStatus.Location = new Point(innerPad, ey);
            _lblEngineStatus.Width = innerWidth;
            ey += _lblEngineStatus.Height + 20;

            _engineCard.Location = new Point(cardX, y);
            _engineCard.Size = new Size(cardWidth, ey);
            y += _engineCard.Height + 18;

            // Layout Preferences Card
            int sy = 20;
            _lblSettingsHeading.Location = new Point(innerPad, sy);
            sy += 34;

            // Storage group
            _divStorageTop.Location = new Point(innerPad, sy);
            _divStorageTop.Width = innerWidth;
            sy += 16;

            _lblSectionStorage.Location = new Point(innerPad, sy);
            sy += 26;

            _lblOutputDir.Location = new Point(innerPad, sy);
            sy += 20;

            int outputButtonsWidth = _btnBrowseOutput.Width + 8 + _btnOpenOutput.Width;
            _txtOutputDir.Location = new Point(innerPad, sy);
            _txtOutputDir.Size = new Size(Math.Max(200, innerWidth - outputButtonsWidth - 10), 36);
            _btnBrowseOutput.Location = new Point(_txtOutputDir.Right + 10, sy);
            _btnOpenOutput.Location = new Point(_btnBrowseOutput.Right + 8, sy);
            sy += 36 + 16;

            _lblFilenameTemplate.Location = new Point(innerPad, sy);
            int labelPrefW = _lblFilenameTemplate.PreferredWidth;
            int hintPrefW = _lblFilenameHint.PreferredWidth;
            int hintX = Math.Max(innerPad + labelPrefW + 12, cardWidth - innerPad - hintPrefW);
            _lblFilenameHint.Location = new Point(hintX, sy);
            sy += 20;

            _txtFilenameTemplate.Location = new Point(innerPad, sy);
            _txtFilenameTemplate.Size = new Size(innerWidth, 36);
            sy += 36 + 14;

            _divStorageToggle.Location = new Point(innerPad, sy);
            _divStorageToggle.Width = innerWidth;
            sy += 4;

            LayoutToggleRow(_rowAutoSort, innerPad, sy, innerWidth);
            sy += _rowAutoSort.RowPanel.Height + 12;

            // Queue, Limits & Encoding group
            _divQueueTop.Location = new Point(innerPad, sy);
            _divQueueTop.Width = innerWidth;
            sy += 16;

            _lblSectionDownloads.Location = new Point(innerPad, sy);
            sy += 26;

            int colGap = 14;
            int col1Width = (innerWidth - colGap) / 2;
            int col2Width = innerWidth - colGap - col1Width;
            int col1X = innerPad;
            int col2X = col1X + col1Width + colGap;

            _lblMaxConcurrent.Location = new Point(col1X, sy);
            _lblSpeedLimit.Location = new Point(col2X, sy);
            sy += 20;

            _stpMaxConcurrent.Location = new Point(col1X, sy);
            _stpMaxConcurrent.Size = new Size(Math.Max(140, col1Width), 36);

            _stpSpeedLimit.Location = new Point(col2X, sy);
            _stpSpeedLimit.Size = new Size(Math.Max(140, col2Width), 36);
            sy += 36 + 14;

            _lblDiscordLimit.Location = new Point(col1X, sy);
            _lblCookies.Location = new Point(col2X, sy);
            sy += 20;

            _stpDiscordTargetMb.Location = new Point(col1X, sy);
            _stpDiscordTargetMb.Size = new Size(Math.Max(140, col1Width), 36);

            _cmbCookies.Location = new Point(col2X, sy);
            _cmbCookies.Size = new Size(Math.Max(140, col2Width), 36);
            sy += 36 + 14;

            _divEncodingToggle.Location = new Point(innerPad, sy);
            _divEncodingToggle.Width = innerWidth;
            sy += 4;

            LayoutToggleRow(_rowHardwareEncoding, innerPad, sy, innerWidth);
            sy += _rowHardwareEncoding.RowPanel.Height + 12;

            // Automation & Tray group
            _divAutomationTop.Location = new Point(innerPad, sy);
            _divAutomationTop.Width = innerWidth;
            sy += 16;

            _lblSectionAutomation.Location = new Point(innerPad, sy);
            sy += 24;

            for (int i = 0; i < _automationRows.Length; i++)
            {
                LayoutToggleRow(_automationRows[i], innerPad, sy, innerWidth);
                sy += _automationRows[i].RowPanel.Height;
                if (i < _automationDividers.Length)
                {
                    _automationDividers[i].Location = new Point(innerPad, sy);
                    _automationDividers[i].Width = innerWidth;
                    sy += 1;
                }
            }
            sy += 16;

            // Footer
            _settingsDivider.Location = new Point(innerPad, sy);
            _settingsDivider.Width = innerWidth;
            sy += 18;

            _btnSaveSettings.Location = new Point(innerPad, sy);
            _btnResetDefaults.Location = new Point(_btnSaveSettings.Right + 10, sy);
            _lblSaveFeedback.Location = new Point(_btnResetDefaults.Right + 14, sy + 10);
            sy += 36 + 22;

            _settingsCard.Location = new Point(cardX, y);
            _settingsCard.Size = new Size(cardWidth, sy);

            int totalHeight = y + sy + 28;
            int totalWidth = Math.Max(cardX + cardWidth + marginX, Math.Max(1, clientWidth));
            _contentHost.Size = new Size(totalWidth, totalHeight);

            _settingsCard.ResumeLayout(true);
            _engineCard.ResumeLayout(true);
            _contentHost.ResumeLayout(true);
            _scrollPanel.ResumeLayout(true);
        }

        private void LayoutEngineTile(
            DarkCardPanel tile,
            PillBadge badge,
            Label versionLabel,
            Label pathLabel,
            int x,
            int y,
            int width)
        {
            tile.Location = new Point(x, y);
            tile.Width = width;
            badge.Location = new Point(Math.Max(90, width - 14 - badge.Width), 12);
            versionLabel.Width = Math.Max(120, width - 28);
            pathLabel.Width = Math.Max(120, width - 28);
        }

        private void LayoutToggleRow(ToggleRowEntry entry, int x, int y, int width)
        {
            entry.RowPanel.Location = new Point(x, y);
            entry.RowPanel.Width = width;

            int toggleX = width - entry.Toggle.Width - 8;
            int toggleY = (entry.RowPanel.Height - entry.Toggle.Height) / 2;
            entry.Toggle.Location = new Point(toggleX, toggleY);

            int textWidth = Math.Max(160, toggleX - 20);
            entry.TitleLabel.Width = textWidth;
            entry.DescLabel.Width = textWidth;
        }

        private void PopulateSettings(AppSettings s)
        {
            if (s == null)
            {
                s = new AppSettings();
            }

            _isPopulating = true;
            try
            {
                _txtOutputDir.Text = s.OutputDirectory ?? "";
                _rowAutoSort.Toggle.Checked = s.AutoSortByPlatform;
                _txtFilenameTemplate.Text = s.FilenameTemplate ?? "";

                decimal concurrent = ClampDecimal((decimal)s.MaxConcurrentDownloads, _stpMaxConcurrent.Minimum, _stpMaxConcurrent.Maximum);
                _stpMaxConcurrent.Value = concurrent;

                decimal speedLimit = ClampDecimal((decimal)s.SpeedLimitMBps, _stpSpeedLimit.Minimum, _stpSpeedLimit.Maximum);
                _stpSpeedLimit.Value = speedLimit;

                double rawDiscordMb = (double.IsNaN(s.DefaultDiscordTargetMb) || double.IsInfinity(s.DefaultDiscordTargetMb) || s.DefaultDiscordTargetMb <= 0.0)
                    ? AppMeta.DefaultDiscordTargetMb
                    : s.DefaultDiscordTargetMb;
                decimal discordLimit = ClampDecimal((decimal)rawDiscordMb, _stpDiscordTargetMb.Minimum, _stpDiscordTargetMb.Maximum);
                _stpDiscordTargetMb.Value = discordLimit;

                SelectCookieSource(s.DefaultCookies);
                _rowHardwareEncoding.Toggle.Checked = s.PreferHardwareEncoding;
                _rowSponsorBlock.Toggle.Checked = s.DefaultSponsorBlock;
                _rowClipboardWatcher.Toggle.Checked = s.ClipboardWatcherEnabled;
                _rowCopyOnComplete.Toggle.Checked = s.CopyFileOnComplete;
                _rowOpenOnFinish.Toggle.Checked = s.OpenFolderOnQueueFinish;
                _rowMinimizeToTray.Toggle.Checked = s.MinimizeToTray;
                _rowTrayNotifications.Toggle.Checked = s.TrayNotifications;
            }
            finally
            {
                _isPopulating = false;
            }
        }

        private AppSettings CollectSettingsFromUi()
        {
            AppSettings defaults = new AppSettings();
            AppSettings updated = _currentSettings != null ? _currentSettings.Clone() : new AppSettings();

            string outputDir = (_txtOutputDir.Text ?? "").Trim();
            if (outputDir.Length == 0)
            {
                outputDir = defaults.OutputDirectory;
                _txtOutputDir.Text = outputDir;
            }

            string template = (_txtFilenameTemplate.Text ?? "").Trim();
            if (template.Length == 0)
            {
                template = defaults.FilenameTemplate;
                _txtFilenameTemplate.Text = template;
            }

            updated.OutputDirectory = outputDir;
            updated.AutoSortByPlatform = _rowAutoSort.Toggle.Checked;
            updated.FilenameTemplate = template;
            updated.MaxConcurrentDownloads = (int)_stpMaxConcurrent.Value;
            updated.SpeedLimitMBps = (double)_stpSpeedLimit.Value;
            updated.DefaultDiscordTargetMb = (double)_stpDiscordTargetMb.Value;
            updated.DefaultCookies = GetSelectedCookieSource();
            updated.PreferHardwareEncoding = _rowHardwareEncoding.Toggle.Checked;
            updated.DefaultSponsorBlock = _rowSponsorBlock.Toggle.Checked;
            updated.ClipboardWatcherEnabled = _rowClipboardWatcher.Toggle.Checked;
            updated.CopyFileOnComplete = _rowCopyOnComplete.Toggle.Checked;
            updated.OpenFolderOnQueueFinish = _rowOpenOnFinish.Toggle.Checked;
            updated.MinimizeToTray = _rowMinimizeToTray.Toggle.Checked;
            updated.TrayNotifications = _rowTrayNotifications.Toggle.Checked;

            return updated;
        }

        private void SelectCookieSource(BrowserCookieSource source)
        {
            for (int i = 0; i < CookieSources.Length; i++)
            {
                if (CookieSources[i] == source)
                {
                    _cmbCookies.SelectedIndex = i;
                    return;
                }
            }

            _cmbCookies.SelectedIndex = 0;
        }

        private BrowserCookieSource GetSelectedCookieSource()
        {
            int idx = _cmbCookies.SelectedIndex;
            if (idx >= 0 && idx < CookieSources.Length)
            {
                return CookieSources[idx];
            }
            return BrowserCookieSource.None;
        }

        private static decimal ClampDecimal(decimal val, decimal min, decimal max)
        {
            if (val < min)
            {
                return min;
            }
            if (val > max)
            {
                return max;
            }
            return val;
        }

        private static string FormatTruncatedPath(string fullPath, int maxLen)
        {
            if (string.IsNullOrEmpty(fullPath))
            {
                return "Not detected";
            }

            if (fullPath.Length <= maxLen || maxLen < 12)
            {
                return fullPath;
            }

            int keepTail = Math.Max(8, (maxLen * 2) / 3);
            int keepHead = Math.Max(3, maxLen - keepTail - 3);
            if (keepHead + keepTail + 3 >= fullPath.Length)
            {
                return fullPath;
            }

            return fullPath.Substring(0, keepHead) + "..." + fullPath.Substring(fullPath.Length - keepTail);
        }

        private void ApplyEngineStatus(EngineStatus status, bool raiseEvent)
        {
            if (status == null || IsDisposed)
            {
                return;
            }

            if (status.HasYtDlp)
            {
                _badgeYtDlp.BadgeText = "Installed";
                _badgeYtDlp.BadgeColor = Theme.Success;
                string ver = string.IsNullOrEmpty(status.YtDlpVersion) ? "Detected" : status.YtDlpVersion;
                _lblYtDlpVersion.Text = string.Format("Version: {0}", ver);
                _lblYtDlpPath.Text = FormatTruncatedPath(status.YtDlpPath, 42);
                _btnInstallYtDlp.Text = "Update yt-dlp";
                if (_toolTip != null)
                {
                    _toolTip.SetToolTip(_lblYtDlpPath, status.YtDlpPath ?? "");
                }
            }
            else
            {
                _badgeYtDlp.BadgeText = "Missing";
                _badgeYtDlp.BadgeColor = Theme.Danger;
                _lblYtDlpVersion.Text = "Not installed";
                _lblYtDlpPath.Text = "Click Install All Missing below";
                _btnInstallYtDlp.Text = "Install yt-dlp";
                if (_toolTip != null)
                {
                    _toolTip.SetToolTip(_lblYtDlpPath, "");
                }
            }

            if (status.HasFfmpeg)
            {
                _badgeFfmpeg.BadgeText = "Installed";
                _badgeFfmpeg.BadgeColor = Theme.Success;
                string ver = string.IsNullOrEmpty(status.FfmpegVersion) ? "Detected" : status.FfmpegVersion;
                _lblFfmpegVersion.Text = string.Format("Version: {0}", ver);
                _lblFfmpegPath.Text = FormatTruncatedPath(status.FfmpegPath, 42);
                if (_toolTip != null)
                {
                    _toolTip.SetToolTip(_lblFfmpegPath, status.FfmpegPath ?? "");
                }
            }
            else
            {
                _badgeFfmpeg.BadgeText = "Missing";
                _badgeFfmpeg.BadgeColor = Theme.Warning;
                _lblFfmpegVersion.Text = "Not installed";
                _lblFfmpegPath.Text = "Required for HD merge, audio & studio";
                if (_toolTip != null)
                {
                    _toolTip.SetToolTip(_lblFfmpegPath, "");
                }
            }

            if (status.IsReady)
            {
                _badgeEngineOverall.BadgeText = "Ready";
                _badgeEngineOverall.BadgeColor = Theme.Success;
                _btnInstallAll.Text = "Update Engines";
                _btnInstallAll.IconKey = "retry";
                if (!_isInstalling)
                {
                    _engineProgress.Value = 100;
                    _engineProgress.FillColor = Theme.Success;
                    _engineProgress.OverlayText = "";
                    _lblEngineStatus.Text = "All media engines are installed and ready.";
                    _lblEngineStatus.ForeColor = Theme.TextSecondary;
                }
            }
            else
            {
                _badgeEngineOverall.BadgeText = "Setup Needed";
                _badgeEngineOverall.BadgeColor = Theme.Warning;
                _btnInstallAll.Text = "Install All Missing";
                _btnInstallAll.IconKey = "download";
                if (!_isInstalling)
                {
                    _engineProgress.Value = (status.HasYtDlp || status.HasFfmpeg) ? 50 : 0;
                    _engineProgress.FillColor = Theme.Warning;
                    _engineProgress.OverlayText = "";
                    _lblEngineStatus.Text = "Click Install All Missing above to set up yt-dlp and FFmpeg in one click.";
                    _lblEngineStatus.ForeColor = Theme.Warning;
                }
            }

            _badgeYtDlp.Invalidate();
            _badgeFfmpeg.Invalidate();
            _badgeEngineOverall.Invalidate();
            _engineProgress.Invalidate();

            if (raiseEvent)
            {
                Action<EngineStatus> handler = EngineStatusChanged;
                if (handler != null)
                {
                    handler(status);
                }
            }
        }

        private void SetInstallingState(bool installing, string initialMessage)
        {
            _isInstalling = installing;
            _btnInstallAll.Enabled = !installing;
            _btnInstallYtDlp.Enabled = !installing;
            _btnInstallFfmpeg.Enabled = !installing;
            _btnRecheck.Enabled = !installing;
            _btnCancelInstall.Visible = installing;
            _btnCancelInstall.Enabled = installing;
            LayoutContent();

            if (installing)
            {
                _engineProgress.Value = 0;
                _engineProgress.FillColor = Theme.Accent;
                _engineProgress.OverlayText = "";
                _lblEngineStatus.Text = initialMessage;
                _lblEngineStatus.ForeColor = Theme.TextPrimary;
            }
        }

        private void HandleInstallProgress(EngineProgressEventArgs args)
        {
            if (args == null)
            {
                return;
            }

            SafeUiInvoke(delegate
            {
                double pct = args.Percent;
                if (pct < 0)
                {
                    pct = 0;
                }
                if (pct > 100)
                {
                    pct = 100;
                }

                _engineProgress.Value = pct;
                _engineProgress.FillColor = Theme.Accent;
                _engineProgress.OverlayText = "";

                string comp = string.IsNullOrEmpty(args.Component) ? "Engine" : args.Component;
                if (!string.IsNullOrEmpty(args.Message))
                {
                    _lblEngineStatus.Text = string.Format("{0} ({1:0}%) - {2}", comp, pct, args.Message);
                }
                else
                {
                    _lblEngineStatus.Text = string.Format("Installing {0} ({1:0}%)...", comp, pct);
                }
                _lblEngineStatus.ForeColor = Theme.TextPrimary;
            });
        }

        private void HandleInstallCompleted(string componentName, bool ok, string message)
        {
            SafeUiInvoke(delegate
            {
                SetInstallingState(false, "");

                if (ok)
                {
                    _engineProgress.Value = 100;
                    _engineProgress.FillColor = Theme.Success;
                    _engineProgress.OverlayText = "";
                    _lblEngineStatus.Text = string.IsNullOrEmpty(message)
                        ? string.Format("{0} installed successfully.", componentName)
                        : message;
                    _lblEngineStatus.ForeColor = Theme.Success;
                    RaiseStatusNotification(string.Format("{0} ready.", componentName));
                }
                else
                {
                    _engineProgress.Value = 0;
                    _engineProgress.FillColor = Theme.Danger;
                    _engineProgress.OverlayText = "";
                    _lblEngineStatus.Text = string.IsNullOrEmpty(message)
                        ? string.Format("{0} installation failed.", componentName)
                        : message;
                    _lblEngineStatus.ForeColor = Theme.Danger;
                    RaiseStatusNotification(string.Format("{0} install failed: {1}", componentName, _lblEngineStatus.Text));
                }

                RefreshEngineStatus();
            });
        }

        private void OnInstallAllClicked(object sender, EventArgs e)
        {
            if (_engineManager == null || _isInstalling)
            {
                return;
            }

            bool ready = false;
            lock (_statusLock)
            {
                if (_lastEngineStatus != null && _lastEngineStatus.IsReady)
                {
                    ready = true;
                }
            }

            string initialMessage = ready
                ? "Updating media engines..."
                : "Installing missing media engines (yt-dlp + FFmpeg)...";
            SetInstallingState(true, initialMessage);
            RaiseStatusNotification(ready ? "Updating media engines..." : "Installing missing media engines...");

            _engineManager.InstallAllEnginesAsync(
                HandleInstallProgress,
                delegate(bool ok, string msg)
                {
                    HandleInstallCompleted("Media Engines", ok, msg);
                });
        }

        private void OnInstallYtDlpClicked(object sender, EventArgs e)
        {
            if (_engineManager == null || _isInstalling)
            {
                return;
            }

            SetInstallingState(true, "Downloading latest yt-dlp release...");
            RaiseStatusNotification("Installing / updating yt-dlp...");

            _engineManager.InstallOrUpdateYtDlpAsync(
                HandleInstallProgress,
                delegate(bool ok, string msg)
                {
                    HandleInstallCompleted("yt-dlp", ok, msg);
                });
        }

        private void OnInstallFfmpegClicked(object sender, EventArgs e)
        {
            if (_engineManager == null || _isInstalling)
            {
                return;
            }

            SetInstallingState(true, "Downloading FFmpeg package...");
            RaiseStatusNotification("Installing FFmpeg...");

            _engineManager.InstallFfmpegAsync(
                HandleInstallProgress,
                delegate(bool ok, string msg)
                {
                    HandleInstallCompleted("FFmpeg", ok, msg);
                });
        }

        private void OnCancelInstallClicked(object sender, EventArgs e)
        {
            if (_engineManager == null || !_isInstalling)
            {
                return;
            }

            _lblEngineStatus.Text = "Cancelling engine installation...";
            _lblEngineStatus.ForeColor = Theme.Warning;
            _btnCancelInstall.Enabled = false;
            _engineManager.CancelActiveInstall();
        }

        private void OnOpenBinFolderClicked(object sender, EventArgs e)
        {
            if (_engineManager == null)
            {
                return;
            }

            OpenDirectoryInExplorer(_engineManager.BinDirectory);
        }

        private void OnRecheckClicked(object sender, EventArgs e)
        {
            RefreshEngineStatus();
            RaiseStatusNotification("Rechecking engine binaries...");
        }

        private void OnBrowseOutputClicked(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Select default download output folder";
                dlg.ShowNewFolderButton = true;

                string current = (_txtOutputDir.Text ?? "").Trim();
                if (current.Length > 0 && Directory.Exists(current))
                {
                    dlg.SelectedPath = current;
                }

                if (dlg.ShowDialog(FindForm()) == DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    _txtOutputDir.Text = dlg.SelectedPath;
                }
            }
        }

        private void OnOpenOutputClicked(object sender, EventArgs e)
        {
            string dir = (_txtOutputDir.Text ?? "").Trim();
            if (dir.Length == 0)
            {
                dir = new AppSettings().OutputDirectory;
            }
            OpenDirectoryInExplorer(dir);
        }

        private void OnSaveSettingsClicked(object sender, EventArgs e)
        {
            AppSettings updated = CollectSettingsFromUi();

            try
            {
                if (_settingsStore != null)
                {
                    _settingsStore.SaveSettings(updated);
                }

                _currentSettings = updated.Clone();
                _lblSaveFeedback.Text = string.Format("Saved at {0}", DateTime.Now.ToString("HH:mm:ss"));
                _lblSaveFeedback.ForeColor = Theme.Success;

                Action<AppSettings> handler = SettingsSaved;
                if (handler != null)
                {
                    handler(updated.Clone());
                }

                RaiseStatusNotification("Settings saved.");
            }
            catch (Exception ex)
            {
                _lblSaveFeedback.Text = string.Format("Save failed: {0}", ex.Message);
                _lblSaveFeedback.ForeColor = Theme.Danger;
                RaiseStatusNotification(string.Format("Failed to save settings: {0}", ex.Message));
            }
        }

        private void OnResetDefaultsClicked(object sender, EventArgs e)
        {
            AppSettings defaults = new AppSettings();
            if (_currentSettings != null && !string.IsNullOrEmpty(_currentSettings.LastPresetId))
            {
                defaults.LastPresetId = _currentSettings.LastPresetId;
            }

            PopulateSettings(defaults);

            try
            {
                if (_settingsStore != null)
                {
                    _settingsStore.SaveSettings(defaults);
                }

                _currentSettings = defaults.Clone();
                _lblSaveFeedback.Text = "Defaults restored and saved.";
                _lblSaveFeedback.ForeColor = Theme.TextSecondary;

                Action<AppSettings> handler = SettingsSaved;
                if (handler != null)
                {
                    handler(defaults.Clone());
                }

                RaiseStatusNotification("Settings reset to defaults.");
            }
            catch (Exception ex)
            {
                _lblSaveFeedback.Text = string.Format("Reset failed: {0}", ex.Message);
                _lblSaveFeedback.ForeColor = Theme.Danger;
            }
        }

        private void OpenDirectoryInExplorer(string dir)
        {
            if (string.IsNullOrEmpty(dir))
            {
                return;
            }

            try
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = dir;
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                RaiseStatusNotification(string.Format("Could not open folder: {0}", ex.Message));
            }
        }

        private void RaiseStatusNotification(string message)
        {
            Action<string> handler = StatusNotification;
            if (handler != null)
            {
                handler(message);
            }
        }

        private void SafeUiInvoke(Action action)
        {
            if (action == null || IsDisposed || Disposing)
            {
                return;
            }

            if (!IsHandleCreated)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(action);
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            }
            else
            {
                action();
            }
        }
    }
}
