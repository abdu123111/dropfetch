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
    public sealed class DownloadView : UserControl
    {
        private sealed class GlyphIconBox : Control
        {
            private readonly string _iconKey;
            private Color _iconColor;
            private readonly Color _surfaceColor;

            public GlyphIconBox(string iconKey, Color iconColor, Color surfaceColor)
            {
                _iconKey = iconKey != null ? iconKey : "";
                _iconColor = iconColor;
                _surfaceColor = surfaceColor;

                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint,
                    true);
                UpdateStyles();

                BackColor = surfaceColor;
                Size = new Size(20, 20);
            }

            public Color IconColor
            {
                get { return _iconColor; }
                set
                {
                    if (_iconColor != value)
                    {
                        _iconColor = value;
                        Invalidate();
                    }
                }
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Painted in OnPaint.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width <= 0 || Height <= 0)
                {
                    return;
                }

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush bg = new SolidBrush(_surfaceColor))
                {
                    g.FillRectangle(bg, ClientRectangle);
                }

                int size = Math.Min(Width, Height) - 4;
                if (size < 8)
                {
                    size = Math.Min(Width, Height);
                }
                Rectangle iconRect = new Rectangle((Width - size) / 2, (Height - size) / 2, size, size);
                Theme.DrawGlyph(g, _iconKey, iconRect, _iconColor, 1.6f);
            }
        }

        private sealed class ClearUrlButton : Control
        {
            private bool _isHovered;
            private bool _isPressed;

            public ClearUrlButton()
            {
                _isHovered = false;
                _isPressed = false;

                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint,
                    true);
                UpdateStyles();

                Size = new Size(26, 26);
                BackColor = Theme.BgSurface;
                Cursor = Cursors.Hand;
                TabStop = false;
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
                _isPressed = false;
                Invalidate();
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left)
                {
                    _isPressed = true;
                    Invalidate();
                }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (_isPressed)
                {
                    _isPressed = false;
                    Invalidate();
                }
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Painted in OnPaint.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width <= 0 || Height <= 0)
                {
                    return;
                }

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush outer = new SolidBrush(Theme.BgSurface))
                {
                    g.FillRectangle(outer, ClientRectangle);
                }

                if (_isHovered || _isPressed)
                {
                    Color fill = _isPressed ? Theme.BorderSubtle : Theme.BgSurfaceAlt;
                    Rectangle pill = new Rectangle(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
                    using (GraphicsPath path = Theme.CreateRoundedRect(pill, pill.Height / 2))
                    using (SolidBrush fillBrush = new SolidBrush(fill))
                    {
                        g.FillPath(fillBrush, path);
                    }
                }

                Color glyphColor = _isHovered || _isPressed ? Theme.TextPrimary : Theme.TextMuted;
                Rectangle glyphRect = new Rectangle((Width - 10) / 2, (Height - 10) / 2, 10, 10);
                Theme.DrawGlyph(g, "win-close", glyphRect, glyphColor, 1.45f);
            }
        }

        private sealed class OutputFolderPill : Control
        {
            private string _displayText;
            private bool _isHovered;
            private bool _isPressed;

            public OutputFolderPill()
            {
                _displayText = "Downloads";
                _isHovered = false;
                _isPressed = false;

                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint,
                    true);
                UpdateStyles();

                Font = Theme.FontSmall;
                Cursor = Cursors.Hand;
                Size = new Size(180, 30);
            }

            public string DisplayText
            {
                get { return _displayText; }
                set
                {
                    string next = value != null ? value : "";
                    if (!string.Equals(_displayText, next, StringComparison.Ordinal))
                    {
                        _displayText = next;
                        Invalidate();
                    }
                }
            }

            public int ComputeDesiredWidth(int maxWidth)
            {
                Size sz = TextRenderer.MeasureText(
                    _displayText,
                    Font,
                    new Size(Math.Max(80, maxWidth), 24),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                int desired = sz.Width + 42;
                if (desired < 120)
                {
                    desired = 120;
                }
                if (desired > maxWidth)
                {
                    desired = maxWidth;
                }
                return desired;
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
                _isPressed = false;
                Invalidate();
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left)
                {
                    _isPressed = true;
                    Invalidate();
                }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (_isPressed)
                {
                    _isPressed = false;
                    Invalidate();
                }
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Painted in OnPaint to eliminate flicker.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width <= 0 || Height <= 0)
                {
                    return;
                }

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush outerBrush = new SolidBrush(Theme.BgWindow))
                {
                    g.FillRectangle(outerBrush, ClientRectangle);
                }

                Rectangle pillRect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                int radius = pillRect.Height / 2;

                Color fill = _isPressed ? Theme.BgInput : (_isHovered ? Theme.BgSurfaceAlt : Theme.BgSurface);
                Color border = _isHovered || _isPressed ? Theme.BorderStrong : Theme.BorderSubtle;
                Color iconColor = _isHovered ? Theme.TextPrimary : Theme.TextMuted;
                Color textColor = _isHovered ? Theme.TextPrimary : Theme.TextSecondary;

                using (GraphicsPath path = Theme.CreateRoundedRect(pillRect, radius))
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

                Rectangle iconRect = new Rectangle(12, (Height - 14) / 2, 14, 14);
                Theme.DrawGlyph(g, "folder", iconRect, iconColor, 1.5f);

                Rectangle textRect = new Rectangle(31, 0, Math.Max(10, Width - 42), Height);
                TextRenderer.DrawText(
                    g,
                    _displayText,
                    Font,
                    textRect,
                    textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private sealed class MediaThumbBox : Control
        {
            private Image _thumbnailImage;
            private string _durationOverlay;
            private bool _isLoading;

            public MediaThumbBox()
            {
                _thumbnailImage = null;
                _durationOverlay = "";
                _isLoading = false;

                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint,
                    true);
                UpdateStyles();

                Size = new Size(192, 108);
            }

            public Image ThumbnailImage
            {
                get { return _thumbnailImage; }
                set
                {
                    if (!object.ReferenceEquals(_thumbnailImage, value))
                    {
                        _thumbnailImage = value;
                        Invalidate();
                    }
                }
            }

            public string DurationOverlay
            {
                get { return _durationOverlay; }
                set
                {
                    string next = value != null ? value : "";
                    if (!string.Equals(_durationOverlay, next, StringComparison.Ordinal))
                    {
                        _durationOverlay = next;
                        Invalidate();
                    }
                }
            }

            public bool IsLoading
            {
                get { return _isLoading; }
                set
                {
                    if (_isLoading != value)
                    {
                        _isLoading = value;
                        Invalidate();
                    }
                }
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Fully painted in OnPaint.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Width <= 0 || Height <= 0)
                {
                    return;
                }

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush outerBrush = new SolidBrush(Theme.BgSurface))
                {
                    g.FillRectangle(outerBrush, ClientRectangle);
                }

                Rectangle bounds = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                const int radius = 8;

                using (GraphicsPath clipPath = Theme.CreateRoundedRect(bounds, radius))
                {
                    if (_thumbnailImage != null && _thumbnailImage.Width > 0 && _thumbnailImage.Height > 0)
                    {
                        GraphicsState saved = g.Save();
                        try
                        {
                            g.SetClip(clipPath, CombineMode.Intersect);
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                            float scaleX = (float)Width / (float)_thumbnailImage.Width;
                            float scaleY = (float)Height / (float)_thumbnailImage.Height;
                            float scale = Math.Max(scaleX, scaleY);
                            float drawW = _thumbnailImage.Width * scale;
                            float drawH = _thumbnailImage.Height * scale;
                            float drawX = (Width - drawW) / 2f;
                            float drawY = (Height - drawH) / 2f;

                            g.DrawImage(_thumbnailImage, drawX, drawY, drawW, drawH);
                        }
                        finally
                        {
                            g.Restore(saved);
                        }

                        if (!string.IsNullOrEmpty(_durationOverlay))
                        {
                            PaintDurationOverlay(g);
                        }

                        using (Pen rimPen = new Pen(Color.FromArgb(42, 255, 255, 255), 1f))
                        {
                            g.DrawPath(rimPen, clipPath);
                        }
                    }
                    else
                    {
                        using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                            bounds,
                            Color.FromArgb(0x13, 0x13, 0x18),
                            Theme.BgInput,
                            LinearGradientMode.Vertical))
                        {
                            g.FillPath(bgBrush, clipPath);
                        }

                        int cx = Width / 2;
                        int cy = _isLoading ? (Height / 2) - 8 : (Height / 2);
                        int badgeSize = 40;
                        Rectangle circleRect = new Rectangle(
                            cx - (badgeSize / 2),
                            cy - (badgeSize / 2),
                            badgeSize,
                            badgeSize);

                        using (SolidBrush circleBrush = new SolidBrush(Theme.BgSurfaceAlt))
                        {
                            g.FillEllipse(circleBrush, circleRect);
                        }
                        using (Pen circlePen = new Pen(Theme.BorderStrong, 1f))
                        {
                            g.DrawEllipse(circlePen, circleRect);
                        }

                        string mainGlyph = _isLoading ? "spark" : "play";
                        Color glyphColor = _isLoading ? Theme.Accent : Theme.TextPrimary;
                        int glyphOffsetX = _isLoading ? 0 : 1;
                        Rectangle glyphRect = new Rectangle(cx - 8 + glyphOffsetX, cy - 8, 16, 16);
                        Theme.DrawGlyph(g, mainGlyph, glyphRect, glyphColor, 1.6f);

                        if (!_isLoading)
                        {
                            Rectangle sparkRect = new Rectangle(circleRect.Right - 6, circleRect.Top - 5, 13, 13);
                            Theme.DrawGlyph(g, "spark", sparkRect, Theme.Accent, 1.5f);
                        }
                        else
                        {
                            Rectangle capRect = new Rectangle(8, cy + 24, Width - 16, 18);
                            TextRenderer.DrawText(
                                g,
                                "Fetching...",
                                Theme.FontSmall,
                                capRect,
                                Theme.TextSecondary,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                        }

                        using (Pen borderPen = new Pen(Theme.BorderSubtle, 1f))
                        {
                            g.DrawPath(borderPen, clipPath);
                        }
                    }
                }
            }

            private void PaintDurationOverlay(Graphics g)
            {
                Size sz = TextRenderer.MeasureText(
                    g,
                    _durationOverlay,
                    Theme.FontMicro,
                    new Size(120, 20),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                int pillW = Math.Max(34, sz.Width + 12);
                int pillH = 20;
                int pillX = Math.Max(6, Width - pillW - 7);
                int pillY = Math.Max(6, Height - pillH - 7);
                Rectangle pillRect = new Rectangle(pillX, pillY, pillW, pillH);

                using (GraphicsPath pillPath = Theme.CreateRoundedRect(pillRect, 5))
                {
                    using (SolidBrush pillBrush = new SolidBrush(Color.FromArgb(218, 9, 9, 11)))
                    {
                        g.FillPath(pillBrush, pillPath);
                    }
                    using (Pen pillPen = new Pen(Color.FromArgb(48, 255, 255, 255), 1f))
                    {
                        g.DrawPath(pillPen, pillPath);
                    }
                }

                TextRenderer.DrawText(
                    g,
                    _durationOverlay,
                    Theme.FontMicro,
                    pillRect,
                    Theme.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }

        private sealed class BatchUrlsDialog : Form
        {
            private readonly DarkCardPanel _inputCard;
            private readonly TextBox _txtUrls;
            private readonly Label _lblPlaceholder;
            private readonly Label _lblCount;
            private readonly AccentButton _btnEnqueue;
            private List<string> _extractedUrls;

            public List<string> ExtractedUrls
            {
                get { return _extractedUrls; }
            }

            public void SetInitialText(string text)
            {
                _txtUrls.Text = text != null ? text : "";
                _txtUrls.SelectionStart = _txtUrls.Text.Length;
                _lblPlaceholder.Visible = _txtUrls.Text.Length == 0;
            }

            public BatchUrlsDialog()
            {
                _extractedUrls = new List<string>();

                this.Text = "Batch URLs";
                this.Size = new Size(640, 448);
                this.MinimumSize = new Size(520, 360);
                this.StartPosition = FormStartPosition.CenterParent;
                this.FormBorderStyle = FormBorderStyle.Sizable;
                this.MaximizeBox = false;
                this.MinimizeBox = false;
                this.ShowInTaskbar = false;
                this.BackColor = Theme.BgWindow;
                this.ForeColor = Theme.TextPrimary;
                this.Font = Theme.FontBody;
                this.DoubleBuffered = true;

                Label lblTitle = new Label();
                lblTitle.Text = "Batch Enqueue URLs";
                lblTitle.Font = Theme.FontHeading;
                lblTitle.ForeColor = Theme.TextPrimary;
                lblTitle.BackColor = Theme.BgWindow;
                lblTitle.UseMnemonic = false;
                lblTitle.AutoSize = true;
                lblTitle.Location = new Point(22, 18);

                Label lblSub = new Label();
                lblSub.Text = "Paste multiple links (one per line or mixed text). Current format and options apply to every item.";
                lblSub.Font = Theme.FontSmall;
                lblSub.ForeColor = Theme.TextSecondary;
                lblSub.BackColor = Theme.BgWindow;
                lblSub.UseMnemonic = false;
                lblSub.AutoSize = false;
                lblSub.Location = new Point(22, 44);
                lblSub.Size = new Size(580, 20);
                lblSub.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

                _inputCard = new DarkCardPanel();
                _inputCard.CardColor = Theme.BgInput;
                _inputCard.BorderColor = Theme.BorderSubtle;
                _inputCard.CornerRadius = 10;
                _inputCard.ShowTopHighlight = false;
                _inputCard.Location = new Point(22, 74);
                _inputCard.Size = new Size(580, 250);
                _inputCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

                _txtUrls = new TextBox();
                _txtUrls.Multiline = true;
                _txtUrls.AcceptsReturn = true;
                _txtUrls.ScrollBars = ScrollBars.Vertical;
                _txtUrls.BorderStyle = BorderStyle.None;
                _txtUrls.BackColor = Theme.BgInput;
                _txtUrls.ForeColor = Theme.TextPrimary;
                _txtUrls.Font = Theme.FontMono;
                _txtUrls.Location = new Point(12, 12);
                _txtUrls.Size = new Size(556, 226);
                _txtUrls.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                _txtUrls.TextChanged += OnUrlsTextChanged;
                _txtUrls.Enter += OnInputFocusChanged;
                _txtUrls.Leave += OnInputFocusChanged;

                _lblPlaceholder = new Label();
                _lblPlaceholder.Text = "https://www.youtube.com/watch?v=...\r\nhttps://x.com/user/status/...\r\nhttps://www.tiktok.com/@user/video/...";
                _lblPlaceholder.Font = Theme.FontMono;
                _lblPlaceholder.ForeColor = Theme.TextMuted;
                _lblPlaceholder.BackColor = Theme.BgInput;
                _lblPlaceholder.UseMnemonic = false;
                _lblPlaceholder.AutoSize = false;
                _lblPlaceholder.Location = new Point(14, 12);
                _lblPlaceholder.Size = new Size(540, 64);
                _lblPlaceholder.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                _lblPlaceholder.Cursor = Cursors.IBeam;
                _lblPlaceholder.Click += OnPlaceholderClick;

                _inputCard.Controls.Add(_txtUrls);
                _inputCard.Controls.Add(_lblPlaceholder);
                _lblPlaceholder.BringToFront();

                _lblCount = new Label();
                _lblCount.Text = "0 valid URLs detected";
                _lblCount.Font = Theme.FontSmall;
                _lblCount.ForeColor = Theme.TextMuted;
                _lblCount.BackColor = Theme.BgWindow;
                _lblCount.UseMnemonic = false;
                _lblCount.AutoSize = true;
                _lblCount.Location = new Point(22, 334);
                _lblCount.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

                AccentButton btnPaste = new AccentButton();
                btnPaste.Text = "Paste";
                btnPaste.IconKey = "paste";
                btnPaste.BaseColor = Theme.BgSurface;
                btnPaste.HoverColor = Theme.BgSurfaceAlt;
                btnPaste.ForeColor = Theme.TextPrimary;
                btnPaste.CornerRadius = 8;
                btnPaste.IsOutline = false;
                btnPaste.Font = Theme.FontBody;
                btnPaste.Size = new Size(96, 36);
                btnPaste.Location = new Point(22, 362);
                btnPaste.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
                btnPaste.Click += OnPasteClick;

                AccentButton btnClear = new AccentButton();
                btnClear.Text = "Clear";
                btnClear.IconKey = "trash";
                btnClear.BaseColor = Theme.BgSurface;
                btnClear.HoverColor = Theme.BgSurfaceAlt;
                btnClear.ForeColor = Theme.TextSecondary;
                btnClear.CornerRadius = 8;
                btnClear.IsOutline = false;
                btnClear.Font = Theme.FontBody;
                btnClear.Size = new Size(92, 36);
                btnClear.Location = new Point(126, 362);
                btnClear.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
                btnClear.Click += OnClearClick;

                AccentButton btnCancel = new AccentButton();
                btnCancel.Text = "Cancel";
                btnCancel.BaseColor = Theme.BorderStrong;
                btnCancel.HoverColor = Theme.TextSecondary;
                btnCancel.ForeColor = Theme.TextPrimary;
                btnCancel.CornerRadius = 8;
                btnCancel.IsOutline = true;
                btnCancel.Font = Theme.FontBody;
                btnCancel.Size = new Size(88, 36);
                btnCancel.Location = new Point(352, 362);
                btnCancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                btnCancel.Click += OnCancelClick;

                _btnEnqueue = new AccentButton();
                _btnEnqueue.Text = "Enqueue All (0)";
                _btnEnqueue.IconKey = "download";
                _btnEnqueue.IsPrimaryWhite = true;
                _btnEnqueue.BaseColor = Theme.CtaPrimary;
                _btnEnqueue.HoverColor = Theme.CtaPrimaryHover;
                _btnEnqueue.ForeColor = Theme.CtaPrimaryText;
                _btnEnqueue.CornerRadius = 8;
                _btnEnqueue.IsOutline = false;
                _btnEnqueue.Font = Theme.FontBodyBold;
                _btnEnqueue.Size = new Size(154, 36);
                _btnEnqueue.Location = new Point(448, 362);
                _btnEnqueue.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                _btnEnqueue.Enabled = false;
                _btnEnqueue.Click += OnEnqueueClick;

                this.Controls.Add(lblTitle);
                this.Controls.Add(lblSub);
                this.Controls.Add(_inputCard);
                this.Controls.Add(_lblCount);
                this.Controls.Add(btnPaste);
                this.Controls.Add(btnClear);
                this.Controls.Add(btnCancel);
                this.Controls.Add(_btnEnqueue);

                this.CancelButton = btnCancel;
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                Theme.ApplyDarkTitleBar(this.Handle);
            }

            private void OnPlaceholderClick(object sender, EventArgs e)
            {
                _txtUrls.Focus();
            }

            private void OnInputFocusChanged(object sender, EventArgs e)
            {
                _inputCard.BorderColor = _txtUrls.Focused ? Theme.Accent : Theme.BorderSubtle;
                _inputCard.Invalidate();
            }

            private void OnUrlsTextChanged(object sender, EventArgs e)
            {
                _lblPlaceholder.Visible = _txtUrls.Text.Length == 0;
                List<string> found = PlatformDetector.ExtractUrlsFromText(_txtUrls.Text);
                _extractedUrls = found != null ? found : new List<string>();
                int count = _extractedUrls.Count;

                if (count == 0)
                {
                    _lblCount.Text = "0 valid URLs detected";
                    _lblCount.ForeColor = Theme.TextMuted;
                }
                else
                {
                    _lblCount.Text = string.Format("{0} valid {1} detected", count, count == 1 ? "URL" : "URLs");
                    _lblCount.ForeColor = Theme.Success;
                }

                _btnEnqueue.Text = string.Format("Enqueue All ({0})", count);
                _btnEnqueue.Enabled = count > 0;
            }

            private void OnPasteClick(object sender, EventArgs e)
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        string clip = Clipboard.GetText();
                        if (!string.IsNullOrEmpty(clip))
                        {
                            if (_txtUrls.Text.Length > 0 && !_txtUrls.Text.EndsWith("\n"))
                            {
                                _txtUrls.AppendText(Environment.NewLine);
                            }
                            _txtUrls.AppendText(clip);
                        }
                    }
                }
                catch
                {
                    // Ignore transient clipboard lock.
                }
            }

            private void OnClearClick(object sender, EventArgs e)
            {
                _txtUrls.Clear();
                _txtUrls.Focus();
            }

            private void OnCancelClick(object sender, EventArgs e)
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            }

            private void OnEnqueueClick(object sender, EventArgs e)
            {
                if (_extractedUrls.Count == 0)
                {
                    return;
                }
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
        }

        private const int SegVideoMp4 = 0;
        private const int SegAudio = 1;
        private const int SegDiscord = 2;
        private const int SegGif = 3;

        private static readonly Color UrlBarRestBorder = Color.FromArgb(0x28, 0x28, 0x30);

        private readonly MetadataService _metadataService;
        private readonly DownloadQueueManager _queueManager;
        private readonly SettingsStore _settingsStore;
        private AppSettings _currentSettings;

        private readonly ToolTip _toolTip;
        private readonly Font _fontSpotlight;
        private readonly Panel _scrollHost;

        // 1. Minimal Header
        private readonly Label _lblHeaderTitle;
        private readonly OutputFolderPill _btnOutputFolder;
        private string _resolvedOutputDir;

        // 2. Hero Spotlight URL Bar
        private readonly DarkCardPanel _urlBar;
        private readonly GlyphIconBox _urlGlyphBox;
        private readonly TextBox _txtUrl;
        private readonly Label _lblUrlPlaceholder;
        private readonly ClearUrlButton _btnClearUrl;
        private readonly AccentButton _btnPaste;
        private readonly AccentButton _btnBatch;
        private readonly AccentButton _btnFetch;
        private bool _urlBarHovered;

        // 3. Adaptive Media Preview Strip
        private readonly DarkCardPanel _previewCard;
        private readonly MediaThumbBox _thumbBox;

        private readonly Label _lblReadyTitle;
        private readonly Label _lblReadyPlatforms;
        private readonly Label _lblReadyHint;

        private readonly PillBadge _badgePlatform;
        private readonly PillBadge _badgePlaylist;
        private readonly Label _lblPreviewState;
        private readonly Label _lblPreviewTitle;
        private readonly Label _lblPreviewUploader;
        private readonly Label _lblPreviewMeta;

        // 4A. Segmented Mode & Adaptive Quality Deck
        private readonly SegmentedControl _segMode;
        private readonly ChipToggle _chipQ4k;
        private readonly ChipToggle _chipQ1440;
        private readonly ChipToggle _chipQ1080;
        private readonly ChipToggle _chipQ720;
        private readonly ChipToggle[] _videoQualityChips;

        private readonly ChipToggle _chipAudioMp3;
        private readonly ChipToggle _chipAudioM4a;
        private readonly ChipToggle _chipAudioWav;
        private readonly ChipToggle[] _audioFormatChips;

        private readonly ChipToggle _chipDiscord20;
        private readonly ChipToggle _chipDiscord50;
        private readonly ChipToggle _chipDiscord100;
        private readonly ChipToggle _chipDiscord10;
        private readonly ChipToggle[] _discordSizeChips;

        private readonly PillBadge _badgeModeInfo;

        // 4B. Compact Options Card
        private readonly DarkCardPanel _optionsCard;
        private readonly Panel _optionsDivider;
        private readonly Label _lblTrimGroup;
        private readonly ModernInput _txtTrimStart;
        private readonly Label _lblTrimDash;
        private readonly ModernInput _txtTrimEnd;
        private readonly AccentButton _btnClearTrim;

        private readonly Label _lblCookiesGroup;
        private readonly ModernDropdown _cmbCookies;

        private readonly Label _lblPlaylistGroup;
        private readonly ChipToggle _chipPlaylist;
        private readonly ModernInput _txtPlaylistRange;

        private readonly ChipToggle _chipSponsorBlock;
        private readonly ChipToggle _chipSubtitles;
        private readonly ChipToggle _chipSplitChapters;
        private readonly ChipToggle _chipCopyForDiscord;
        private readonly ChipToggle[] _featureChips;

        // 5. Bottom Action Dock
        private readonly Panel _actionBar;
        private readonly AccentButton _btnDownloadNow;
        private readonly AccentButton _btnAddToQueue;
        private readonly AccentButton _btnCopyCli;
        private readonly Label _lblDockSummary;

        // Runtime State
        private MediaInfo _prefetchedInfo;
        private VideoQuality _selectedVideoQuality;
        private DownloadMode _selectedAudioMode;
        private double _selectedDiscordTargetMb;
        private int _fetchGeneration;
        private bool _isFetching;
        private bool _showingMediaDetail;
        private bool _updatingModeChips;
        private string _activeValidationError;
        private bool _disposed;

        public event Action<string> StatusNotification;
        public event Action NavigateToQueueRequested;

        public DownloadView(
            MetadataService metadataService,
            DownloadQueueManager queueManager,
            SettingsStore settingsStore,
            AppSettings currentSettings)
        {
            if (metadataService == null) throw new ArgumentNullException("metadataService");
            if (queueManager == null) throw new ArgumentNullException("queueManager");
            if (settingsStore == null) throw new ArgumentNullException("settingsStore");

            _metadataService = metadataService;
            _queueManager = queueManager;
            _settingsStore = settingsStore;
            _currentSettings = currentSettings != null ? currentSettings.Clone() : new AppSettings();
            _resolvedOutputDir = "";
            _selectedVideoQuality = VideoQuality.Q1080p;
            _selectedAudioMode = DownloadMode.AudioMp3;
            _selectedDiscordTargetMb = NormalizeDiscordTargetMb(_currentSettings.DefaultDiscordTargetMb);
            _activeValidationError = "";

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 350;
            _toolTip.AutoPopDelay = 6000;
            _fontSpotlight = new Font("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point);

            this.BackColor = Theme.BgWindow;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.DoubleBuffered = true;

            _scrollHost = new Panel();
            _scrollHost.Dock = DockStyle.Fill;
            _scrollHost.BackColor = Theme.BgWindow;
            _scrollHost.AutoScroll = true;
            ControlStyler.StylePanelScroll(_scrollHost);
            this.Controls.Add(_scrollHost);

            // 1. Minimal Header
            _lblHeaderTitle = new Label();
            _lblHeaderTitle.Text = "Download";
            _lblHeaderTitle.Font = Theme.FontHero;
            _lblHeaderTitle.ForeColor = Theme.TextPrimary;
            _lblHeaderTitle.BackColor = Theme.BgWindow;
            _lblHeaderTitle.UseMnemonic = false;
            _lblHeaderTitle.AutoSize = true;

            _btnOutputFolder = new OutputFolderPill();
            _btnOutputFolder.Click += OnOutputFolderClick;

            // 2. Hero Spotlight URL Bar
            _urlBar = new DarkCardPanel();
            _urlBar.CardColor = Theme.BgSurface;
            _urlBar.BorderColor = UrlBarRestBorder;
            _urlBar.CornerRadius = 12;
            _urlBar.ShowTopHighlight = true;
            _urlBar.Cursor = Cursors.IBeam;
            _urlBar.Click += OnUrlBarClick;
            _urlBar.MouseEnter += OnUrlBarMouseEnter;
            _urlBar.MouseLeave += OnUrlBarMouseLeave;

            _urlGlyphBox = new GlyphIconBox("link", Theme.TextMuted, Theme.BgSurface);
            _urlGlyphBox.Cursor = Cursors.IBeam;
            _urlGlyphBox.Click += OnUrlBarClick;
            _urlGlyphBox.MouseEnter += OnUrlBarMouseEnter;
            _urlGlyphBox.MouseLeave += OnUrlBarMouseLeave;

            _txtUrl = new TextBox();
            _txtUrl.BorderStyle = BorderStyle.None;
            _txtUrl.BackColor = Theme.BgSurface;
            _txtUrl.ForeColor = Theme.TextPrimary;
            _txtUrl.Font = _fontSpotlight;
            _txtUrl.TextChanged += OnUrlTextChanged;
            _txtUrl.KeyDown += OnUrlKeyDown;
            _txtUrl.Enter += OnUrlFocusChanged;
            _txtUrl.Leave += OnUrlFocusChanged;
            _txtUrl.MouseEnter += OnUrlBarMouseEnter;
            _txtUrl.MouseLeave += OnUrlBarMouseLeave;

            _lblUrlPlaceholder = new Label();
            _lblUrlPlaceholder.Text = "Paste a YouTube, TikTok, X, Twitch, or Instagram link...";
            _lblUrlPlaceholder.Font = _fontSpotlight;
            _lblUrlPlaceholder.ForeColor = Theme.TextMuted;
            _lblUrlPlaceholder.BackColor = Theme.BgSurface;
            _lblUrlPlaceholder.UseMnemonic = false;
            _lblUrlPlaceholder.AutoEllipsis = true;
            _lblUrlPlaceholder.Cursor = Cursors.IBeam;
            _lblUrlPlaceholder.Click += OnUrlBarClick;
            _lblUrlPlaceholder.MouseEnter += OnUrlBarMouseEnter;
            _lblUrlPlaceholder.MouseLeave += OnUrlBarMouseLeave;

            _btnClearUrl = new ClearUrlButton();
            _btnClearUrl.Visible = false;
            _btnClearUrl.Click += OnClearUrlClick;
            _btnClearUrl.MouseEnter += OnUrlBarMouseEnter;
            _btnClearUrl.MouseLeave += OnUrlBarMouseLeave;
            _toolTip.SetToolTip(_btnClearUrl, "Clear URL");

            _btnPaste = new AccentButton();
            _btnPaste.Text = "Paste";
            _btnPaste.IconKey = "paste";
            _btnPaste.BaseColor = Theme.BgSurface;
            _btnPaste.HoverColor = Theme.BgSurfaceAlt;
            _btnPaste.ForeColor = Theme.TextSecondary;
            _btnPaste.CornerRadius = 8;
            _btnPaste.IsOutline = false;
            _btnPaste.Font = Theme.FontSmall;
            _btnPaste.Click += OnPasteClick;
            _toolTip.SetToolTip(_btnPaste, "Paste link (or multiple links) from clipboard");

            _btnBatch = new AccentButton();
            _btnBatch.Text = "Batch";
            _btnBatch.IconKey = "batch";
            _btnBatch.BaseColor = Theme.BgSurface;
            _btnBatch.HoverColor = Theme.BgSurfaceAlt;
            _btnBatch.ForeColor = Theme.TextSecondary;
            _btnBatch.CornerRadius = 8;
            _btnBatch.IsOutline = false;
            _btnBatch.Font = Theme.FontSmall;
            _btnBatch.Click += OnBatchClick;
            _toolTip.SetToolTip(_btnBatch, "Enqueue multiple URLs at once");

            _btnFetch = new AccentButton();
            _btnFetch.Text = "Fetch";
            _btnFetch.BaseColor = Theme.BgSurfaceAlt;
            _btnFetch.HoverColor = Theme.BorderStrong;
            _btnFetch.ForeColor = Theme.TextPrimary;
            _btnFetch.CornerRadius = 8;
            _btnFetch.IsOutline = false;
            _btnFetch.Font = Theme.FontBodyBold;
            _btnFetch.Click += OnFetchClick;
            _toolTip.SetToolTip(_btnFetch, "Fetch preview metadata (Enter)");

            _urlBar.Controls.Add(_urlGlyphBox);
            _urlBar.Controls.Add(_txtUrl);
            _urlBar.Controls.Add(_lblUrlPlaceholder);
            _urlBar.Controls.Add(_btnClearUrl);
            _urlBar.Controls.Add(_btnPaste);
            _urlBar.Controls.Add(_btnBatch);
            _urlBar.Controls.Add(_btnFetch);
            _lblUrlPlaceholder.BringToFront();

            // 3. Adaptive Media Preview Strip
            _previewCard = CreateCard(12);

            _thumbBox = new MediaThumbBox();

            _lblReadyTitle = new Label();
            _lblReadyTitle.Text = "Ready for any link";
            _lblReadyTitle.Font = Theme.FontHeading;
            _lblReadyTitle.ForeColor = Theme.TextPrimary;
            _lblReadyTitle.BackColor = Theme.BgSurface;
            _lblReadyTitle.UseMnemonic = false;
            _lblReadyTitle.AutoEllipsis = true;

            _lblReadyPlatforms = new Label();
            _lblReadyPlatforms.Text = "YouTube \u00B7 TikTok \u00B7 X \u00B7 Twitch \u00B7 Instagram \u00B7 Reddit \u00B7 Kick \u00B7 SoundCloud";
            _lblReadyPlatforms.Font = Theme.FontSmall;
            _lblReadyPlatforms.ForeColor = Theme.TextSecondary;
            _lblReadyPlatforms.BackColor = Theme.BgSurface;
            _lblReadyPlatforms.UseMnemonic = false;
            _lblReadyPlatforms.AutoEllipsis = true;

            _lblReadyHint = new Label();
            _lblReadyHint.Text = "Enter to preview  |  Ctrl+Enter to grab immediately";
            _lblReadyHint.Font = Theme.FontMono;
            _lblReadyHint.ForeColor = Theme.TextMuted;
            _lblReadyHint.BackColor = Theme.BgSurface;
            _lblReadyHint.UseMnemonic = false;
            _lblReadyHint.AutoEllipsis = true;

            _badgePlatform = new PillBadge();
            _badgePlatform.BadgeText = "MEDIA";
            _badgePlatform.BadgeColor = Theme.Accent;
            _badgePlatform.ShowDot = true;
            _badgePlatform.Size = new Size(88, 22);
            _badgePlatform.Visible = false;

            _badgePlaylist = new PillBadge();
            _badgePlaylist.BadgeText = "PLAYLIST";
            _badgePlaylist.BadgeColor = Theme.Warning;
            _badgePlaylist.ShowDot = false;
            _badgePlaylist.Size = new Size(92, 22);
            _badgePlaylist.Visible = false;

            _lblPreviewState = new Label();
            _lblPreviewState.Text = "";
            _lblPreviewState.Font = Theme.FontSmall;
            _lblPreviewState.ForeColor = Theme.Accent;
            _lblPreviewState.BackColor = Theme.BgSurface;
            _lblPreviewState.UseMnemonic = false;
            _lblPreviewState.AutoEllipsis = true;
            _lblPreviewState.TextAlign = ContentAlignment.MiddleRight;
            _lblPreviewState.Visible = false;

            _lblPreviewTitle = new Label();
            _lblPreviewTitle.Text = "";
            _lblPreviewTitle.Font = Theme.FontHeading;
            _lblPreviewTitle.ForeColor = Theme.TextPrimary;
            _lblPreviewTitle.BackColor = Theme.BgSurface;
            _lblPreviewTitle.UseMnemonic = false;
            _lblPreviewTitle.AutoEllipsis = true;
            _lblPreviewTitle.Visible = false;

            _lblPreviewUploader = new Label();
            _lblPreviewUploader.Text = "";
            _lblPreviewUploader.Font = Theme.FontBody;
            _lblPreviewUploader.ForeColor = Theme.TextSecondary;
            _lblPreviewUploader.BackColor = Theme.BgSurface;
            _lblPreviewUploader.UseMnemonic = false;
            _lblPreviewUploader.AutoEllipsis = true;
            _lblPreviewUploader.Visible = false;

            _lblPreviewMeta = new Label();
            _lblPreviewMeta.Text = "";
            _lblPreviewMeta.Font = Theme.FontMono;
            _lblPreviewMeta.ForeColor = Theme.TextMuted;
            _lblPreviewMeta.BackColor = Theme.BgSurface;
            _lblPreviewMeta.UseMnemonic = false;
            _lblPreviewMeta.AutoEllipsis = true;
            _lblPreviewMeta.Visible = false;

            _previewCard.Controls.Add(_thumbBox);
            _previewCard.Controls.Add(_lblReadyTitle);
            _previewCard.Controls.Add(_lblReadyPlatforms);
            _previewCard.Controls.Add(_lblReadyHint);
            _previewCard.Controls.Add(_badgePlatform);
            _previewCard.Controls.Add(_badgePlaylist);
            _previewCard.Controls.Add(_lblPreviewState);
            _previewCard.Controls.Add(_lblPreviewTitle);
            _previewCard.Controls.Add(_lblPreviewUploader);
            _previewCard.Controls.Add(_lblPreviewMeta);

            // 4A. Segmented Mode & Quality Deck
            _segMode = new SegmentedControl();
            _segMode.CornerRadius = 9;
            _segMode.SetSegments(new string[] { "Video MP4", "Audio", "Discord 20MB", "GIF" }, null);
            _segMode.SelectedIndex = SegVideoMp4;
            _segMode.SelectedIndexChanged += OnModeSegmentChanged;

            _chipQ4k = CreateRadioChip("4K", VideoQuality.Q2160p, 54);
            _chipQ1440 = CreateRadioChip("1440p", VideoQuality.Q1440p, 70);
            _chipQ1080 = CreateRadioChip("1080p", VideoQuality.Q1080p, 70);
            _chipQ720 = CreateRadioChip("720p", VideoQuality.Q720p, 64);
            _videoQualityChips = new ChipToggle[] { _chipQ4k, _chipQ1440, _chipQ1080, _chipQ720 };
            for (int i = 0; i < _videoQualityChips.Length; i++)
            {
                _videoQualityChips[i].CheckedChanged += OnVideoQualityChipChanged;
            }

            _chipAudioMp3 = CreateRadioChip("MP3 320k", DownloadMode.AudioMp3, 94);
            _chipAudioM4a = CreateRadioChip("M4A", DownloadMode.AudioM4a, 60);
            _chipAudioWav = CreateRadioChip("WAV", DownloadMode.AudioWav, 60);
            _audioFormatChips = new ChipToggle[] { _chipAudioMp3, _chipAudioM4a, _chipAudioWav };
            for (int i = 0; i < _audioFormatChips.Length; i++)
            {
                _audioFormatChips[i].CheckedChanged += OnAudioFormatChipChanged;
            }

            _chipDiscord20 = CreateRadioChip("20 MB", 19.5, 62);
            _chipDiscord50 = CreateRadioChip("50 MB", 48.0, 62);
            _chipDiscord100 = CreateRadioChip("100 MB", 96.0, 68);
            _chipDiscord10 = CreateRadioChip("10 MB", 9.5, 62);
            _toolTip.SetToolTip(_chipDiscord20, "Target <= 19.5 MB (safety headroom for 20 MB Discord limit)");
            _toolTip.SetToolTip(_chipDiscord50, "Target <= 48 MB (safety headroom for 50 MB Nitro Basic limit)");
            _toolTip.SetToolTip(_chipDiscord100, "Target <= 96 MB (safety headroom for 100 MB Nitro limit)");
            _toolTip.SetToolTip(_chipDiscord10, "Target <= 9.5 MB (legacy 10 MB Discord limit)");
            _discordSizeChips = new ChipToggle[] { _chipDiscord20, _chipDiscord50, _chipDiscord100, _chipDiscord10 };
            for (int i = 0; i < _discordSizeChips.Length; i++)
            {
                _discordSizeChips[i].CheckedChanged += OnDiscordSizeChipChanged;
            }

            _badgeModeInfo = new PillBadge();
            _badgeModeInfo.BadgeText = "Palette-optimized looping GIF";
            _badgeModeInfo.BadgeColor = Theme.TextSecondary;
            _badgeModeInfo.ShowDot = true;
            _badgeModeInfo.Font = Theme.FontSmall;
            _badgeModeInfo.Visible = false;

            // 4B. Compact Options Card
            _optionsCard = CreateCard(12);

            _optionsDivider = new Panel();
            _optionsDivider.BackColor = Theme.BorderSubtle;
            _optionsDivider.Height = 1;
            _optionsDivider.Enabled = false;

            _lblTrimGroup = CreateGroupLabel("Trim Clip");

            _txtTrimStart = new ModernInput();
            _txtTrimStart.Placeholder = "00:00";
            _txtTrimStart.InputFont = Theme.FontMono;
            _txtTrimStart.CornerRadius = 8;
            _txtTrimStart.TextChanged += OnTrimTextChanged;
            SetInputTooltip(_txtTrimStart, "Clip start timestamp (MM:SS or HH:MM:SS)");

            _lblTrimDash = new Label();
            _lblTrimDash.Text = "-";
            _lblTrimDash.Font = Theme.FontSmall;
            _lblTrimDash.ForeColor = Theme.TextMuted;
            _lblTrimDash.BackColor = Theme.BgSurface;
            _lblTrimDash.UseMnemonic = false;
            _lblTrimDash.TextAlign = ContentAlignment.MiddleCenter;

            _txtTrimEnd = new ModernInput();
            _txtTrimEnd.Placeholder = "00:30";
            _txtTrimEnd.InputFont = Theme.FontMono;
            _txtTrimEnd.CornerRadius = 8;
            _txtTrimEnd.TextChanged += OnTrimTextChanged;
            SetInputTooltip(_txtTrimEnd, "Clip end timestamp (MM:SS or HH:MM:SS)");

            _btnClearTrim = new AccentButton();
            _btnClearTrim.Text = "Clear";
            _btnClearTrim.BaseColor = Theme.BgSurfaceAlt;
            _btnClearTrim.HoverColor = Theme.BorderStrong;
            _btnClearTrim.ForeColor = Theme.TextSecondary;
            _btnClearTrim.CornerRadius = 8;
            _btnClearTrim.IsOutline = false;
            _btnClearTrim.Font = Theme.FontSmall;
            _btnClearTrim.Click += OnClearTrimClick;

            _lblCookiesGroup = CreateGroupLabel("Cookies");

            _cmbCookies = new ModernDropdown();
            _cmbCookies.CornerRadius = 8;
            _cmbCookies.SetItems(new string[] { "Public", "Chrome", "Edge", "Brave", "Firefox" }, 0);
            _cmbCookies.SelectedIndexChanged += OnOptionValueChanged;
            _toolTip.SetToolTip(_cmbCookies, "Use browser cookies for age-restricted or private media");

            _lblPlaylistGroup = CreateGroupLabel("Playlist");

            _chipPlaylist = CreateFeatureChip("Playlist", "Download all videos from playlist URLs");
            _chipPlaylist.CheckedChanged += OnPlaylistChipChanged;

            _txtPlaylistRange = new ModernInput();
            _txtPlaylistRange.Placeholder = "1-10";
            _txtPlaylistRange.InputFont = Theme.FontMono;
            _txtPlaylistRange.CornerRadius = 8;
            _txtPlaylistRange.Enabled = false;
            _txtPlaylistRange.TextChanged += OnOptionValueChanged;
            SetInputTooltip(_txtPlaylistRange, "Optional item range, e.g. 1-10 or 1,3,5");

            _chipSponsorBlock = CreateFeatureChip("SponsorBlock", "Remove sponsored segments via SponsorBlock");
            _chipSponsorBlock.CheckedChanged += OnOptionValueChanged;

            _chipSubtitles = CreateFeatureChip("Subtitles (EN/AR)", "Embed English and Arabic subtitles");
            _chipSubtitles.CheckedChanged += OnOptionValueChanged;

            _chipSplitChapters = CreateFeatureChip("Split Chapters", "Split multi-chapter videos into separate files");
            _chipSplitChapters.CheckedChanged += OnOptionValueChanged;

            _chipCopyForDiscord = CreateFeatureChip("Copy File for Discord", "Copy finished file to clipboard for instant Ctrl+V");
            _chipCopyForDiscord.CheckedChanged += OnOptionValueChanged;

            _featureChips = new ChipToggle[]
            {
                _chipSponsorBlock,
                _chipSubtitles,
                _chipSplitChapters,
                _chipCopyForDiscord
            };

            _optionsCard.Controls.Add(_lblTrimGroup);
            _optionsCard.Controls.Add(_txtTrimStart);
            _optionsCard.Controls.Add(_lblTrimDash);
            _optionsCard.Controls.Add(_txtTrimEnd);
            _optionsCard.Controls.Add(_btnClearTrim);
            _optionsCard.Controls.Add(_lblCookiesGroup);
            _optionsCard.Controls.Add(_cmbCookies);
            _optionsCard.Controls.Add(_lblPlaylistGroup);
            _optionsCard.Controls.Add(_chipPlaylist);
            _optionsCard.Controls.Add(_txtPlaylistRange);
            _optionsCard.Controls.Add(_optionsDivider);
            for (int i = 0; i < _featureChips.Length; i++)
            {
                _optionsCard.Controls.Add(_featureChips[i]);
            }

            // 5. Bottom Action Dock
            _actionBar = new Panel();
            _actionBar.BackColor = Theme.BgWindow;

            _btnDownloadNow = new AccentButton();
            _btnDownloadNow.Text = "Download Now";
            _btnDownloadNow.IconKey = "download";
            _btnDownloadNow.IsPrimaryWhite = true;
            _btnDownloadNow.BaseColor = Theme.CtaPrimary;
            _btnDownloadNow.HoverColor = Theme.CtaPrimaryHover;
            _btnDownloadNow.ForeColor = Theme.CtaPrimaryText;
            _btnDownloadNow.CornerRadius = 9;
            _btnDownloadNow.IsOutline = false;
            _btnDownloadNow.Font = Theme.FontBodyBold;
            _btnDownloadNow.Click += OnDownloadNowClick;

            _btnAddToQueue = new AccentButton();
            _btnAddToQueue.Text = "Add to Queue";
            _btnAddToQueue.IconKey = "queue";
            _btnAddToQueue.BaseColor = Theme.BorderStrong;
            _btnAddToQueue.HoverColor = Theme.TextSecondary;
            _btnAddToQueue.ForeColor = Theme.TextPrimary;
            _btnAddToQueue.CornerRadius = 9;
            _btnAddToQueue.IsOutline = true;
            _btnAddToQueue.Font = Theme.FontBodyBold;
            _btnAddToQueue.Click += OnAddToQueueClick;

            _btnCopyCli = new AccentButton();
            _btnCopyCli.Text = "Copy CLI";
            _btnCopyCli.IconKey = "copy";
            _btnCopyCli.BaseColor = Theme.BorderStrong;
            _btnCopyCli.HoverColor = Theme.TextSecondary;
            _btnCopyCli.ForeColor = Theme.TextSecondary;
            _btnCopyCli.CornerRadius = 9;
            _btnCopyCli.IsOutline = true;
            _btnCopyCli.Font = Theme.FontSmall;
            _btnCopyCli.Click += OnCopyCliClick;
            _toolTip.SetToolTip(_btnCopyCli, "Copy exact yt-dlp command for current URL and options");

            _lblDockSummary = new Label();
            _lblDockSummary.Text = "";
            _lblDockSummary.Font = Theme.FontSmall;
            _lblDockSummary.ForeColor = Theme.TextMuted;
            _lblDockSummary.BackColor = Theme.BgWindow;
            _lblDockSummary.UseMnemonic = false;
            _lblDockSummary.AutoEllipsis = true;
            _lblDockSummary.TextAlign = ContentAlignment.MiddleRight;

            _actionBar.Controls.Add(_btnDownloadNow);
            _actionBar.Controls.Add(_btnAddToQueue);
            _actionBar.Controls.Add(_btnCopyCli);
            _actionBar.Controls.Add(_lblDockSummary);

            // Add all sections to scroll host
            _scrollHost.Controls.Add(_lblHeaderTitle);
            _scrollHost.Controls.Add(_btnOutputFolder);
            _scrollHost.Controls.Add(_urlBar);
            _scrollHost.Controls.Add(_previewCard);
            _scrollHost.Controls.Add(_segMode);
            for (int i = 0; i < _videoQualityChips.Length; i++)
            {
                _scrollHost.Controls.Add(_videoQualityChips[i]);
            }
            for (int i = 0; i < _audioFormatChips.Length; i++)
            {
                _scrollHost.Controls.Add(_audioFormatChips[i]);
            }
            for (int i = 0; i < _discordSizeChips.Length; i++)
            {
                _scrollHost.Controls.Add(_discordSizeChips[i]);
            }
            _scrollHost.Controls.Add(_badgeModeInfo);
            _scrollHost.Controls.Add(_optionsCard);
            _scrollHost.Controls.Add(_actionBar);

            _scrollHost.Resize += OnHostResize;

            ApplySettingsToControls(_currentSettings, true);
            SyncModeControls();
            SetPreviewReadyMode();
            UpdateDockSummary();
            LayoutAll();
        }

        public void SetUrlAndPreview(string url)
        {
            if (this.IsDisposed)
            {
                return;
            }
            if (this.InvokeRequired)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action<string>(SetUrlAndPreview), url);
                }
                return;
            }

            string clean = url != null ? url.Trim() : "";
            _txtUrl.Text = clean;
            _txtUrl.SelectionStart = _txtUrl.Text.Length;
            _lblUrlPlaceholder.Visible = _txtUrl.Text.Length == 0;
            UpdateUrlClearButtonVisibility();
            ClearValidationError();

            if (PlatformDetector.IsValidHttpUrl(clean))
            {
                StartPreviewFetch();
            }
            else if (clean.Length == 0)
            {
                ResetPreviewToReady();
            }
        }

        public void PasteFromClipboardAndPreview()
        {
            if (this.IsDisposed)
            {
                return;
            }
            if (this.InvokeRequired)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action(PasteFromClipboardAndPreview));
                }
                return;
            }

            PasteClipboardIntoUrlBar();
        }

        public void UpdateSettings(AppSettings settings)
        {
            if (this.IsDisposed)
            {
                return;
            }
            if (this.InvokeRequired)
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke(new Action<AppSettings>(UpdateSettings), settings);
                }
                return;
            }

            _currentSettings = settings != null ? settings.Clone() : new AppSettings();
            ApplySettingsToControls(_currentSettings, false);
            SyncModeControls();
            UpdatePreviewMetaDisplay();
            UpdateDockSummary();
            LayoutAll();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                _metadataService.CancelPending();
                ClearThumbnailImage();
                _toolTip.Dispose();
                _fontSpotlight.Dispose();
            }
            base.Dispose(disposing);
        }

        private DarkCardPanel CreateCard(int radius)
        {
            DarkCardPanel card = new DarkCardPanel();
            card.CardColor = Theme.BgSurface;
            card.BorderColor = Theme.BorderSubtle;
            card.CornerRadius = radius;
            card.ShowTopHighlight = true;
            return card;
        }

        private Label CreateGroupLabel(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = Theme.FontSmall;
            lbl.ForeColor = Theme.TextSecondary;
            lbl.BackColor = Theme.BgSurface;
            lbl.UseMnemonic = false;
            lbl.AutoSize = false;
            lbl.AutoEllipsis = true;
            lbl.Height = 18;
            return lbl;
        }

        private ChipToggle CreateRadioChip(string text, object tagValue, int minWidth)
        {
            ChipToggle chip = new ChipToggle();
            chip.LabelText = text;
            chip.Tag = tagValue;
            chip.ActiveAccent = Theme.Accent;
            chip.ShowCheckDot = false;
            Size sz = TextRenderer.MeasureText(text, Theme.FontBodyBold);
            chip.Size = new Size(Math.Max(minWidth, sz.Width + 24), 32);
            return chip;
        }

        private ChipToggle CreateFeatureChip(string text, string tooltip)
        {
            ChipToggle chip = new ChipToggle();
            chip.LabelText = text;
            chip.ActiveAccent = Theme.Accent;
            chip.ShowCheckDot = true;
            Size sz = TextRenderer.MeasureText(text, Theme.FontBody);
            chip.Size = new Size(Math.Max(94, sz.Width + 42), 32);
            if (!string.IsNullOrEmpty(tooltip))
            {
                _toolTip.SetToolTip(chip, tooltip);
            }
            return chip;
        }

        private void SetInputTooltip(ModernInput input, string tip)
        {
            _toolTip.SetToolTip(input, tip);
            if (input.InnerTextBox != null)
            {
                _toolTip.SetToolTip(input.InnerTextBox, tip);
            }
        }

        private void ApplySettingsToControls(AppSettings settings, bool applyPreset)
        {
            if (settings == null)
            {
                return;
            }

            _cmbCookies.SelectedIndex = CookiesToIndex(settings.DefaultCookies);
            _chipCopyForDiscord.Checked = settings.CopyFileOnComplete;
            _selectedDiscordTargetMb = NormalizeDiscordTargetMb(settings.DefaultDiscordTargetMb);

            if (applyPreset)
            {
                PresetDefinition preset = PresetCatalog.GetById(settings.LastPresetId);
                if (preset != null)
                {
                    ApplyPresetToModeDeck(preset, settings.DefaultSponsorBlock);
                }
                else
                {
                    _chipSponsorBlock.Checked = settings.DefaultSponsorBlock;
                }
            }
            else
            {
                _chipSponsorBlock.Checked = settings.DefaultSponsorBlock;
            }

            RefreshOutputFolderPill();
        }

        private void ApplyPresetToModeDeck(PresetDefinition preset, bool defaultSponsorBlock)
        {
            DownloadOptions temp = new DownloadOptions();
            PresetCatalog.ApplyPreset(preset, temp);

            _updatingModeChips = true;
            try
            {
                if (temp.Mode == DownloadMode.VideoMp4)
                {
                    _segMode.SelectedIndex = SegVideoMp4;
                    _selectedVideoQuality = NormalizeVideoQuality(temp.Quality);
                }
                else if (temp.Mode == DownloadMode.AudioMp3 ||
                         temp.Mode == DownloadMode.AudioM4a ||
                         temp.Mode == DownloadMode.AudioWav)
                {
                    _segMode.SelectedIndex = SegAudio;
                    _selectedAudioMode = temp.Mode;
                }
                else if (temp.Mode == DownloadMode.Discord20Mb)
                {
                    _segMode.SelectedIndex = SegDiscord;
                }
                else if (temp.Mode == DownloadMode.Gif)
                {
                    _segMode.SelectedIndex = SegGif;
                }

                _chipSponsorBlock.Checked = temp.SponsorBlockRemove || defaultSponsorBlock;
            }
            finally
            {
                _updatingModeChips = false;
            }

            SyncModeControls();
        }

        private static double NormalizeDiscordTargetMb(double raw)
        {
            if (double.IsNaN(raw) || double.IsInfinity(raw) || raw < 1.0 || raw > 500.0)
            {
                return AppMeta.DefaultDiscordTargetMb;
            }
            return raw;
        }

        private static VideoQuality NormalizeVideoQuality(VideoQuality quality)
        {
            if (quality == VideoQuality.Q2160p || quality == VideoQuality.Best)
            {
                return VideoQuality.Q2160p;
            }
            if (quality == VideoQuality.Q1440p)
            {
                return VideoQuality.Q1440p;
            }
            if (quality == VideoQuality.Q720p || quality == VideoQuality.Q480p)
            {
                return VideoQuality.Q720p;
            }
            return VideoQuality.Q1080p;
        }

        private void RefreshOutputFolderPill()
        {
            string dir = _currentSettings != null ? _currentSettings.OutputDirectory : "";
            if (string.IsNullOrEmpty(dir) && _settingsStore != null)
            {
                DownloadOptions previewOpts = new DownloadOptions();
                previewOpts.OutputDirectory = "";
                previewOpts.AutoSortByPlatform = false;
                dir = _settingsStore.ResolveOutputDirectory(previewOpts, MediaPlatform.Generic);
            }

            _resolvedOutputDir = dir != null ? dir.Trim() : "";
            string compact = FormatCompactPath(_resolvedOutputDir);
            if (_currentSettings != null && _currentSettings.AutoSortByPlatform)
            {
                _btnOutputFolder.DisplayText = compact + "\\<Platform>";
                _toolTip.SetToolTip(
                    _btnOutputFolder,
                    string.Format("{0}\\<Platform>  (click to open folder)", _resolvedOutputDir));
            }
            else
            {
                _btnOutputFolder.DisplayText = compact;
                _toolTip.SetToolTip(
                    _btnOutputFolder,
                    string.Format("{0}  (click to open folder)", string.IsNullOrEmpty(_resolvedOutputDir) ? "Downloads" : _resolvedOutputDir));
            }
        }

        private static string FormatCompactPath(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath))
            {
                return "Downloads";
            }

            string trimmed = fullPath.TrimEnd('\\', '/');
            if (trimmed.Length <= 28)
            {
                return trimmed;
            }

            string leaf = Path.GetFileName(trimmed);
            string parentPath = Path.GetDirectoryName(trimmed);
            string parentName = !string.IsNullOrEmpty(parentPath) ? Path.GetFileName(parentPath) : "";

            if (!string.IsNullOrEmpty(parentName) && !string.IsNullOrEmpty(leaf))
            {
                return string.Format("...\\{0}\\{1}", parentName, leaf);
            }
            if (!string.IsNullOrEmpty(leaf))
            {
                return "...\\" + leaf;
            }
            return trimmed;
        }

        private void OnOutputFolderClick(object sender, EventArgs e)
        {
            string dir = _resolvedOutputDir;
            if (string.IsNullOrEmpty(dir))
            {
                RaiseStatusNotification("No output folder configured yet.");
                return;
            }

            try
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "explorer.exe";
                psi.Arguments = "\"" + dir + "\"";
                psi.UseShellExecute = true;
                Process.Start(psi);
                RaiseStatusNotification("Opened output folder: " + dir);
            }
            catch
            {
                RaiseStatusNotification("Could not open output folder in Explorer.");
            }
        }

        private void UpdateUrlGlyphColor()
        {
            if (_txtUrl.Focused)
            {
                _urlGlyphBox.IconColor = Theme.Accent;
            }
            else if (PlatformDetector.IsValidHttpUrl(_txtUrl.Text.Trim()))
            {
                _urlGlyphBox.IconColor = Theme.TextPrimary;
            }
            else
            {
                _urlGlyphBox.IconColor = Theme.TextMuted;
            }
        }

        private void OnUrlBarClick(object sender, EventArgs e)
        {
            _txtUrl.Focus();
        }

        private void OnUrlBarMouseEnter(object sender, EventArgs e)
        {
            if (!_urlBarHovered)
            {
                _urlBarHovered = true;
                UpdateUrlBarBorder();
            }
        }

        private void OnUrlBarMouseLeave(object sender, EventArgs e)
        {
            if (_urlBarHovered)
            {
                _urlBarHovered = false;
                UpdateUrlBarBorder();
            }
        }

        private void OnUrlFocusChanged(object sender, EventArgs e)
        {
            UpdateUrlBarBorder();
        }

        private void UpdateUrlBarBorder()
        {
            if (_txtUrl.Focused)
            {
                _urlBar.BorderColor = Theme.Accent;
            }
            else if (_urlBarHovered)
            {
                _urlBar.BorderColor = Theme.BorderStrong;
            }
            else
            {
                _urlBar.BorderColor = UrlBarRestBorder;
            }
            _urlBar.Invalidate();
            UpdateUrlGlyphColor();
        }

        private void OnUrlTextChanged(object sender, EventArgs e)
        {
            string url = _txtUrl.Text.Trim();
            _lblUrlPlaceholder.Visible = _txtUrl.Text.Length == 0;
            UpdateUrlClearButtonVisibility();
            ClearValidationError();

            bool staleFetched = _prefetchedInfo != null &&
                                !string.Equals(_prefetchedInfo.Url, url, StringComparison.OrdinalIgnoreCase);
            if (staleFetched)
            {
                _prefetchedInfo = null;
            }

            if (url.Length == 0)
            {
                ResetPreviewToReady();
            }
            else
            {
                if (_showingMediaDetail)
                {
                    ResetPreviewToReady();
                }

                if (!_showingMediaDetail && !_isFetching)
                {
                    if (PlatformDetector.IsValidHttpUrl(url))
                    {
                        MediaPlatform detected = PlatformDetector.Detect(url);
                        string platformName = PlatformDetector.GetPlatformDisplayName(detected);
                        _lblReadyHint.Text = string.Format(
                            "{0} link detected  |  Enter to preview  |  Ctrl+Enter to grab",
                            platformName);
                        _lblReadyHint.ForeColor = Theme.TextSecondary;
                    }
                    else
                    {
                        _lblReadyHint.Text = "Enter a valid http:// or https:// media URL";
                        _lblReadyHint.ForeColor = Theme.Warning;
                    }
                }
            }

            UpdateUrlGlyphColor();
        }

        private void OnUrlKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                if (e.Control)
                {
                    EnqueueCurrentUrl(true);
                }
                else
                {
                    StartPreviewFetch();
                }
            }
        }

        private void UpdateUrlClearButtonVisibility()
        {
            bool shouldShow = _txtUrl.Text.Length > 0;
            if (_btnClearUrl.Visible != shouldShow)
            {
                _btnClearUrl.Visible = shouldShow;
                LayoutUrlInputBounds();
            }
        }

        private void OnClearUrlClick(object sender, EventArgs e)
        {
            _txtUrl.Clear();
            ResetPreviewToReady();
            ClearValidationError();
            _txtUrl.Focus();
        }

        private void OnPasteClick(object sender, EventArgs e)
        {
            PasteClipboardIntoUrlBar();
        }

        private void PasteClipboardIntoUrlBar()
        {
            try
            {
                if (!Clipboard.ContainsText())
                {
                    RaiseStatusNotification("Clipboard does not contain text.");
                    return;
                }

                string clip = Clipboard.GetText();
                if (string.IsNullOrWhiteSpace(clip))
                {
                    RaiseStatusNotification("Clipboard is empty.");
                    return;
                }

                string trimmed = clip.Trim();
                List<string> urls = PlatformDetector.ExtractUrlsFromText(trimmed);
                if (urls != null && urls.Count > 1)
                {
                    OpenBatchDialogWithInitialText(trimmed);
                    return;
                }

                _txtUrl.Text = urls != null && urls.Count == 1 ? urls[0] : trimmed;
                _txtUrl.SelectionStart = _txtUrl.Text.Length;

                if (PlatformDetector.IsValidHttpUrl(_txtUrl.Text.Trim()))
                {
                    StartPreviewFetch();
                }
            }
            catch
            {
                RaiseStatusNotification("Could not read from clipboard.");
            }
        }

        private void OnFetchClick(object sender, EventArgs e)
        {
            StartPreviewFetch();
        }

        private void OnBatchClick(object sender, EventArgs e)
        {
            OpenBatchDialogWithInitialText(null);
        }

        private void OpenBatchDialogWithInitialText(string initialText)
        {
            string trimError;
            if (!ValidateTrimRange(GetSafeInputText(_txtTrimStart), GetSafeInputText(_txtTrimEnd), out trimError))
            {
                ShowValidationError(trimError);
                RaiseStatusNotification(trimError);
                return;
            }

            using (BatchUrlsDialog dlg = new BatchUrlsDialog())
            {
                if (!string.IsNullOrEmpty(initialText))
                {
                    dlg.SetInitialText(initialText);
                }

                Form owner = this.FindForm();
                DialogResult result = owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
                if (result == DialogResult.OK && dlg.ExtractedUrls.Count > 0)
                {
                    DownloadOptions opts = BuildCurrentOptions();
                    List<DownloadJob> jobs = _queueManager.EnqueueBatch(dlg.ExtractedUrls, opts);
                    int count = jobs != null ? jobs.Count : dlg.ExtractedUrls.Count;
                    RaiseStatusNotification(string.Format("Added {0} link(s) to the download queue.", count));
                    RaiseNavigateToQueue();
                }
            }
        }

        private void ResetPreviewToReady()
        {
            _fetchGeneration++;
            _isFetching = false;
            _prefetchedInfo = null;
            _metadataService.CancelPending();

            _btnFetch.Enabled = true;
            _btnFetch.Text = "Fetch";

            ClearThumbnailImage();
            _thumbBox.DurationOverlay = "";
            _thumbBox.IsLoading = false;

            SetPreviewReadyMode();
        }

        private void SetPreviewReadyMode()
        {
            _showingMediaDetail = false;

            _lblReadyTitle.Text = "Ready for any link";
            _lblReadyPlatforms.Text = "YouTube \u00B7 TikTok \u00B7 X \u00B7 Twitch \u00B7 Instagram \u00B7 Reddit \u00B7 Kick \u00B7 SoundCloud";
            _lblReadyHint.Text = "Enter to preview  |  Ctrl+Enter to grab immediately";
            _lblReadyHint.ForeColor = Theme.TextMuted;

            _lblReadyTitle.Visible = true;
            _lblReadyPlatforms.Visible = true;
            _lblReadyHint.Visible = true;

            _badgePlatform.Visible = false;
            _badgePlaylist.Visible = false;
            _lblPreviewState.Visible = false;
            _lblPreviewTitle.Visible = false;
            _lblPreviewUploader.Visible = false;
            _lblPreviewMeta.Visible = false;
        }

        private void SetPreviewDetailMode()
        {
            _showingMediaDetail = true;

            _lblReadyTitle.Visible = false;
            _lblReadyPlatforms.Visible = false;
            _lblReadyHint.Visible = false;

            _badgePlatform.Visible = true;
            _lblPreviewState.Visible = true;
            _lblPreviewTitle.Visible = true;
            _lblPreviewUploader.Visible = true;
            _lblPreviewMeta.Visible = true;
        }

        private void StartPreviewFetch()
        {
            string url = _txtUrl.Text.Trim();
            if (!PlatformDetector.IsValidHttpUrl(url))
            {
                string err = "Enter a valid http:// or https:// media URL first.";
                ShowValidationError(err);
                RaiseStatusNotification(err);
                _txtUrl.Focus();
                return;
            }

            ClearValidationError();
            _fetchGeneration++;
            int generation = _fetchGeneration;

            _isFetching = true;
            _prefetchedInfo = null;
            _btnFetch.Enabled = false;
            _btnFetch.Text = "Fetching";

            ClearThumbnailImage();
            _thumbBox.DurationOverlay = "";
            _thumbBox.IsLoading = true;

            SetPreviewDetailMode();
            MediaPlatform detected = PlatformDetector.Detect(url);
            UpdatePlatformBadge(detected);

            if (PlatformDetector.LooksLikePlaylist(url))
            {
                _badgePlaylist.BadgeText = "PLAYLIST";
                Size pSz = TextRenderer.MeasureText(_badgePlaylist.BadgeText, Theme.FontMicro);
                _badgePlaylist.Size = new Size(Math.Max(78, pSz.Width + 20), 22);
                _badgePlaylist.Visible = true;
            }
            else
            {
                _badgePlaylist.Visible = false;
            }

            _lblPreviewTitle.Text = "Fetching media metadata...";
            _lblPreviewTitle.ForeColor = Theme.TextPrimary;
            _lblPreviewUploader.Text = url;
            _lblPreviewUploader.ForeColor = Theme.TextSecondary;
            _lblPreviewMeta.Text = "Inspecting formats, resolution, and duration...";
            _lblPreviewMeta.ForeColor = Theme.TextMuted;
            _lblPreviewState.Text = "Fetching";
            _lblPreviewState.ForeColor = Theme.Accent;
            LayoutPreviewHeaderBadges();

            _metadataService.CancelPending();

            BrowserCookieSource cookies = GetSelectedCookies();
            bool allowPlaylist = _chipPlaylist.Checked;

            _metadataService.FetchAsync(url, cookies, allowPlaylist, delegate(MediaInfo info, string errorMsg)
            {
                if (this.IsDisposed || !this.IsHandleCreated)
                {
                    return;
                }

                this.BeginInvoke(new Action(delegate()
                {
                    if (this.IsDisposed || generation != _fetchGeneration)
                    {
                        return;
                    }

                    _isFetching = false;
                    _btnFetch.Enabled = true;
                    _btnFetch.Text = "Fetch";
                    _thumbBox.IsLoading = false;

                    if (info != null && string.IsNullOrEmpty(errorMsg))
                    {
                        ApplyFetchedPreview(info, generation);
                    }
                    else
                    {
                        string msg = !string.IsNullOrEmpty(errorMsg)
                            ? errorMsg
                            : "Could not fetch preview metadata. You can still download directly.";
                        _lblPreviewTitle.Text = "Preview unavailable";
                        _lblPreviewTitle.ForeColor = Theme.Warning;
                        _lblPreviewUploader.Text = url;
                        _lblPreviewMeta.Text = msg;
                        _lblPreviewMeta.ForeColor = Theme.Danger;
                        _lblPreviewState.Text = "Failed";
                        _lblPreviewState.ForeColor = Theme.Danger;
                        RaiseStatusNotification("Preview failed: " + msg);
                    }
                }));
            });
        }

        private void ApplyFetchedPreview(MediaInfo info, int generation)
        {
            _prefetchedInfo = info;
            SetPreviewDetailMode();
            UpdatePlatformBadge(info.Platform);

            if (info.IsPlaylist || info.PlaylistCount > 1)
            {
                _badgePlaylist.BadgeText = info.PlaylistCount > 0
                    ? string.Format("PLAYLIST ({0})", info.PlaylistCount)
                    : "PLAYLIST";
                Size pSz = TextRenderer.MeasureText(_badgePlaylist.BadgeText, Theme.FontMicro);
                _badgePlaylist.Size = new Size(Math.Max(82, pSz.Width + 20), 22);
                _badgePlaylist.Visible = true;
            }
            else
            {
                _badgePlaylist.Visible = false;
            }
            LayoutPreviewHeaderBadges();

            _lblPreviewTitle.Text = !string.IsNullOrEmpty(info.Title) ? info.Title : "Untitled Media";
            _lblPreviewTitle.ForeColor = Theme.TextPrimary;

            _lblPreviewUploader.Text = !string.IsNullOrEmpty(info.Uploader)
                ? info.Uploader
                : PlatformDetector.GetPlatformDisplayName(info.Platform);
            _lblPreviewUploader.ForeColor = Theme.TextSecondary;

            string durationText = info.DurationSeconds > 0
                ? PlatformDetector.FormatTimestamp(info.DurationSeconds)
                : "LIVE";
            _thumbBox.DurationOverlay = durationText;

            UpdatePreviewMetaDisplay();

            _lblPreviewState.Text = "";
            _lblPreviewState.Visible = false;

            RaiseStatusNotification("Loaded preview: " + _lblPreviewTitle.Text);

            if (!string.IsNullOrEmpty(info.ThumbnailUrl))
            {
                _metadataService.FetchThumbnailAsync(info.ThumbnailUrl, delegate(Image img)
                {
                    if (img == null)
                    {
                        return;
                    }

                    if (this.IsDisposed || !this.IsHandleCreated)
                    {
                        img.Dispose();
                        return;
                    }

                    this.BeginInvoke(new Action(delegate()
                    {
                        if (this.IsDisposed || generation != _fetchGeneration)
                        {
                            img.Dispose();
                            return;
                        }

                        ClearThumbnailImage();
                        _thumbBox.ThumbnailImage = img;
                    }));
                });
            }
        }

        private void UpdatePreviewMetaDisplay()
        {
            if (_prefetchedInfo == null || !_showingMediaDetail || _isFetching)
            {
                return;
            }

            string durationText = _prefetchedInfo.DurationSeconds > 0
                ? PlatformDetector.FormatTimestamp(_prefetchedInfo.DurationSeconds)
                : "LIVE";
            string maxResText = _prefetchedInfo.MaxHeight > 0
                ? string.Format("{0}p Max", _prefetchedInfo.MaxHeight)
                : "Auto Resolution";
            string sizeText = _prefetchedInfo.EstimatedBytes > 0
                ? string.Format("~{0}", PlatformDetector.FormatBytes(_prefetchedInfo.EstimatedBytes))
                : "Size Auto";

            string meta = string.Format(
                "{0}  \u00B7  {1}  \u00B7  {2}",
                maxResText,
                sizeText,
                durationText);

            if (_segMode.SelectedIndex == SegDiscord && _prefetchedInfo.EstimatedBytes > 0)
            {
                long targetBytes = (long)(_selectedDiscordTargetMb * 1024.0 * 1024.0);
                if (_prefetchedInfo.EstimatedBytes <= targetBytes)
                {
                    meta = meta + "  \u00B7  Fits target directly";
                    _lblPreviewMeta.ForeColor = Theme.Success;
                }
                else
                {
                    meta = meta + "  \u00B7  Will smart-compress";
                    _lblPreviewMeta.ForeColor = Theme.Warning;
                }
            }
            else
            {
                _lblPreviewMeta.ForeColor = Theme.TextMuted;
            }

            _lblPreviewMeta.Text = meta;
        }

        private void ClearThumbnailImage()
        {
            Image existing = _thumbBox.ThumbnailImage;
            _thumbBox.ThumbnailImage = null;
            if (existing != null)
            {
                existing.Dispose();
            }
        }

        private void UpdatePlatformBadge(MediaPlatform platform)
        {
            string name = PlatformDetector.GetPlatformDisplayName(platform);
            _badgePlatform.BadgeText = name.ToUpperInvariant();
            _badgePlatform.BadgeColor = Theme.GetPlatformColor(platform);
            Size sz = TextRenderer.MeasureText(_badgePlatform.BadgeText, Theme.FontMicro);
            _badgePlatform.Size = new Size(Math.Max(74, sz.Width + 28), 22);
            _badgePlatform.Invalidate();
            LayoutPreviewHeaderBadges();
        }

        private void LayoutPreviewHeaderBadges()
        {
            int left = _thumbBox.Right + 18;
            _badgePlatform.Location = new Point(left, 14);
            _badgePlaylist.Location = new Point(_badgePlatform.Right + 8, 14);

            int stateLeft = (_badgePlaylist.Visible ? _badgePlaylist.Right : _badgePlatform.Right) + 10;
            int stateW = Math.Max(40, _previewCard.Width - 16 - stateLeft);
            _lblPreviewState.Location = new Point(stateLeft, 15);
            _lblPreviewState.Size = new Size(stateW, 20);
        }

        private void OnModeSegmentChanged(object sender, EventArgs e)
        {
            SyncModeControls();
            UpdatePreviewMetaDisplay();
            UpdateDockSummary();
            LayoutAll();
        }

        private void OnVideoQualityChipChanged(object sender, EventArgs e)
        {
            if (_updatingModeChips)
            {
                return;
            }

            ChipToggle clicked = sender as ChipToggle;
            if (clicked == null || !(clicked.Tag is VideoQuality))
            {
                return;
            }

            _updatingModeChips = true;
            try
            {
                _selectedVideoQuality = (VideoQuality)clicked.Tag;
                for (int i = 0; i < _videoQualityChips.Length; i++)
                {
                    _videoQualityChips[i].Checked = object.ReferenceEquals(_videoQualityChips[i], clicked);
                }
            }
            finally
            {
                _updatingModeChips = false;
            }

            UpdateDockSummary();
        }

        private void OnAudioFormatChipChanged(object sender, EventArgs e)
        {
            if (_updatingModeChips)
            {
                return;
            }

            ChipToggle clicked = sender as ChipToggle;
            if (clicked == null || !(clicked.Tag is DownloadMode))
            {
                return;
            }

            _updatingModeChips = true;
            try
            {
                _selectedAudioMode = (DownloadMode)clicked.Tag;
                for (int i = 0; i < _audioFormatChips.Length; i++)
                {
                    _audioFormatChips[i].Checked = object.ReferenceEquals(_audioFormatChips[i], clicked);
                }
            }
            finally
            {
                _updatingModeChips = false;
            }

            UpdateDockSummary();
        }

        private void OnDiscordSizeChipChanged(object sender, EventArgs e)
        {
            if (_updatingModeChips)
            {
                return;
            }

            ChipToggle clicked = sender as ChipToggle;
            if (clicked == null || !(clicked.Tag is double))
            {
                return;
            }

            _updatingModeChips = true;
            try
            {
                _selectedDiscordTargetMb = NormalizeDiscordTargetMb((double)clicked.Tag);
                for (int i = 0; i < _discordSizeChips.Length; i++)
                {
                    _discordSizeChips[i].Checked = object.ReferenceEquals(_discordSizeChips[i], clicked);
                }
            }
            finally
            {
                _updatingModeChips = false;
            }

            UpdatePreviewMetaDisplay();
            UpdateDockSummary();
        }

        private void SyncModeControls()
        {
            int seg = _segMode.SelectedIndex;
            bool isVideo = (seg == SegVideoMp4);
            bool isAudio = (seg == SegAudio);
            bool isDiscord = (seg == SegDiscord);
            bool isGif = (seg == SegGif);

            _updatingModeChips = true;
            try
            {
                for (int i = 0; i < _videoQualityChips.Length; i++)
                {
                    ChipToggle chip = _videoQualityChips[i];
                    chip.Visible = isVideo;
                    chip.Checked = (chip.Tag is VideoQuality) && ((VideoQuality)chip.Tag == _selectedVideoQuality);
                }

                for (int i = 0; i < _audioFormatChips.Length; i++)
                {
                    ChipToggle chip = _audioFormatChips[i];
                    chip.Visible = isAudio;
                    chip.Checked = (chip.Tag is DownloadMode) && ((DownloadMode)chip.Tag == _selectedAudioMode);
                }

                for (int i = 0; i < _discordSizeChips.Length; i++)
                {
                    ChipToggle chip = _discordSizeChips[i];
                    chip.Visible = isDiscord;
                    chip.Checked = (chip.Tag is double) && (Math.Abs((double)chip.Tag - _selectedDiscordTargetMb) < 0.05);
                }
            }
            finally
            {
                _updatingModeChips = false;
            }

            if (isGif)
            {
                _badgeModeInfo.BadgeText = "Palette-optimized looping GIF";
                _badgeModeInfo.BadgeColor = Theme.TextSecondary;
                _badgeModeInfo.Visible = true;
            }
            else
            {
                _badgeModeInfo.Visible = false;
            }
        }

        private void OnTrimTextChanged(object sender, EventArgs e)
        {
            string start = GetSafeInputText(_txtTrimStart);
            string end = GetSafeInputText(_txtTrimEnd);

            if (start.Length == 0 && end.Length == 0)
            {
                _lblTrimGroup.Text = "Trim Clip";
                _lblTrimGroup.ForeColor = Theme.TextSecondary;
                ClearValidationError();
                UpdateDockSummary();
                return;
            }

            string err;
            if (!ValidateTrimRange(start, end, out err))
            {
                _lblTrimGroup.Text = "Trim Clip (invalid range)";
                _lblTrimGroup.ForeColor = Theme.Danger;
                ShowValidationError(err);
            }
            else
            {
                _lblTrimGroup.Text = "Trim Clip (active)";
                _lblTrimGroup.ForeColor = Theme.Success;
                ClearValidationError();
                UpdateDockSummary();
            }
        }

        private void OnClearTrimClick(object sender, EventArgs e)
        {
            _txtTrimStart.Text = "";
            _txtTrimEnd.Text = "";
            _lblTrimGroup.Text = "Trim Clip";
            _lblTrimGroup.ForeColor = Theme.TextSecondary;
            ClearValidationError();
            UpdateDockSummary();
        }

        private void OnPlaylistChipChanged(object sender, EventArgs e)
        {
            _txtPlaylistRange.Enabled = _chipPlaylist.Checked;
            UpdateDockSummary();
        }

        private void OnOptionValueChanged(object sender, EventArgs e)
        {
            UpdateDockSummary();
        }

        private void OnDownloadNowClick(object sender, EventArgs e)
        {
            EnqueueCurrentUrl(true);
        }

        private void OnAddToQueueClick(object sender, EventArgs e)
        {
            EnqueueCurrentUrl(false);
        }

        private void OnCopyCliClick(object sender, EventArgs e)
        {
            string trimStart = GetSafeInputText(_txtTrimStart);
            string trimEnd = GetSafeInputText(_txtTrimEnd);
            string trimError;
            if (!ValidateTrimRange(trimStart, trimEnd, out trimError))
            {
                ShowValidationError(trimError);
                RaiseStatusNotification(trimError);
                return;
            }

            string rawUrl = _txtUrl.Text != null ? _txtUrl.Text.Trim() : "";
            bool hasValidUrl = PlatformDetector.IsValidHttpUrl(rawUrl);
            string effectiveUrl = hasValidUrl ? rawUrl : (rawUrl.Length > 0 ? rawUrl : "<URL>");

            DownloadOptions opts = BuildCurrentOptions();
            MediaPlatform platform = hasValidUrl ? PlatformDetector.Detect(rawUrl) : MediaPlatform.Generic;
            string outDir = _settingsStore != null
                ? _settingsStore.ResolveOutputDirectory(opts, platform)
                : _resolvedOutputDir;

            List<string> args = YtDlpArgBuilder.BuildDownloadArgs(effectiveUrl, opts, outDir, "");
            string command = "yt-dlp " + YtDlpArgBuilder.JoinArgs(args);

            try
            {
                Clipboard.SetText(command);
                RaiseStatusNotification(hasValidUrl
                    ? "Copied yt-dlp command to clipboard."
                    : "Copied yt-dlp command template to clipboard.");
            }
            catch
            {
                RaiseStatusNotification("Could not copy command to clipboard.");
            }
        }

        private void EnqueueCurrentUrl(bool navigateToQueue)
        {
            string url = _txtUrl.Text.Trim();
            if (!PlatformDetector.IsValidHttpUrl(url))
            {
                string msg = "Enter a valid http:// or https:// media URL before downloading.";
                ShowValidationError(msg);
                RaiseStatusNotification(msg);
                _txtUrl.Focus();
                return;
            }

            string trimStart = GetSafeInputText(_txtTrimStart);
            string trimEnd = GetSafeInputText(_txtTrimEnd);
            string trimError;
            if (!ValidateTrimRange(trimStart, trimEnd, out trimError))
            {
                ShowValidationError(trimError);
                RaiseStatusNotification(trimError);
                return;
            }

            ClearValidationError();

            DownloadOptions options = BuildCurrentOptions();
            MediaInfo infoToPass = null;
            if (_prefetchedInfo != null &&
                string.Equals(_prefetchedInfo.Url, url, StringComparison.OrdinalIgnoreCase))
            {
                infoToPass = _prefetchedInfo;
            }

            DownloadJob job = _queueManager.Enqueue(url, options, infoToPass);
            string displayTitle = (job != null && !string.IsNullOrEmpty(job.Title)) ? job.Title : url;
            RaiseStatusNotification("Queued: " + displayTitle);

            if (navigateToQueue)
            {
                RaiseNavigateToQueue();
            }
            else
            {
                _txtUrl.Clear();
                ResetPreviewToReady();
                _txtUrl.Focus();
            }
        }

        private DownloadOptions BuildCurrentOptions()
        {
            DownloadOptions opts = new DownloadOptions();

            int seg = _segMode.SelectedIndex;
            if (seg == SegAudio)
            {
                opts.Mode = _selectedAudioMode;
                opts.Quality = VideoQuality.Best;
            }
            else if (seg == SegDiscord)
            {
                opts.Mode = DownloadMode.Discord20Mb;
                opts.Quality = _selectedDiscordTargetMb >= 15.0 ? VideoQuality.Q1080p : VideoQuality.Q720p;
            }
            else if (seg == SegGif)
            {
                opts.Mode = DownloadMode.Gif;
                opts.Quality = VideoQuality.Q720p;
            }
            else
            {
                opts.Mode = DownloadMode.VideoMp4;
                opts.Quality = _selectedVideoQuality;
            }

            opts.DiscordTargetMb = _selectedDiscordTargetMb;
            opts.PreferHardwareEncoding = _currentSettings != null ? _currentSettings.PreferHardwareEncoding : true;
            opts.OutputDirectory = _currentSettings != null ? _currentSettings.OutputDirectory : "";
            opts.AutoSortByPlatform = _currentSettings != null && _currentSettings.AutoSortByPlatform;
            opts.FilenameTemplate = _currentSettings != null ? _currentSettings.FilenameTemplate : opts.FilenameTemplate;
            opts.TrimStart = GetSafeInputText(_txtTrimStart);
            opts.TrimEnd = GetSafeInputText(_txtTrimEnd);
            opts.EmbedSubtitles = _chipSubtitles.Checked;
            opts.SplitChapters = _chipSplitChapters.Checked;
            opts.SponsorBlockRemove = _chipSponsorBlock.Checked;
            opts.CookiesFrom = GetSelectedCookies();
            opts.AllowPlaylist = _chipPlaylist.Checked;
            opts.PlaylistRange = _chipPlaylist.Checked ? GetSafeInputText(_txtPlaylistRange) : "";
            opts.SpeedLimitMBps = _currentSettings != null ? _currentSettings.SpeedLimitMBps : 0;
            opts.CopyFileOnComplete = _chipCopyForDiscord.Checked;

            return opts;
        }

        private void ShowValidationError(string message)
        {
            _activeValidationError = message != null ? message : "";
            _lblDockSummary.Text = _activeValidationError;
            _lblDockSummary.ForeColor = Theme.Danger;
        }

        private void ClearValidationError()
        {
            if (!string.IsNullOrEmpty(_activeValidationError))
            {
                _activeValidationError = "";
                UpdateDockSummary();
            }
        }

        private void UpdateDockSummary()
        {
            if (!string.IsNullOrEmpty(_activeValidationError))
            {
                _lblDockSummary.Text = _activeValidationError;
                _lblDockSummary.ForeColor = Theme.Danger;
                return;
            }

            List<string> parts = new List<string>();

            int seg = _segMode.SelectedIndex;
            if (seg == SegAudio)
            {
                if (_selectedAudioMode == DownloadMode.AudioWav)
                {
                    parts.Add("WAV Lossless");
                }
                else if (_selectedAudioMode == DownloadMode.AudioM4a)
                {
                    parts.Add("M4A Audio");
                }
                else
                {
                    parts.Add("MP3 320k");
                }
            }
            else if (seg == SegDiscord)
            {
                parts.Add(string.Format(CultureInfo.InvariantCulture, "Discord <= {0:0.#} MB", _selectedDiscordTargetMb));
            }
            else if (seg == SegGif)
            {
                parts.Add("Looping GIF");
            }
            else
            {
                parts.Add("MP4 " + FormatQualityLabel(_selectedVideoQuality));
            }

            string trimStart = GetSafeInputText(_txtTrimStart);
            string trimEnd = GetSafeInputText(_txtTrimEnd);
            if (trimStart.Length > 0 || trimEnd.Length > 0)
            {
                string sLabel = trimStart.Length > 0 ? trimStart : "0:00";
                string eLabel = trimEnd.Length > 0 ? trimEnd : "end";
                parts.Add(string.Format("Trim {0}-{1}", sLabel, eLabel));
            }

            BrowserCookieSource cookies = GetSelectedCookies();
            if (cookies != BrowserCookieSource.None)
            {
                string browserName = !string.IsNullOrEmpty(_cmbCookies.SelectedText)
                    ? _cmbCookies.SelectedText
                    : cookies.ToString();
                parts.Add(browserName + " Cookies");
            }

            if (_chipPlaylist.Checked)
            {
                string range = GetSafeInputText(_txtPlaylistRange);
                parts.Add(range.Length > 0 ? string.Format("Playlist ({0})", range) : "Playlist");
            }

            if (_chipSponsorBlock.Checked)
            {
                parts.Add("SponsorBlock ON");
            }
            if (_chipSubtitles.Checked)
            {
                parts.Add("Subs EN/AR");
            }
            if (_chipSplitChapters.Checked)
            {
                parts.Add("Chapters");
            }
            if (_chipCopyForDiscord.Checked)
            {
                parts.Add("Copy File");
            }

            _lblDockSummary.Text = string.Join("  |  ", parts.ToArray());
            _lblDockSummary.ForeColor = Theme.TextMuted;
        }

        private static string FormatQualityLabel(VideoQuality quality)
        {
            switch (quality)
            {
                case VideoQuality.Q2160p:
                case VideoQuality.Best:
                    return "4K";
                case VideoQuality.Q1440p:
                    return "1440p";
                case VideoQuality.Q720p:
                    return "720p";
                case VideoQuality.Q480p:
                    return "480p";
                case VideoQuality.Q1080p:
                default:
                    return "1080p";
            }
        }

        private BrowserCookieSource GetSelectedCookies()
        {
            switch (_cmbCookies.SelectedIndex)
            {
                case 1:
                    return BrowserCookieSource.Chrome;
                case 2:
                    return BrowserCookieSource.Edge;
                case 3:
                    return BrowserCookieSource.Brave;
                case 4:
                    return BrowserCookieSource.Firefox;
                case 0:
                default:
                    return BrowserCookieSource.None;
            }
        }

        private static int CookiesToIndex(BrowserCookieSource source)
        {
            switch (source)
            {
                case BrowserCookieSource.Chrome:
                    return 1;
                case BrowserCookieSource.Edge:
                    return 2;
                case BrowserCookieSource.Brave:
                    return 3;
                case BrowserCookieSource.Firefox:
                    return 4;
                case BrowserCookieSource.None:
                default:
                    return 0;
            }
        }

        private static string GetSafeInputText(ModernInput input)
        {
            if (input == null || input.Text == null)
            {
                return "";
            }
            return input.Text.Trim();
        }

        private bool ValidateTrimRange(string startText, string endText, out string error)
        {
            error = "";
            double startSeconds;
            string startErr;
            if (!PlatformDetector.TryParseTimestamp(startText, out startSeconds, out startErr))
            {
                error = string.IsNullOrEmpty(startErr) ? "Invalid start timestamp (use MM:SS)." : "Start time: " + startErr;
                return false;
            }

            double endSeconds;
            string endErr;
            if (!PlatformDetector.TryParseTimestamp(endText, out endSeconds, out endErr))
            {
                error = string.IsNullOrEmpty(endErr) ? "Invalid end timestamp (use MM:SS)." : "End time: " + endErr;
                return false;
            }

            if (!string.IsNullOrEmpty(startText) && !string.IsNullOrEmpty(endText) && endSeconds <= startSeconds)
            {
                error = "Trim End time must be greater than Start time.";
                return false;
            }

            return true;
        }

        private void OnHostResize(object sender, EventArgs e)
        {
            LayoutAll();
        }

        private void LayoutAll()
        {
            int padX = 28;
            int availW = _scrollHost.ClientSize.Width - (padX * 2);
            if (availW < 640)
            {
                availW = 640;
            }

            int scrollY = _scrollHost.AutoScrollPosition.Y;
            int y = 18;

            // 1. Minimal Header Row
            _lblHeaderTitle.Location = new Point(padX, y + scrollY);

            int maxPillW = Math.Max(140, Math.Min(340, availW - 180));
            int pillW = _btnOutputFolder.ComputeDesiredWidth(maxPillW);
            _btnOutputFolder.Size = new Size(pillW, 30);
            _btnOutputFolder.Location = new Point(padX + availW - pillW, y + 3 + scrollY);

            y += 48;

            // 2. Hero Spotlight URL Bar (54px)
            const int urlBarH = 54;
            _urlBar.Location = new Point(padX, y + scrollY);
            _urlBar.Size = new Size(availW, urlBarH);

            const int pillBtnH = 34;
            const int pillBtnTop = 10;
            const int btnGap = 6;
            const int fetchW = 86;
            const int batchW = 82;
            const int pasteW = 78;

            int fetchX = availW - 10 - fetchW;
            int batchX = fetchX - btnGap - batchW;
            int pasteX = batchX - btnGap - pasteW;

            _btnFetch.Location = new Point(fetchX, pillBtnTop);
            _btnFetch.Size = new Size(fetchW, pillBtnH);

            _btnBatch.Location = new Point(batchX, pillBtnTop);
            _btnBatch.Size = new Size(batchW, pillBtnH);

            _btnPaste.Location = new Point(pasteX, pillBtnTop);
            _btnPaste.Size = new Size(pasteW, pillBtnH);

            const int clearSize = 26;
            _btnClearUrl.Location = new Point(pasteX - 6 - clearSize, (urlBarH - clearSize) / 2);
            _btnClearUrl.Size = new Size(clearSize, clearSize);

            _urlGlyphBox.Location = new Point(16, (urlBarH - 20) / 2);
            _urlGlyphBox.Size = new Size(20, 20);

            LayoutUrlInputBounds();

            y += urlBarH + 16;

            // 3. Adaptive Media Preview Strip (134px)
            const int previewCardH = 134;
            _previewCard.Location = new Point(padX, y + scrollY);
            _previewCard.Size = new Size(availW, previewCardH);

            _thumbBox.Location = new Point(14, 13);
            _thumbBox.Size = new Size(192, 108);

            int metaX = _thumbBox.Right + 18;
            int metaW = Math.Max(220, availW - metaX - 18);

            // Ready state layout
            _lblReadyTitle.Location = new Point(metaX, 26);
            _lblReadyTitle.Size = new Size(metaW, 24);

            _lblReadyPlatforms.Location = new Point(metaX, 55);
            _lblReadyPlatforms.Size = new Size(metaW, 20);

            _lblReadyHint.Location = new Point(metaX, 82);
            _lblReadyHint.Size = new Size(metaW, 20);

            // Detail state layout
            LayoutPreviewHeaderBadges();

            _lblPreviewTitle.Location = new Point(metaX, 42);
            _lblPreviewTitle.Size = new Size(metaW, 24);

            _lblPreviewUploader.Location = new Point(metaX, 68);
            _lblPreviewUploader.Size = new Size(metaW, 20);

            _lblPreviewMeta.Location = new Point(metaX, 94);
            _lblPreviewMeta.Size = new Size(metaW, 20);

            y += previewCardH + 18;

            // 4A. Segmented Mode & Adaptive Quality Row
            _segMode.Location = new Point(padX, y + scrollY);
            int segW = availW >= 740 ? 464 : 408;
            _segMode.Size = new Size(segW, 38);
            int modeDeckH = LayoutModeDeckRow();

            y += modeDeckH + 12;

            // 4B. Compact Options Card
            _optionsCard.Location = new Point(padX, y + scrollY);
            int optionsH = LayoutOptionsCard(availW);
            _optionsCard.Size = new Size(availW, optionsH);

            y += optionsH + 18;

            // 5. Bottom Action Dock
            const int actionBarH = 44;
            _actionBar.Location = new Point(padX, y + scrollY);
            _actionBar.Size = new Size(availW, actionBarH);

            _btnDownloadNow.Location = new Point(0, 1);
            _btnDownloadNow.Size = new Size(172, 42);

            _btnAddToQueue.Location = new Point(_btnDownloadNow.Right + 10, 1);
            _btnAddToQueue.Size = new Size(152, 42);

            _btnCopyCli.Location = new Point(_btnAddToQueue.Right + 10, 1);
            _btnCopyCli.Size = new Size(104, 42);

            int summaryX = _btnCopyCli.Right + 14;
            _lblDockSummary.Location = new Point(summaryX, 4);
            _lblDockSummary.Size = new Size(Math.Max(120, availW - summaryX), 36);

            y += actionBarH + 22;
            _scrollHost.AutoScrollMinSize = new Size(0, y);
        }

        private void LayoutUrlInputBounds()
        {
            const int urlBarH = 54;
            const int inputLeft = 46;
            int rightLimit = _btnClearUrl.Visible ? (_btnClearUrl.Left - 6) : (_btnPaste.Left - 10);
            int inputW = Math.Max(140, rightLimit - inputLeft);
            int textH = Math.Max(20, _txtUrl.PreferredHeight);
            int textTop = (urlBarH - textH) / 2;

            _txtUrl.Location = new Point(inputLeft, textTop);
            _txtUrl.Size = new Size(inputW, textH);

            _lblUrlPlaceholder.Location = new Point(inputLeft + 1, textTop);
            _lblUrlPlaceholder.Size = new Size(Math.Max(100, inputW - 2), textH);
        }

        private int LayoutModeDeckRow()
        {
            int padX = 28;
            int availW = _scrollHost.ClientSize.Width - (padX * 2);
            if (availW < 640)
            {
                availW = 640;
            }

            int rightEdge = padX + availW;
            int segRight = _segMode.Right;
            int inlineY = _segMode.Top + 3;
            int wrappedY = _segMode.Bottom + 8;
            const int chipGap = 8;

            bool videoWraps = ComputeChipRowWidth(_videoQualityChips, chipGap) > (rightEdge - segRight - 12);
            bool audioWraps = ComputeChipRowWidth(_audioFormatChips, chipGap) > (rightEdge - segRight - 12);
            bool discordWraps = ComputeChipRowWidth(_discordSizeChips, chipGap) > (rightEdge - segRight - 12);

            PlaceChipRow(_videoQualityChips, padX, rightEdge, inlineY, wrappedY, chipGap, videoWraps);
            PlaceChipRow(_audioFormatChips, padX, rightEdge, inlineY, wrappedY, chipGap, audioWraps);
            PlaceChipRow(_discordSizeChips, padX, rightEdge, inlineY, wrappedY, chipGap, discordWraps);

            // Info pill for GIF mode (right-aligned)
            Size infoSz = TextRenderer.MeasureText(
                _badgeModeInfo.BadgeText,
                _badgeModeInfo.Font,
                new Size(400, 26),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int maxInfoW = Math.Max(140, rightEdge - segRight - 14);
            int infoW = Math.Min(maxInfoW, Math.Max(160, infoSz.Width + 32));
            _badgeModeInfo.Size = new Size(infoW, 28);
            _badgeModeInfo.Location = new Point(rightEdge - infoW, _segMode.Top + 5);

            int seg = _segMode.SelectedIndex;
            bool activeWrapped = (seg == SegVideoMp4 && videoWraps) ||
                                 (seg == SegAudio && audioWraps) ||
                                 (seg == SegDiscord && discordWraps);
            return activeWrapped ? 78 : 38;
        }

        private static int ComputeChipRowWidth(ChipToggle[] chips, int gap)
        {
            if (chips == null || chips.Length == 0)
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < chips.Length; i++)
            {
                if (i > 0)
                {
                    total += gap;
                }
                total += chips[i].Width;
            }
            return total;
        }

        private static void PlaceChipRow(
            ChipToggle[] chips,
            int leftEdge,
            int rightEdge,
            int inlineY,
            int wrappedY,
            int gap,
            bool wrap)
        {
            if (chips == null || chips.Length == 0)
            {
                return;
            }

            if (wrap)
            {
                int x = leftEdge;
                for (int i = 0; i < chips.Length; i++)
                {
                    ChipToggle chip = chips[i];
                    chip.Location = new Point(x, wrappedY);
                    x += chip.Width + gap;
                }
            }
            else
            {
                int x = rightEdge;
                for (int i = chips.Length - 1; i >= 0; i--)
                {
                    ChipToggle chip = chips[i];
                    x -= chip.Width;
                    chip.Location = new Point(x, inlineY);
                    x -= gap;
                }
            }
        }

        private int LayoutOptionsCard(int cardWidth)
        {
            const int pad = 18;
            int innerW = cardWidth - (pad * 2);
            const int labelY = 14;
            const int ctrlY = 36;
            const int ctrlH = 34;

            bool compact = innerW < 720;
            int trimFieldW = compact ? 78 : 92;
            int clearBtnW = compact ? 48 : 54;
            int groupGap = compact ? 18 : 28;

            // Left Group: Trim Clip
            int trimX = pad;
            _txtTrimStart.Location = new Point(trimX, ctrlY);
            _txtTrimStart.Size = new Size(trimFieldW, ctrlH);

            _lblTrimDash.Location = new Point(_txtTrimStart.Right + 2, ctrlY);
            _lblTrimDash.Size = new Size(14, ctrlH);

            _txtTrimEnd.Location = new Point(_lblTrimDash.Right + 2, ctrlY);
            _txtTrimEnd.Size = new Size(trimFieldW, ctrlH);

            _btnClearTrim.Location = new Point(_txtTrimEnd.Right + 8, ctrlY);
            _btnClearTrim.Size = new Size(clearBtnW, ctrlH);

            int trimGroupW = _btnClearTrim.Right - trimX;
            _lblTrimGroup.Location = new Point(trimX, labelY);
            _lblTrimGroup.Width = trimGroupW;

            // Middle Group: Cookies
            int cookiesX = _btnClearTrim.Right + groupGap;
            int remainingW = (pad + innerW) - cookiesX - groupGap;
            int cookiesW = Math.Max(136, Math.Min(210, (int)(remainingW * 0.44)));

            _lblCookiesGroup.Location = new Point(cookiesX, labelY);
            _lblCookiesGroup.Width = cookiesW;

            _cmbCookies.Location = new Point(cookiesX, ctrlY);
            _cmbCookies.Size = new Size(cookiesW, ctrlH);

            // Right Group: Playlist
            int playlistX = cookiesX + cookiesW + groupGap;
            int playlistGroupW = Math.Max(170, (pad + innerW) - playlistX);

            _lblPlaylistGroup.Location = new Point(playlistX, labelY);
            _lblPlaylistGroup.Width = playlistGroupW;

            int playlistChipW = Math.Max(94, Math.Min(116, _chipPlaylist.Width));
            _chipPlaylist.Location = new Point(playlistX, ctrlY);
            _chipPlaylist.Size = new Size(playlistChipW, ctrlH);

            int rangeX = _chipPlaylist.Right + 8;
            int rangeW = Math.Max(72, (pad + innerW) - rangeX);
            _txtPlaylistRange.Location = new Point(rangeX, ctrlY);
            _txtPlaylistRange.Size = new Size(rangeW, ctrlH);

            _optionsDivider.Location = new Point(pad, 86);
            _optionsDivider.Size = new Size(innerW, 1);

            // Bottom Chip Strip (y = 102, flows cleanly if width is narrow)
            int chipX = pad;
            int chipY = 102;
            const int chipGapX = 10;
            const int chipGapY = 8;
            const int chipH = 32;

            for (int i = 0; i < _featureChips.Length; i++)
            {
                ChipToggle chip = _featureChips[i];
                if (chipX > pad && chipX + chip.Width > pad + innerW)
                {
                    chipX = pad;
                    chipY += chipH + chipGapY;
                }
                chip.Location = new Point(chipX, chipY);
                chip.Height = chipH;
                chipX += chip.Width + chipGapX;
            }

            return chipY + chipH + 18;
        }

        private void RaiseStatusNotification(string message)
        {
            Action<string> handler = StatusNotification;
            if (handler != null)
            {
                handler(message);
            }
        }

        private void RaiseNavigateToQueue()
        {
            Action handler = NavigateToQueueRequested;
            if (handler != null)
            {
                handler();
            }
        }
    }
}
