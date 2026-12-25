using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using DropFetch.Core;
using DropFetch.Services;

namespace DropFetch.UI
{
    public sealed class LocalToolsView : UserControl
    {
        private readonly LocalMediaService _mediaService;
        private readonly EngineManager _engineManager;
        private readonly ToolTip _toolTip;

        private Panel _scrollHost;
        private Panel _contentCanvas;

        // Header
        private Label _lblTitle;
        private Label _lblHeaderHint;

        // Slim missing-FFmpeg notice bar (38px)
        private DarkCardPanel _ffmpegBanner;
        private StatusDotControl _ffmpegDot;
        private Label _lblFfmpegWarn;
        private AccentButton _btnInstallFfmpeg;

        // Compact Drop Zone (96px) + Inline Selected-File Strip
        private DropZonePanel _dropZone;
        private AccentButton _btnBrowse;
        private DarkCardPanel _fileInfoStrip;
        private Label _lblFileName;
        private PillBadge _badgeFileSize;
        private PillBadge _badgeDuration;
        private AccentButton _btnClearFile;

        // 3x2 Bento Grid of Tool Cards
        private readonly List<ActionTileControl> _actionTiles;

        // Unified Parameters & Run Card
        private DarkCardPanel _paramsRunCard;
        private Label _lblTrimStart;
        private ModernInput _txtTrimStart;
        private Label _lblTrimEnd;
        private ModernInput _txtTrimEnd;

        private Label _lblTargetMb;
        private ModernStepper _stepperTargetMb;
        private ChipToggle _chipPreset195;
        private ChipToggle _chipPreset48;
        private ChipToggle _chipPreset95Nitro;
        private Label _lblEncoder;
        private ChipToggle _chipGpuAccel;

        private Label _lblGifFps;
        private ModernStepper _stepperGifFps;
        private Label _lblGifWidth;
        private ModernStepper _stepperGifWidth;

        private Label _lblOutputPath;
        private ModernInput _txtOutputPath;
        private AccentButton _btnSaveAs;

        private Panel _runDivider;
        private AccentButton _btnRun;
        private AccentButton _btnCancel;
        private AccentButton _btnOpenFile;
        private AccentButton _btnOpenFolder;
        private AccentButton _btnCopyDiscord;
        private ModernProgressBar _progressBar;
        private Label _lblStatus;
        private Label _lblProgressMeta;

        // State
        private string _selectedFilePath;
        private long _selectedFileSize;
        private double _selectedDurationSeconds;
        private LocalToolAction _selectedAction;
        private string _lastOutputPath;
        private bool _userEditedOutputPath;
        private bool _suppressOutputChanged;
        private bool _suppressPresetSync;
        private bool _isRunning;
        private bool _hasCompletedOutput;
        private bool _ffmpegMissing;
        private int _probeGeneration;
        private int _engineCheckInFlight;

        public event Action<string> StatusNotification;
        public event Action OpenEngineSettingsRequested;

        public LocalToolsView(LocalMediaService mediaService, EngineManager engineManager)
        {
            if (mediaService == null)
            {
                throw new ArgumentNullException("mediaService");
            }

            if (engineManager == null)
            {
                throw new ArgumentNullException("engineManager");
            }

            _mediaService = mediaService;
            _engineManager = engineManager;
            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 350;
            _toolTip.ReshowDelay = 150;
            _toolTip.AutoPopDelay = 6000;

            _actionTiles = new List<ActionTileControl>();

            _selectedFilePath = string.Empty;
            _selectedFileSize = 0;
            _selectedDurationSeconds = 0.0;
            _selectedAction = LocalToolAction.Discord20Mb;
            _lastOutputPath = string.Empty;
            _userEditedOutputPath = false;
            _suppressOutputChanged = false;
            _suppressPresetSync = false;
            _isRunning = false;
            _hasCompletedOutput = false;
            _ffmpegMissing = false;
            _probeGeneration = 0;
            _engineCheckInFlight = 0;

            DoubleBuffered = true;
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBody;
            AllowDrop = true;

            BuildUi();
            WireEvents();
            SelectAction(LocalToolAction.Discord20Mb);
            UpdateFileInfoDisplay();
            UpdateActionButtonsState();
            LayoutContent();
        }

