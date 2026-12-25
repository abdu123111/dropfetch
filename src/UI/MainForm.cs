using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using DropFetch.Core;
using DropFetch.Services;

namespace DropFetch.UI
{
    public sealed class MainForm : Form
    {
        private const int TabDownload = 0;
        private const int TabQueue = 1;
        private const int TabLocalTools = 2;
        private const int TabHistory = 3;
        private const int TabSettings = 4;

        private const int SidebarWidth = 212;
        private const int TitleBarHeight = 40;
        private const int StatusBarHeight = 26;
        private const int ClipboardBannerHeight = 46;
        private const int ResizeGripSize = 6;

        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCLBUTTONDOWN = 0x00A1;

        private const int HTTRANSPARENT = -1;
        private const int HTCAPTION = 2;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        private static readonly Color BannerSurfaceColor = Color.FromArgb(0x14, 0x14, 0x19);
        private static readonly Color BrandGradientStart = Color.FromArgb(0xFF, 0x5A, 0x67);
        private static readonly Color BrandGradientEnd = Color.FromArgb(0xD9, 0x26, 0x48);
        private static readonly Color CloseHoverColor = Color.FromArgb(0xE1, 0x1D, 0x48);
        private static readonly Color ClosePressedColor = Color.FromArgb(0xBE, 0x12, 0x3C);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private sealed class ChromePanel : Panel
        {
            private readonly Form _ownerForm;
            private bool _forwardEdgeResize;

            public ChromePanel(Form ownerForm)
            {
                _ownerForm = ownerForm;
                _forwardEdgeResize = true;
                this.DoubleBuffered = true;
                this.SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw,
                    true);
                this.UpdateStyles();
            }

            public bool ForwardEdgeResize
            {
                get { return _forwardEdgeResize; }
                set { _forwardEdgeResize = value; }
            }

            protected override void WndProc(ref Message m)
            {
                if (_forwardEdgeResize &&
                    m.Msg == WM_NCHITTEST &&
                    _ownerForm != null &&
                    !_ownerForm.IsDisposed &&
                    _ownerForm.WindowState == FormWindowState.Normal)
                {
                    long lp = m.LParam.ToInt64();
                    int sx = (short)(lp & 0xFFFF);
                    int sy = (short)((lp >> 16) & 0xFFFF);
                    Point formPt = _ownerForm.PointToClient(new Point(sx, sy));

                    if (formPt.X <= ResizeGripSize ||
                        formPt.X >= _ownerForm.ClientSize.Width - ResizeGripSize ||
                        formPt.Y <= ResizeGripSize ||
                        formPt.Y >= _ownerForm.ClientSize.Height - ResizeGripSize)
                    {
                        m.Result = (IntPtr)HTTRANSPARENT;
                        return;
                    }
                }

                base.WndProc(ref m);
            }
        }

        private sealed class WindowChromeButton : Control
        {
            private readonly string _iconKey;
            private readonly bool _isClose;
            private bool _isHovered;
            private bool _isPressed;
            private bool _isMaximizedState;

            public WindowChromeButton(string iconKey, bool isClose)
            {
                _iconKey = iconKey ?? "";
                _isClose = isClose;
                _isHovered = false;
                _isPressed = false;
                _isMaximizedState = false;

                this.SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint,
                    true);
                this.UpdateStyles();

                this.Size = new Size(46, TitleBarHeight - 1);
                this.BackColor = Theme.BgWindow;
                this.Cursor = Cursors.Default;
                this.TabStop = false;
            }

            public bool IsMaximizedState
            {
                get { return _isMaximizedState; }
                set
                {
                    if (_isMaximizedState != value)
                    {
                        _isMaximizedState = value;
                        this.Invalidate();
                    }
                }
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                _isHovered = true;
                this.Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _isHovered = false;
                _isPressed = false;
                this.Invalidate();
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left)
                {
                    _isPressed = true;
                    this.Invalidate();
                }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (_isPressed)
                {
                    _isPressed = false;
                    this.Invalidate();
                }
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Painted completely in OnPaint
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color bg = Theme.BgWindow;
                Color fg = Theme.TextSecondary;

                if (_isClose)
                {
                    if (_isPressed)
                    {
                        bg = ClosePressedColor;
                        fg = Color.White;
                    }
                    else if (_isHovered)
                    {
                        bg = CloseHoverColor;
                        fg = Color.White;
                    }
                }
                else
                {
                    if (_isPressed)
                    {
                        bg = Theme.BorderSubtle;
                        fg = Theme.TextPrimary;
                    }
                    else if (_isHovered)
                    {
                        bg = Theme.BgSurfaceAlt;
                        fg = Theme.TextPrimary;
                    }
                }

                using (SolidBrush bgBrush = new SolidBrush(bg))
                {
                    g.FillRectangle(bgBrush, this.ClientRectangle);
                }

                int glyphSize = 11;
                Rectangle glyphRect = new Rectangle(
                    (this.Width - glyphSize) / 2,
                    (this.Height - glyphSize) / 2,
                    glyphSize,
                    glyphSize);

