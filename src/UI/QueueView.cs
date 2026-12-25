using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using DropFetch.Core;
using DropFetch.Services;

namespace DropFetch.UI
{
    public sealed class QueueView : UserControl
    {
        private sealed class BufferedScrollPanel : Panel
        {
            public BufferedScrollPanel()
            {
                this.DoubleBuffered = true;
                this.SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw,
                    true);
                this.UpdateStyles();
            }
        }

        private sealed class ModeTagPill : Control
        {
            private string _tagText;

            public ModeTagPill()
            {
                _tagText = "";
                this.SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint,
                    true);
                this.UpdateStyles();
                this.Font = Theme.FontSmall;
                this.Size = new Size(80, 22);
                this.TabStop = false;
            }

            public string TagText
            {
                get { return _tagText; }
                set
                {
                    string next = value ?? "";
                    if (!string.Equals(_tagText, next, StringComparison.Ordinal))
                    {
                        _tagText = next;
                        Size sz = TextRenderer.MeasureText(
                            _tagText,
                            Theme.FontSmall,
                            new Size(220, 22),
                            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                        this.Size = new Size(Math.Max(58, sz.Width + 18), 22);
                        this.Invalidate();
                    }
                }
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Painted in OnPaint to avoid flicker
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush parentBrush = new SolidBrush(Theme.BgSurface))
                {
                    g.FillRectangle(parentBrush, this.ClientRectangle);
                }

                Rectangle r = new Rectangle(0, 0, Math.Max(1, this.Width - 1), Math.Max(1, this.Height - 1));
                using (GraphicsPath path = Theme.CreateRoundedRect(r, 6))
                {
                    using (SolidBrush fill = new SolidBrush(Theme.BgSurfaceAlt))
                    {
                        g.FillPath(fill, path);
                    }
                    using (Pen border = new Pen(Theme.BorderSubtle, 1f))
                    {
                        g.DrawPath(border, path);
                    }
                }

                TextRenderer.DrawText(
                    g,
                    _tagText,
                    Theme.FontSmall,
                    this.ClientRectangle,
                    Theme.TextSecondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }

        private sealed class EmptyQueueState : Control
        {
            public EmptyQueueState()
            {
                this.SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint,
                    true);
                this.UpdateStyles();
                this.Size = new Size(540, 146);
                this.BackColor = Theme.BgWindow;
                this.TabStop = false;
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Painted in OnPaint to avoid flicker
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush bg = new SolidBrush(Theme.BgWindow))
                {
                    g.FillRectangle(bg, this.ClientRectangle);
                }

                // Subtle centered vector queue emblem
                int emblemSize = 48;
                Rectangle emblemBox = new Rectangle((this.Width - emblemSize) / 2, 10, emblemSize, emblemSize);
                using (GraphicsPath ep = Theme.CreateRoundedRect(emblemBox, 12))
                {
                    using (SolidBrush eb = new SolidBrush(Theme.BgSurface))
                    {
                        g.FillPath(eb, ep);
                    }
                    using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
                    {
                        g.DrawPath(pen, ep);
                    }
                }

                Rectangle glyphRect = new Rectangle(emblemBox.X + 13, emblemBox.Y + 13, 22, 22);
                Theme.DrawGlyph(g, "queue", glyphRect, Theme.TextMuted, 1.6f);

                TextFormatFlags centerFlags =
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

                Rectangle titleRect = new Rectangle(10, 72, this.Width - 20, 26);
                TextRenderer.DrawText(g, "No active transfers", Theme.FontHeading, titleRect, Theme.TextSecondary, centerFlags);

                Rectangle hintRect = new Rectangle(10, 100, this.Width - 20, 22);
                TextRenderer.DrawText(
                    g,
                    "Paste a URL in Download or copy a supported link to queue transfers.",
                    Theme.FontBody,
                    hintRect,
                    Theme.TextMuted,
                    centerFlags);
            }
        }

        private sealed class PlatformStripeBar : Control
        {
            private Color _stripeColor;

            public PlatformStripeBar(Color initialColor)
            {
                _stripeColor = initialColor;
                this.SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint,
                    true);
                this.UpdateStyles();
                this.Size = new Size(4, 80);
                this.TabStop = false;
            }

            public Color StripeColor
            {
                get { return _stripeColor; }
                set
                {
                    if (_stripeColor != value)
                    {
                        _stripeColor = value;
                        this.Invalidate();
                    }
                }
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Painted in OnPaint to avoid flicker
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush bg = new SolidBrush(Theme.BgSurface))
                {
                    g.FillRectangle(bg, this.ClientRectangle);
                }

                Rectangle bar = new Rectangle(0, 0, Math.Max(2, this.Width - 1), Math.Max(4, this.Height - 1));
                using (GraphicsPath path = Theme.CreateRoundedRect(bar, 2))
                using (SolidBrush brush = new SolidBrush(_stripeColor))
                {
                    g.FillPath(brush, path);
                }
            }
        }

        private sealed class JobCardItem
        {
            public string JobId;
            public string OutputFilePath;
            public string FallbackOutputDir;
            public JobStatus LastStatus;
            public bool StatusInitialized;

            public DarkCardPanel Card;
            public PlatformStripeBar PlatformStripe;
            public PillBadge BadgePlatform;
            public Label LblTitle;
            public ModeTagPill ModePill;
            public ModernProgressBar ProgressBar;
            public Label LblMetrics;
            public Label LblStatusMessage;

            public AccentButton BtnCancel;
            public AccentButton BtnRetry;
            public AccentButton BtnOpenFile;
            public AccentButton BtnOpenFolder;
            public AccentButton BtnCopyFile;
            public AccentButton BtnRemove;
        }

        private readonly DownloadQueueManager _queueManager;
        private readonly Dictionary<string, JobCardItem> _cardsByJobId;
        private readonly List<string> _orderedIds;

        // Header controls
        private readonly Panel _headerPanel;
        private readonly Label _lblTitle;
        private readonly PillBadge _badgeActive;
        private readonly PillBadge _badgeQueued;
        private readonly PillBadge _badgeCompleted;
        private readonly PillBadge _badgePaused;
        private readonly AccentButton _btnPauseResume;
        private readonly AccentButton _btnRetryFailed;
        private readonly AccentButton _btnClearFinished;
        private readonly AccentButton _btnOpenOutputFolder;

        // Scrollable transfer deck
        private readonly BufferedScrollPanel _listPanel;
        private readonly EmptyQueueState _emptyState;

        private const int HeaderSingleRowHeight = 68;
        private const int HeaderCompactHeight = 100;
        private const int CardHeight = 116;
        private const int CardSpacing = 10;

        public event Action<string> StatusNotification;

        public QueueView(DownloadQueueManager queueManager)
        {
            if (queueManager == null)
            {
                throw new ArgumentNullException("queueManager");
            }

            _queueManager = queueManager;
            _cardsByJobId = new Dictionary<string, JobCardItem>(StringComparer.Ordinal);
            _orderedIds = new List<string>();

            this.BackColor = Theme.BgWindow;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.DoubleBuffered = true;

            // Header bar
            _headerPanel = new Panel();
            _headerPanel.Dock = DockStyle.Top;
            _headerPanel.Height = HeaderSingleRowHeight;
            _headerPanel.BackColor = Theme.BgWindow;
            _headerPanel.Paint += OnHeaderPaint;
            _headerPanel.Resize += OnHeaderResize;

            _lblTitle = new Label();
            _lblTitle.Text = "Transfer Queue";
            _lblTitle.Font = Theme.FontHero;
            _lblTitle.ForeColor = Theme.TextPrimary;
            _lblTitle.BackColor = Theme.BgWindow;
            _lblTitle.UseMnemonic = false;
            _lblTitle.AutoSize = true;
            _lblTitle.Location = new Point(28, 17);

            _badgeActive = new PillBadge();
            _badgeActive.ShowDot = true;
            _badgeActive.BadgeColor = Theme.Accent;
            _badgeActive.BadgeText = "0 Active";
            _badgeActive.Size = new Size(86, 24);

            _badgeQueued = new PillBadge();
            _badgeQueued.ShowDot = true;
            _badgeQueued.BadgeColor = Theme.Warning;
            _badgeQueued.BadgeText = "0 Queued";
            _badgeQueued.Size = new Size(92, 24);

            _badgeCompleted = new PillBadge();
            _badgeCompleted.ShowDot = true;
            _badgeCompleted.BadgeColor = Theme.Success;
            _badgeCompleted.BadgeText = "0 Done";
            _badgeCompleted.Size = new Size(82, 24);

            _badgePaused = new PillBadge();
            _badgePaused.ShowDot = true;
            _badgePaused.BadgeColor = Theme.Warning;
            _badgePaused.BadgeText = "Paused";
            _badgePaused.Size = new Size(82, 24);
            _badgePaused.Visible = false;

            _btnPauseResume = CreateGhostButton("Pause Queue", "", Theme.TextPrimary, 124);
            _btnPauseResume.Click += OnPauseResumeClick;

            _btnRetryFailed = CreateGhostButton("Retry Failed", "retry", Theme.TextSecondary, 116);
            _btnRetryFailed.Click += OnRetryFailedClick;

            _btnClearFinished = CreateGhostButton("Clear Finished", "trash", Theme.TextSecondary, 128);
            _btnClearFinished.Click += OnClearFinishedClick;

            _btnOpenOutputFolder = CreateGhostButton("Open Folder", "folder", Theme.TextPrimary, 118);
            _btnOpenOutputFolder.Click += OnOpenOutputFolderClick;

            _headerPanel.Controls.Add(_lblTitle);
            _headerPanel.Controls.Add(_badgeActive);
            _headerPanel.Controls.Add(_badgeQueued);
            _headerPanel.Controls.Add(_badgeCompleted);
            _headerPanel.Controls.Add(_badgePaused);
            _headerPanel.Controls.Add(_btnPauseResume);
            _headerPanel.Controls.Add(_btnRetryFailed);
            _headerPanel.Controls.Add(_btnClearFinished);
            _headerPanel.Controls.Add(_btnOpenOutputFolder);

            // Scrollable transfer list host
            _listPanel = new BufferedScrollPanel();
            _listPanel.Dock = DockStyle.Fill;
            _listPanel.BackColor = Theme.BgWindow;
            _listPanel.AutoScroll = true;
            ControlStyler.StylePanelScroll(_listPanel);
            _listPanel.Resize += OnListResize;

            // Minimalist empty state (no giant awkward box)
            _emptyState = new EmptyQueueState();
            _listPanel.Controls.Add(_emptyState);

            this.Controls.Add(_listPanel);
            this.Controls.Add(_headerPanel);

            _queueManager.JobUpdated += OnManagerJobUpdated;
            _queueManager.QueueChanged += OnManagerQueueChanged;
            _queueManager.JobCompleted += OnManagerJobCompleted;

            LayoutHeader();
            SyncQueueList();
        }

        public void RefreshQueue()
        {
            if (this.IsDisposed)
            {
                return;
            }
            if (this.InvokeRequired)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(RefreshQueue));
                }
                return;
            }

            SyncQueueList();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _queueManager.JobUpdated -= OnManagerJobUpdated;
                _queueManager.QueueChanged -= OnManagerQueueChanged;
                _queueManager.JobCompleted -= OnManagerJobCompleted;
            }
            base.Dispose(disposing);
        }

        private void OnManagerJobUpdated(DownloadJob job)
        {
            if (job == null || this.IsDisposed || !this.IsHandleCreated)
            {
                return;
            }

            this.BeginInvoke(new Action(delegate()
            {
                if (this.IsDisposed)
                {
                    return;
                }

                JobCardItem item;
                if (_cardsByJobId.TryGetValue(job.Id, out item))
                {
                    UpdateJobCard(item, job);
                    UpdateHeaderCountsFromSnapshot();
                }
                else
                {
                    SyncQueueList();
                }
            }));
        }

        private void OnManagerQueueChanged()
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
                SyncQueueList();
            }));
        }

        private void OnManagerJobCompleted(DownloadJob job)
        {
            if (job == null || this.IsDisposed || !this.IsHandleCreated)
            {
                return;
            }

            this.BeginInvoke(new Action(delegate()
            {
                if (this.IsDisposed)
                {
                    return;
                }

                JobCardItem item;
                if (_cardsByJobId.TryGetValue(job.Id, out item))
                {
                    UpdateJobCard(item, job);
                    UpdateHeaderCountsFromSnapshot();
                }
                else
                {
                    SyncQueueList();
                }
            }));
        }

        private void SyncQueueList()
        {
            List<DownloadJob> snapshot = _queueManager.GetSnapshot();
            if (snapshot == null)
            {
                snapshot = new List<DownloadJob>();
            }

            HashSet<string> activeIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i] != null && !string.IsNullOrEmpty(snapshot[i].Id))
                {
                    activeIds.Add(snapshot[i].Id);
                }
            }

            List<string> toRemove = new List<string>();
            foreach (string existingId in _cardsByJobId.Keys)
            {
                if (!activeIds.Contains(existingId))
                {
                    toRemove.Add(existingId);
                }
            }

            bool structureChanged = toRemove.Count > 0;
            if (structureChanged)
            {
                _listPanel.SuspendLayout();
            }

            try
            {
                for (int i = 0; i < toRemove.Count; i++)
                {
                    string remId = toRemove[i];
                    JobCardItem oldItem = _cardsByJobId[remId];
                    _cardsByJobId.Remove(remId);
                    _listPanel.Controls.Remove(oldItem.Card);
                    oldItem.Card.Dispose();
                }

                List<string> newOrder = new List<string>(snapshot.Count);
                for (int i = 0; i < snapshot.Count; i++)
                {
                    DownloadJob job = snapshot[i];
                    if (job == null || string.IsNullOrEmpty(job.Id))
                    {
                        continue;
                    }

                    newOrder.Add(job.Id);

                    JobCardItem item;
                    if (!_cardsByJobId.TryGetValue(job.Id, out item))
                    {
                        if (!structureChanged)
                        {
                            structureChanged = true;
                            _listPanel.SuspendLayout();
                        }
                        item = CreateJobCard(job);
                        _cardsByJobId[job.Id] = item;
                        _listPanel.Controls.Add(item.Card);
                    }

                    UpdateJobCard(item, job);
                }

                _orderedIds.Clear();
                _orderedIds.AddRange(newOrder);
            }
            finally
            {
                if (structureChanged)
                {
                    _listPanel.ResumeLayout(false);
                }
            }

            UpdateHeaderCounts(snapshot);
            LayoutJobCards();
        }

        private JobCardItem CreateJobCard(DownloadJob job)
        {
            JobCardItem item = new JobCardItem();
            item.JobId = job.Id;
            Color platformColor = Theme.GetPlatformColor(job.Platform);

            DarkCardPanel card = new DarkCardPanel();
            card.CardColor = Theme.BgSurface;
            card.BorderColor = Theme.BorderSubtle;
            card.CornerRadius = 10;
            card.ShowTopHighlight = true;
            card.Height = CardHeight;
            item.Card = card;

            PlatformStripeBar stripe = new PlatformStripeBar(platformColor);
            stripe.Location = new Point(6, 14);
            stripe.Size = new Size(4, CardHeight - 28);
            item.PlatformStripe = stripe;

            PillBadge badge = new PillBadge();
            badge.ShowDot = true;
            badge.BadgeColor = platformColor;
            badge.BadgeText = PlatformDetector.GetPlatformDisplayName(job.Platform);
            Size badgeSz = TextRenderer.MeasureText(
                badge.BadgeText,
                Theme.FontSmall,
                new Size(180, 22),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            badge.Size = new Size(Math.Max(68, badgeSz.Width + 26), 22);
            item.BadgePlatform = badge;

            Label lblTitle = new Label();
            lblTitle.Font = Theme.FontBodyBold;
            lblTitle.ForeColor = Theme.TextPrimary;
            lblTitle.BackColor = Theme.BgSurface;
            lblTitle.UseMnemonic = false;
            lblTitle.AutoEllipsis = true;
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;
            item.LblTitle = lblTitle;

            ModeTagPill modePill = new ModeTagPill();
            modePill.TagText = FormatModeQualityTag(job.Options);
            item.ModePill = modePill;

            // Ultra-clean 8px ModernProgressBar with NO text smashed inside
            ModernProgressBar bar = new ModernProgressBar();
            bar.Value = 0;
            bar.FillColor = Theme.Accent;
            bar.OverlayText = "";
            bar.Height = 8;
            item.ProgressBar = bar;

            // Clean mono readout row right below the 8px progress bar
            Label lblMetrics = new Label();
            lblMetrics.Font = Theme.FontMono;
            lblMetrics.ForeColor = Theme.TextSecondary;
            lblMetrics.BackColor = Theme.BgSurface;
            lblMetrics.UseMnemonic = false;
            lblMetrics.AutoEllipsis = true;
            lblMetrics.TextAlign = ContentAlignment.MiddleLeft;
            item.LblMetrics = lblMetrics;

            // Subtle secondary status / filename / error row
            Label lblStatus = new Label();
            lblStatus.Font = Theme.FontSmall;
            lblStatus.ForeColor = Theme.TextMuted;
            lblStatus.BackColor = Theme.BgSurface;
            lblStatus.UseMnemonic = false;
            lblStatus.AutoEllipsis = true;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            item.LblStatusMessage = lblStatus;

            // Crisp icon-enhanced action buttons
            item.BtnCancel = CreateCardActionButton("Cancel", "cancel", false, true, Theme.Danger, Color.FromArgb(0xF8, 0x71, 0x71), Theme.Danger, 86);
            item.BtnCancel.Click += delegate(object s, EventArgs e)
            {
                if (_queueManager.CancelJob(item.JobId))
                {
                    RaiseStatusNotification("Cancelled download.");
                }
            };

            item.BtnRetry = CreateCardActionButton("Retry", "retry", true, false, Theme.CtaPrimary, Theme.CtaPrimaryHover, Theme.CtaPrimaryText, 82);
            item.BtnRetry.Click += delegate(object s, EventArgs e)
            {
                if (_queueManager.RetryJob(item.JobId))
                {
                    RaiseStatusNotification("Re-queued download.");
                }
            };

            item.BtnOpenFile = CreateCardActionButton("Open", "play", true, false, Theme.CtaPrimary, Theme.CtaPrimaryHover, Theme.CtaPrimaryText, 80);
            item.BtnOpenFile.Click += delegate(object s, EventArgs e)
            {
                OpenOutputFile(item.OutputFilePath);
            };

            item.BtnOpenFolder = CreateCardActionButton("Folder", "folder", false, true, Theme.BorderStrong, Theme.TextSecondary, Theme.TextPrimary, 86);
            item.BtnOpenFolder.Click += delegate(object s, EventArgs e)
            {
                OpenContainingFolder(item.OutputFilePath, item.FallbackOutputDir);
            };

            item.BtnCopyFile = CreateCardActionButton("Copy for Discord", "copy", false, true, Theme.Accent, Theme.AccentHover, Theme.TextPrimary, 144);
            item.BtnCopyFile.Click += delegate(object s, EventArgs e)
            {
                CopyOutputFile(item.OutputFilePath);
            };

            item.BtnRemove = CreateCardActionButton("Remove", "trash", false, true, Theme.BorderSubtle, Theme.BorderStrong, Theme.TextSecondary, 90);
            item.BtnRemove.Click += delegate(object s, EventArgs e)
            {
                _queueManager.RemoveJob(item.JobId);
            };

            card.Controls.Add(stripe);
            card.Controls.Add(badge);
            card.Controls.Add(lblTitle);
            card.Controls.Add(modePill);
            card.Controls.Add(bar);
            card.Controls.Add(lblMetrics);
            card.Controls.Add(lblStatus);
            card.Controls.Add(item.BtnCancel);
            card.Controls.Add(item.BtnRetry);
            card.Controls.Add(item.BtnOpenFile);
            card.Controls.Add(item.BtnOpenFolder);
            card.Controls.Add(item.BtnCopyFile);
            card.Controls.Add(item.BtnRemove);

            return item;
        }

        private void UpdateJobCard(JobCardItem item, DownloadJob job)
        {
            item.OutputFilePath = job.OutputFilePath;
            item.FallbackOutputDir = job.Options != null ? job.Options.OutputDirectory : "";

            bool needsCardLayout = false;

            Color platformColor = Theme.GetPlatformColor(job.Platform);
            string platformText = PlatformDetector.GetPlatformDisplayName(job.Platform);
            if (!string.Equals(item.BadgePlatform.BadgeText, platformText, StringComparison.Ordinal) ||
                item.PlatformStripe.StripeColor != platformColor)
            {
                item.PlatformStripe.StripeColor = platformColor;
                item.BadgePlatform.BadgeText = platformText;
                item.BadgePlatform.BadgeColor = platformColor;
                Size sz = TextRenderer.MeasureText(
                    platformText,
                    Theme.FontSmall,
                    new Size(180, 22),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                item.BadgePlatform.Size = new Size(Math.Max(68, sz.Width + 26), 22);
                item.BadgePlatform.Invalidate();
                needsCardLayout = true;
            }

            string title = !string.IsNullOrEmpty(job.Title) ? job.Title : job.Url;
            if (!string.Equals(item.LblTitle.Text, title, StringComparison.Ordinal))
            {
                item.LblTitle.Text = title;
            }

            string modeTag = FormatModeQualityTag(job.Options);
            if (!string.Equals(item.ModePill.TagText, modeTag, StringComparison.Ordinal))
            {
                item.ModePill.TagText = modeTag;
                needsCardLayout = true;
            }

            double pct = job.ProgressPercent;
            if (pct < 0.0) pct = 0.0;
            if (pct > 100.0) pct = 100.0;
            if (job.Status == JobStatus.Completed) pct = 100.0;

            Color fillColor = GetStatusColor(job.Status);
            bool progressDirty = Math.Abs(item.ProgressBar.Value - pct) > 0.05 ||
                                 item.ProgressBar.FillColor != fillColor ||
                                 !string.IsNullOrEmpty(item.ProgressBar.OverlayText);

            if (progressDirty)
            {
                item.ProgressBar.Value = pct;
                item.ProgressBar.FillColor = fillColor;
                item.ProgressBar.OverlayText = "";
                item.ProgressBar.Invalidate();
            }

            string metricsLine = BuildMonoReadoutLine(job, pct);
            if (!string.Equals(item.LblMetrics.Text, metricsLine, StringComparison.Ordinal))
            {
                item.LblMetrics.Text = metricsLine;
            }

            Color metricsColor = GetMetricsColor(job.Status);
            if (item.LblMetrics.ForeColor != metricsColor)
            {
                item.LblMetrics.ForeColor = metricsColor;
            }

            string statusLine = BuildStatusMessage(job, _queueManager.IsPaused);
            if (!string.Equals(item.LblStatusMessage.Text, statusLine, StringComparison.Ordinal))
            {
                item.LblStatusMessage.Text = statusLine;
            }

            Color statusColor = job.Status == JobStatus.Failed
                ? Theme.Danger
                : (job.Status == JobStatus.Completed ? Theme.TextSecondary : Theme.TextMuted);
            if (item.LblStatusMessage.ForeColor != statusColor)
            {
                item.LblStatusMessage.ForeColor = statusColor;
            }

            bool statusChanged = !item.StatusInitialized || item.LastStatus != job.Status;
            if (statusChanged)
            {
                item.LastStatus = job.Status;
                item.StatusInitialized = true;

                bool isRunning = job.Status == JobStatus.Queued ||
                                 job.Status == JobStatus.FetchingInfo ||
                                 job.Status == JobStatus.Downloading ||
                                 job.Status == JobStatus.PostProcessing;
                bool isRetryable = job.Status == JobStatus.Failed || job.Status == JobStatus.Cancelled;
                bool isCompleted = job.Status == JobStatus.Completed;

                item.BtnCancel.Visible = isRunning;
                item.BtnRetry.Visible = isRetryable;
                item.BtnOpenFile.Visible = isCompleted;
                item.BtnOpenFolder.Visible = isCompleted;
                item.BtnCopyFile.Visible = isCompleted;
                item.BtnRemove.Visible = !isRunning;
                needsCardLayout = true;
            }

            if (needsCardLayout && item.Card.Width > 0)
            {
                LayoutSingleCard(item, item.Card.Width);
            }
        }

        private void LayoutHeader()
        {
            int w = _headerPanel.ClientSize.Width;
            int rightX = Math.Max(560, w - 28);

            _btnOpenOutputFolder.Location = new Point(rightX - _btnOpenOutputFolder.Width, 18);
            _btnClearFinished.Location = new Point(_btnOpenOutputFolder.Left - 8 - _btnClearFinished.Width, 18);
            _btnRetryFailed.Location = new Point(_btnClearFinished.Left - 8 - _btnRetryFailed.Width, 18);
            _btnPauseResume.Location = new Point(_btnRetryFailed.Left - 8 - _btnPauseResume.Width, 18);

            int badgesWidth = _badgeActive.Width + 8 + _badgeQueued.Width + 8 + _badgeCompleted.Width;
            if (_badgePaused.Visible)
            {
                badgesWidth += 8 + _badgePaused.Width;
            }

            int inlineStartX = _lblTitle.Right + 16;
            bool fitsInline = (inlineStartX + badgesWidth + 16) <= _btnPauseResume.Left;

            if (fitsInline)
            {
                if (_headerPanel.Height != HeaderSingleRowHeight)
                {
                    _headerPanel.Height = HeaderSingleRowHeight;
                }
                int badgeY = 22;
                _badgeActive.Location = new Point(inlineStartX, badgeY);
                _badgeQueued.Location = new Point(_badgeActive.Right + 8, badgeY);
                _badgeCompleted.Location = new Point(_badgeQueued.Right + 8, badgeY);
                _badgePaused.Location = new Point(_badgeCompleted.Right + 8, badgeY);
            }
            else
            {
                if (_headerPanel.Height != HeaderCompactHeight)
                {
                    _headerPanel.Height = HeaderCompactHeight;
                }
                int badgeY = 58;
                _badgeActive.Location = new Point(28, badgeY);
                _badgeQueued.Location = new Point(_badgeActive.Right + 8, badgeY);
                _badgeCompleted.Location = new Point(_badgeQueued.Right + 8, badgeY);
                _badgePaused.Location = new Point(_badgeCompleted.Right + 8, badgeY);
            }

            _headerPanel.Invalidate();
        }

        private void OnHeaderPaint(object sender, PaintEventArgs e)
        {
            int w = _headerPanel.ClientSize.Width;
            int h = _headerPanel.ClientSize.Height;
            if (w <= 56 || h <= 2)
            {
                return;
            }

            using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
            {
                e.Graphics.DrawLine(pen, 28, h - 1, w - 28, h - 1);
            }
        }

        private void LayoutJobCards()
        {
            int padX = 28;
            int availW = _listPanel.ClientSize.Width - (padX * 2);
            if (availW < 620)
            {
                availW = 620;
            }

            if (_orderedIds.Count == 0)
            {
                _emptyState.Visible = true;
                int ex = Math.Max(padX, (_listPanel.ClientSize.Width - _emptyState.Width) / 2);
                int ey = Math.Max(42, ((_listPanel.ClientSize.Height - _emptyState.Height) * 2) / 5);
                _emptyState.Location = new Point(ex, ey);
                _listPanel.AutoScrollMinSize = new Size(0, 0);
                return;
            }

            _emptyState.Visible = false;
            int scrollY = _listPanel.AutoScrollPosition.Y;
            int y = 16;

            for (int i = 0; i < _orderedIds.Count; i++)
            {
                JobCardItem item;
                if (!_cardsByJobId.TryGetValue(_orderedIds[i], out item))
                {
                    continue;
                }

                int targetTop = y + scrollY;
                if (item.Card.Left != padX || item.Card.Top != targetTop)
                {
                    item.Card.Location = new Point(padX, targetTop);
                }
                if (item.Card.Width != availW || item.Card.Height != CardHeight)
                {
                    item.Card.Size = new Size(availW, CardHeight);
                }

                LayoutSingleCard(item, availW);
                y += CardHeight + CardSpacing;
            }

            _listPanel.AutoScrollMinSize = new Size(0, y + 18);
        }

        private void LayoutSingleCard(JobCardItem item, int cardW)
        {
            int padLeft = 20;
            int padRight = 16;

            // Row 1: Platform Badge + Bold Title + Subtle Mode/Quality Pill
            item.BadgePlatform.Location = new Point(padLeft, 14);
            item.ModePill.Location = new Point(cardW - padRight - item.ModePill.Width, 14);

            int titleX = item.BadgePlatform.Right + 10;
            int titleW = Math.Max(120, item.ModePill.Left - titleX - 12);
            item.LblTitle.Location = new Point(titleX, 13);
            item.LblTitle.Size = new Size(titleW, 24);

            // Row 2: Thin 8px ModernProgressBar (clean, zero smashed overlay text)
            item.ProgressBar.Location = new Point(padLeft, 48);
            item.ProgressBar.Size = new Size(Math.Max(200, cardW - padLeft - padRight), 8);

            // Row 3: Action buttons right-aligned, mono readout + status detail left-aligned
            int btnY = 69;
            int rightCursor = cardW - padRight;
            int btnGap = 6;

            AccentButton[] buttonsRightToLeft = new AccentButton[]
            {
                item.BtnRemove,
                item.BtnCancel,
                item.BtnRetry,
                item.BtnCopyFile,
                item.BtnOpenFolder,
                item.BtnOpenFile
            };

            for (int i = 0; i < buttonsRightToLeft.Length; i++)
            {
                AccentButton b = buttonsRightToLeft[i];
                if (!b.Visible)
                {
                    continue;
                }
                rightCursor -= b.Width;
                b.Location = new Point(rightCursor, btnY);
                rightCursor -= btnGap;
            }

            int infoW = Math.Max(160, rightCursor - padLeft - 10);
            item.LblMetrics.Location = new Point(padLeft, 64);
            item.LblMetrics.Size = new Size(infoW, 20);

            item.LblStatusMessage.Location = new Point(padLeft, 85);
            item.LblStatusMessage.Size = new Size(infoW, 20);
        }

        private void UpdateHeaderCountsFromSnapshot()
        {
            List<DownloadJob> snapshot = _queueManager.GetSnapshot();
            UpdateHeaderCounts(snapshot != null ? snapshot : new List<DownloadJob>());
        }

        private void UpdateHeaderCounts(List<DownloadJob> snapshot)
        {
            int active = 0;
            int queued = 0;
            int completed = 0;
            int failed = 0;

            for (int i = 0; i < snapshot.Count; i++)
            {
                DownloadJob j = snapshot[i];
                if (j == null) continue;
                if (j.Status == JobStatus.FetchingInfo ||
                    j.Status == JobStatus.Downloading ||
                    j.Status == JobStatus.PostProcessing)
                {
                    active++;
                }
                else if (j.Status == JobStatus.Queued)
                {
                    queued++;
                }
                else if (j.Status == JobStatus.Completed)
                {
                    completed++;
                }
                else if (j.Status == JobStatus.Failed)
                {
                    failed++;
                }
            }

            bool isPaused = _queueManager.IsPaused;
            bool anyChanged = false;
            if (UpdateStatBadge(_badgeActive, string.Format("{0} Active", active))) anyChanged = true;
            if (UpdateStatBadge(_badgeQueued, string.Format("{0} Queued", queued))) anyChanged = true;
            if (UpdateStatBadge(_badgeCompleted, string.Format("{0} Done", completed))) anyChanged = true;
            if (_badgePaused.Visible != isPaused)
            {
                _badgePaused.Visible = isPaused;
                anyChanged = true;
            }

            SyncHeaderControlButtons(isPaused, failed);

            if (anyChanged)
            {
                LayoutHeader();
            }
        }

        private void SyncHeaderControlButtons(bool isPaused, int failedCount)
        {
            string pauseText = isPaused ? "Resume Queue" : "Pause Queue";
            string pauseIcon = isPaused ? "play" : "";
            Color pauseBase = isPaused ? Theme.Warning : Theme.BorderStrong;
            Color pauseHover = isPaused ? Theme.Lighten(Theme.Warning, 0.14) : Theme.TextSecondary;
            Color pauseFore = isPaused ? Theme.Warning : Theme.TextPrimary;

            if (!string.Equals(_btnPauseResume.Text, pauseText, StringComparison.Ordinal))
            {
                _btnPauseResume.Text = pauseText;
            }
            if (!string.Equals(_btnPauseResume.IconKey, pauseIcon, StringComparison.Ordinal))
            {
                _btnPauseResume.IconKey = pauseIcon;
            }
            if (_btnPauseResume.BaseColor != pauseBase)
            {
                _btnPauseResume.BaseColor = pauseBase;
            }
            if (_btnPauseResume.HoverColor != pauseHover)
            {
                _btnPauseResume.HoverColor = pauseHover;
            }
            if (_btnPauseResume.ForeColor != pauseFore)
            {
                _btnPauseResume.ForeColor = pauseFore;
            }

            Color retryBase = failedCount > 0 ? Theme.Warning : Theme.BorderStrong;
            Color retryHover = failedCount > 0 ? Theme.Lighten(Theme.Warning, 0.14) : Theme.TextSecondary;
            Color retryFore = failedCount > 0 ? Theme.Warning : Theme.TextSecondary;

            if (_btnRetryFailed.BaseColor != retryBase)
            {
                _btnRetryFailed.BaseColor = retryBase;
            }
            if (_btnRetryFailed.HoverColor != retryHover)
            {
                _btnRetryFailed.HoverColor = retryHover;
            }
            if (_btnRetryFailed.ForeColor != retryFore)
            {
                _btnRetryFailed.ForeColor = retryFore;
            }
        }

        private static bool UpdateStatBadge(PillBadge badge, string text)
        {
            if (string.Equals(badge.BadgeText, text, StringComparison.Ordinal))
            {
                return false;
            }
            badge.BadgeText = text;
            Size sz = TextRenderer.MeasureText(
                text,
                Theme.FontSmall,
                new Size(180, 24),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            badge.Size = new Size(Math.Max(78, sz.Width + 28), 24);
            badge.Invalidate();
            return true;
        }

        private void OnHeaderResize(object sender, EventArgs e)
        {
            LayoutHeader();
        }

        private void OnListResize(object sender, EventArgs e)
        {
            LayoutJobCards();
        }

        private void OnPauseResumeClick(object sender, EventArgs e)
        {
            if (_queueManager.IsPaused)
            {
                _queueManager.ResumeQueue();
                RaiseStatusNotification("Resumed download queue.");
            }
            else
            {
                _queueManager.PauseQueue();
                RaiseStatusNotification("Paused download queue. Active transfers will finish.");
            }
            UpdateHeaderCountsFromSnapshot();
        }

        private void OnRetryFailedClick(object sender, EventArgs e)
        {
            int retried = _queueManager.RetryAllFailed();
            if (retried > 0)
            {
                RaiseStatusNotification(string.Format("Re-queued {0} failed job(s).", retried));
            }
            else
            {
                RaiseStatusNotification("No failed jobs to retry.");
            }
        }

        private void OnClearFinishedClick(object sender, EventArgs e)
        {
            int cleared = _queueManager.ClearFinished();
            if (cleared > 0)
            {
                RaiseStatusNotification(string.Format("Cleared {0} finished job(s) from queue.", cleared));
            }
            else
            {
                RaiseStatusNotification("No completed, failed, or cancelled jobs to clear.");
            }
        }

        private void OnOpenOutputFolderClick(object sender, EventArgs e)
        {
            string folder = ResolveBestOutputFolder();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                RaiseStatusNotification("Output folder does not exist yet.");
                return;
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "explorer.exe";
                psi.Arguments = "\"" + folder + "\"";
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                RaiseStatusNotification("Could not open folder: " + ex.Message);
            }
        }

        private string ResolveBestOutputFolder()
        {
            List<DownloadJob> snapshot = _queueManager.GetSnapshot();
            if (snapshot != null)
            {
                for (int i = snapshot.Count - 1; i >= 0; i--)
                {
                    DownloadJob job = snapshot[i];
                    if (job != null && !string.IsNullOrEmpty(job.OutputFilePath))
                    {
                        string dir = Path.GetDirectoryName(job.OutputFilePath);
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        {
                            return dir;
                        }
                    }
                }

                for (int i = snapshot.Count - 1; i >= 0; i--)
                {
                    DownloadJob job = snapshot[i];
                    if (job != null && job.Options != null && !string.IsNullOrEmpty(job.Options.OutputDirectory))
                    {
                        if (Directory.Exists(job.Options.OutputDirectory))
                        {
                            return job.Options.OutputDirectory;
                        }
                    }
                }
            }

            string downloads = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads");
            string dropFetchDir = Path.Combine(downloads, "DropFetch");
            if (Directory.Exists(dropFetchDir))
            {
                return dropFetchDir;
            }
            return downloads;
        }

        private void OpenOutputFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                RaiseStatusNotification("Output file was moved or no longer exists.");
                return;
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = filePath;
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                RaiseStatusNotification("Could not open file: " + ex.Message);
            }
        }

        private void OpenContainingFolder(string filePath, string fallbackDir)
        {
            try
            {
                if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "explorer.exe";
                    psi.Arguments = "/select,\"" + filePath + "\"";
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    return;
                }

                string dir = !string.IsNullOrEmpty(filePath) ? Path.GetDirectoryName(filePath) : fallbackDir;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                {
                    dir = ResolveBestOutputFolder();
                }

                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "explorer.exe";
                    psi.Arguments = "\"" + dir + "\"";
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                else
                {
                    RaiseStatusNotification("Folder not found.");
                }
            }
            catch (Exception ex)
            {
                RaiseStatusNotification("Could not open folder: " + ex.Message);
            }
        }

        private void CopyOutputFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                RaiseStatusNotification("Output file not found to copy.");
                return;
            }

            bool ok = DownloadQueueManager.CopyFileToClipboard(filePath);
            if (ok)
            {
                RaiseStatusNotification("Copied file to clipboard - paste directly into Discord with Ctrl+V.");
            }
            else
            {
                RaiseStatusNotification("Failed to copy file to clipboard.");
            }
        }

        private static AccentButton CreateGhostButton(string text, string iconKey, Color foreColor, int width)
        {
            AccentButton btn = new AccentButton();
            btn.Text = text;
            btn.IconKey = iconKey;
            btn.IsOutline = true;
            btn.IsPrimaryWhite = false;
            btn.BaseColor = Theme.BorderStrong;
            btn.HoverColor = Theme.TextSecondary;
            btn.ForeColor = foreColor;
            btn.CornerRadius = 7;
            btn.Font = Theme.FontSmall;
            btn.Size = new Size(width, 32);
            return btn;
        }

        private static AccentButton CreateCardActionButton(
            string text,
            string iconKey,
            bool isPrimaryWhite,
            bool isOutline,
            Color baseColor,
            Color hoverColor,
            Color foreColor,
            int width)
        {
            AccentButton btn = new AccentButton();
            btn.Text = text;
            btn.IconKey = iconKey;
            btn.IsPrimaryWhite = isPrimaryWhite;
            btn.IsOutline = isOutline;
            btn.BaseColor = baseColor;
            btn.HoverColor = hoverColor;
            btn.ForeColor = foreColor;
            btn.CornerRadius = 7;
            btn.Font = Theme.FontSmall;
            btn.Size = new Size(width, 28);
            btn.Visible = false;
            return btn;
        }

        private static Color GetStatusColor(JobStatus status)
        {
            switch (status)
            {
                case JobStatus.Completed:
                    return Theme.Success;
                case JobStatus.Failed:
                    return Theme.Danger;
                case JobStatus.Cancelled:
                    return Theme.TextMuted;
                case JobStatus.FetchingInfo:
                case JobStatus.PostProcessing:
                    return Theme.Warning;
                default:
                    return Theme.Accent;
            }
        }

        private static Color GetMetricsColor(JobStatus status)
        {
            switch (status)
            {
                case JobStatus.Completed:
                    return Theme.Success;
                case JobStatus.Failed:
                    return Theme.Danger;
                case JobStatus.Downloading:
                    return Theme.TextPrimary;
                case JobStatus.FetchingInfo:
                case JobStatus.PostProcessing:
                    return Theme.Warning;
                default:
                    return Theme.TextSecondary;
            }
        }

        private static string BuildMonoReadoutLine(DownloadJob job, double pct)
        {
            List<string> parts = new List<string>();

            switch (job.Status)
            {
                case JobStatus.Queued:
                    parts.Add("QUEUED");
                    parts.Add("0.0%");
                    break;
                case JobStatus.FetchingInfo:
                    parts.Add("RESOLVING");
                    break;
                case JobStatus.PostProcessing:
                    parts.Add("POST-PROCESSING");
                    if (pct > 0.0)
                    {
                        parts.Add(string.Format("{0:0.0}%", pct));
                    }
                    break;
                case JobStatus.Completed:
                    parts.Add("100%");
                    string savedSize = TryGetCompletedSizeText(job.OutputFilePath);
                    if (!string.IsNullOrEmpty(savedSize))
                    {
                        parts.Add(savedSize);
                    }
                    else if (!string.IsNullOrEmpty(job.SizeText))
                    {
                        parts.Add(job.SizeText);
                    }
                    parts.Add("COMPLETED");
                    break;
                case JobStatus.Failed:
                    parts.Add("FAILED");
                    if (pct > 0.0)
                    {
                        parts.Add(string.Format("{0:0.0}%", pct));
                    }
                    break;
                case JobStatus.Cancelled:
                    parts.Add("CANCELLED");
                    break;
                default:
                    parts.Add(string.Format("{0:0.0}%", pct));
                    if (!string.IsNullOrEmpty(job.SpeedText))
                    {
                        parts.Add(job.SpeedText);
                    }
                    if (!string.IsNullOrEmpty(job.SizeText))
                    {
                        parts.Add(job.SizeText);
                    }
                    if (!string.IsNullOrEmpty(job.EtaText))
                    {
                        parts.Add("ETA " + job.EtaText);
                    }
                    break;
            }

            if (job.Status == JobStatus.PostProcessing && !string.IsNullOrEmpty(job.SizeText))
            {
                parts.Add(job.SizeText);
            }

            return string.Join("  |  ", parts.ToArray());
        }

        private static string TryGetCompletedSizeText(string outputFilePath)
        {
            if (string.IsNullOrEmpty(outputFilePath))
            {
                return "";
            }
            try
            {
                FileInfo fi = new FileInfo(outputFilePath);
                if (fi.Exists)
                {
                    return PlatformDetector.FormatBytes(fi.Length);
                }
            }
            catch
            {
                // Ignore file stat failure
            }
            return "";
        }

        private static string BuildStatusMessage(DownloadJob job, bool isQueuePaused)
        {
            if (job.Status == JobStatus.Failed && !string.IsNullOrEmpty(job.ErrorMessage))
            {
                return job.ErrorMessage;
            }
            if (job.Status == JobStatus.Completed)
            {
                return !string.IsNullOrEmpty(job.OutputFilePath)
                    ? Path.GetFileName(job.OutputFilePath)
                    : "Transfer completed";
            }
            if (job.Status == JobStatus.Queued && isQueuePaused)
            {
                return "Queue paused - click Resume Queue to continue";
            }
            if (!string.IsNullOrEmpty(job.StatusMessage))
            {
                return job.StatusMessage;
            }

            switch (job.Status)
            {
                case JobStatus.Queued:
                    return "Waiting for available download slot...";
                case JobStatus.FetchingInfo:
                    return "Resolving stream formats...";
                case JobStatus.Downloading:
                    return !string.IsNullOrEmpty(job.Url) ? job.Url : "Downloading media...";
                case JobStatus.PostProcessing:
                    return "Merging / converting with FFmpeg...";
                case JobStatus.Cancelled:
                    return "Cancelled by user";
                default:
                    return "Download failed";
            }
        }

        private static string FormatModeQualityTag(DownloadOptions options)
        {
            if (options == null)
            {
                return "MP4";
            }

            string q = FormatQualityShort(options.Quality);
            switch (options.Mode)
            {
                case DownloadMode.VideoMp4:
                    return string.Format("MP4 {0}", q);
                case DownloadMode.AudioMp3:
                    return "MP3 Audio";
                case DownloadMode.AudioWav:
                    return "WAV Audio";
                case DownloadMode.AudioM4a:
                    return "M4A Audio";
                case DownloadMode.Discord20Mb:
                    {
                        double targetMb = (options.DiscordTargetMb > 0.5 && options.DiscordTargetMb <= 500.0)
                            ? options.DiscordTargetMb
                            : AppMeta.DefaultDiscordTargetMb;
                        return string.Format(CultureInfo.InvariantCulture, "Discord <={0:0.#}MB", Math.Ceiling(targetMb));
                    }
                case DownloadMode.Gif:
                    return "GIF Clip";
                default:
                    return "Media";
            }
        }

        private static string FormatQualityShort(VideoQuality quality)
        {
            switch (quality)
            {
                case VideoQuality.Q2160p: return "4K";
                case VideoQuality.Q1440p: return "1440p";
                case VideoQuality.Q1080p: return "1080p";
                case VideoQuality.Q720p: return "720p";
                case VideoQuality.Q480p: return "480p";
                default: return "Best";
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
    }
}