        private void BuildUi()
        {
            _scrollHost = new Panel();
            _scrollHost.Dock = DockStyle.Fill;
            _scrollHost.AutoScroll = true;
            _scrollHost.BackColor = Theme.BgWindow;
            _scrollHost.AllowDrop = true;
            ControlStyler.StylePanelScroll(_scrollHost);

            _contentCanvas = new Panel();
            _contentCanvas.BackColor = Theme.BgWindow;
            _contentCanvas.Location = new Point(0, 0);
            _contentCanvas.AllowDrop = true;

            // Header
            _lblTitle = new Label();
            _lblTitle.Text = "Local Clip Studio";
            _lblTitle.Font = Theme.FontTitle;
            _lblTitle.ForeColor = Theme.TextPrimary;
            _lblTitle.BackColor = Theme.BgWindow;
            _lblTitle.UseMnemonic = false;
            _lblTitle.AutoSize = true;

            _lblHeaderHint = new Label();
            _lblHeaderHint.Text = "Offline FFmpeg processing";
            _lblHeaderHint.Font = Theme.FontSmall;
            _lblHeaderHint.ForeColor = Theme.TextMuted;
            _lblHeaderHint.BackColor = Theme.BgWindow;
            _lblHeaderHint.UseMnemonic = false;
            _lblHeaderHint.AutoSize = true;

            // Slim 38px missing-FFmpeg notice bar
            Color bannerFill = Color.FromArgb(24, 20, 15);
            Color bannerBorder = Color.FromArgb(68, 52, 24);

            _ffmpegBanner = new DarkCardPanel();
            _ffmpegBanner.CornerRadius = 9;
            _ffmpegBanner.CardColor = bannerFill;
            _ffmpegBanner.BorderColor = bannerBorder;
            _ffmpegBanner.ShowTopHighlight = false;
            _ffmpegBanner.Visible = false;

            _ffmpegDot = new StatusDotControl();
            _ffmpegDot.DotColor = Theme.Warning;
            _ffmpegDot.BackColor = bannerFill;
            _ffmpegDot.Size = new Size(10, 10);

            _lblFfmpegWarn = new Label();
            _lblFfmpegWarn.Text = "FFmpeg is not installed yet \u2014 required for local clip tools.";
            _lblFfmpegWarn.Font = Theme.FontSmall;
            _lblFfmpegWarn.ForeColor = Theme.TextSecondary;
            _lblFfmpegWarn.BackColor = bannerFill;
            _lblFfmpegWarn.UseMnemonic = false;
            _lblFfmpegWarn.AutoEllipsis = true;
            _lblFfmpegWarn.TextAlign = ContentAlignment.MiddleLeft;

            _btnInstallFfmpeg = new AccentButton();
            _btnInstallFfmpeg.Text = "Open Engine Settings";
            _btnInstallFfmpeg.IconKey = "settings";
            _btnInstallFfmpeg.BaseColor = Theme.BorderStrong;
            _btnInstallFfmpeg.HoverColor = Theme.Warning;
            _btnInstallFfmpeg.ForeColor = Theme.TextPrimary;
            _btnInstallFfmpeg.CornerRadius = 6;
            _btnInstallFfmpeg.IsOutline = true;
            _btnInstallFfmpeg.Font = Theme.FontSmall;
            _btnInstallFfmpeg.Size = new Size(166, 26);

            _ffmpegBanner.Controls.Add(_ffmpegDot);
            _ffmpegBanner.Controls.Add(_lblFfmpegWarn);
            _ffmpegBanner.Controls.Add(_btnInstallFfmpeg);

            // Compact 96px Drag & Drop Zone
            _dropZone = new DropZonePanel();
            _dropZone.AllowDrop = true;
            _dropZone.Cursor = Cursors.Hand;

            _btnBrowse = new AccentButton();
            _btnBrowse.Text = "Browse File";
            _btnBrowse.IconKey = "folder";
            _btnBrowse.BaseColor = Theme.BorderStrong;
            _btnBrowse.HoverColor = Theme.BorderFocus;
            _btnBrowse.ForeColor = Theme.TextPrimary;
            _btnBrowse.CornerRadius = 7;
            _btnBrowse.IsOutline = true;
            _btnBrowse.Font = Theme.FontSmall;
            _btnBrowse.Size = new Size(118, 32);
            _dropZone.Controls.Add(_btnBrowse);

            // Compact inline selected-file strip (shown when loaded)
            _fileInfoStrip = new DarkCardPanel();
            _fileInfoStrip.CornerRadius = 9;
            _fileInfoStrip.CardColor = Theme.BgSurface;
            _fileInfoStrip.BorderColor = Theme.BorderSubtle;
            _fileInfoStrip.ShowTopHighlight = true;
            _fileInfoStrip.AllowDrop = true;
            _fileInfoStrip.Visible = false;

            _lblFileName = new Label();
            _lblFileName.Font = Theme.FontBodyBold;
            _lblFileName.ForeColor = Theme.TextPrimary;
            _lblFileName.BackColor = Theme.BgSurface;
            _lblFileName.UseMnemonic = false;
            _lblFileName.AutoEllipsis = true;
            _lblFileName.TextAlign = ContentAlignment.MiddleLeft;
            _lblFileName.Text = string.Empty;

            _badgeFileSize = new PillBadge();
            _badgeFileSize.BadgeColor = Theme.TextSecondary;
            _badgeFileSize.BadgeText = "--";
            _badgeFileSize.ShowDot = false;
            _badgeFileSize.Size = new Size(80, 22);

            _badgeDuration = new PillBadge();
            _badgeDuration.BadgeColor = Theme.Accent;
            _badgeDuration.BadgeText = "--:--";
            _badgeDuration.ShowDot = true;
            _badgeDuration.Size = new Size(92, 22);

            _btnClearFile = new AccentButton();
            _btnClearFile.Text = "Clear";
            _btnClearFile.IconKey = "cancel";
            _btnClearFile.BaseColor = Theme.BorderStrong;
            _btnClearFile.HoverColor = Theme.Danger;
            _btnClearFile.ForeColor = Theme.TextSecondary;
            _btnClearFile.CornerRadius = 6;
            _btnClearFile.IsOutline = true;
            _btnClearFile.Font = Theme.FontSmall;
            _btnClearFile.Size = new Size(74, 24);

            _fileInfoStrip.Controls.Add(_lblFileName);
            _fileInfoStrip.Controls.Add(_badgeFileSize);
            _fileInfoStrip.Controls.Add(_badgeDuration);
            _fileInfoStrip.Controls.Add(_btnClearFile);

            // 3x2 Bento Grid of Tool Cards directly on obsidian canvas
            AddActionTile(
                LocalToolAction.Discord20Mb,
                "Discord 20MB",
                "MP4",
                "Smart bitrate fit under Discord 20MB cap",
                Color.FromArgb(0x81, 0x8C, 0xF8));

            AddActionTile(
                LocalToolAction.LosslessTrim,
                "Lossless Trim",
                "COPY",
                "Instant stream cut with zero quality loss",
                Theme.Success);

            AddActionTile(
                LocalToolAction.ExtractMp3,
                "Extract MP3",
                "320K",
                "High-bitrate MP3 audio extraction",
                Color.FromArgb(0xEC, 0x48, 0x99));

            AddActionTile(
                LocalToolAction.ExtractWav,
                "Extract WAV",
                "PCM",
                "Uncompressed 16-bit studio WAV track",
                Color.FromArgb(0x14, 0xB8, 0xA6));

            AddActionTile(
                LocalToolAction.ConvertMp4,
                "Convert MP4",
                "H.264",
                "Universal H.264 + AAC with faststart",
                Theme.Accent);

            AddActionTile(
                LocalToolAction.MakeGif,
                "Make GIF",
                "GIF",
                "Palette-optimized crisp looping GIF",
                Theme.Warning);

            // Unified Parameters & Run Card
            _paramsRunCard = new DarkCardPanel();
            _paramsRunCard.CornerRadius = 11;
            _paramsRunCard.CardColor = Theme.BgSurface;
            _paramsRunCard.BorderColor = Theme.BorderSubtle;
            _paramsRunCard.ShowTopHighlight = true;

            _lblTrimStart = CreateCardLabel("Trim Start");
            _txtTrimStart = new ModernInput();
            _txtTrimStart.Placeholder = "00:00 (optional)";
            _txtTrimStart.InputFont = Theme.FontMono;
            _txtTrimStart.CornerRadius = 8;

            _lblTrimEnd = CreateCardLabel("Trim End");
            _txtTrimEnd = new ModernInput();
            _txtTrimEnd.Placeholder = "Full clip";
            _txtTrimEnd.InputFont = Theme.FontMono;
            _txtTrimEnd.CornerRadius = 8;

            // Discord target MB stepper + quick ChipToggle presets + GPU acceleration toggle
            _lblTargetMb = CreateCardLabel("Target Size");
            _stepperTargetMb = new ModernStepper();
            _stepperTargetMb.Minimum = 1.0m;
            _stepperTargetMb.Maximum = 500.0m;
            _stepperTargetMb.Increment = 0.5m;
            _stepperTargetMb.DecimalPlaces = 1;
            _stepperTargetMb.Suffix = " MB";
            _stepperTargetMb.Value = 19.5m;
            _stepperTargetMb.Size = new Size(134, 34);

            _chipPreset195 = CreatePresetChip("19.5 MB", true);
            _chipPreset48 = CreatePresetChip("48 MB", false);
            _chipPreset95Nitro = CreatePresetChip("95 MB", false);

            _lblEncoder = CreateCardLabel("Encoder");
            _chipGpuAccel = new ChipToggle();
            _chipGpuAccel.LabelText = "GPU Accel";
            _chipGpuAccel.ActiveAccent = Theme.Success;
            _chipGpuAccel.ShowCheckDot = true;
            _chipGpuAccel.Checked = true;
            _chipGpuAccel.Size = new Size(104, 28);
            _toolTip.SetToolTip(_chipGpuAccel, "Use hardware H.264 GPU encoding (NVENC / AMF / QSV) when available, with automatic CPU fallback");

            // GIF FPS & Width steppers
            _lblGifFps = CreateCardLabel("GIF FPS");
            _stepperGifFps = new ModernStepper();
            _stepperGifFps.Minimum = 5m;
            _stepperGifFps.Maximum = 30m;
            _stepperGifFps.Increment = 1m;
            _stepperGifFps.DecimalPlaces = 0;
            _stepperGifFps.Suffix = " fps";
            _stepperGifFps.Value = 15m;
            _stepperGifFps.Size = new Size(116, 34);

            _lblGifWidth = CreateCardLabel("Max Width");
            _stepperGifWidth = new ModernStepper();
            _stepperGifWidth.Minimum = 160m;
            _stepperGifWidth.Maximum = 1280m;
            _stepperGifWidth.Increment = 40m;
            _stepperGifWidth.DecimalPlaces = 0;
            _stepperGifWidth.Suffix = " px";
            _stepperGifWidth.Value = 480m;
            _stepperGifWidth.Size = new Size(128, 34);

            // Output path
            _lblOutputPath = CreateCardLabel("Output Path");
            _txtOutputPath = new ModernInput();
            _txtOutputPath.Placeholder = "Auto-generated next to input file...";
            _txtOutputPath.IconKey = "folder";
            _txtOutputPath.InputFont = Theme.FontMono;
            _txtOutputPath.CornerRadius = 8;

            _btnSaveAs = new AccentButton();
            _btnSaveAs.Text = "Save As";
            _btnSaveAs.BaseColor = Theme.BorderStrong;
            _btnSaveAs.HoverColor = Theme.BorderFocus;
            _btnSaveAs.ForeColor = Theme.TextPrimary;
            _btnSaveAs.CornerRadius = 8;
            _btnSaveAs.IsOutline = true;
            _btnSaveAs.Font = Theme.FontSmall;
            _btnSaveAs.Size = new Size(88, 34);

            // Hairline divider before Run row
            _runDivider = new Panel();
            _runDivider.BackColor = Theme.BorderSubtle;
            _runDivider.Height = 1;

            // Primary white Run Tool CTA + Cancel outline + post-completion pills
            _btnRun = new AccentButton();
            _btnRun.Text = "Run Tool";
            _btnRun.IconKey = "play";
            _btnRun.IsPrimaryWhite = true;
            _btnRun.IsOutline = false;
            _btnRun.BaseColor = Theme.CtaPrimary;
            _btnRun.HoverColor = Theme.CtaPrimaryHover;
            _btnRun.ForeColor = Theme.CtaPrimaryText;
            _btnRun.CornerRadius = 8;
            _btnRun.Font = Theme.FontBodyBold;
            _btnRun.Size = new Size(138, 36);

            _btnCancel = new AccentButton();
            _btnCancel.Text = "Cancel";
            _btnCancel.IconKey = "cancel";
            _btnCancel.BaseColor = Theme.BorderStrong;
            _btnCancel.HoverColor = Theme.Danger;
            _btnCancel.ForeColor = Theme.TextSecondary;
            _btnCancel.CornerRadius = 8;
            _btnCancel.IsOutline = true;
            _btnCancel.Font = Theme.FontSmall;
            _btnCancel.Size = new Size(92, 36);
            _btnCancel.Enabled = false;

            _btnOpenFile = new AccentButton();
            _btnOpenFile.Text = "Open File";
            _btnOpenFile.IconKey = "play";
            _btnOpenFile.BaseColor = Theme.BorderStrong;
            _btnOpenFile.HoverColor = Theme.BorderFocus;
            _btnOpenFile.ForeColor = Theme.TextPrimary;
            _btnOpenFile.CornerRadius = 7;
            _btnOpenFile.IsOutline = true;
            _btnOpenFile.Font = Theme.FontSmall;
            _btnOpenFile.Size = new Size(104, 32);
            _btnOpenFile.Visible = false;
            _toolTip.SetToolTip(_btnOpenFile, "Open output file in default media player");

            _btnOpenFolder = new AccentButton();
            _btnOpenFolder.Text = "Open Folder";
            _btnOpenFolder.IconKey = "folder";
            _btnOpenFolder.BaseColor = Theme.BorderStrong;
            _btnOpenFolder.HoverColor = Theme.BorderFocus;
            _btnOpenFolder.ForeColor = Theme.TextPrimary;
            _btnOpenFolder.CornerRadius = 7;
            _btnOpenFolder.IsOutline = true;
            _btnOpenFolder.Font = Theme.FontSmall;
            _btnOpenFolder.Size = new Size(118, 32);
            _btnOpenFolder.Visible = false;
            _toolTip.SetToolTip(_btnOpenFolder, "Reveal output file in Explorer");

            _btnCopyDiscord = new AccentButton();
            _btnCopyDiscord.Text = "Copy for Discord";
            _btnCopyDiscord.IconKey = "copy";
            _btnCopyDiscord.BaseColor = Theme.Success;
            _btnCopyDiscord.HoverColor = Theme.Success;
            _btnCopyDiscord.ForeColor = Theme.TextPrimary;
            _btnCopyDiscord.CornerRadius = 7;
            _btnCopyDiscord.IsOutline = true;
            _btnCopyDiscord.Font = Theme.FontSmall;
            _btnCopyDiscord.Size = new Size(146, 32);
            _btnCopyDiscord.Visible = false;
            _toolTip.SetToolTip(_btnCopyDiscord, "Copy output file to clipboard for Ctrl+V in Discord");

            // Sleek slim ModernProgressBar (empty OverlayText = clean minimal bar)
            _progressBar = new ModernProgressBar();
            _progressBar.Value = 0.0;
            _progressBar.FillColor = Theme.Accent;
            _progressBar.OverlayText = string.Empty;
            _progressBar.Height = 8;

            _lblStatus = new Label();
            _lblStatus.Text = "Drop a video or audio clip to begin.";
            _lblStatus.Font = Theme.FontSmall;
            _lblStatus.ForeColor = Theme.TextSecondary;
            _lblStatus.BackColor = Theme.BgSurface;
            _lblStatus.UseMnemonic = false;
            _lblStatus.AutoEllipsis = true;
            _lblStatus.TextAlign = ContentAlignment.MiddleLeft;

            _lblProgressMeta = new Label();
            _lblProgressMeta.Text = "Ready";
            _lblProgressMeta.Font = Theme.FontMono;
            _lblProgressMeta.ForeColor = Theme.TextMuted;
            _lblProgressMeta.BackColor = Theme.BgSurface;
            _lblProgressMeta.UseMnemonic = false;
            _lblProgressMeta.TextAlign = ContentAlignment.MiddleRight;

            _paramsRunCard.Controls.Add(_lblTrimStart);
            _paramsRunCard.Controls.Add(_txtTrimStart);
            _paramsRunCard.Controls.Add(_lblTrimEnd);
            _paramsRunCard.Controls.Add(_txtTrimEnd);
            _paramsRunCard.Controls.Add(_lblTargetMb);
            _paramsRunCard.Controls.Add(_stepperTargetMb);
            _paramsRunCard.Controls.Add(_chipPreset195);
            _paramsRunCard.Controls.Add(_chipPreset48);
            _paramsRunCard.Controls.Add(_chipPreset95Nitro);
            _paramsRunCard.Controls.Add(_lblEncoder);
            _paramsRunCard.Controls.Add(_chipGpuAccel);
            _paramsRunCard.Controls.Add(_lblGifFps);
            _paramsRunCard.Controls.Add(_stepperGifFps);
            _paramsRunCard.Controls.Add(_lblGifWidth);
            _paramsRunCard.Controls.Add(_stepperGifWidth);
            _paramsRunCard.Controls.Add(_lblOutputPath);
            _paramsRunCard.Controls.Add(_txtOutputPath);
            _paramsRunCard.Controls.Add(_btnSaveAs);
            _paramsRunCard.Controls.Add(_runDivider);
            _paramsRunCard.Controls.Add(_btnRun);
            _paramsRunCard.Controls.Add(_btnCancel);
            _paramsRunCard.Controls.Add(_btnOpenFile);
            _paramsRunCard.Controls.Add(_btnOpenFolder);
            _paramsRunCard.Controls.Add(_btnCopyDiscord);
            _paramsRunCard.Controls.Add(_progressBar);
            _paramsRunCard.Controls.Add(_lblStatus);
            _paramsRunCard.Controls.Add(_lblProgressMeta);

            // Assemble on content canvas
            _contentCanvas.Controls.Add(_lblTitle);
            _contentCanvas.Controls.Add(_lblHeaderHint);
            _contentCanvas.Controls.Add(_ffmpegBanner);
            _contentCanvas.Controls.Add(_dropZone);
            _contentCanvas.Controls.Add(_fileInfoStrip);

            for (int i = 0; i < _actionTiles.Count; i++)
            {
                _contentCanvas.Controls.Add(_actionTiles[i]);
            }

            _contentCanvas.Controls.Add(_paramsRunCard);

            _scrollHost.Controls.Add(_contentCanvas);
            Controls.Add(_scrollHost);
        }