                if (string.Equals(_iconKey, "win-max", StringComparison.Ordinal) && _isMaximizedState)
                {
                    DrawRestoreGlyph(g, glyphRect, fg);
                }
                else
                {
                    Theme.DrawGlyph(g, _iconKey, glyphRect, fg, 1.35f);
                }
            }

            private static void DrawRestoreGlyph(Graphics g, Rectangle bounds, Color color)
            {
                SmoothingMode oldMode = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.Default;
                try
                {
                    int x = bounds.X;
                    int y = bounds.Y;
                    using (Pen pen = new Pen(color, 1.2f))
                    {
                        // Front lower-left square
                        g.DrawRectangle(pen, x, y + 2, 8, 8);
                        // Back upper-right L-frame
                        g.DrawLine(pen, x + 2, y, x + 10, y);
                        g.DrawLine(pen, x + 10, y, x + 10, y + 8);
                        g.DrawLine(pen, x + 2, y, x + 2, y + 2);
                        g.DrawLine(pen, x + 8, y + 8, x + 10, y + 8);
                    }
                }
                finally
                {
                    g.SmoothingMode = oldMode;
                }
            }
        }

        private sealed class IconDismissButton : Control
        {
            private bool _isHovered;
            private bool _isPressed;

            public IconDismissButton()
            {
                this.SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint,
                    true);
                this.UpdateStyles();

                this.Size = new Size(28, 28);
                this.Cursor = Cursors.Hand;
                this.TabStop = false;
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                _isHovered = true;
                this.Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _isHovered = false;
                _isPressed = false;
                this.Invalidate();
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left)
                {
                    _isPressed = true;
                    this.Invalidate();
                }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (_isPressed)
                {
                    _isPressed = false;
                    this.Invalidate();
                }
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Painted completely in OnPaint
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush outer = new SolidBrush(BannerSurfaceColor))
                {
                    g.FillRectangle(outer, this.ClientRectangle);
                }

                Color fill = _isPressed
                    ? Theme.BorderSubtle
                    : (_isHovered ? Theme.BgSurfaceAlt : Color.FromArgb(0x18, 0x18, 0x20));
                Color border = _isHovered ? Theme.BorderStrong : Theme.BorderSubtle;
                Color glyphColor = _isHovered ? Theme.TextPrimary : Theme.TextSecondary;

                Rectangle rect = new Rectangle(0, 0, Math.Max(1, this.Width - 1), Math.Max(1, this.Height - 1));
                using (GraphicsPath path = Theme.CreateRoundedRect(rect, 7))
                {
                    using (SolidBrush fillBrush = new SolidBrush(fill))
                    {
                        g.FillPath(fillBrush, path);
                    }
                    using (Pen borderPen = new Pen(border, 1f))
                    {
                        g.DrawPath(borderPen, path);
                    }
                }

                Rectangle glyphRect = new Rectangle(
                    (this.Width - 10) / 2,
                    (this.Height - 10) / 2,
                    10,
                    10);
                Theme.DrawGlyph(g, "win-close", glyphRect, glyphColor, 1.45f);
            }
        }

        private readonly bool _enableTrayAndWatcher;

        // Core Services
        private readonly SettingsStore _settingsStore;
        private readonly EngineManager _engineManager;
        private readonly MetadataService _metadataService;
        private readonly DownloadQueueManager _queueManager;
        private readonly LocalMediaService _localMediaService;
        private readonly ClipboardWatcher _clipboardWatcher;
        private AppSettings _settings;

        // Frameless Titlebar
        private readonly ChromePanel _titleBar;
        private readonly WindowChromeButton _btnWinMin;
        private readonly WindowChromeButton _btnWinMax;
        private readonly WindowChromeButton _btnWinClose;
        private int _pendingTransferCount;

        // Sidebar
        private readonly ChromePanel _sidebarPanel;
        private readonly NavTabButton _btnNavDownload;
        private readonly NavTabButton _btnNavQueue;
        private readonly NavTabButton _btnNavLocalTools;
        private readonly NavTabButton _btnNavHistory;
        private readonly NavTabButton _btnNavSettings;
        private readonly NavTabButton[] _navButtons;
        private readonly string[] _tabNames;
        private readonly string[] _tabIconKeys;

        private readonly DarkCardPanel _engineStatusCard;
        private readonly PillBadge _badgeEngineStatus;
        private readonly Label _lblEngineSub;

        // Main Right Area
        private readonly ChromePanel _rightContainer;
        private readonly ChromePanel _clipboardBanner;
        private readonly PillBadge _badgeClipPlatform;
        private readonly Label _lblClipUrl;
        private readonly AccentButton _btnClipLoad;
        private readonly IconDismissButton _btnClipDismiss;
        private string _detectedClipboardUrl;

        private readonly ChromePanel _viewHost;
        private readonly DownloadView _downloadView;
        private readonly QueueView _queueView;
        private readonly LocalToolsView _localToolsView;
        private readonly HistoryView _historyView;
        private readonly SettingsView _settingsView;
        private readonly Control[] _views;

        // Bottom Status Strip
        private readonly ChromePanel _statusBar;
        private readonly Label _lblStatusText;
        private readonly Label _lblStatusMeta;
        private readonly System.Windows.Forms.Timer _toastTimer;

        // System Tray & State
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private bool _trayHintShown;
        private Icon _customAppIcon;
        private int _activeTabIndex;
        private bool _resourcesDisposed;

        public MainForm()
            : this(true)
        {
        }

        public MainForm(bool enableTrayAndWatcher)
        {
            _enableTrayAndWatcher = enableTrayAndWatcher;
            _detectedClipboardUrl = "";
            _activeTabIndex = TabDownload;
            _pendingTransferCount = 0;

            _tabNames = new string[]
            {
                "Download",
                "Queue",
                "Local Tools",
                "History",
                "Settings"
            };
            _tabIconKeys = new string[]
            {
                "download",
                "queue",
                "scissors",
                "history",
                "settings"
            };

            // Core Services
            _settingsStore = new SettingsStore();
            _settings = _settingsStore.LoadSettings();
            if (_settings == null)
            {
                _settings = new AppSettings();
            }

            _engineManager = new EngineManager();
            _metadataService = new MetadataService(_engineManager);
            _queueManager = new DownloadQueueManager(_engineManager, _settingsStore);
            _queueManager.MaxConcurrent = _settings.MaxConcurrentDownloads;
            _localMediaService = new LocalMediaService(_engineManager);
            _clipboardWatcher = new ClipboardWatcher();
            _clipboardWatcher.Enabled = _enableTrayAndWatcher && _settings.ClipboardWatcherEnabled;

            // Frameless Form Configuration
            this.FormBorderStyle = FormBorderStyle.None;
            this.Text = string.Format("{0} - {1}", AppMeta.Name, AppMeta.Tagline);
            this.MinimumSize = new Size(1060, 680);
            this.Size = new Size(1200, 770);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Theme.BgWindow;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.Padding = new Padding(1);
            this.DoubleBuffered = true;
            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            this.UpdateStyles();

            _customAppIcon = CreateAppIcon();
            this.Icon = _customAppIcon != null ? _customAppIcon : SystemIcons.Application;

            // Integrated 40px Top Titlebar
            _titleBar = new ChromePanel(this);
            _titleBar.Dock = DockStyle.Top;
            _titleBar.Height = TitleBarHeight;
            _titleBar.BackColor = Theme.BgWindow;
            _titleBar.Paint += OnTitleBarPaint;
            _titleBar.MouseDown += OnTitleBarMouseDown;
            _titleBar.Resize += OnTitleBarResize;

            _btnWinMin = new WindowChromeButton("win-min", false);
            _btnWinMin.Click += OnWinMinClick;

            _btnWinMax = new WindowChromeButton("win-max", false);
            _btnWinMax.Click += OnWinMaxClick;

            _btnWinClose = new WindowChromeButton("win-close", true);
            _btnWinClose.Click += OnWinCloseClick;

            _titleBar.Controls.Add(_btnWinMin);
            _titleBar.Controls.Add(_btnWinMax);
            _titleBar.Controls.Add(_btnWinClose);

            // Refined 212px Obsidian Sidebar
            _sidebarPanel = new ChromePanel(this);
            _sidebarPanel.Dock = DockStyle.Left;
            _sidebarPanel.Width = SidebarWidth;
            _sidebarPanel.BackColor = Theme.BgSidebar;
            _sidebarPanel.Paint += OnSidebarPaint;
            _sidebarPanel.Resize += OnSidebarResize;

            _btnNavDownload = CreateNavButton("Download", "download", 14, TabDownload);
            _btnNavQueue = CreateNavButton("Queue", "queue", 56, TabQueue);
            _btnNavLocalTools = CreateNavButton("Local Tools", "scissors", 98, TabLocalTools);
            _btnNavHistory = CreateNavButton("History", "history", 140, TabHistory);
            _btnNavSettings = CreateNavButton("Settings", "settings", 182, TabSettings);

            _navButtons = new NavTabButton[]
            {
                _btnNavDownload,
                _btnNavQueue,
                _btnNavLocalTools,
                _btnNavHistory,
                _btnNavSettings
            };

            for (int i = 0; i < _navButtons.Length; i++)
            {
                _sidebarPanel.Controls.Add(_navButtons[i]);
            }

            // Bottom Engine Status Pill Card (generous padding, zero clipping)
            _engineStatusCard = new DarkCardPanel();
            _engineStatusCard.CardColor = Theme.BgSurface;
            _engineStatusCard.BorderColor = Theme.BorderSubtle;
            _engineStatusCard.CornerRadius = 10;
            _engineStatusCard.ShowTopHighlight = true;
            _engineStatusCard.Size = new Size(SidebarWidth - 28, 70);
            _engineStatusCard.Location = new Point(14, 300);
            _engineStatusCard.Cursor = Cursors.Hand;
            _engineStatusCard.Click += OnEngineStatusClick;
            _engineStatusCard.MouseEnter += OnEngineCardMouseEnter;
            _engineStatusCard.MouseLeave += OnEngineCardMouseLeave;

            _badgeEngineStatus = new PillBadge();
            _badgeEngineStatus.ShowDot = true;
            _badgeEngineStatus.BadgeText = "Checking...";
            _badgeEngineStatus.BadgeColor = Theme.TextMuted;
            _badgeEngineStatus.Size = new Size(SidebarWidth - 52, 24);
            _badgeEngineStatus.Location = new Point(12, 11);
            _badgeEngineStatus.Cursor = Cursors.Hand;
            _badgeEngineStatus.Click += OnEngineStatusClick;
            _badgeEngineStatus.MouseEnter += OnEngineCardMouseEnter;
            _badgeEngineStatus.MouseLeave += OnEngineCardMouseLeave;

            _lblEngineSub = new Label();
            _lblEngineSub.Text = "Inspecting yt-dlp / FFmpeg";
            _lblEngineSub.Font = Theme.FontSmall;
            _lblEngineSub.ForeColor = Theme.TextMuted;
            _lblEngineSub.BackColor = Theme.BgSurface;
            _lblEngineSub.UseMnemonic = false;
            _lblEngineSub.AutoEllipsis = true;
            _lblEngineSub.Size = new Size(SidebarWidth - 52, 20);
            _lblEngineSub.Location = new Point(12, 40);
            _lblEngineSub.Cursor = Cursors.Hand;
            _lblEngineSub.Click += OnEngineStatusClick;
            _lblEngineSub.MouseEnter += OnEngineCardMouseEnter;
            _lblEngineSub.MouseLeave += OnEngineCardMouseLeave;

            _engineStatusCard.Controls.Add(_badgeEngineStatus);
            _engineStatusCard.Controls.Add(_lblEngineSub);
            _sidebarPanel.Controls.Add(_engineStatusCard);

            // Main Right Area
            _rightContainer = new ChromePanel(this);
            _rightContainer.Dock = DockStyle.Fill;
            _rightContainer.BackColor = Theme.BgWindow;

            // Docked Clipboard-Detected Banner (hidden until a media URL is copied)
            _clipboardBanner = new ChromePanel(this);
            _clipboardBanner.Dock = DockStyle.Top;
            _clipboardBanner.Height = ClipboardBannerHeight;
            _clipboardBanner.BackColor = BannerSurfaceColor;
            _clipboardBanner.Visible = false;
            _clipboardBanner.Paint += OnClipboardBannerPaint;
            _clipboardBanner.Resize += OnClipboardBannerResize;

            _badgeClipPlatform = new PillBadge();
            _badgeClipPlatform.ShowDot = true;
            _badgeClipPlatform.BadgeText = "Link";
            _badgeClipPlatform.BadgeColor = Theme.Accent;
            _badgeClipPlatform.Size = new Size(84, 24);
            _badgeClipPlatform.Location = new Point(16, 11);

            _lblClipUrl = new Label();
            _lblClipUrl.Text = "Copied media URL detected";
            _lblClipUrl.Font = Theme.FontBody;
            _lblClipUrl.ForeColor = Theme.TextPrimary;
            _lblClipUrl.BackColor = BannerSurfaceColor;
            _lblClipUrl.UseMnemonic = false;
            _lblClipUrl.AutoEllipsis = true;
            _lblClipUrl.TextAlign = ContentAlignment.MiddleLeft;

            _btnClipLoad = new AccentButton();
            _btnClipLoad.Text = "Load Link";
            _btnClipLoad.IconKey = "link";
            _btnClipLoad.IsPrimaryWhite = true;
            _btnClipLoad.IsOutline = false;
            _btnClipLoad.CornerRadius = 7;
            _btnClipLoad.Font = Theme.FontSmall;
            _btnClipLoad.Size = new Size(102, 28);
            _btnClipLoad.Click += OnClipLoadClick;

            _btnClipDismiss = new IconDismissButton();
            _btnClipDismiss.Click += OnClipDismissClick;

            _clipboardBanner.Controls.Add(_badgeClipPlatform);
            _clipboardBanner.Controls.Add(_lblClipUrl);
            _clipboardBanner.Controls.Add(_btnClipLoad);
            _clipboardBanner.Controls.Add(_btnClipDismiss);

            // Minimalist 26px Bottom Status Strip
            _statusBar = new ChromePanel(this);
            _statusBar.Dock = DockStyle.Bottom;
            _statusBar.Height = StatusBarHeight;
            _statusBar.BackColor = Theme.BgSidebar;
            _statusBar.Paint += OnStatusBarPaint;

            _lblStatusText = new Label();
            _lblStatusText.Text = "Ready";
            _lblStatusText.Font = Theme.FontSmall;
            _lblStatusText.ForeColor = Theme.TextMuted;
            _lblStatusText.BackColor = Theme.BgSidebar;
            _lblStatusText.UseMnemonic = false;
            _lblStatusText.AutoEllipsis = true;
            _lblStatusText.TextAlign = ContentAlignment.MiddleLeft;
            _lblStatusText.Dock = DockStyle.Fill;
            _lblStatusText.Padding = new Padding(16, 0, 8, 0);

            _lblStatusMeta = new Label();
            _lblStatusMeta.Text = _enableTrayAndWatcher ? "Clipboard Watcher: ON" : "Headless Mode";
            _lblStatusMeta.Font = Theme.FontSmall;
            _lblStatusMeta.ForeColor = Theme.TextMuted;
            _lblStatusMeta.BackColor = Theme.BgSidebar;
            _lblStatusMeta.UseMnemonic = false;
            _lblStatusMeta.TextAlign = ContentAlignment.MiddleRight;
            _lblStatusMeta.Dock = DockStyle.Right;
            _lblStatusMeta.Width = 220;
            _lblStatusMeta.Padding = new Padding(0, 0, 16, 0);

            _statusBar.Controls.Add(_lblStatusText);
            _statusBar.Controls.Add(_lblStatusMeta);

            _toastTimer = new System.Windows.Forms.Timer();
            _toastTimer.Interval = 5000;
            _toastTimer.Tick += OnToastTimerTick;

            // Center View Host (2px invisible right padding gives smooth right-edge resize hit target)
            _viewHost = new ChromePanel(this);
            _viewHost.Dock = DockStyle.Fill;
            _viewHost.BackColor = Theme.BgWindow;
            _viewHost.Padding = new Padding(0, 0, 2, 0);

            _downloadView = new DownloadView(_metadataService, _queueManager, _settingsStore, _settings);
            _queueView = new QueueView(_queueManager);
            _localToolsView = new LocalToolsView(_localMediaService, _engineManager);
            _historyView = new HistoryView(_settingsStore);
            _settingsView = new SettingsView(_settingsStore, _engineManager, _settings);

            _views = new Control[]
            {
                _downloadView,
                _queueView,
                _localToolsView,
                _historyView,
                _settingsView
            };

            for (int i = 0; i < _views.Length; i++)
            {
                _views[i].Dock = DockStyle.Fill;
                _views[i].Visible = (i == TabDownload);
                _viewHost.Controls.Add(_views[i]);
            }

            // Dock order inside _rightContainer: Fill first, then Top/Bottom
            _rightContainer.Controls.Add(_viewHost);
            _rightContainer.Controls.Add(_clipboardBanner);
            _rightContainer.Controls.Add(_statusBar);

            // Dock order on Form: Fill first, then Left, then Top (full-width titlebar!)
            this.Controls.Add(_rightContainer);
            this.Controls.Add(_sidebarPanel);
            this.Controls.Add(_titleBar);

            WireEvents();

            if (_enableTrayAndWatcher)
            {
                InitializeTrayIcon();
            }

            SwitchTab(TabDownload);
            UpdateQueueBadge();
            UpdateClipboardMetaLabel();
            LayoutTitleBarButtons();
            LayoutSidebarFooter();
            LayoutClipboardBanner();
        }

        private NavTabButton CreateNavButton(string text, string iconKey, int top, int tabIndex)
        {
            NavTabButton btn = new NavTabButton();
            btn.Text = text;
            btn.IconKey = iconKey;
            btn.Tag = tabIndex;
            btn.IsActive = false;
            btn.BadgeText = "";
            btn.Location = new Point(10, top);
            btn.Size = new Size(SidebarWidth - 21, 38);
            btn.Font = Theme.FontBody;
            btn.Click += OnNavButtonClick;
            return btn;
        }

        private void WireEvents()
        {
            _downloadView.StatusNotification += ShowStatusToast;
            _downloadView.NavigateToQueueRequested += OnNavigateToQueueRequested;

            _queueView.StatusNotification += ShowStatusToast;

            _localToolsView.StatusNotification += ShowStatusToast;
            _localToolsView.OpenEngineSettingsRequested += OnOpenEngineSettingsRequested;

            _historyView.StatusNotification += ShowStatusToast;
            _historyView.RedownloadUrlRequested += OnRedownloadUrlRequested;

            _settingsView.StatusNotification += ShowStatusToast;
            _settingsView.SettingsSaved += OnSettingsSaved;
            _settingsView.EngineStatusChanged += OnEngineStatusChanged;

            _queueManager.QueueChanged += OnQueueChanged;
            _queueManager.JobUpdated += OnQueueJobUpdated;
            _queueManager.JobCompleted += OnQueueJobCompleted;
            _queueManager.AllJobsFinished += OnAllJobsFinished;

            _clipboardWatcher.MediaUrlCopied += OnMediaUrlCopied;
            this.Resize += OnMainFormResize;
        }

        private void InitializeTrayIcon()
        {
            _trayMenu = new ContextMenuStrip();

            ToolStripMenuItem itemShow = new ToolStripMenuItem("Show DropFetch");
            itemShow.Click += delegate(object s, EventArgs e)
            {
                RestoreFromTray();
            };

            ToolStripMenuItem itemQueue = new ToolStripMenuItem("Open Queue");
            itemQueue.Click += delegate(object s, EventArgs e)
            {
                RestoreFromTray();
                SwitchTab(TabQueue);
            };

            ToolStripMenuItem itemExit = new ToolStripMenuItem("Exit");
            itemExit.Click += delegate(object s, EventArgs e)
            {
                this.Close();
            };

            _trayMenu.Items.Add(itemShow);
            _trayMenu.Items.Add(itemQueue);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(itemExit);

            _trayIcon = new NotifyIcon();
            _trayIcon.Text = AppMeta.Name;
            _trayIcon.Icon = this.Icon;
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate(object s, EventArgs e)
            {
                RestoreFromTray();
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyFramelessWindowStyle(this.Handle);

            if (_enableTrayAndWatcher)
            {
                _clipboardWatcher.Attach(this.Handle);
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            InspectEnginesInBackground();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.D1) || keyData == (Keys.Control | Keys.NumPad1))
            {
                SwitchTab(TabDownload);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D2) || keyData == (Keys.Control | Keys.NumPad2))
            {
                SwitchTab(TabQueue);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D3) || keyData == (Keys.Control | Keys.NumPad3))
            {
                SwitchTab(TabLocalTools);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D4) || keyData == (Keys.Control | Keys.NumPad4))
            {
                SwitchTab(TabHistory);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D5) || keyData == (Keys.Control | Keys.NumPad5))
            {
                SwitchTab(TabSettings);
                return true;
            }

            if (keyData == (Keys.Control | Keys.V) && _activeTabIndex == TabDownload)
            {
                Control focused = GetDeepestActiveControl();
                if (!(focused is TextBoxBase))
                {
                    _downloadView.PasteFromClipboardAndPreview();
                    return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private Control GetDeepestActiveControl()
        {
            Control current = this.ActiveControl;
            while (current != null)
            {
                IContainerControl container = current as IContainerControl;
                if (container == null || container.ActiveControl == null || object.ReferenceEquals(container.ActiveControl, current))
                {
                    break;
                }
                current = container.ActiveControl;
            }
            return current;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            if (this.WindowState == FormWindowState.Normal && this.Width > 2 && this.Height > 2)
            {
                using (Pen framePen = new Pen(Theme.BorderSubtle, 1f))
                {
                    e.Graphics.DrawRectangle(framePen, 0, 0, this.Width - 1, this.Height - 1);
                }
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (_enableTrayAndWatcher && _clipboardWatcher != null && _clipboardWatcher.HandleWndProc(ref m))
            {
                m.Result = IntPtr.Zero;
                return;
            }

            if (m.Msg == WM_GETMINMAXINFO)
            {
                base.WndProc(ref m);
                HandleGetMinMaxInfo(m.LParam);
                return;
            }

            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if (this.WindowState == FormWindowState.Normal)
                {
                    long lp = m.LParam.ToInt64();
                    int sx = (short)(lp & 0xFFFF);
                    int sy = (short)((lp >> 16) & 0xFFFF);
                    Point pt = this.PointToClient(new Point(sx, sy));

                    bool left = pt.X <= ResizeGripSize;
                    bool right = pt.X >= this.ClientSize.Width - ResizeGripSize;
                    bool top = pt.Y <= ResizeGripSize;
                    bool bottom = pt.Y >= this.ClientSize.Height - ResizeGripSize;

                    if (top && left)
                    {
                        m.Result = (IntPtr)HTTOPLEFT;
                        return;
                    }
                    if (top && right)
                    {
                        m.Result = (IntPtr)HTTOPRIGHT;
                        return;
                    }
                    if (bottom && left)
                    {
                        m.Result = (IntPtr)HTBOTTOMLEFT;
                        return;
                    }
                    if (bottom && right)
                    {
                        m.Result = (IntPtr)HTBOTTOMRIGHT;
                        return;
                    }
                    if (left)
                    {
                        m.Result = (IntPtr)HTLEFT;
                        return;
                    }
                    if (right)
                    {
                        m.Result = (IntPtr)HTRIGHT;
                        return;
                    }
                    if (top)
                    {
                        m.Result = (IntPtr)HTTOP;
                        return;
                    }
                    if (bottom)
                    {
                        m.Result = (IntPtr)HTBOTTOM;
                        return;
                    }
                }
                return;
            }

            base.WndProc(ref m);
        }

        private void HandleGetMinMaxInfo(IntPtr lParam)
        {
            if (lParam == IntPtr.Zero)
            {
                return;
            }

            try
            {
                Screen screen = Screen.FromHandle(this.Handle);
                if (screen == null)
                {
                    return;
                }

                Rectangle work = screen.WorkingArea;
                Rectangle bounds = screen.Bounds;

                Marshal.WriteInt32(lParam, 8, work.Width);
                Marshal.WriteInt32(lParam, 12, work.Height);
                Marshal.WriteInt32(lParam, 16, work.Left - bounds.Left);
                Marshal.WriteInt32(lParam, 20, work.Top - bounds.Top);
                if (this.MinimumSize.Width > 0)
                {
                    Marshal.WriteInt32(lParam, 24, this.MinimumSize.Width);
                }
                if (this.MinimumSize.Height > 0)
                {
                    Marshal.WriteInt32(lParam, 28, this.MinimumSize.Height);
                }
            }
            catch
            {
                // Safely ignore in headless or teardown states
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            DisposeOwnedResources();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeOwnedResources();
            }
            base.Dispose(disposing);
        }

        private void DisposeOwnedResources()
        {
            if (_resourcesDisposed)
            {
                return;
            }
            _resourcesDisposed = true;

            _toastTimer.Stop();
            _toastTimer.Dispose();

            _queueManager.QueueChanged -= OnQueueChanged;
            _queueManager.JobUpdated -= OnQueueJobUpdated;
            _queueManager.JobCompleted -= OnQueueJobCompleted;
            _queueManager.AllJobsFinished -= OnAllJobsFinished;
            _clipboardWatcher.MediaUrlCopied -= OnMediaUrlCopied;

            _metadataService.CancelPending();

            if (_clipboardWatcher != null)
            {
                _clipboardWatcher.Detach();
                _clipboardWatcher.Dispose();
            }

            if (_queueManager != null)
            {
                _queueManager.Dispose();
            }

            if (_localMediaService != null)
            {
                _localMediaService.Dispose();
            }

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }

            if (_trayMenu != null)
            {
                _trayMenu.Dispose();
                _trayMenu = null;
            }

            if (_customAppIcon != null)
            {
                try
                {
                    if (!this.IsDisposed)
                    {
                        this.Icon = SystemIcons.Application;
                    }
                }
                catch
                {
                    // Ignore if form handle already torn down
                }
                _customAppIcon.Dispose();
                _customAppIcon = null;
            }
        }

        private void ToggleMaximizeRestore()
        {
            if (this.WindowState == FormWindowState.Maximized)
            {
                this.WindowState = FormWindowState.Normal;
            }
            else
            {
                this.WindowState = FormWindowState.Maximized;
            }
        }

        private void OnTitleBarMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            if (e.Clicks == 2)
            {
                ToggleMaximizeRestore();
                return;
            }

            ReleaseCapture();
            SendMessage(this.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }

        private void OnWinMinClick(object sender, EventArgs e)
        {
            this.WindowState = FormWindowState.Minimized;
        }

        private void OnWinMaxClick(object sender, EventArgs e)
        {
            ToggleMaximizeRestore();
        }

        private void OnWinCloseClick(object sender, EventArgs e)
        {
            this.Close();
        }

        private void OnTitleBarResize(object sender, EventArgs e)
        {
            LayoutTitleBarButtons();
        }

        private void LayoutTitleBarButtons()
        {
            int w = _titleBar.ClientSize.Width;
            if (w <= 0)
            {
                return;
            }

            int btnH = TitleBarHeight - 1;
            _btnWinClose.Size = new Size(46, btnH);
            _btnWinMax.Size = new Size(46, btnH);
            _btnWinMin.Size = new Size(46, btnH);

            _btnWinClose.Location = new Point(w - _btnWinClose.Width, 0);
            _btnWinMax.Location = new Point(_btnWinClose.Left - _btnWinMax.Width, 0);
            _btnWinMin.Location = new Point(_btnWinMax.Left - _btnWinMin.Width, 0);
            _titleBar.Invalidate();
        }

        private void OnTitleBarPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int w = _titleBar.ClientSize.Width;
            int h = _titleBar.ClientSize.Height;

            // Left 212px Obsidian Sidebar top continuation
            using (SolidBrush sideBrush = new SolidBrush(Theme.BgSidebar))
            {
                g.FillRectangle(sideBrush, 0, 0, SidebarWidth, h);
            }

            // Right window canvas top chrome
            if (w > SidebarWidth)
            {
                using (SolidBrush mainBrush = new SolidBrush(Theme.BgWindow))
                {
                    g.FillRectangle(mainBrush, SidebarWidth, 0, w - SidebarWidth, h);
                }
            }

            // Crisp 1px vertical hairline aligning seamlessly with sidebar edge
            using (Pen hairline = new Pen(Theme.BorderSubtle, 1f))
            {
                g.DrawLine(hairline, SidebarWidth - 1, 0, SidebarWidth - 1, h);
                g.DrawLine(hairline, SidebarWidth, h - 1, w, h - 1);
            }

            // Subtle inset divider under brand header inside sidebar column
            using (Pen softLine = new Pen(Color.FromArgb(0x1B, 0x1B, 0x22), 1f))
            {
                g.DrawLine(softLine, 14, h - 1, SidebarWidth - 15, h - 1);
            }

            // Minimalist custom coral-gradient rounded brand emblem
            Rectangle logoRect = new Rectangle(15, 8, 24, 24);
            using (GraphicsPath logoPath = Theme.CreateRoundedRect(logoRect, 7))
            {
                using (LinearGradientBrush grad = new LinearGradientBrush(
                    logoRect,
                    BrandGradientStart,
                    BrandGradientEnd,
                    LinearGradientMode.ForwardDiagonal))
                {
                    g.FillPath(grad, logoPath);
                }
                using (Pen glossPen = new Pen(Color.FromArgb(46, 255, 255, 255), 1f))
                {
                    g.DrawPath(glossPen, logoPath);
                }
            }

            Rectangle brandGlyphRect = new Rectangle(logoRect.X + 5, logoRect.Y + 5, 14, 14);
            Theme.DrawGlyph(g, "brand", brandGlyphRect, Color.White, 1.75f);

            // Brand name + subtle muted version tag
            TextFormatFlags titleFlags =
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

            Size nameSize = TextRenderer.MeasureText(g, AppMeta.Name, Theme.FontHeading, new Size(SidebarWidth - 54, h), titleFlags);
            int nameWidth = Math.Min(nameSize.Width + 2, SidebarWidth - 56);
            Rectangle nameRect = new Rectangle(47, 0, nameWidth, h);
            TextRenderer.DrawText(g, AppMeta.Name, Theme.FontHeading, nameRect, Theme.TextPrimary, titleFlags);

            string verText = "v" + AppMeta.Version;
            Size verSize = TextRenderer.MeasureText(g, verText, Theme.FontMicro, new Size(64, 18), titleFlags);
            int verX = nameRect.Right + 7;
            int verW = verSize.Width + 10;
            if (verX + verW <= SidebarWidth - 10)
            {
                Rectangle verPill = new Rectangle(verX, (h - 17) / 2 + 1, verW, 17);
                using (GraphicsPath vp = Theme.CreateRoundedRect(verPill, 5))
                {
                    using (SolidBrush pillBg = new SolidBrush(Color.FromArgb(0x16, 0x16, 0x1C)))
                    {
                        g.FillPath(pillBg, vp);
                    }
                    using (Pen pillBorder = new Pen(Theme.BorderSubtle, 1f))
                    {
                        g.DrawPath(pillBorder, vp);
                    }
                }
                TextRenderer.DrawText(
                    g,
                    verText,
                    Theme.FontMicro,
                    verPill,
                    Theme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // Right-side subtle active view breadcrumb and live transfer indicator
            int rightLimit = _btnWinMin.Left - 14;
            if (rightLimit > SidebarWidth + 140)
            {
                // Subtle vertical separator tick before window buttons
                using (Pen tickPen = new Pen(Theme.BorderSubtle, 1f))
                {
                    g.DrawLine(tickPen, _btnWinMin.Left - 1, 11, _btnWinMin.Left - 1, h - 11);
                }

                string viewTitle = (_activeTabIndex >= 0 && _activeTabIndex < _tabNames.Length)
                    ? _tabNames[_activeTabIndex]
                    : "Download";
                string viewIcon = (_activeTabIndex >= 0 && _activeTabIndex < _tabIconKeys.Length)
                    ? _tabIconKeys[_activeTabIndex]
                    : "download";

                Size viewSize = TextRenderer.MeasureText(g, viewTitle, Theme.FontSmall, new Size(160, h), titleFlags);
                int cursorX = rightLimit - viewSize.Width;

                Rectangle viewRect = new Rectangle(cursorX, 0, viewSize.Width + 2, h);
                TextRenderer.DrawText(g, viewTitle, Theme.FontSmall, viewRect, Theme.TextSecondary, titleFlags);

                cursorX -= 18;
                Rectangle viewIconRect = new Rectangle(cursorX, (h - 12) / 2, 12, 12);
                Theme.DrawGlyph(g, viewIcon, viewIconRect, Theme.TextMuted, 1.45f);

                if (_pendingTransferCount > 0 && cursorX > SidebarWidth + 120)
                {
                    string transferText = _pendingTransferCount == 1
                        ? "1 transfer active"
                        : string.Format("{0} transfers active", _pendingTransferCount);
                    Size trSize = TextRenderer.MeasureText(g, transferText, Theme.FontSmall, new Size(160, h), titleFlags);
                    int pillW = trSize.Width + 22;
                    int pillX = cursorX - 16 - pillW;

                    if (pillX > SidebarWidth + 16)
                    {
                        Rectangle statusPill = new Rectangle(pillX, (h - 22) / 2, pillW, 22);
                        using (GraphicsPath sp = Theme.CreateRoundedRect(statusPill, 11))
                        {
                            using (SolidBrush spBg = new SolidBrush(Color.FromArgb(0x18, 0x14, 0x18)))
                            {
                                g.FillPath(spBg, sp);
                            }
                            using (Pen spBorder = new Pen(Color.FromArgb(0x45, 0xFF, 0x4F, 0x5E), 1f))
                            {
                                g.DrawPath(spBorder, sp);
                            }
                        }

                        using (SolidBrush dotBrush = new SolidBrush(Theme.Accent))
                        {
                            g.FillEllipse(dotBrush, statusPill.X + 8, statusPill.Y + 8, 6, 6);
                        }

                        Rectangle trRect = new Rectangle(statusPill.X + 18, statusPill.Y, trSize.Width + 2, statusPill.Height);
                        TextRenderer.DrawText(g, transferText, Theme.FontSmall, trRect, Theme.TextPrimary, titleFlags);
                    }
                }
            }
        }

        private void InspectEnginesInBackground()
        {
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                EngineStatus status = null;
                try
                {
                    status = _engineManager.Inspect();
                }
                catch
                {
                    status = new EngineStatus();
                }

                if (this.IsDisposed || !this.IsHandleCreated)
                {
                    return;
                }

                this.BeginInvoke(new Action(delegate()
                {
                    if (!this.IsDisposed)
                    {
                        ApplyEngineStatus(status);
                    }
                }));
            });
        }

        private void ApplyEngineStatus(EngineStatus status)
        {
            if (status != null && status.IsReady)
            {
                _badgeEngineStatus.ShowDot = true;
                _badgeEngineStatus.BadgeText = "Engines Ready";
                _badgeEngineStatus.BadgeColor = Theme.Success;
                _lblEngineSub.Text = "yt-dlp + FFmpeg ready";
                _lblEngineSub.ForeColor = Theme.TextMuted;
            }
            else
            {
                _badgeEngineStatus.ShowDot = true;
                _badgeEngineStatus.BadgeText = "Setup Engines";
                _badgeEngineStatus.BadgeColor = Theme.Warning;
                if (status != null && !status.HasYtDlp && !status.HasFfmpeg)
                {
                    _lblEngineSub.Text = "Install yt-dlp & FFmpeg";
                }
                else if (status != null && !status.HasYtDlp)
                {
                    _lblEngineSub.Text = "Missing yt-dlp - click to setup";
                }
                else
                {
                    _lblEngineSub.Text = "Missing FFmpeg - click to setup";
                }
                _lblEngineSub.ForeColor = Theme.Warning;
            }

            _badgeEngineStatus.Invalidate();
        }

        private void SwitchTab(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= _views.Length)
            {
                return;
            }

            _activeTabIndex = tabIndex;

            for (int i = 0; i < _navButtons.Length; i++)
            {
                _navButtons[i].IsActive = (i == tabIndex);
                _navButtons[i].Invalidate();
            }

            for (int i = 0; i < _views.Length; i++)
            {
                _views[i].Visible = (i == tabIndex);
            }

            _titleBar.Invalidate();

            if (tabIndex == TabQueue)
            {
                _queueView.RefreshQueue();
            }
            else if (tabIndex == TabHistory)
            {
                _historyView.ReloadHistory();
            }
            else if (tabIndex == TabSettings)
            {
                _settingsView.RefreshEngineStatus();
            }
        }

        private void OnNavButtonClick(object sender, EventArgs e)
        {
            NavTabButton btn = sender as NavTabButton;
            if (btn != null && btn.Tag is int)
            {
                SwitchTab((int)btn.Tag);
            }
        }

        private void OnEngineStatusClick(object sender, EventArgs e)
        {
            SwitchTab(TabSettings);
            ShowStatusToast("Manage or install yt-dlp and FFmpeg in Engine Setup.");
        }

        private void OnEngineCardMouseEnter(object sender, EventArgs e)
        {
            _engineStatusCard.BorderColor = Theme.BorderStrong;
        }

        private void OnEngineCardMouseLeave(object sender, EventArgs e)
        {
            Point pt = _engineStatusCard.PointToClient(Cursor.Position);
            if (!_engineStatusCard.ClientRectangle.Contains(pt))
            {
                _engineStatusCard.BorderColor = Theme.BorderSubtle;
            }
        }

        private void OnNavigateToQueueRequested()
        {
            SwitchTab(TabQueue);
        }

        private void OnOpenEngineSettingsRequested()
        {
            SwitchTab(TabSettings);
        }

        private void OnRedownloadUrlRequested(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return;
            }
            SwitchTab(TabDownload);
            _downloadView.SetUrlAndPreview(url);
            ShowStatusToast("Loaded URL from history.");
        }

        private void OnSettingsSaved(AppSettings updated)
        {
            if (updated == null)
            {
                return;
            }

            _settings = updated.Clone();
            _queueManager.MaxConcurrent = _settings.MaxConcurrentDownloads;
            _clipboardWatcher.Enabled = _enableTrayAndWatcher && _settings.ClipboardWatcherEnabled;
            _downloadView.UpdateSettings(_settings);
            UpdateClipboardMetaLabel();

            if (!_clipboardWatcher.Enabled)
            {
                _clipboardBanner.Visible = false;
            }
        }

        private void OnEngineStatusChanged(EngineStatus status)
        {
            if (this.IsDisposed)
            {
                return;
            }
            if (this.InvokeRequired)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action<EngineStatus>(OnEngineStatusChanged), status);
                }
                return;
            }

            ApplyEngineStatus(status);
        }

        private void OnQueueChanged()
        {
            ScheduleQueueBadgeUpdate();
        }

        private void OnQueueJobUpdated(DownloadJob job)
        {
            ScheduleQueueBadgeUpdate();
        }

        private void OnQueueJobCompleted(DownloadJob job)
        {
            if (this.IsDisposed || !this.IsHandleCreated)
            {
                return;
            }

            this.BeginInvoke(new Action(delegate()
            {
                if (this.IsDisposed)
                {
                    return;
                }

                UpdateQueueBadge();
                if (_activeTabIndex == TabHistory)
                {
                    _historyView.ReloadHistory();
                }

                if (job != null)
                {
                    string name = !string.IsNullOrEmpty(job.Title) ? job.Title : job.Url;
                    if (job.Status == JobStatus.Completed)
                    {
                        ShowStatusToast("Completed: " + name);
                    }
                    else if (job.Status == JobStatus.Failed)
                    {
                        ShowStatusToast("Failed: " + name);
                    }
                }
            }));
        }

        private void OnAllJobsFinished()
        {
            if (this.IsDisposed || !this.IsHandleCreated)
            {
                return;
            }

            this.BeginInvoke(new Action(delegate()
            {
                if (this.IsDisposed)
                {
                    return;
                }

                UpdateQueueBadge();
                ShowStatusToast("All queued downloads finished.");

                if (_enableTrayAndWatcher && _settings.TrayNotifications && _trayIcon != null)
                {
                    _trayIcon.ShowBalloonTip(
                        4000,
                        AppMeta.Name,
                        "All queued downloads have finished.",
                        ToolTipIcon.Info);
                }

                if (_enableTrayAndWatcher &&
                    _settings.OpenFolderOnQueueFinish &&
                    !string.IsNullOrEmpty(_settings.OutputDirectory) &&
                    Directory.Exists(_settings.OutputDirectory))
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = "explorer.exe";
                        psi.Arguments = "\"" + _settings.OutputDirectory + "\"";
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                    catch
                    {
                        // Ignore Explorer open failure
                    }
                }
            }));
        }

        private void ScheduleQueueBadgeUpdate()
        {
            if (this.IsDisposed || !this.IsHandleCreated)
            {
                return;
            }

            this.BeginInvoke(new Action(delegate()
            {
                if (!this.IsDisposed)
                {
                    UpdateQueueBadge();
                }
            }));
        }

        private void UpdateQueueBadge()
        {
            int pending = _queueManager.ActiveCount + _queueManager.QueuedCount;
            bool countChanged = (_pendingTransferCount != pending);
            _pendingTransferCount = pending;

            string badge = pending > 0 ? pending.ToString() : "";
            if (!string.Equals(_btnNavQueue.BadgeText, badge, StringComparison.Ordinal))
            {
                _btnNavQueue.BadgeText = badge;
                _btnNavQueue.Invalidate();
            }

            if (countChanged)
            {
                _titleBar.Invalidate();
            }
        }

        private void OnMediaUrlCopied(string url)
        {
            if (!_enableTrayAndWatcher || !_settings.ClipboardWatcherEnabled || string.IsNullOrEmpty(url))
            {
                return;
            }
            if (this.IsDisposed || !this.IsHandleCreated)
            {
                return;
            }

            this.BeginInvoke(new Action(delegate()
            {
                if (this.IsDisposed)
                {
                    return;
                }

                _detectedClipboardUrl = url.Trim();
                MediaPlatform platform = PlatformDetector.Detect(_detectedClipboardUrl);
                string platformName = PlatformDetector.GetPlatformDisplayName(platform);

                _badgeClipPlatform.ShowDot = true;
                _badgeClipPlatform.BadgeText = platformName;
                _badgeClipPlatform.BadgeColor = Theme.GetPlatformColor(platform);
                Size sz = TextRenderer.MeasureText(
                    _badgeClipPlatform.BadgeText,
                    Theme.FontSmall,
                    new Size(180, 24),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                _badgeClipPlatform.Size = new Size(Math.Max(74, sz.Width + 26), 24);
                _badgeClipPlatform.Invalidate();

                _lblClipUrl.Text = string.Format("Copied {0} link detected  -  {1}", platformName, _detectedClipboardUrl);
                _clipboardBanner.Visible = true;
                LayoutClipboardBanner();

                ShowStatusToast(string.Format("Detected copied {0} link.", platformName));
            }));
        }

        private void OnClipLoadClick(object sender, EventArgs e)
        {
            string url = _detectedClipboardUrl;
            _clipboardBanner.Visible = false;
            _detectedClipboardUrl = "";

            if (string.IsNullOrEmpty(url))
            {
                return;
            }

            _clipboardWatcher.IgnoreNextUrl(url);
            SwitchTab(TabDownload);
            _downloadView.SetUrlAndPreview(url);
            ShowStatusToast("Loaded link from clipboard.");
        }

        private void OnClipDismissClick(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(_detectedClipboardUrl))
            {
                _clipboardWatcher.IgnoreNextUrl(_detectedClipboardUrl);
            }
            _detectedClipboardUrl = "";
            _clipboardBanner.Visible = false;
        }

        private void LayoutClipboardBanner()
        {
            int w = _clipboardBanner.ClientSize.Width;
            if (w <= 0)
            {
                return;
            }

            _btnClipDismiss.Location = new Point(w - 16 - _btnClipDismiss.Width, 9);
            _btnClipLoad.Location = new Point(_btnClipDismiss.Left - 8 - _btnClipLoad.Width, 9);

            int textX = _badgeClipPlatform.Right + 12;
            int textW = Math.Max(120, _btnClipLoad.Left - textX - 12);
            _lblClipUrl.Location = new Point(textX, 10);
            _lblClipUrl.Size = new Size(textW, 26);
        }

        private void OnClipboardBannerResize(object sender, EventArgs e)
        {
            LayoutClipboardBanner();
        }

        private void ShowStatusToast(string message)
        {
            if (this.IsDisposed)
            {
                return;
            }
            if (this.InvokeRequired)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action<string>(ShowStatusToast), message);
                }
                return;
            }

            _lblStatusText.Text = !string.IsNullOrEmpty(message) ? message : "Ready";
            _lblStatusText.ForeColor = Theme.TextPrimary;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void OnToastTimerTick(object sender, EventArgs e)
        {
            _toastTimer.Stop();
            _lblStatusText.ForeColor = Theme.TextMuted;
        }

        private void UpdateClipboardMetaLabel()
        {
            if (!_enableTrayAndWatcher)
            {
                _lblStatusMeta.Text = "Headless Mode";
                return;
            }

            _lblStatusMeta.Text = _settings.ClipboardWatcherEnabled
                ? "Clipboard Watcher: ON"
                : "Clipboard Watcher: OFF";
        }

        private void OnMainFormResize(object sender, EventArgs e)
        {
            if (this.IsDisposed)
            {
                return;
            }

            bool isMax = (this.WindowState == FormWindowState.Maximized);
            _btnWinMax.IsMaximizedState = isMax;

            Padding targetPad = isMax ? new Padding(0) : new Padding(1);
            if (this.Padding != targetPad)
            {
                this.Padding = targetPad;
            }

            Padding viewPad = isMax ? new Padding(0) : new Padding(0, 0, 2, 0);
            if (_viewHost.Padding != viewPad)
            {
                _viewHost.Padding = viewPad;
            }

            this.Invalidate();

            if (_enableTrayAndWatcher &&
                _settings.MinimizeToTray &&
                this.WindowState == FormWindowState.Minimized &&
                _trayIcon != null)
            {
                this.Hide();
                if (!_trayHintShown && _settings.TrayNotifications)
                {
                    _trayHintShown = true;
                    _trayIcon.ShowBalloonTip(
                        2500,
                        AppMeta.Name,
                        "DropFetch is minimized to the system tray. Double-click to restore.",
                        ToolTipIcon.Info);
                }
            }
        }

        private void RestoreFromTray()
        {
            this.Show();
            if (this.WindowState == FormWindowState.Minimized)
            {
                this.WindowState = FormWindowState.Normal;
            }
            this.Activate();
        }

        private void OnSidebarResize(object sender, EventArgs e)
        {
            if (this.IsDisposed)
            {
                return;
            }
            LayoutSidebarFooter();
        }

        private void LayoutSidebarFooter()
        {
            int availW = _sidebarPanel.ClientSize.Width;
            int cardW = Math.Max(160, availW - 28);
            int cardH = 70;
            int y = Math.Max(242, _sidebarPanel.ClientSize.Height - cardH - 16);

            _engineStatusCard.Location = new Point(14, y);
            _engineStatusCard.Size = new Size(cardW, cardH);
            _badgeEngineStatus.Size = new Size(Math.Max(120, cardW - 24), 24);
            _lblEngineSub.Size = new Size(Math.Max(120, cardW - 24), 20);
        }

        private void OnSidebarPaint(object sender, PaintEventArgs e)
        {
            using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
            {
                e.Graphics.DrawLine(pen, _sidebarPanel.Width - 1, 0, _sidebarPanel.Width - 1, _sidebarPanel.Height);
            }
        }

        private void OnClipboardBannerPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;

            // Crisp coral-red left accent bar
            using (SolidBrush accentBar = new SolidBrush(Theme.Accent))
            {
                g.FillRectangle(accentBar, 0, 0, 3, _clipboardBanner.Height);
            }

            // Subtle bottom hairline separator
            using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
            {
                g.DrawLine(pen, 0, _clipboardBanner.Height - 1, _clipboardBanner.Width, _clipboardBanner.Height - 1);
            }
        }

        private void OnStatusBarPaint(object sender, PaintEventArgs e)
        {
            using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
            {
                e.Graphics.DrawLine(pen, 0, 0, _statusBar.Width, 0);
            }
        }

        private static Icon CreateAppIcon()
        {
            try
            {
                using (Bitmap bmp = new Bitmap(32, 32))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    Rectangle r = new Rectangle(1, 1, 29, 29);
                    using (GraphicsPath path = Theme.CreateRoundedRect(r, 8))
                    using (LinearGradientBrush bg = new LinearGradientBrush(
                        r,
                        BrandGradientStart,
                        BrandGradientEnd,
                        LinearGradientMode.ForwardDiagonal))
                    {
                        g.FillPath(bg, path);
                    }

                    Theme.DrawGlyph(g, "brand", new Rectangle(7, 7, 18, 18), Color.White, 2.2f);

                    IntPtr hIcon = bmp.GetHicon();
                    try
                    {
                        using (Icon temp = Icon.FromHandle(hIcon))
                        {
                            return (Icon)temp.Clone();
                        }
                    }
                    finally
                    {
                        DestroyIcon(hIcon);
                    }
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
