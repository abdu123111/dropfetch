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
    public sealed class HistoryView : UserControl
    {
        private const int RowHeight = 68;
        private const int RowSpacing = 8;

        private readonly SettingsStore _settingsStore;
        private readonly ToolTip _toolTip;
        private readonly System.Windows.Forms.Timer _searchDebounceTimer;
        private readonly List<MediaPlatform?> _platformFilterValues;

        private Panel _headerPanel;
        private Label _titleLabel;
        private PillBadge _countBadge;
        private AccentButton _refreshBtn;
        private AccentButton _clearBtn;

        private Panel _filterBar;
        private ModernInput _searchInput;
        private ModernDropdown _platformDropdown;

        private Panel _listPanel;
        private bool _suppressFilterEvents;

        public event Action<string> RedownloadUrlRequested;
        public event Action<string> StatusNotification;

        public HistoryView(SettingsStore settingsStore)
        {
            if (settingsStore == null)
            {
                throw new ArgumentNullException("settingsStore");
            }

            _settingsStore = settingsStore;
            _platformFilterValues = new List<MediaPlatform?>();

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 350;
            _toolTip.ReshowDelay = 150;
            _toolTip.AutoPopDelay = 7000;

            _searchDebounceTimer = new System.Windows.Forms.Timer();
            _searchDebounceTimer.Interval = 180;
            _searchDebounceTimer.Tick += SearchDebounceTimer_Tick;

            DoubleBuffered = true;
            BackColor = Theme.BgWindow;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBody;
            Dock = DockStyle.Fill;
            Padding = new Padding(24, 18, 24, 18);

            BuildLayout();
            ReloadHistory();
        }

        private void BuildLayout()
        {
            SuspendLayout();

            // 1. Linear-style clean header
            _headerPanel = new Panel();
            _headerPanel.Dock = DockStyle.Top;
            _headerPanel.Height = 38;
            _headerPanel.BackColor = Theme.BgWindow;

            _titleLabel = new Label();
            _titleLabel.Text = "History";
            _titleLabel.Font = Theme.FontTitle;
            _titleLabel.ForeColor = Theme.TextPrimary;
            _titleLabel.BackColor = Theme.BgWindow;
            _titleLabel.UseMnemonic = false;
            _titleLabel.AutoSize = true;
            _titleLabel.Location = new Point(0, 4);

            _countBadge = new PillBadge();
            _countBadge.BadgeColor = Theme.TextMuted;
            _countBadge.BadgeText = "0 items";
            _countBadge.ShowDot = false;
            _countBadge.Size = new Size(74, 22);

            _clearBtn = new AccentButton();
            _clearBtn.Text = "Clear";
            _clearBtn.IconKey = "trash";
            _clearBtn.BaseColor = Theme.BorderStrong;
            _clearBtn.HoverColor = Theme.Danger;
            _clearBtn.ForeColor = Theme.TextSecondary;
            _clearBtn.IsOutline = true;
            _clearBtn.CornerRadius = 7;
            _clearBtn.Font = Theme.FontSmall;
            _clearBtn.Size = new Size(82, 30);
            _clearBtn.Click += ClearBtn_Click;
            _toolTip.SetToolTip(_clearBtn, "Clear all history records (files on disk are kept)");

            _refreshBtn = new AccentButton();
            _refreshBtn.Text = "Refresh";
            _refreshBtn.IconKey = "retry";
            _refreshBtn.BaseColor = Theme.BorderStrong;
            _refreshBtn.HoverColor = Theme.BorderFocus;
            _refreshBtn.ForeColor = Theme.TextSecondary;
            _refreshBtn.IsOutline = true;
            _refreshBtn.CornerRadius = 7;
            _refreshBtn.Font = Theme.FontSmall;
            _refreshBtn.Size = new Size(92, 30);
            _refreshBtn.Click += RefreshBtn_Click;
            _toolTip.SetToolTip(_refreshBtn, "Reload download history");

            _headerPanel.Controls.Add(_titleLabel);
            _headerPanel.Controls.Add(_countBadge);
            _headerPanel.Controls.Add(_refreshBtn);
            _headerPanel.Controls.Add(_clearBtn);
            _headerPanel.Resize += HeaderPanel_Resize;

            // 2. Sleek filter bar (ModernInput + ModernDropdown)
            Panel filterSpacer = new Panel();
            filterSpacer.Dock = DockStyle.Top;
            filterSpacer.Height = 12;
            filterSpacer.BackColor = Theme.BgWindow;

            _filterBar = new Panel();
            _filterBar.Dock = DockStyle.Top;
            _filterBar.Height = 36;
            _filterBar.BackColor = Theme.BgWindow;

            _searchInput = new ModernInput();
            _searchInput.IconKey = "search";
            _searchInput.Placeholder = "Search title, URL, or file...";
            _searchInput.CornerRadius = 8;
            _searchInput.Location = new Point(0, 0);
            _searchInput.Size = new Size(420, 36);
            _searchInput.TextChanged += SearchInput_TextChanged;
            _searchInput.EnterPressed += SearchInput_EnterPressed;
            if (_searchInput.InnerTextBox != null)
            {
                _searchInput.InnerTextBox.KeyDown += SearchInnerBox_KeyDown;
            }

            _platformDropdown = new ModernDropdown();
            _platformDropdown.CornerRadius = 8;
            _platformDropdown.Size = new Size(176, 36);
            PopulatePlatformFilter();
            _platformDropdown.SelectedIndexChanged += PlatformDropdown_SelectedIndexChanged;

            _filterBar.Controls.Add(_searchInput);
            _filterBar.Controls.Add(_platformDropdown);
            _filterBar.Resize += FilterBar_Resize;

            Panel listSpacer = new Panel();
            listSpacer.Dock = DockStyle.Top;
            listSpacer.Height = 14;
            listSpacer.BackColor = Theme.BgWindow;

            // 3. Clean scrollable list area
            _listPanel = new Panel();
            _listPanel.Dock = DockStyle.Fill;
            _listPanel.BackColor = Theme.BgWindow;
            ControlStyler.StylePanelScroll(_listPanel);
            _listPanel.Resize += ListPanel_Resize;

            // Reverse docking order for WinForms Fill + Top stacking
            Controls.Add(_listPanel);
            Controls.Add(listSpacer);
            Controls.Add(_filterBar);
            Controls.Add(filterSpacer);
            Controls.Add(_headerPanel);

            PositionHeaderControls();
            PositionFilterControls();

            ResumeLayout(true);
        }

        private void PopulatePlatformFilter()
        {
            _suppressFilterEvents = true;
            try
            {
                _platformFilterValues.Clear();
                List<string> labels = new List<string>();

                _platformFilterValues.Add(null);
                labels.Add("All Platforms");

                MediaPlatform[] allPlatforms = (MediaPlatform[])Enum.GetValues(typeof(MediaPlatform));
                for (int i = 0; i < allPlatforms.Length; i++)
                {
                    MediaPlatform p = allPlatforms[i];
                    _platformFilterValues.Add(p);
                    labels.Add(PlatformDetector.GetPlatformDisplayName(p));
                }

                _platformDropdown.SetItems(labels, 0);
            }
            finally
            {
                _suppressFilterEvents = false;
            }
        }

        public void ReloadHistory()
        {
            if (IsHandleCreated && InvokeRequired)
            {
                BeginInvoke(new Action(ReloadHistory));
                return;
            }

            string query = _searchInput != null && _searchInput.Text != null
                ? _searchInput.Text.Trim()
                : string.Empty;
            MediaPlatform? selectedPlatform = GetSelectedPlatformFilter();
            bool hasFilter = !string.IsNullOrEmpty(query) || selectedPlatform.HasValue;

            List<HistoryEntry> entries = new List<HistoryEntry>();
            int totalCount = 0;

            try
            {
                List<HistoryEntry> matched = _settingsStore.SearchHistory(query, selectedPlatform);
                if (matched != null)
                {
                    entries.AddRange(matched);
                }

                if (hasFilter)
                {
                    List<HistoryEntry> all = _settingsStore.LoadHistory();
                    totalCount = all != null ? all.Count : entries.Count;
                }
                else
                {
                    totalCount = entries.Count;
                }
            }
            catch (Exception ex)
            {
                RaiseStatus(string.Format("Failed to load history: {0}", ex.Message));
            }

            // Show newest entries first while staying resilient to non-ISO strings.
            entries.Sort(CompareEntriesNewestFirst);

            UpdateCountBadge(entries.Count, totalCount, hasFilter);
            _clearBtn.Enabled = totalCount > 0;

            RenderHistoryRows(entries, hasFilter);
        }

        private void UpdateCountBadge(int shownCount, int totalCount, bool hasFilter)
        {
            string badgeText;
            if (totalCount == 0)
            {
                badgeText = "0 items";
            }
            else if (hasFilter)
            {
                badgeText = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} of {1}",
                    shownCount,
                    totalCount);
            }
            else
            {
                badgeText = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} {1}",
                    totalCount,
                    totalCount == 1 ? "item" : "items");
            }

            _countBadge.BadgeText = badgeText;
            _countBadge.BadgeColor = hasFilter ? Theme.Accent : Theme.TextMuted;
            Size measured = TextRenderer.MeasureText(
                badgeText,
                Theme.FontMicro,
                new Size(180, 22),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            _countBadge.Width = Math.Max(64, measured.Width + 20);
            _countBadge.Invalidate();
            PositionHeaderControls();
        }

        private void RenderHistoryRows(List<HistoryEntry> entries, bool hasFilter)
        {
            _listPanel.SuspendLayout();
            try
            {
                _listPanel.AutoScrollPosition = Point.Empty;
                DisposeListControls();

                if (entries.Count == 0)
                {
                    DarkCardPanel emptyCard = BuildEmptyStateCard(hasFilter);
                    _listPanel.Controls.Add(emptyCard);
                }
                else
                {
                    for (int i = 0; i < entries.Count; i++)
                    {
                        DarkCardPanel rowCard = CreateHistoryRow(entries[i]);
                        _listPanel.Controls.Add(rowCard);
                    }
                }

                LayoutRows();
            }
            finally
            {
                _listPanel.ResumeLayout(true);
            }
        }

        private DarkCardPanel BuildEmptyStateCard(bool hasFilter)
        {
            DarkCardPanel card = new DarkCardPanel();
            card.Tag = "EMPTY_STATE";
            card.Size = new Size(460, hasFilter ? 196 : 154);
            card.CornerRadius = 12;
            card.CardColor = Theme.BgSurface;
            card.BorderColor = Theme.BorderSubtle;
            card.ShowTopHighlight = true;

            EmptyGlyphBox iconBox = new EmptyGlyphBox(hasFilter ? "search" : "history");
            iconBox.Name = "EmptyGlyphBox";
            iconBox.BackColor = Theme.BgSurface;
            iconBox.Size = new Size(44, 44);
            iconBox.Location = new Point((card.Width - 44) / 2, 24);

            Label heading = new Label();
            heading.Text = hasFilter ? "No matching downloads" : "No download history yet";
            heading.Font = Theme.FontHeading;
            heading.ForeColor = Theme.TextPrimary;
            heading.BackColor = Theme.BgSurface;
            heading.UseMnemonic = false;
            heading.TextAlign = ContentAlignment.MiddleCenter;
            heading.Location = new Point(24, 78);
            heading.Size = new Size(card.Width - 48, 24);
            heading.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            Label desc = new Label();
            desc.Text = hasFilter
                ? "Try another search term or switch back to All Platforms."
                : "Completed downloads appear here with quick Play, Copy, and Re-run actions.";
            desc.Font = Theme.FontSmall;
            desc.ForeColor = Theme.TextMuted;
            desc.BackColor = Theme.BgSurface;
            desc.UseMnemonic = false;
            desc.TextAlign = ContentAlignment.MiddleCenter;
            desc.Location = new Point(28, 106);
            desc.Size = new Size(card.Width - 56, 32);
            desc.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            card.Controls.Add(iconBox);
            card.Controls.Add(heading);
            card.Controls.Add(desc);

            if (hasFilter)
            {
                AccentButton resetBtn = new AccentButton();
                resetBtn.Text = "Reset Filters";
                resetBtn.IconKey = "retry";
                resetBtn.BaseColor = Theme.BorderStrong;
                resetBtn.HoverColor = Theme.BorderFocus;
                resetBtn.ForeColor = Theme.TextPrimary;
                resetBtn.IsOutline = true;
                resetBtn.CornerRadius = 7;
                resetBtn.Font = Theme.FontSmall;
                resetBtn.Size = new Size(124, 30);
                resetBtn.Name = "ResetFiltersButton";
                resetBtn.Click += ResetFiltersBtn_Click;
                card.Controls.Add(resetBtn);
            }

            return card;
        }

        private DarkCardPanel CreateHistoryRow(HistoryEntry entry)
        {
            DarkCardPanel card = new DarkCardPanel();
            card.Height = RowHeight;
            card.CornerRadius = 10;
            card.CardColor = Theme.BgSurface;
            card.BorderColor = Theme.BorderSubtle;
            card.ShowTopHighlight = true;
            card.Width = 760;

            bool fileExists = SafeFileExists(entry.OutputFilePath);

            // Right-aligned compact ghost action buttons (vertically centered)
            int rightCursor = card.Width - 12;
            int btnH = 28;
            int btnY = (RowHeight - btnH) / 2;
            int gap = 4;

            AccentButton deleteBtn = CreateRowButton("Delete", "trash", Theme.BorderStrong, Theme.Danger, Theme.TextMuted, 76, btnH);
            rightCursor -= deleteBtn.Width;
            deleteBtn.Location = new Point(rightCursor, btnY);
            deleteBtn.Click += delegate(object s, EventArgs e) { HandleDeleteEntry(entry); };
            _toolTip.SetToolTip(deleteBtn, "Remove entry from history");

            rightCursor -= gap;
            AccentButton rerunBtn = CreateRowButton("Re-run", "retry", Theme.BorderStrong, Theme.Accent, Theme.TextPrimary, 78, btnH);
            rightCursor -= rerunBtn.Width;
            rerunBtn.Location = new Point(rightCursor, btnY);
            rerunBtn.Enabled = !string.IsNullOrEmpty(entry.Url);
            rerunBtn.Click += delegate(object s, EventArgs e) { HandleRedownload(entry); };
            _toolTip.SetToolTip(rerunBtn, "Load this URL into the Download tab");

            rightCursor -= gap;
            AccentButton copyFileBtn = CreateRowButton("Copy", "copy", Theme.BorderStrong, Theme.Success, Theme.TextSecondary, 70, btnH);
            rightCursor -= copyFileBtn.Width;
            copyFileBtn.Location = new Point(rightCursor, btnY);
            copyFileBtn.Enabled = fileExists;
            copyFileBtn.Click += delegate(object s, EventArgs e) { HandleCopyFile(entry); };
            _toolTip.SetToolTip(copyFileBtn, "Copy file to clipboard (ready to paste in Discord)");

            rightCursor -= gap;
            AccentButton openFolderBtn = CreateRowButton("Folder", "folder", Theme.BorderStrong, Theme.BorderFocus, Theme.TextSecondary, 76, btnH);
            rightCursor -= openFolderBtn.Width;
            openFolderBtn.Location = new Point(rightCursor, btnY);
            openFolderBtn.Enabled = HasAccessibleFolder(entry.OutputFilePath);
            openFolderBtn.Click += delegate(object s, EventArgs e) { HandleOpenFolder(entry); };
            _toolTip.SetToolTip(openFolderBtn, "Reveal file in Explorer");

            rightCursor -= gap;
            AccentButton playBtn = CreateRowButton("Play", "play", Theme.BorderStrong, Theme.BorderFocus, Theme.TextPrimary, 66, btnH);
            rightCursor -= playBtn.Width;
            playBtn.Location = new Point(rightCursor, btnY);
            playBtn.Enabled = fileExists;
            playBtn.Click += delegate(object s, EventArgs e) { HandleOpenFile(entry); };
            _toolTip.SetToolTip(playBtn, "Play downloaded file");

            int leftLimit = Math.Max(140, playBtn.Left - 14);

            // Top-left: Colored platform dot + pill
            string platformName = PlatformDetector.GetPlatformDisplayName(entry.Platform);
            Size pillSize = TextRenderer.MeasureText(
                platformName,
                Theme.FontMicro,
                new Size(140, 20),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int pillWidth = Math.Max(74, Math.Min(116, pillSize.Width + 28));

            PillBadge platformBadge = new PillBadge();
            platformBadge.BadgeColor = Theme.GetPlatformColor(entry.Platform);
            platformBadge.BadgeText = platformName;
            platformBadge.ShowDot = true;
            platformBadge.Location = new Point(14, 12);
            platformBadge.Size = new Size(pillWidth, 21);

            // Top-left (next to pill): Bold title
            string displayTitle = !string.IsNullOrEmpty(entry.Title)
                ? entry.Title
                : (!string.IsNullOrEmpty(entry.Url) ? entry.Url : "(Untitled download)");

            int titleX = platformBadge.Right + 10;
            Label titleLabel = new Label();
            titleLabel.Text = displayTitle;
            titleLabel.Font = Theme.FontBodyBold;
            titleLabel.ForeColor = Theme.TextPrimary;
            titleLabel.BackColor = Theme.BgSurface;
            titleLabel.UseMnemonic = false;
            titleLabel.AutoEllipsis = true;
            titleLabel.TextAlign = ContentAlignment.MiddleLeft;
            titleLabel.Location = new Point(titleX, 11);
            titleLabel.Size = new Size(Math.Max(60, leftLimit - titleX), 22);
            titleLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            string tooltipText = BuildRowTooltip(entry, fileExists);
            _toolTip.SetToolTip(titleLabel, tooltipText);

            // Bottom-left: Subtle mode / quality / size / date metadata line
            string modeStr = FormatModeQuality(entry.Mode, entry.Quality);
            string sizeStr = entry.FileSizeBytes > 0
                ? PlatformDetector.FormatBytes(entry.FileSizeBytes)
                : "Size unknown";
            string dateStr = FormatCompletedDate(entry.CompletedAtUtc);

            string metaText = string.Format(
                CultureInfo.InvariantCulture,
                "{0}  \u2022  {1}  \u2022  {2}",
                modeStr,
                sizeStr,
                dateStr);
            if (!fileExists)
            {
                metaText = metaText + "  \u2022  File missing";
            }

            Label metaLabel = new Label();
            metaLabel.Text = metaText;
            metaLabel.Font = Theme.FontSmall;
            metaLabel.ForeColor = fileExists ? Theme.TextMuted : Theme.Warning;
            metaLabel.BackColor = Theme.BgSurface;
            metaLabel.UseMnemonic = false;
            metaLabel.AutoEllipsis = true;
            metaLabel.TextAlign = ContentAlignment.MiddleLeft;
            metaLabel.Location = new Point(15, 39);
            metaLabel.Size = new Size(Math.Max(80, leftLimit - 15), 18);
            metaLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _toolTip.SetToolTip(metaLabel, tooltipText);

            card.Controls.Add(platformBadge);
            card.Controls.Add(titleLabel);
            card.Controls.Add(metaLabel);
            card.Controls.Add(playBtn);
            card.Controls.Add(openFolderBtn);
            card.Controls.Add(copyFileBtn);
            card.Controls.Add(rerunBtn);
            card.Controls.Add(deleteBtn);

            // Subtle hairline border hover polish across card + passive children
            EventHandler onEnter = delegate(object s, EventArgs e)
            {
                card.BorderColor = Theme.BorderStrong;
            };
            EventHandler onLeave = delegate(object s, EventArgs e)
            {
                if (!card.IsDisposed)
                {
                    Point pt = card.PointToClient(Cursor.Position);
                    if (!card.ClientRectangle.Contains(pt))
                    {
                        card.BorderColor = Theme.BorderSubtle;
                    }
                }
            };

            card.MouseEnter += onEnter;
            card.MouseLeave += onLeave;
            titleLabel.MouseEnter += onEnter;
            titleLabel.MouseLeave += onLeave;
            metaLabel.MouseEnter += onEnter;
            metaLabel.MouseLeave += onLeave;
            platformBadge.MouseEnter += onEnter;
            platformBadge.MouseLeave += onLeave;

            return card;
        }

        private static AccentButton CreateRowButton(
            string text,
            string iconKey,
            Color baseColor,
            Color hoverColor,
            Color foreColor,
            int width,
            int height)
        {
            AccentButton btn = new AccentButton();
            btn.Text = text;
            btn.IconKey = iconKey;
            btn.BaseColor = baseColor;
            btn.HoverColor = hoverColor;
            btn.ForeColor = foreColor;
            btn.IsOutline = true;
            btn.Font = Theme.FontSmall;
            btn.CornerRadius = 6;
            btn.Size = new Size(width, height);
            btn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            return btn;
        }

        private void LayoutRows()
        {
            if (_listPanel == null || _listPanel.Controls.Count == 0)
            {
                return;
            }

            bool willOverflow = (_listPanel.Controls.Count * (RowHeight + RowSpacing)) > _listPanel.ClientSize.Height;
            int scrollMargin = (!_listPanel.VerticalScroll.Visible && willOverflow) ? 20 : 6;
            int targetWidth = Math.Max(600, _listPanel.ClientSize.Width - scrollMargin);
            int scrollX = _listPanel.AutoScrollPosition.X;
            int y = _listPanel.AutoScrollPosition.Y;

            for (int i = 0; i < _listPanel.Controls.Count; i++)
            {
                Control ctrl = _listPanel.Controls[i];
                if (string.Equals(ctrl.Tag as string, "EMPTY_STATE", StringComparison.Ordinal))
                {
                    int emptyWidth = Math.Min(targetWidth, 460);
                    int emptyX = Math.Max(0, (_listPanel.ClientSize.Width - emptyWidth) / 2);
                    int emptyY = Math.Max(28, (_listPanel.ClientSize.Height - ctrl.Height) / 3);
                    ctrl.SetBounds(emptyX, emptyY, emptyWidth, ctrl.Height);

                    Control[] iconMatches = ctrl.Controls.Find("EmptyGlyphBox", false);
                    if (iconMatches.Length > 0)
                    {
                        Control iconCtrl = iconMatches[0];
                        iconCtrl.Location = new Point((ctrl.Width - iconCtrl.Width) / 2, 24);
                    }

                    Control[] resetMatches = ctrl.Controls.Find("ResetFiltersButton", false);
                    if (resetMatches.Length > 0)
                    {
                        Control resetBtn = resetMatches[0];
                        resetBtn.Location = new Point((ctrl.Width - resetBtn.Width) / 2, 148);
                    }
                    return;
                }

                ctrl.SetBounds(scrollX, y, targetWidth, ctrl.Height);
                y += ctrl.Height + RowSpacing;
            }
        }

        private void DisposeListControls()
        {
            while (_listPanel.Controls.Count > 0)
            {
                Control ctrl = _listPanel.Controls[0];
                _listPanel.Controls.RemoveAt(0);
                ctrl.Dispose();
            }
        }

        private MediaPlatform? GetSelectedPlatformFilter()
        {
            if (_platformDropdown == null)
            {
                return null;
            }

            int idx = _platformDropdown.SelectedIndex;
            if (idx < 0 || idx >= _platformFilterValues.Count)
            {
                return null;
            }

            return _platformFilterValues[idx];
        }

        private void HandleOpenFile(HistoryEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.OutputFilePath) || !SafeFileExists(entry.OutputFilePath))
            {
                RaiseStatus("File no longer exists on disk.");
                ReloadHistory();
                return;
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(entry.OutputFilePath);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                RaiseStatus(string.Format("Could not open file: {0}", ex.Message));
            }
        }

        private void HandleOpenFolder(HistoryEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.OutputFilePath))
            {
                RaiseStatus("No output folder recorded for this entry.");
                return;
            }

            try
            {
                if (SafeFileExists(entry.OutputFilePath))
                {
                    ProcessStartInfo psi = new ProcessStartInfo(
                        "explorer.exe",
                        string.Format("/select,\"{0}\"", entry.OutputFilePath));
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    return;
                }

                string folder = Path.GetDirectoryName(entry.OutputFilePath);
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                {
                    ProcessStartInfo psi = new ProcessStartInfo(
                        "explorer.exe",
                        string.Format("\"{0}\"", folder));
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    return;
                }

                RaiseStatus("Output folder no longer exists.");
            }
            catch (Exception ex)
            {
                RaiseStatus(string.Format("Could not open folder: {0}", ex.Message));
            }
        }

        private void HandleCopyFile(HistoryEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.OutputFilePath) || !SafeFileExists(entry.OutputFilePath))
            {
                RaiseStatus("File no longer exists on disk.");
                ReloadHistory();
                return;
            }

            bool ok = DownloadQueueManager.CopyFileToClipboard(entry.OutputFilePath);
            if (ok)
            {
                RaiseStatus("File copied to clipboard - paste directly into Discord.");
            }
            else
            {
                RaiseStatus("Failed to copy file to clipboard.");
            }
        }

        private void HandleRedownload(HistoryEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Url))
            {
                RaiseStatus("No source URL saved for this entry.");
                return;
            }

            Action<string> handler = RedownloadUrlRequested;
            if (handler != null)
            {
                handler(entry.Url);
            }
            RaiseStatus("Sent URL to Download tab.");
        }

        private void HandleDeleteEntry(HistoryEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Id))
            {
                return;
            }

            try
            {
                _settingsStore.RemoveHistory(entry.Id);
                ReloadHistory();
                RaiseStatus("Removed entry from history.");
            }
            catch (Exception ex)
            {
                RaiseStatus(string.Format("Failed to remove entry: {0}", ex.Message));
            }
        }

        private void RefreshBtn_Click(object sender, EventArgs e)
        {
            ReloadHistory();
            RaiseStatus("History refreshed.");
        }

        private void ClearBtn_Click(object sender, EventArgs e)
        {
            DialogResult confirm = MessageBox.Show(
                this,
                "Clear all download history entries?\n\nDownloaded files on disk will not be deleted.",
                "Clear Download History",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
            {
                return;
            }

            try
            {
                _settingsStore.ClearHistory();
                ReloadHistory();
                RaiseStatus("Download history cleared.");
            }
            catch (Exception ex)
            {
                RaiseStatus(string.Format("Failed to clear history: {0}", ex.Message));
            }
        }

        private void ResetFiltersBtn_Click(object sender, EventArgs e)
        {
            _suppressFilterEvents = true;
            try
            {
                _searchInput.Text = string.Empty;
                if (_platformFilterValues.Count > 0)
                {
                    _platformDropdown.SelectedIndex = 0;
                }
            }
            finally
            {
                _suppressFilterEvents = false;
            }

            _searchDebounceTimer.Stop();
            ReloadHistory();
        }

        private void SearchInput_TextChanged(object sender, EventArgs e)
        {
            if (_suppressFilterEvents)
            {
                return;
            }

            _searchDebounceTimer.Stop();
            _searchDebounceTimer.Start();
        }

        private void SearchInput_EnterPressed(object sender, EventArgs e)
        {
            _searchDebounceTimer.Stop();
            ReloadHistory();
        }

        private void SearchInnerBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && !string.IsNullOrEmpty(_searchInput.Text))
            {
                e.SuppressKeyPress = true;
                _searchInput.Text = string.Empty;
            }
        }

        private void SearchDebounceTimer_Tick(object sender, EventArgs e)
        {
            _searchDebounceTimer.Stop();
            ReloadHistory();
        }

        private void PlatformDropdown_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressFilterEvents)
            {
                return;
            }

            ReloadHistory();
        }

        private void HeaderPanel_Resize(object sender, EventArgs e)
        {
            PositionHeaderControls();
        }

        private void PositionHeaderControls()
        {
            if (_headerPanel == null)
            {
                return;
            }

            int right = _headerPanel.ClientSize.Width;
            int badgeY = _titleLabel.Top + Math.Max(0, (_titleLabel.Height - _countBadge.Height) / 2 + 1);
            _countBadge.Location = new Point(_titleLabel.Right + 10, badgeY);

            int btnY = Math.Max(0, (_headerPanel.Height - _clearBtn.Height) / 2);
            _clearBtn.Location = new Point(Math.Max(260, right - _clearBtn.Width), btnY);
            _refreshBtn.Location = new Point(Math.Max(160, _clearBtn.Left - 8 - _refreshBtn.Width), btnY);
        }

        private void FilterBar_Resize(object sender, EventArgs e)
        {
            PositionFilterControls();
        }

        private void PositionFilterControls()
        {
            if (_filterBar == null)
            {
                return;
            }

            int w = _filterBar.ClientSize.Width;
            int dropW = _platformDropdown.Width;
            int dropX = Math.Max(220, w - dropW);
            _platformDropdown.SetBounds(dropX, 0, dropW, 36);

            int searchW = Math.Max(160, dropX - 10);
            _searchInput.SetBounds(0, 0, searchW, 36);
        }

        private void ListPanel_Resize(object sender, EventArgs e)
        {
            LayoutRows();
        }

        private void RaiseStatus(string message)
        {
            Action<string> handler = StatusNotification;
            if (handler != null && !string.IsNullOrEmpty(message))
            {
                handler(message);
            }
        }

        private static int CompareEntriesNewestFirst(HistoryEntry a, HistoryEntry b)
        {
            DateTime dtA;
            DateTime dtB;
            bool okA = TryParseUtc(a != null ? a.CompletedAtUtc : null, out dtA);
            bool okB = TryParseUtc(b != null ? b.CompletedAtUtc : null, out dtB);

            if (okA && okB)
            {
                return dtB.CompareTo(dtA);
            }
            if (okA)
            {
                return -1;
            }
            if (okB)
            {
                return 1;
            }

            return string.Compare(
                b != null ? (b.CompletedAtUtc ?? string.Empty) : string.Empty,
                a != null ? (a.CompletedAtUtc ?? string.Empty) : string.Empty,
                StringComparison.Ordinal);
        }

        private static bool TryParseUtc(string isoText, out DateTime result)
        {
            if (string.IsNullOrEmpty(isoText))
            {
                result = DateTime.MinValue;
                return false;
            }

            return DateTime.TryParse(
                isoText,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out result);
        }

        private static string FormatCompletedDate(string isoUtc)
        {
            DateTime utc;
            if (!TryParseUtc(isoUtc, out utc))
            {
                return string.IsNullOrEmpty(isoUtc) ? "-" : isoUtc;
            }

            DateTime local = utc.ToLocalTime();
            DateTime today = DateTime.Now.Date;
            if (local.Date == today)
            {
                return string.Format(CultureInfo.InvariantCulture, "Today, {0}", local.ToString("HH:mm", CultureInfo.InvariantCulture));
            }
            if (local.Date == today.AddDays(-1))
            {
                return string.Format(CultureInfo.InvariantCulture, "Yesterday, {0}", local.ToString("HH:mm", CultureInfo.InvariantCulture));
            }

            return local.ToString("MMM dd, yyyy HH:mm", CultureInfo.InvariantCulture);
        }

        private static string FormatModeQuality(DownloadMode mode, VideoQuality quality)
        {
            switch (mode)
            {
                case DownloadMode.VideoMp4:
                    return string.Format(CultureInfo.InvariantCulture, "MP4 {0}", FormatQualityShort(quality));
                case DownloadMode.AudioMp3:
                    return "MP3 320k";
                case DownloadMode.AudioWav:
                    return "WAV PCM";
                case DownloadMode.AudioM4a:
                    return "M4A Audio";
                case DownloadMode.Discord20Mb:
                    return "Discord 20MB";
                case DownloadMode.Gif:
                    return "GIF Clip";
                default:
                    return mode.ToString();
            }
        }

        private static string FormatQualityShort(VideoQuality quality)
        {
            switch (quality)
            {
                case VideoQuality.Q2160p:
                    return "4K";
                case VideoQuality.Q1440p:
                    return "1440p";
                case VideoQuality.Q1080p:
                    return "1080p";
                case VideoQuality.Q720p:
                    return "720p";
                case VideoQuality.Q480p:
                    return "480p";
                case VideoQuality.Best:
                default:
                    return "Best";
            }
        }

        private static string BuildRowTooltip(HistoryEntry entry, bool fileExists)
        {
            string title = !string.IsNullOrEmpty(entry.Title) ? entry.Title : "(Untitled)";
            string url = !string.IsNullOrEmpty(entry.Url) ? entry.Url : "-";
            string path = !string.IsNullOrEmpty(entry.OutputFilePath) ? entry.OutputFilePath : "-";
            string state = fileExists ? "On disk" : "File not found on disk";

            return string.Format(CultureInfo.InvariantCulture, "{0}\nURL: {1}\nFile: {2} ({3})", title, url, path, state);
        }

        private static bool SafeFileExists(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            try
            {
                return File.Exists(path);
            }
            catch
            {
                return false;
            }
        }

        private static bool HasAccessibleFolder(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return false;
            }

            try
            {
                if (File.Exists(filePath))
                {
                    return true;
                }
                string dir = Path.GetDirectoryName(filePath);
                return !string.IsNullOrEmpty(dir) && Directory.Exists(dir);
            }
            catch
            {
                return false;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_searchDebounceTimer != null)
                {
                    _searchDebounceTimer.Stop();
                    _searchDebounceTimer.Tick -= SearchDebounceTimer_Tick;
                    _searchDebounceTimer.Dispose();
                }

                if (_listPanel != null)
                {
                    DisposeListControls();
                }

                if (_toolTip != null)
                {
                    _toolTip.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        private sealed class EmptyGlyphBox : Control
        {
            private readonly string _iconKey;

            public EmptyGlyphBox(string iconKey)
            {
                _iconKey = iconKey ?? "history";
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
                Size = new Size(44, 44);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using (GraphicsPath path = Theme.CreateRoundedRect(rect, 11))
                using (SolidBrush fillBrush = new SolidBrush(Theme.BgSurfaceAlt))
                using (Pen borderPen = new Pen(Theme.BorderSubtle, 1f))
                {
                    g.FillPath(fillBrush, path);
                    g.DrawPath(borderPen, path);
                }

                Rectangle glyphRect = new Rectangle(12, 12, Math.Max(8, Width - 24), Math.Max(8, Height - 24));
                Theme.DrawGlyph(g, _iconKey, glyphRect, Theme.TextMuted, 1.6f);
            }
        }
    }
}