        private void AddActionTile(
            LocalToolAction action,
            string title,
            string badge,
            string subtitle,
            Color tagColor)
        {
            ActionTileControl tile = new ActionTileControl(action, title, badge, subtitle, tagColor);
            tile.Click += delegate(object sender, EventArgs e)
            {
                if (!_isRunning)
                {
                    SelectAction(tile.ToolAction);
                }
            };
            _actionTiles.Add(tile);
        }

        private static Label CreateCardLabel(string text)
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

        private static ChipToggle CreatePresetChip(string label, bool isChecked)
        {
            ChipToggle chip = new ChipToggle();
            chip.LabelText = label;
            chip.ActiveAccent = Theme.Accent;
            chip.ShowCheckDot = true;
            chip.Checked = isChecked;
            chip.Size = new Size(92, 28);
            return chip;
        }

        private void WireEvents()
        {
            Resize += delegate(object sender, EventArgs e)
            {
                LayoutContent();
            };

            _scrollHost.Resize += delegate(object sender, EventArgs e)
            {
                LayoutContent();
            };

            VisibleChanged += delegate(object sender, EventArgs e)
            {
                if (Visible && IsHandleCreated)
                {
                    RefreshEngineBannerAsync();
                }
            };

            HandleCreated += delegate(object sender, EventArgs e)
            {
                if (Visible)
                {
                    RefreshEngineBannerAsync();
                }
            };

            // Drag & Drop across entire view
            WireDragEvents(this);
            WireDragEvents(_scrollHost);
            WireDragEvents(_contentCanvas);
            WireDragEvents(_dropZone);
            WireDragEvents(_fileInfoStrip);

            _dropZone.Click += delegate(object sender, EventArgs e)
            {
                if (!_isRunning)
                {
                    BrowseForInputFile();
                }
            };

            _btnBrowse.Click += delegate(object sender, EventArgs e)
            {
                if (!_isRunning)
                {
                    BrowseForInputFile();
                }
            };

            _btnClearFile.Click += delegate(object sender, EventArgs e)
            {
                if (!_isRunning)
                {
                    ClearSelectedFile();
                }
            };

            _btnInstallFfmpeg.Click += delegate(object sender, EventArgs e)
            {
                Action handler = OpenEngineSettingsRequested;
                if (handler != null)
                {
                    handler();
                }
            };

            _stepperTargetMb.ValueChanged += delegate(object sender, EventArgs e)
            {
                if (!_suppressPresetSync)
                {
                    SyncDiscordPresetChipsFromStepper();
                }
            };

            _chipPreset195.CheckedChanged += delegate(object sender, EventArgs e)
            {
                ApplyDiscordPresetChip(_chipPreset195, 19.5m);
            };

            _chipPreset48.CheckedChanged += delegate(object sender, EventArgs e)
            {
                ApplyDiscordPresetChip(_chipPreset48, 48.0m);
            };

            _chipPreset95Nitro.CheckedChanged += delegate(object sender, EventArgs e)
            {
                ApplyDiscordPresetChip(_chipPreset95Nitro, 95.0m);
            };

            _txtOutputPath.TextChanged += delegate(object sender, EventArgs e)
            {
                if (!_suppressOutputChanged)
                {
                    _userEditedOutputPath = true;
                }
            };

            _txtTrimStart.EnterPressed += OnInputEnterPressed;
            _txtTrimEnd.EnterPressed += OnInputEnterPressed;
            _txtOutputPath.EnterPressed += OnInputEnterPressed;

            _btnSaveAs.Click += delegate(object sender, EventArgs e)
            {
                if (!_isRunning)
                {
                    BrowseForOutputPath();
                }
            };

            _btnRun.Click += delegate(object sender, EventArgs e)
            {
                StartProcessing();
            };

            _btnCancel.Click += delegate(object sender, EventArgs e)
            {
                CancelProcessing();
            };

            _btnOpenFile.Click += delegate(object sender, EventArgs e)
            {
                OpenOutputFile();
            };

            _btnOpenFolder.Click += delegate(object sender, EventArgs e)
            {
                OpenOutputFolder();
            };

            _btnCopyDiscord.Click += delegate(object sender, EventArgs e)
            {
                CopyOutputForDiscord();
            };
        }

        private void OnInputEnterPressed(object sender, EventArgs e)
        {
            if (!_isRunning && !string.IsNullOrEmpty(_selectedFilePath) && File.Exists(_selectedFilePath))
            {
                StartProcessing();
            }
        }

        private void ApplyDiscordPresetChip(ChipToggle chosen, decimal targetMb)
        {
            if (_suppressPresetSync)
            {
                return;
            }

            _suppressPresetSync = true;
            try
            {
                _stepperTargetMb.Value = targetMb;
                _chipPreset195.Checked = (chosen == _chipPreset195);
                _chipPreset48.Checked = (chosen == _chipPreset48);
                _chipPreset95Nitro.Checked = (chosen == _chipPreset95Nitro);
            }
            finally
            {
                _suppressPresetSync = false;
            }
        }

        private void SyncDiscordPresetChipsFromStepper()
        {
            _suppressPresetSync = true;
            try
            {
                double val = (double)_stepperTargetMb.Value;
                _chipPreset195.Checked = Math.Abs(val - 19.5) < 0.05;
                _chipPreset48.Checked = Math.Abs(val - 48.0) < 0.05;
                _chipPreset95Nitro.Checked = Math.Abs(val - 95.0) < 0.05;
            }
            finally
            {
                _suppressPresetSync = false;
            }
        }

        private void WireDragEvents(Control ctrl)
        {
            ctrl.DragEnter += OnAnyDragEnter;
            ctrl.DragLeave += OnAnyDragLeave;
            ctrl.DragDrop += OnAnyDragDrop;
        }

        private void OnAnyDragEnter(object sender, DragEventArgs e)
        {
            if (_isRunning || e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.None;
                return;
            }

            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0 && File.Exists(files[0]))
            {
                e.Effect = DragDropEffects.Copy;
                _dropZone.IsDragHover = true;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void OnAnyDragLeave(object sender, EventArgs e)
        {
            _dropZone.IsDragHover = false;
        }

        private void OnAnyDragDrop(object sender, DragEventArgs e)
        {
            _dropZone.IsDragHover = false;

            if (_isRunning)
            {
                RaiseStatusNotification("Wait for the current operation to finish before dropping another file.");
                return;
            }

            if (e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return;
            }

            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0)
            {
                return;
            }

            for (int i = 0; i < files.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(files[i]) && File.Exists(files[i]))
                {
                    LoadInputFile(files[i]);
                    return;
                }
            }

            RaiseStatusNotification("Drop a media file (not a folder).");
        }

        private void BrowseForInputFile()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Select Video or Audio File";
                dlg.Filter =
                    "Media Files (*.mp4;*.mkv;*.mov;*.webm;*.avi;*.flv;*.m4v;*.ts;*.mp3;*.wav;*.m4a;*.flac;*.ogg;*.aac)|" +
                    "*.mp4;*.mkv;*.mov;*.webm;*.avi;*.flv;*.m4v;*.ts;*.mp3;*.wav;*.m4a;*.flac;*.ogg;*.aac|" +
                    "All Files (*.*)|*.*";
                dlg.Multiselect = false;

                if (!string.IsNullOrEmpty(_selectedFilePath))
                {
                    string dir = Path.GetDirectoryName(_selectedFilePath);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    {
                        dlg.InitialDirectory = dir;
                    }
                }

                if (dlg.ShowDialog(this) == DialogResult.OK && File.Exists(dlg.FileName))
                {
                    LoadInputFile(dlg.FileName);
                }
            }
        }

        private void BrowseForOutputPath()
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Choose Output File Path";

                string current = _txtOutputPath.Text != null ? _txtOutputPath.Text.Trim() : string.Empty;
                if (!string.IsNullOrEmpty(current))
                {
                    string dir = Path.GetDirectoryName(current);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    {
                        dlg.InitialDirectory = dir;
                    }

                    dlg.FileName = Path.GetFileName(current);
                }
                else if (!string.IsNullOrEmpty(_selectedFilePath))
                {
                    string suggested = _mediaService.SuggestOutputPath(_selectedFilePath, _selectedAction);
                    dlg.InitialDirectory = Path.GetDirectoryName(suggested);
                    dlg.FileName = Path.GetFileName(suggested);
                }

                string ext = GetExpectedExtension(_selectedAction, _selectedFilePath);
                string cleanExt = ext.TrimStart('.');
                dlg.DefaultExt = cleanExt;
                dlg.Filter = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} File (*.{1})|*.{1}|All Files (*.*)|*.*",
                    cleanExt.ToUpperInvariant(),
                    cleanExt);

                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.FileName))
                {
                    SetOutputPathText(dlg.FileName, true);
                }
            }
        }

        private void LoadInputFile(string filePath)
        {
            _selectedFilePath = filePath;
            _selectedDurationSeconds = 0.0;
            _selectedFileSize = 0;
            _userEditedOutputPath = false;
            _hasCompletedOutput = false;
            _lastOutputPath = string.Empty;

            try
            {
                FileInfo info = new FileInfo(filePath);
                if (info.Exists)
                {
                    _selectedFileSize = info.Length;
                }
            }
            catch
            {
                _selectedFileSize = 0;
            }

            SetOutputPathText(_mediaService.SuggestOutputPath(filePath, _selectedAction), false);
            UpdateFileInfoDisplay();
            UpdateActionButtonsState();

            _progressBar.Value = 0.0;
            _progressBar.FillColor = Theme.Accent;
            _lblStatus.ForeColor = Theme.TextSecondary;
            _lblStatus.Text = "Ready to run " + GetToolShortName(_selectedAction) + " on " + Path.GetFileName(filePath);
            _lblProgressMeta.ForeColor = Theme.TextMuted;
            _lblProgressMeta.Text = "Ready";

            LayoutContent();

            // Probe duration asynchronously so UI stays completely responsive.
            int token = Interlocked.Increment(ref _probeGeneration);
            _badgeDuration.BadgeText = "Probing...";
            _badgeDuration.Invalidate();

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                double probed = _mediaService.ProbeDurationSeconds(filePath);
                SafeUiInvoke(delegate()
                {
                    if (token != _probeGeneration)
                    {
                        return;
                    }

                    _selectedDurationSeconds = probed;
                    UpdateFileInfoDisplay();
                });
            });
        }

        private void ClearSelectedFile()
        {
            Interlocked.Increment(ref _probeGeneration);
            _selectedFilePath = string.Empty;
            _selectedFileSize = 0;
            _selectedDurationSeconds = 0.0;
            _userEditedOutputPath = false;
            _hasCompletedOutput = false;
            _lastOutputPath = string.Empty;

            SetOutputPathText(string.Empty, false);
            UpdateFileInfoDisplay();
            UpdateActionButtonsState();

            _progressBar.Value = 0.0;
            _progressBar.FillColor = Theme.Accent;
            _lblStatus.ForeColor = Theme.TextSecondary;
            _lblStatus.Text = "Drop a video or audio clip to begin.";
            _toolTip.SetToolTip(_lblStatus, string.Empty);
            _lblProgressMeta.ForeColor = Theme.TextMuted;
            _lblProgressMeta.Text = "Ready";

            LayoutContent();
        }

        private void SelectAction(LocalToolAction action)
        {
            _selectedAction = action;

            for (int i = 0; i < _actionTiles.Count; i++)
            {
                _actionTiles[i].IsSelected = (_actionTiles[i].ToolAction == action);
            }

            bool isDiscord = (action == LocalToolAction.Discord20Mb);
            bool isGif = (action == LocalToolAction.MakeGif);
            bool supportsGpu = (action == LocalToolAction.Discord20Mb || action == LocalToolAction.ConvertMp4);

            _lblTargetMb.Visible = isDiscord;
            _stepperTargetMb.Visible = isDiscord;
            _chipPreset195.Visible = isDiscord;
            _chipPreset48.Visible = isDiscord;
            _chipPreset95Nitro.Visible = isDiscord;

            _lblEncoder.Visible = supportsGpu;
            _chipGpuAccel.Visible = supportsGpu;

            _lblGifFps.Visible = isGif;
            _stepperGifFps.Visible = isGif;
            _lblGifWidth.Visible = isGif;
            _stepperGifWidth.Visible = isGif;

            if (action == LocalToolAction.LosslessTrim)
            {
                _lblTrimStart.Text = "Trim Start";
                _lblTrimEnd.Text = "Trim End";
                _txtTrimStart.Placeholder = "00:10";
                _txtTrimEnd.Placeholder = "00:45";
            }
            else
            {
                _lblTrimStart.Text = "Trim Start";
                _lblTrimEnd.Text = "Trim End";
                _txtTrimStart.Placeholder = "00:00 (optional)";
                _txtTrimEnd.Placeholder = "Full clip";
            }

            if (!string.IsNullOrEmpty(_selectedFilePath) && !_userEditedOutputPath)
            {
                SetOutputPathText(_mediaService.SuggestOutputPath(_selectedFilePath, action), false);
            }

            if (!string.IsNullOrEmpty(_selectedFilePath) && !_isRunning && !_hasCompletedOutput)
            {
                _lblStatus.ForeColor = Theme.TextSecondary;
                _lblStatus.Text = "Ready to run " + GetToolShortName(action) + " on " + Path.GetFileName(_selectedFilePath);
            }

            LayoutContent();
        }

        private void StartProcessing()
        {
            if (_isRunning || _mediaService.IsBusy)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(_selectedFilePath) || !File.Exists(_selectedFilePath))
            {
                SetErrorStatus("Select a valid input media file first.");
                return;
            }

            EngineStatus engine = _engineManager.Inspect();
            if (engine == null || !engine.HasFfmpeg)
            {
                _ffmpegMissing = true;
                _ffmpegBanner.Visible = true;
                LayoutContent();
                SetErrorStatus("FFmpeg is required. Click 'Open Engine Settings' above to install it.");
                return;
            }
            else if (_ffmpegMissing)
            {
                _ffmpegMissing = false;
                _ffmpegBanner.Visible = false;
                LayoutContent();
            }

            string trimStart = _txtTrimStart.Text != null ? _txtTrimStart.Text.Trim() : string.Empty;
            string trimEnd = _txtTrimEnd.Text != null ? _txtTrimEnd.Text.Trim() : string.Empty;

            if (_selectedAction == LocalToolAction.LosslessTrim &&
                string.IsNullOrEmpty(trimStart) &&
                string.IsNullOrEmpty(trimEnd))
            {
                SetErrorStatus("Enter a Trim Start and/or Trim End timestamp for Lossless Trim.");
                FocusInput(_txtTrimStart);
                return;
            }

            double startSec = 0.0;
            double endSec = 0.0;
            string err;

            if (!string.IsNullOrEmpty(trimStart))
            {
                if (!PlatformDetector.TryParseTimestamp(trimStart, out startSec, out err))
                {
                    SetErrorStatus("Invalid Trim Start: " + err);
                    FocusInput(_txtTrimStart);
                    return;
                }
            }

            if (!string.IsNullOrEmpty(trimEnd))
            {
                if (!PlatformDetector.TryParseTimestamp(trimEnd, out endSec, out err))
                {
                    SetErrorStatus("Invalid Trim End: " + err);
                    FocusInput(_txtTrimEnd);
                    return;
                }
            }

            if (!string.IsNullOrEmpty(trimStart) && !string.IsNullOrEmpty(trimEnd) && endSec <= startSec)
            {
                SetErrorStatus("Trim End must be greater than Trim Start.");
                FocusInput(_txtTrimEnd);
                return;
            }

            string outputPath = _txtOutputPath.Text != null ? _txtOutputPath.Text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(outputPath) ||
                (!_userEditedOutputPath && File.Exists(outputPath)))
            {
                outputPath = _mediaService.SuggestOutputPath(_selectedFilePath, _selectedAction);
                SetOutputPathText(outputPath, false);
            }

            long inputBytesSnapshot = _selectedFileSize;
            if (inputBytesSnapshot <= 0)
            {
                try
                {
                    FileInfo inputInfo = new FileInfo(_selectedFilePath);
                    if (inputInfo.Exists)
                    {
                        inputBytesSnapshot = inputInfo.Length;
                    }
                }
                catch
                {
                }
            }

            LocalToolRequest req = new LocalToolRequest();
            req.InputFilePath = _selectedFilePath;
            req.OutputFilePath = outputPath;
            req.Action = _selectedAction;
            req.TrimStart = trimStart;
            req.TrimEnd = trimEnd;
            req.TargetMaxMegabytes = (double)_stepperTargetMb.Value;
            req.PreferHardwareEncoding = _chipGpuAccel.Checked;
            req.GifFps = (int)_stepperGifFps.Value;
            req.GifWidth = (int)_stepperGifWidth.Value;

            _isRunning = true;
            _hasCompletedOutput = false;
            _progressBar.FillColor = Theme.Accent;
            _progressBar.Value = 0.0;
            _lblStatus.ForeColor = Theme.TextSecondary;
            _lblStatus.Text = "Starting FFmpeg...";
            _toolTip.SetToolTip(_lblStatus, string.Empty);
            _lblProgressMeta.ForeColor = Theme.TextSecondary;
            _lblProgressMeta.Text = "0%";
            UpdateActionButtonsState();
            LayoutContent();

            _mediaService.RunAsync(
                req,
                delegate(LocalToolProgress progress)
                {
                    SafeUiInvoke(delegate()
                    {
                        if (progress == null)
                        {
                            return;
                        }

                        _progressBar.Value = progress.Percent;
                        _lblProgressMeta.ForeColor = Theme.TextSecondary;
                        _lblProgressMeta.Text = progress.Percent > 0.0
                            ? string.Format(CultureInfo.InvariantCulture, "{0:0}%", progress.Percent)
                            : "Working";
                        _lblStatus.ForeColor = Theme.TextSecondary;
                        _lblStatus.Text = !string.IsNullOrEmpty(progress.StatusText)
                            ? progress.StatusText
                            : "Processing...";
                    });
                },
                delegate(bool ok, string resultPath, string errorMsg)
                {
                    SafeUiInvoke(delegate()
                    {
                        _isRunning = false;

                        if (ok && !string.IsNullOrEmpty(resultPath))
                        {
                            _lastOutputPath = resultPath;
                            _hasCompletedOutput = true;
                            _progressBar.FillColor = Theme.Success;
                            _progressBar.Value = 100.0;

                            long outBytes = 0;
                            try
                            {
                                FileInfo fi = new FileInfo(resultPath);
                                if (fi.Exists)
                                {
                                    outBytes = fi.Length;
                                }
                            }
                            catch
                            {
                            }

                            string fileName = Path.GetFileName(resultPath);
                            string completionSummary = BuildCompletionSummary(fileName, inputBytesSnapshot, outBytes);

                            _lblStatus.ForeColor = Theme.Success;
                            _lblStatus.Text = completionSummary;
                            _toolTip.SetToolTip(_lblStatus, completionSummary);

                            _lblProgressMeta.ForeColor = Theme.Success;
                            _lblProgressMeta.Text = "100%";

                            UpdateActionButtonsState();
                            LayoutContent();

                            RaiseStatusNotification(completionSummary);
                        }
                        else
                        {
                            _hasCompletedOutput = false;
                            bool cancelled = !string.IsNullOrEmpty(errorMsg) &&
                                errorMsg.IndexOf("cancel", StringComparison.OrdinalIgnoreCase) >= 0;

                            _progressBar.FillColor = cancelled ? Theme.Warning : Theme.Danger;
                            _lblProgressMeta.ForeColor = cancelled ? Theme.Warning : Theme.Danger;
                            _lblProgressMeta.Text = cancelled ? "Cancelled" : "Failed";
                            _lblStatus.ForeColor = cancelled ? Theme.Warning : Theme.Danger;
                            _lblStatus.Text = string.IsNullOrEmpty(errorMsg) ? "Processing failed." : errorMsg;

                            UpdateActionButtonsState();
                            LayoutContent();

                            RaiseStatusNotification(_lblStatus.Text);
                        }
                    });
                });
        }

        private void CancelProcessing()
        {
            if (!_isRunning)
            {
                return;
            }

            _lblStatus.ForeColor = Theme.Warning;
            _lblStatus.Text = "Cancelling...";
            _lblProgressMeta.ForeColor = Theme.Warning;
            _lblProgressMeta.Text = "Stopping";
            _btnCancel.Enabled = false;
            _mediaService.Cancel();
        }

        private void OpenOutputFile()
        {
            if (string.IsNullOrEmpty(_lastOutputPath) || !File.Exists(_lastOutputPath))
            {
                RaiseStatusNotification("Output file is no longer available.");
                return;
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(_lastOutputPath);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                RaiseStatusNotification("Could not open file: " + ex.Message);
            }
        }

        private void OpenOutputFolder()
        {
            if (string.IsNullOrEmpty(_lastOutputPath))
            {
                return;
            }

            try
            {
                if (File.Exists(_lastOutputPath))
                {
                    Process.Start("explorer.exe", "/select,\"" + _lastOutputPath + "\"");
                }
                else
                {
                    string dir = Path.GetDirectoryName(_lastOutputPath);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    {
                        Process.Start("explorer.exe", "\"" + dir + "\"");
                    }
                }
            }
            catch (Exception ex)
            {
                RaiseStatusNotification("Could not open folder: " + ex.Message);
            }
        }

        private void CopyOutputForDiscord()
        {
            if (string.IsNullOrEmpty(_lastOutputPath) || !File.Exists(_lastOutputPath))
            {
                RaiseStatusNotification("Output file is no longer available.");
                return;
            }

            bool copied = DownloadQueueManager.CopyFileToClipboard(_lastOutputPath);
            if (copied)
            {
                RaiseStatusNotification("Copied file to clipboard - press Ctrl+V in Discord to upload.");
            }
            else
            {
                RaiseStatusNotification("Failed to copy file to clipboard.");
            }
        }

        private void RefreshEngineBannerAsync()
        {
            if (Interlocked.CompareExchange(ref _engineCheckInFlight, 1, 0) != 0)
            {
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                EngineStatus status = null;
                try
                {
                    status = _engineManager.Inspect();
                }
                catch
                {
                    status = null;
                }
                finally
                {
                    Interlocked.Exchange(ref _engineCheckInFlight, 0);
                }

                bool missing = (status == null || !status.HasFfmpeg);
                SafeUiInvoke(delegate()
                {
                    if (_ffmpegMissing != missing)
                    {
                        _ffmpegMissing = missing;
                        _ffmpegBanner.Visible = missing;
                        LayoutContent();
                    }
                });
            });
        }

        private void UpdateFileInfoDisplay()
        {
            bool hasFile = !string.IsNullOrEmpty(_selectedFilePath);

            if (!hasFile)
            {
                _fileInfoStrip.Visible = false;
                _lblFileName.Text = string.Empty;
                _dropZone.HasFile = false;
                _dropZone.SelectedFileName = string.Empty;
            }
            else
            {
                string fileName = Path.GetFileName(_selectedFilePath);
                _lblFileName.Text = fileName;
                _toolTip.SetToolTip(_lblFileName, _selectedFilePath);

                _badgeFileSize.BadgeText = _selectedFileSize > 0
                    ? PlatformDetector.FormatBytes(_selectedFileSize)
                    : "0 B";
                _badgeFileSize.Invalidate();

                _badgeDuration.BadgeText = _selectedDurationSeconds > 0.0
                    ? PlatformDetector.FormatTimestamp(_selectedDurationSeconds)
                    : "--:--";
                _badgeDuration.Invalidate();

                _fileInfoStrip.Visible = true;
                _dropZone.HasFile = true;
                _dropZone.SelectedFileName = fileName;
            }

            LayoutFileInfoStrip();
        }

        private void UpdateActionButtonsState()
        {
            bool hasFile = !string.IsNullOrEmpty(_selectedFilePath) && File.Exists(_selectedFilePath);

            _btnRun.Enabled = !_isRunning && hasFile;
            _btnCancel.Enabled = _isRunning;
            _btnBrowse.Enabled = !_isRunning;
            _btnClearFile.Enabled = !_isRunning && hasFile;
            _btnSaveAs.Enabled = !_isRunning;
            _txtTrimStart.Enabled = !_isRunning;
            _txtTrimEnd.Enabled = !_isRunning;
            _txtOutputPath.Enabled = !_isRunning;
            _stepperTargetMb.Enabled = !_isRunning;
            _chipPreset195.Enabled = !_isRunning;
            _chipPreset48.Enabled = !_isRunning;
            _chipPreset95Nitro.Enabled = !_isRunning;
            _chipGpuAccel.Enabled = !_isRunning;
            _stepperGifFps.Enabled = !_isRunning;
            _stepperGifWidth.Enabled = !_isRunning;

            bool showCompletion = _hasCompletedOutput && !_isRunning && !string.IsNullOrEmpty(_lastOutputPath);
            _btnOpenFile.Visible = showCompletion;
            _btnOpenFolder.Visible = showCompletion;
            _btnCopyDiscord.Visible = showCompletion;

            for (int i = 0; i < _actionTiles.Count; i++)
            {
                _actionTiles[i].Enabled = !_isRunning;
            }
        }

        private void SetOutputPathText(string value, bool markUserEdited)
        {
            _suppressOutputChanged = true;
            try
            {
                _txtOutputPath.Text = value ?? string.Empty;
                _userEditedOutputPath = markUserEdited;
            }
            finally
            {
                _suppressOutputChanged = false;
            }
        }

        private void SetErrorStatus(string message)
        {
            _lblStatus.ForeColor = Theme.Danger;
            _lblStatus.Text = message;
            _lblProgressMeta.ForeColor = Theme.Danger;
            _lblProgressMeta.Text = "Error";
            RaiseStatusNotification(message);
        }

        private void RaiseStatusNotification(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            Action<string> handler = StatusNotification;
            if (handler != null)
            {
                handler(message);
            }
        }

        private static void FocusInput(ModernInput input)
        {
            if (input == null)
            {
                return;
            }

            if (input.InnerTextBox != null)
            {
                input.InnerTextBox.Focus();
            }
            else
            {
                input.Focus();
            }
        }

        private void LayoutContent()
        {
            if (_scrollHost == null || _contentCanvas == null)
            {
                return;
            }

            int padX = 24;
            int padTop = 18;
            int padBottom = 20;
            int available = _scrollHost.ClientSize.Width - (padX * 2);
            if (available < 540)
            {
                available = 540;
            }

            int y = padTop;

            // Header row
            _lblTitle.Location = new Point(padX, y);
            _lblHeaderHint.Location = new Point(
                padX + available - _lblHeaderHint.Width,
                y + Math.Max(0, (_lblTitle.Height - _lblHeaderHint.Height) / 2 + 2));
            y += Math.Max(28, _lblTitle.Height) + 12;

            // Slim 38px missing-FFmpeg notice bar
            if (_ffmpegBanner.Visible)
            {
                int bannerH = 38;
                _ffmpegBanner.SetBounds(padX, y, available, bannerH);
                _ffmpegDot.Location = new Point(14, (bannerH - _ffmpegDot.Height) / 2);
                _btnInstallFfmpeg.Location = new Point(available - _btnInstallFfmpeg.Width - 10, (bannerH - _btnInstallFfmpeg.Height) / 2);
                int warnX = _ffmpegDot.Right + 10;
                _lblFfmpegWarn.SetBounds(warnX, 0, Math.Max(100, _btnInstallFfmpeg.Left - warnX - 12), bannerH);
                y += bannerH + 12;
            }

            // Compact 96px Drag & Drop Zone
            int dropH = 96;
            _dropZone.SetBounds(padX, y, available, dropH);
            _btnBrowse.Location = new Point(available - _btnBrowse.Width - 18, (dropH - _btnBrowse.Height) / 2);
            y += dropH;

            // Compact inline selected-file strip when loaded
            if (_fileInfoStrip.Visible)
            {
                y += 8;
                _fileInfoStrip.SetBounds(padX, y, available, 38);
                LayoutFileInfoStrip();
                y += 38;
            }

            y += 14;

            // 3x2 Bento Grid of Tool Cards
            int cols = available >= 640 ? 3 : 2;
            int tileGap = 10;
            int tileW = (available - (tileGap * (cols - 1))) / cols;
            int tileH = 68;

            for (int i = 0; i < _actionTiles.Count; i++)
            {
                int row = i / cols;
                int col = i % cols;
                int tx = padX + (col * (tileW + tileGap));
                int ty = y + (row * (tileH + tileGap));
                _actionTiles[i].SetBounds(tx, ty, tileW, tileH);
            }

            int totalRows = (_actionTiles.Count + cols - 1) / cols;
            y += (totalRows * tileH) + ((totalRows - 1) * tileGap) + 14;

            // Unified Parameters & Run Card
            int cardPadX = 16;
            int innerW = available - (cardPadX * 2);
            int optY = 14;
            int inputH = 34;

            if (_selectedAction == LocalToolAction.Discord20Mb)
            {
                int presetsW = _stepperTargetMb.Width + 10 + _chipPreset195.Width + 6 + _chipPreset48.Width + 6 + _chipPreset95Nitro.Width;
                int discordGroupW = presetsW + 14 + _chipGpuAccel.Width;
                if (innerW >= discordGroupW + 250)
                {
                    int trimAreaW = innerW - discordGroupW - 16;
                    int trimColW = (trimAreaW - 10) / 2;
                    int targetX = cardPadX + trimAreaW + 16;
                    int gpuX = targetX + presetsW + 14;

                    _lblTrimStart.Location = new Point(cardPadX, optY);
                    _lblTrimEnd.Location = new Point(cardPadX + trimColW + 10, optY);
                    _lblTargetMb.Location = new Point(targetX, optY);
                    _lblEncoder.Location = new Point(gpuX, optY);
                    optY += 19;

                    _txtTrimStart.SetBounds(cardPadX, optY, trimColW, inputH);
                    _txtTrimEnd.SetBounds(cardPadX + trimColW + 10, optY, trimAreaW - trimColW - 10, inputH);

                    _stepperTargetMb.SetBounds(targetX, optY, _stepperTargetMb.Width, inputH);
                    int chipY = optY + ((inputH - _chipPreset195.Height) / 2);
                    _chipPreset195.Location = new Point(_stepperTargetMb.Right + 10, chipY);
                    _chipPreset48.Location = new Point(_chipPreset195.Right + 6, chipY);
                    _chipPreset95Nitro.Location = new Point(_chipPreset48.Right + 6, chipY);
                    _chipGpuAccel.Location = new Point(gpuX, chipY);
                    optY += inputH + 12;
                }
                else
                {
                    int halfW = (innerW - 12) / 2;
                    _lblTrimStart.Location = new Point(cardPadX, optY);
                    _lblTrimEnd.Location = new Point(cardPadX + halfW + 12, optY);
                    optY += 19;

                    _txtTrimStart.SetBounds(cardPadX, optY, halfW, inputH);
                    _txtTrimEnd.SetBounds(cardPadX + halfW + 12, optY, innerW - halfW - 12, inputH);
                    optY += inputH + 10;

                    int targetLabelY = optY;
                    _lblTargetMb.Location = new Point(cardPadX, targetLabelY);
                    if (innerW >= discordGroupW)
                    {
                        _lblEncoder.Location = new Point(cardPadX + presetsW + 14, targetLabelY);
                    }
                    optY += 19;

                    _stepperTargetMb.SetBounds(cardPadX, optY, _stepperTargetMb.Width, inputH);
                    int chipY = optY + ((inputH - _chipPreset195.Height) / 2);
                    _chipPreset195.Location = new Point(_stepperTargetMb.Right + 10, chipY);
                    _chipPreset48.Location = new Point(_chipPreset195.Right + 6, chipY);
                    _chipPreset95Nitro.Location = new Point(_chipPreset48.Right + 6, chipY);

                    if (innerW >= discordGroupW)
                    {
                        _chipGpuAccel.Location = new Point(_chipPreset95Nitro.Right + 14, chipY);
                        optY += inputH + 12;
                    }
                    else
                    {
                        optY += inputH + 10;
                        _lblEncoder.Location = new Point(cardPadX, optY);
                        optY += 19;
                        _chipGpuAccel.Location = new Point(cardPadX, optY);
                        optY += _chipGpuAccel.Height + 12;
                    }
                }
            }
            else if (_selectedAction == LocalToolAction.ConvertMp4)
            {
                int gpuW = _chipGpuAccel.Width;
                int trimAreaW = innerW - gpuW - 16;
                int trimColW = (trimAreaW - 10) / 2;
                int gpuX = cardPadX + trimAreaW + 16;

                _lblTrimStart.Location = new Point(cardPadX, optY);
                _lblTrimEnd.Location = new Point(cardPadX + trimColW + 10, optY);
                _lblEncoder.Location = new Point(gpuX, optY);
                optY += 19;

                _txtTrimStart.SetBounds(cardPadX, optY, trimColW, inputH);
                _txtTrimEnd.SetBounds(cardPadX + trimColW + 10, optY, trimAreaW - trimColW - 10, inputH);
                int chipY = optY + ((inputH - _chipGpuAccel.Height) / 2);
                _chipGpuAccel.Location = new Point(gpuX, chipY);
                optY += inputH + 12;
            }
            else if (_selectedAction == LocalToolAction.MakeGif)
            {
                int gifGroupW = _stepperGifFps.Width + 12 + _stepperGifWidth.Width;
                if (innerW >= gifGroupW + 276)
                {
                    int trimAreaW = innerW - gifGroupW - 16;
                    int trimColW = (trimAreaW - 10) / 2;
                    int fpsX = cardPadX + trimAreaW + 16;
                    int widthX = fpsX + _stepperGifFps.Width + 12;

                    _lblTrimStart.Location = new Point(cardPadX, optY);
                    _lblTrimEnd.Location = new Point(cardPadX + trimColW + 10, optY);
                    _lblGifFps.Location = new Point(fpsX, optY);
                    _lblGifWidth.Location = new Point(widthX, optY);
                    optY += 19;

                    _txtTrimStart.SetBounds(cardPadX, optY, trimColW, inputH);
                    _txtTrimEnd.SetBounds(cardPadX + trimColW + 10, optY, trimAreaW - trimColW - 10, inputH);
                    _stepperGifFps.SetBounds(fpsX, optY, _stepperGifFps.Width, inputH);
                    _stepperGifWidth.SetBounds(widthX, optY, _stepperGifWidth.Width, inputH);
                    optY += inputH + 12;
                }
                else
                {
                    int halfW = (innerW - 12) / 2;
                    _lblTrimStart.Location = new Point(cardPadX, optY);
                    _lblTrimEnd.Location = new Point(cardPadX + halfW + 12, optY);
                    optY += 19;

                    _txtTrimStart.SetBounds(cardPadX, optY, halfW, inputH);
                    _txtTrimEnd.SetBounds(cardPadX + halfW + 12, optY, innerW - halfW - 12, inputH);
                    optY += inputH + 10;

                    _lblGifFps.Location = new Point(cardPadX, optY);
                    _lblGifWidth.Location = new Point(cardPadX + _stepperGifFps.Width + 14, optY);
                    optY += 19;

                    _stepperGifFps.SetBounds(cardPadX, optY, _stepperGifFps.Width, inputH);
                    _stepperGifWidth.SetBounds(cardPadX + _stepperGifFps.Width + 14, optY, _stepperGifWidth.Width, inputH);
                    optY += inputH + 12;
                }
            }
            else
            {
                int halfW = (innerW - 12) / 2;
                _lblTrimStart.Location = new Point(cardPadX, optY);
                _lblTrimEnd.Location = new Point(cardPadX + halfW + 12, optY);
                optY += 19;

                _txtTrimStart.SetBounds(cardPadX, optY, halfW, inputH);
                _txtTrimEnd.SetBounds(cardPadX + halfW + 12, optY, innerW - halfW - 12, inputH);
                optY += inputH + 12;
            }

            // Output Path row
            _lblOutputPath.Location = new Point(cardPadX, optY);
            optY += 19;

            _btnSaveAs.Location = new Point(cardPadX + innerW - _btnSaveAs.Width, optY);
            _txtOutputPath.SetBounds(cardPadX, optY, Math.Max(140, _btnSaveAs.Left - cardPadX - 10), inputH);
            optY += inputH + 14;

            // Hairline divider
            _runDivider.SetBounds(cardPadX, optY, innerW, 1);
            optY += 14;

            // Run / Cancel / Post-Completion pills row
            _btnRun.Location = new Point(cardPadX, optY);
            _btnCancel.Location = new Point(_btnRun.Right + 8, optY);

            int completionRowW = _btnOpenFile.Width + 8 + _btnOpenFolder.Width + 8 + _btnCopyDiscord.Width;
            int neededSingleRowW = _btnRun.Width + 8 + _btnCancel.Width + 16 + completionRowW;
            if (_btnOpenFolder.Visible && innerW < neededSingleRowW)
            {
                optY += _btnRun.Height + 8;
                _btnOpenFile.Location = new Point(cardPadX, optY);
                _btnOpenFolder.Location = new Point(_btnOpenFile.Right + 8, optY);
                _btnCopyDiscord.Location = new Point(_btnOpenFolder.Right + 8, optY);
                optY += _btnCopyDiscord.Height + 12;
            }
            else
            {
                int completionY = optY + ((_btnRun.Height - _btnCopyDiscord.Height) / 2);
                _btnCopyDiscord.Location = new Point(cardPadX + innerW - _btnCopyDiscord.Width, completionY);
                _btnOpenFolder.Location = new Point(_btnCopyDiscord.Left - _btnOpenFolder.Width - 8, completionY);
                _btnOpenFile.Location = new Point(_btnOpenFolder.Left - _btnOpenFile.Width - 8, completionY);
                optY += _btnRun.Height + 12;
            }

            // Sleek slim progress bar
            _progressBar.SetBounds(cardPadX, optY, innerW, 8);
            optY += _progressBar.Height + 8;

            // Status & right-aligned percentage/state meta
            int metaW = 84;
            _lblProgressMeta.SetBounds(cardPadX + innerW - metaW, optY, metaW, 18);
            _lblStatus.SetBounds(cardPadX, optY, Math.Max(100, innerW - metaW - 10), 18);
            optY += 18 + 14;

            _paramsRunCard.SetBounds(padX, y, available, optY);
            y += _paramsRunCard.Height;

            _contentCanvas.Size = new Size(available + (padX * 2), y + padBottom);
        }

        private void LayoutFileInfoStrip()
        {
            if (_fileInfoStrip == null || !_fileInfoStrip.Visible)
            {
                return;
            }

            int w = _fileInfoStrip.Width;
            int h = _fileInfoStrip.Height;
            int rightEdge = w - 10;

            _btnClearFile.Location = new Point(rightEdge - _btnClearFile.Width, (h - _btnClearFile.Height) / 2);
            rightEdge = _btnClearFile.Left - 8;

            _badgeDuration.Location = new Point(rightEdge - _badgeDuration.Width, (h - _badgeDuration.Height) / 2);
            rightEdge = _badgeDuration.Left - 6;

            _badgeFileSize.Location = new Point(rightEdge - _badgeFileSize.Width, (h - _badgeFileSize.Height) / 2);
            rightEdge = _badgeFileSize.Left - 12;

            int labelWidth = rightEdge - 14;
            if (labelWidth < 80)
            {
                labelWidth = 80;
            }

            _lblFileName.SetBounds(14, 0, labelWidth, h);
        }

        private void SafeUiInvoke(Action action)
        {
            if (action == null || IsDisposed || Disposing)
            {
                return;
            }

            if (InvokeRequired)
            {
                if (!IsHandleCreated)
                {
                    return;
                }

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

        private static string BuildCompletionSummary(string fileName, long inputBytes, long outBytes)
        {
            if (inputBytes > 0 && outBytes > 0)
            {
                string beforeStr = PlatformDetector.FormatBytes(inputBytes);
                string afterStr = PlatformDetector.FormatBytes(outBytes);

                if (outBytes < inputBytes)
                {
                    double savedPct = ((double)(inputBytes - outBytes) / (double)inputBytes) * 100.0;
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "Done: {0} -> {1} ({2:0.#}% saved) - {3}",
                        beforeStr,
                        afterStr,
                        savedPct,
                        fileName);
                }

                if (outBytes == inputBytes)
                {
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "Done: {0} -> {1} (0% saved) - {2}",
                        beforeStr,
                        afterStr,
                        fileName);
                }

                double growthPct = ((double)(outBytes - inputBytes) / (double)inputBytes) * 100.0;
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "Done: {0} -> {1} (+{2:0.#}%) - {3}",
                    beforeStr,
                    afterStr,
                    growthPct,
                    fileName);
            }

            if (outBytes > 0)
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "Saved {0} ({1})",
                    fileName,
                    PlatformDetector.FormatBytes(outBytes));
            }

            return string.Format(CultureInfo.InvariantCulture, "Saved {0}", fileName);
        }

        private static string GetToolShortName(LocalToolAction action)
        {
            switch (action)
            {
                case LocalToolAction.Discord20Mb:
                    return "Discord 20MB";
                case LocalToolAction.LosslessTrim:
                    return "Lossless Trim";
                case LocalToolAction.ExtractMp3:
                    return "Extract MP3";
                case LocalToolAction.ExtractWav:
                    return "Extract WAV";
                case LocalToolAction.ConvertMp4:
                    return "Convert MP4";
                case LocalToolAction.MakeGif:
                    return "Make GIF";
                default:
                    return "Local Tool";
            }
        }

        private static string GetExpectedExtension(LocalToolAction action, string inputPath)
        {
            switch (action)
            {
                case LocalToolAction.ExtractMp3:
                    return ".mp3";
                case LocalToolAction.ExtractWav:
                    return ".wav";
                case LocalToolAction.MakeGif:
                    return ".gif";
                case LocalToolAction.LosslessTrim:
                    if (!string.IsNullOrEmpty(inputPath))
                    {
                        string ext = Path.GetExtension(inputPath);
                        if (!string.IsNullOrWhiteSpace(ext))
                        {
                            return ext.ToLowerInvariant();
                        }
                    }
                    return ".mp4";
                default:
                    return ".mp4";
            }
        }

        private static Color BlendColor(Color a, Color b, double amount)
        {
            double t = amount < 0.0 ? 0.0 : (amount > 1.0 ? 1.0 : amount);
            int r = (int)Math.Round(a.R + ((b.R - a.R) * t));
            int g = (int)Math.Round(a.G + ((b.G - a.G) * t));
            int bl = (int)Math.Round(a.B + ((b.B - a.B) * t));
            return Color.FromArgb(255, ClampByte(r), ClampByte(g), ClampByte(bl));
        }

        private static int ClampByte(int value)
        {
            if (value < 0)
            {
                return 0;
            }
            if (value > 255)
            {
                return 255;
            }
            return value;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_toolTip != null)
                {
                    _toolTip.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        private sealed class StatusDotControl : Control
        {
            private Color _dotColor;

            public StatusDotControl()
            {
                _dotColor = Theme.Warning;
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
                Size = new Size(10, 10);
            }

            public Color DotColor
            {
                get { return _dotColor; }
                set
                {
                    if (_dotColor != value)
                    {
                        _dotColor = value;
                        Invalidate();
                    }
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                int d = Math.Min(Width, Height) - 2;
                if (d < 4)
                {
                    d = 4;
                }

                float x = (Width - d) / 2f;
                float y = (Height - d) / 2f;
                using (SolidBrush brush = new SolidBrush(_dotColor))
                {
                    g.FillEllipse(brush, x, y, d, d);
                }
            }
        }

        private sealed class DropZonePanel : Panel
        {
            private bool _isDragHover;
            private bool _isMouseHover;
            private bool _hasFile;
            private string _selectedFileName;

            public DropZonePanel()
            {
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
                DoubleBuffered = true;
                BackColor = Theme.BgWindow;
                _isDragHover = false;
                _isMouseHover = false;
                _hasFile = false;
                _selectedFileName = string.Empty;
            }

            public bool IsDragHover
            {
                get { return _isDragHover; }
                set
                {
                    if (_isDragHover != value)
                    {
                        _isDragHover = value;
                        Invalidate();
                    }
                }
            }

            public bool HasFile
            {
                get { return _hasFile; }
                set
                {
                    if (_hasFile != value)
                    {
                        _hasFile = value;
                        Invalidate();
                    }
                }
            }

            public string SelectedFileName
            {
                get { return _selectedFileName; }
                set
                {
                    _selectedFileName = value ?? string.Empty;
                    Invalidate();
                }
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                _isMouseHover = true;
                Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _isMouseHover = false;
                Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                // Fully painted in OnPaint to prevent flicker.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush outerBrush = new SolidBrush(Theme.BgWindow))
                {
                    g.FillRectangle(outerBrush, ClientRectangle);
                }

                Rectangle rect = new Rectangle(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
                if (rect.Width <= 4 || rect.Height <= 4)
                {
                    return;
                }

                Color fill = _isDragHover
                    ? BlendColor(Theme.BgSurface, Theme.Accent, 0.10)
                    : (_isMouseHover ? BlendColor(Theme.BgInput, Theme.BgSurface, 0.70) : Theme.BgInput);

                Color border = _isDragHover
                    ? Theme.Accent
                    : (_isMouseHover || _hasFile ? Theme.BorderStrong : Theme.BorderSubtle);

                using (GraphicsPath path = Theme.CreateRoundedRect(rect, 11))
                using (SolidBrush fillBrush = new SolidBrush(fill))
                using (Pen borderPen = new Pen(border, _isDragHover ? 1.6f : 1.1f))
                {
                    borderPen.DashStyle = _isDragHover ? DashStyle.Solid : DashStyle.Dash;
                    g.FillPath(fillBrush, path);
                    g.DrawPath(borderPen, path);
                }

                // Left icon container with anti-aliased "upload" vector glyph
                int iconBoxSize = 42;
                int iconBoxX = 20;
                int iconBoxY = (Height - iconBoxSize) / 2;
                Rectangle iconBoxRect = new Rectangle(iconBoxX, iconBoxY, iconBoxSize, iconBoxSize);

                Color iconBg = _isDragHover
                    ? BlendColor(Theme.BgSurfaceAlt, Theme.Accent, 0.22)
                    : Theme.BgSurface;
                Color iconBorder = _isDragHover ? Theme.Accent : Theme.BorderSubtle;
                Color glyphColor = _isDragHover
                    ? Theme.AccentHover
                    : (_hasFile ? Theme.TextPrimary : Theme.TextSecondary);

                using (GraphicsPath iconPath = Theme.CreateRoundedRect(iconBoxRect, 9))
                using (SolidBrush iconBrush = new SolidBrush(iconBg))
                using (Pen iconPen = new Pen(iconBorder, 1f))
                {
                    g.FillPath(iconBrush, iconPath);
                    g.DrawPath(iconPen, iconPath);
                }

                Rectangle glyphBounds = new Rectangle(iconBoxX + 11, iconBoxY + 11, 20, 20);
                Theme.DrawGlyph(g, "upload", glyphBounds, glyphColor, 1.6f);

                // Crisp text area to the left of the Browse File button
                int textLeft = iconBoxRect.Right + 16;
                int textRight = Math.Max(textLeft + 100, Width - 154);
                int textWidth = textRight - textLeft;

                string heading = _isDragHover
                    ? "Release to load clip"
                    : (_hasFile ? "Drop another video or audio clip to replace" : "Drop a video or audio clip here");

                string sub = _hasFile && !string.IsNullOrEmpty(_selectedFileName)
                    ? "Loaded: " + _selectedFileName
                    : "MP4, MKV, MOV, WebM, AVI, MP3, WAV, FLAC, M4A";

                Rectangle headRect = new Rectangle(textLeft, 24, textWidth, 24);
                Rectangle subRect = new Rectangle(textLeft, 48, textWidth, 20);

                TextRenderer.DrawText(
                    g,
                    heading,
                    Theme.FontBodyBold,
                    headRect,
                    _isDragHover ? Theme.AccentHover : Theme.TextPrimary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(
                    g,
                    sub,
                    Theme.FontSmall,
                    subRect,
                    Theme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private sealed class ActionTileControl : Control
        {
            private readonly LocalToolAction _toolAction;
            private readonly string _title;
            private readonly string _badge;
            private readonly string _subtitle;
            private readonly Color _tagColor;
            private bool _isSelected;
            private bool _isHovered;

            public ActionTileControl(
                LocalToolAction toolAction,
                string title,
                string badge,
                string subtitle,
                Color tagColor)
            {
                _toolAction = toolAction;
                _title = title;
                _badge = badge;
                _subtitle = subtitle;
                _tagColor = tagColor;
                _isSelected = false;
                _isHovered = false;

                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.Selectable,
                    true);

                Cursor = Cursors.Hand;
                TabStop = true;
                BackColor = Theme.BgWindow;
            }

            public LocalToolAction ToolAction
            {
                get { return _toolAction; }
            }

            public bool IsSelected
            {
                get { return _isSelected; }
                set
                {
                    if (_isSelected != value)
                    {
                        _isSelected = value;
                        Invalidate();
                    }
                }
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                _isHovered = true;
                Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _isHovered = false;
                Invalidate();
            }

            protected override void OnEnabledChanged(EventArgs e)
            {
                base.OnEnabledChanged(e);
                Cursor = Enabled ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }

            protected override void OnGotFocus(EventArgs e)
            {
                base.OnGotFocus(e);
                Invalidate();
            }

            protected override void OnLostFocus(EventArgs e)
            {
                base.OnLostFocus(e);
                Invalidate();
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                {
                    OnClick(EventArgs.Empty);
                    e.Handled = true;
                }
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Fully painted in OnPaint to prevent flicker.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush outerBrush = new SolidBrush(Theme.BgWindow))
                {
                    g.FillRectangle(outerBrush, ClientRectangle);
                }

                Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                if (rect.Width <= 4 || rect.Height <= 4)
                {
                    return;
                }

                Color fill;
                Color border;
                if (_isSelected)
                {
                    fill = BlendColor(Theme.BgSurface, Theme.Accent, 0.07);
                    border = Theme.Accent;
                }
                else if ((_isHovered || Focused) && Enabled)
                {
                    fill = Theme.BgSurfaceAlt;
                    border = Theme.BorderStrong;
                }
                else
                {
                    fill = Theme.BgSurface;
                    border = Theme.BorderSubtle;
                }

                using (GraphicsPath path = Theme.CreateRoundedRect(rect, 10))
                using (SolidBrush fillBrush = new SolidBrush(fill))
                using (Pen borderPen = new Pen(border, 1f))
                {
                    g.FillPath(fillBrush, path);

                    // Subtle top-edge obsidian specular catch
                    using (Pen topLightPen = new Pen(Color.FromArgb(_isSelected ? 22 : 14, 255, 255, 255), 1f))
                    {
                        g.DrawLine(topLightPen, rect.Left + 10, rect.Top + 1, rect.Right - 10, rect.Top + 1);
                    }

                    g.DrawPath(borderPen, path);
                }

                // Small colored format badge top-right
                int badgeW = 48;
                int badgeH = 19;
                Rectangle badgeRect = new Rectangle(Width - badgeW - 12, 11, badgeW, badgeH);
                Color badgeFill = BlendColor(fill, _tagColor, 0.16);
                Color badgeBorder = BlendColor(fill, _tagColor, 0.42);
                Color badgeText = BlendColor(_tagColor, Color.White, 0.30);

                using (GraphicsPath pillPath = Theme.CreateRoundedRect(badgeRect, 5))
                using (SolidBrush pillBrush = new SolidBrush(badgeFill))
                using (Pen pillPen = new Pen(badgeBorder, 1f))
                {
                    g.FillPath(pillBrush, pillPath);
                    g.DrawPath(pillPen, pillPath);
                }

                TextRenderer.DrawText(
                    g,
                    _badge,
                    Theme.FontMicro,
                    badgeRect,
                    badgeText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                // Active coral indicator dot + crisp title
                int titleX = 13;
                if (_isSelected)
                {
                    using (SolidBrush dotBrush = new SolidBrush(Theme.Accent))
                    {
                        g.FillEllipse(dotBrush, 13f, 18f, 6f, 6f);
                    }
                    titleX = 24;
                }

                Rectangle titleRect = new Rectangle(titleX, 10, Math.Max(20, badgeRect.Left - titleX - 8), 22);
                TextRenderer.DrawText(
                    g,
                    _title,
                    Theme.FontBodyBold,
                    titleRect,
                    Enabled ? Theme.TextPrimary : Theme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                // Concise 1-line subtitle
                Rectangle subRect = new Rectangle(13, 38, Math.Max(20, Width - 26), 19);
                TextRenderer.DrawText(
                    g,
                    _subtitle,
                    Theme.FontSmall,
                    subRect,
                    _isSelected || _isHovered ? Theme.TextSecondary : Theme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }
}
