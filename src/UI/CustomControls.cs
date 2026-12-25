using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DropFetch.UI
{
    public sealed class DarkCardPanel : Panel
    {
        private int _cornerRadius;
        private Color _cardColor;
        private Color _borderColor;
        private bool _showTopHighlight;

        public DarkCardPanel()
        {
            _cornerRadius = 10;
            _cardColor = Theme.BgSurface;
            _borderColor = Theme.BorderSubtle;
            _showTopHighlight = true;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            UpdateStyles();

            DoubleBuffered = true;
            BorderStyle = BorderStyle.None;
            BackColor = _cardColor;
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set
            {
                int next = value < 0 ? 0 : value;
                if (_cornerRadius != next)
                {
                    _cornerRadius = next;
                    Invalidate();
                }
            }
        }

        public Color CardColor
        {
            get { return _cardColor; }
            set
            {
                if (_cardColor != value)
                {
                    _cardColor = value;
                    if (value.A == 255)
                    {
                        BackColor = value;
                    }
                    Invalidate();
                }
            }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set
            {
                if (_borderColor != value)
                {
                    _borderColor = value;
                    Invalidate();
                }
            }
        }

        public bool ShowTopHighlight
        {
            get { return _showTopHighlight; }
            set
            {
                if (_showTopHighlight != value)
                {
                    _showTopHighlight = value;
                    Invalidate();
                }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                return;
            }

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, ClientSize.Width - 1), Math.Max(1, ClientSize.Height - 1));
            using (GraphicsPath path = Theme.CreateRoundedRect(rect, _cornerRadius))
            using (SolidBrush fillBrush = new SolidBrush(_cardColor))
            {
                g.FillPath(fillBrush, path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                return;
            }

            Graphics g = e.Graphics;
            Rectangle rect = new Rectangle(0, 0, Math.Max(1, ClientSize.Width - 1), Math.Max(1, ClientSize.Height - 1));

            if (_showTopHighlight && ClientSize.Width > 8 && ClientSize.Height > 4)
            {
                int inset = Math.Max(2, Math.Min(_cornerRadius, ClientSize.Width / 4));
                int x1 = inset;
                int x2 = ClientSize.Width - 1 - inset;
                if (x2 > x1)
                {
                    g.SmoothingMode = SmoothingMode.None;
                    using (Pen highlightPen = new Pen(Color.FromArgb(14, 255, 255, 255), 1f))
                    {
                        g.DrawLine(highlightPen, x1, 1, x2, 1);
                    }
                }
            }

            if (_borderColor.A > 0)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = Theme.CreateRoundedRect(rect, _cornerRadius))
                using (Pen borderPen = new Pen(_borderColor, 1f))
                {
                    g.DrawPath(borderPen, path);
                }
            }
        }
    }

    public sealed class AccentButton : Button
    {
        private Color _baseColor;
        private Color _hoverColor;
        private bool _baseExplicitlySet;
        private bool _hoverExplicitlySet;
        private int _cornerRadius;
        private bool _isOutline;
        private bool _isPrimaryWhite;
        private string _iconKey;
        private bool _isHovered;
        private bool _isPressed;

        public AccentButton()
        {
            _baseColor = Theme.Accent;
            _hoverColor = Theme.AccentHover;
            _baseExplicitlySet = false;
            _hoverExplicitlySet = false;
            _cornerRadius = 8;
            _isOutline = false;
            _isPrimaryWhite = false;
            _iconKey = string.Empty;
            _isHovered = false;
            _isPressed = false;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            UpdateStyles();

            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = Theme.FontBodyBold;
            ForeColor = Theme.TextPrimary;
            Cursor = Cursors.Hand;
            Size = new Size(110, 34);
        }

        public Color BaseColor
        {
            get { return _baseColor; }
            set
            {
                _baseExplicitlySet = true;
                if (_baseColor != value)
                {
                    _baseColor = value;
                    if (!_hoverExplicitlySet)
                    {
                        _hoverColor = Theme.Lighten(value, 0.14);
                    }
                    Invalidate();
                }
            }
        }

        public Color HoverColor
        {
            get { return _hoverColor; }
            set
            {
                _hoverExplicitlySet = true;
                if (_hoverColor != value)
                {
                    _hoverColor = value;
                    Invalidate();
                }
            }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set
            {
                int next = value < 0 ? 0 : value;
                if (_cornerRadius != next)
                {
                    _cornerRadius = next;
                    Invalidate();
                }
            }
        }

        public bool IsOutline
        {
            get { return _isOutline; }
            set
            {
                if (_isOutline != value)
                {
                    _isOutline = value;
                    Invalidate();
                }
            }
        }

        public bool IsPrimaryWhite
        {
            get { return _isPrimaryWhite; }
            set
            {
                if (_isPrimaryWhite != value)
                {
                    _isPrimaryWhite = value;
                    Invalidate();
                }
            }
        }

        public string IconKey
        {
            get { return _iconKey; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_iconKey, next, StringComparison.Ordinal))
                {
                    _iconKey = next;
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
            _isPressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left)
            {
                _isPressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            if (_isPressed)
            {
                _isPressed = false;
                Invalidate();
            }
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Fully painted in OnPaint to eliminate flicker.
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }

            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color fillColor;
            Color borderColor;
            Color textColor;
            bool drawTopSheen = false;

            if (!Enabled)
            {
                if (_isPrimaryWhite)
                {
                    fillColor = Theme.Blend(outerBg, Theme.CtaPrimary, 0.16);
                    borderColor = Theme.BorderSubtle;
                }
                else if (_isOutline)
                {
                    fillColor = Theme.BgSurface;
                    borderColor = Theme.Blend(outerBg, Theme.BorderSubtle, 0.70);
                }
                else
                {
                    fillColor = Theme.Blend(outerBg, _baseColor, 0.24);
                    borderColor = fillColor;
                }
                textColor = Theme.TextMuted;
            }
            else if (_isPrimaryWhite)
            {
                if (_isPressed)
                {
                    fillColor = Color.FromArgb(0xD4, 0xD4, 0xD8);
                }
                else if (_isHovered)
                {
                    fillColor = Theme.CtaPrimaryHover;
                }
                else
                {
                    fillColor = Theme.CtaPrimary;
                }
                borderColor = fillColor;
                textColor = Theme.CtaPrimaryText;
            }
            else if (_isOutline)
            {
                bool useNeutralGhost = !_baseExplicitlySet ||
                    _baseColor == Theme.Accent ||
                    _baseColor == Theme.BorderSubtle ||
                    _baseColor == Theme.BorderStrong ||
                    _baseColor == Theme.BgSurface ||
                    _baseColor == Theme.BgSurfaceAlt;

                if (useNeutralGhost)
                {
                    if (_isPressed)
                    {
                        fillColor = Color.FromArgb(0x21, 0x21, 0x29);
                        borderColor = Color.FromArgb(0x3E, 0x3E, 0x4A);
                    }
                    else if (_isHovered)
                    {
                        fillColor = Theme.BgSurfaceAlt;
                        borderColor = Theme.BorderStrong;
                    }
                    else
                    {
                        fillColor = Theme.BgSurface;
                        borderColor = Theme.BorderSubtle;
                    }
                    textColor = (ForeColor == Color.White || ForeColor == Theme.TextPrimary)
                        ? Theme.TextPrimary
                        : ForeColor;
                    drawTopSheen = true;
                }
                else
                {
                    if (_isPressed)
                    {
                        fillColor = Theme.Blend(Theme.BgSurface, _baseColor, 0.24);
                        borderColor = _hoverColor;
                    }
                    else if (_isHovered)
                    {
                        fillColor = Theme.Blend(Theme.BgSurface, _baseColor, 0.14);
                        borderColor = Theme.Blend(Theme.BgSurface, _baseColor, 0.72);
                    }
                    else
                    {
                        fillColor = Theme.Blend(Theme.BgSurface, _baseColor, 0.06);
                        borderColor = Theme.Blend(Theme.BgSurface, _baseColor, 0.45);
                    }
                    textColor = (ForeColor == Color.White || ForeColor == Theme.TextPrimary)
                        ? Theme.Blend(_baseColor, Color.White, 0.35)
                        : ForeColor;
                }
            }
            else
            {
                if (_isPressed)
                {
                    fillColor = Theme.Darken(_baseColor, 0.14);
                }
                else if (_isHovered)
                {
                    fillColor = _hoverColor;
                }
                else
                {
                    fillColor = _baseColor;
                }
                borderColor = Theme.Lighten(fillColor, 0.10);
                textColor = ForeColor;
                drawTopSheen = true;
            }

            using (GraphicsPath path = Theme.CreateRoundedRect(rect, _cornerRadius))
            {
                using (SolidBrush fillBrush = new SolidBrush(fillColor))
                {
                    g.FillPath(fillBrush, path);
                }

                if (drawTopSheen && Width > 10 && Height > 6)
                {
                    int inset = Math.Max(3, Math.Min(_cornerRadius, Width / 4));
                    int x2 = Width - 1 - inset;
                    if (x2 > inset)
                    {
                        g.SmoothingMode = SmoothingMode.None;
                        using (Pen sheenPen = new Pen(Color.FromArgb(_isOutline ? 12 : 24, 255, 255, 255), 1f))
                        {
                            g.DrawLine(sheenPen, inset, 1, x2, 1);
                        }
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                    }
                }

                using (Pen borderPen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            if (Focused && ShowFocusCues && Enabled)
            {
                Rectangle focusRect = new Rectangle(2, 2, Math.Max(1, Width - 5), Math.Max(1, Height - 5));
                Color focusColor = _isPrimaryWhite ? Theme.Accent : Theme.BorderFocus;
                using (GraphicsPath focusPath = Theme.CreateRoundedRect(focusRect, Math.Max(0, _cornerRadius - 2)))
                using (Pen focusPen = new Pen(focusColor, 1f))
                {
                    g.DrawPath(focusPen, focusPath);
                }
            }

            string label = Text ?? string.Empty;
            bool hasIcon = !string.IsNullOrEmpty(_iconKey);
            bool hasText = !string.IsNullOrEmpty(label);

            if (hasIcon)
            {
                int iconSize = Math.Max(10, Math.Min(15, Height - 10));
                if (!hasText)
                {
                    Rectangle iconRect = new Rectangle(
                        (Width - iconSize) / 2,
                        (Height - iconSize) / 2,
                        iconSize,
                        iconSize);
                    Theme.DrawGlyph(g, _iconKey, iconRect, textColor, 1.65f);
                }
                else
                {
                    int gap = 6;
                    int maxTextWidth = Math.Max(1, Width - 16 - iconSize - gap);
                    Size textSize = TextRenderer.MeasureText(
                        g,
                        label,
                        Font,
                        new Size(maxTextWidth, Height),
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                    int renderedTextWidth = Math.Min(textSize.Width, maxTextWidth);
                    int contentWidth = iconSize + gap + renderedTextWidth;
                    int startX = Math.Max(8, (Width - contentWidth) / 2);

                    Rectangle iconRect = new Rectangle(startX, (Height - iconSize) / 2, iconSize, iconSize);
                    Theme.DrawGlyph(g, _iconKey, iconRect, textColor, 1.65f);

                    int textX = startX + iconSize + gap;
                    Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, Width - textX - 8), Height);
                    TextRenderer.DrawText(
                        g,
                        label,
                        Font,
                        textRect,
                        textColor,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
            else if (hasText)
            {
                Rectangle textRect = new Rectangle(8, 0, Math.Max(1, Width - 16), Height);
                TextRenderer.DrawText(
                    g,
                    label,
                    Font,
                    textRect,
                    textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    public sealed class NavTabButton : Button
    {
        private bool _isActive;
        private string _badgeText;
        private string _iconKey;
        private bool _isHovered;
        private bool _isPressed;

        public NavTabButton()
        {
            _isActive = false;
            _badgeText = string.Empty;
            _iconKey = string.Empty;
            _isHovered = false;
            _isPressed = false;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            UpdateStyles();

            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = Theme.FontBody;
            ForeColor = Theme.TextSecondary;
            Cursor = Cursors.Hand;
            Size = new Size(196, 38);
        }

        public bool IsActive
        {
            get { return _isActive; }
            set
            {
                if (_isActive != value)
                {
                    _isActive = value;
                    Invalidate();
                }
            }
        }

        public string BadgeText
        {
            get { return _badgeText; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_badgeText, next, StringComparison.Ordinal))
                {
                    _badgeText = next;
                    Invalidate();
                }
            }
        }

        public string IconKey
        {
            get { return _iconKey; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_iconKey, next, StringComparison.Ordinal))
                {
                    _iconKey = next;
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
            _isPressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left)
            {
                _isPressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            if (_isPressed)
            {
                _isPressed = false;
                Invalidate();
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Fully painted in OnPaint to prevent flicker.
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }

            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            Rectangle pillRect = new Rectangle(10, 2, Math.Max(1, Width - 20), Math.Max(1, Height - 4));
            if (_isActive || _isHovered || _isPressed)
            {
                Color bgFill;
                if (_isActive)
                {
                    bgFill = Color.FromArgb(0x18, 0x18, 0x1E);
                }
                else if (_isPressed)
                {
                    bgFill = Theme.BgSurfaceAlt;
                }
                else
                {
                    bgFill = Color.FromArgb(0x13, 0x13, 0x18);
                }

                using (GraphicsPath bgPath = Theme.CreateRoundedRect(pillRect, 8))
                {
                    using (SolidBrush bgBrush = new SolidBrush(bgFill))
                    {
                        g.FillPath(bgBrush, bgPath);
                    }

                    if (_isActive)
                    {
                        using (Pen activeBorder = new Pen(Color.FromArgb(0x26, 0x26, 0x30), 1f))
                        {
                            g.DrawPath(activeBorder, bgPath);
                        }
                    }
                }
            }

            if (_isActive)
            {
                int barHeight = Math.Max(14, Height - 18);
                int barY = (Height - barHeight) / 2;
                Rectangle barRect = new Rectangle(3, barY, 3, barHeight);
                using (GraphicsPath barPath = Theme.CreateRoundedRect(barRect, 2))
                using (SolidBrush barBrush = new SolidBrush(Theme.Accent))
                {
                    g.FillPath(barBrush, barPath);
                }
            }

            int rightReserved = 16;
            if (!string.IsNullOrEmpty(_badgeText))
            {
                Size badgeTextSize = TextRenderer.MeasureText(
                    g,
                    _badgeText,
                    Theme.FontMicro,
                    new Size(120, 20),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                int badgeWidth = Math.Max(20, badgeTextSize.Width + 12);
                int badgeHeight = 18;
                int badgeX = Width - 18 - badgeWidth;
                int badgeY = (Height - badgeHeight) / 2;
                Rectangle badgeRect = new Rectangle(badgeX, badgeY, badgeWidth, badgeHeight);

                using (GraphicsPath badgePath = Theme.CreateRoundedRect(badgeRect, badgeHeight / 2))
                using (SolidBrush badgeBrush = new SolidBrush(Theme.Accent))
                {
                    g.FillPath(badgeBrush, badgePath);
                }

                TextRenderer.DrawText(
                    g,
                    _badgeText,
                    Theme.FontMicro,
                    badgeRect,
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                rightReserved = (Width - badgeX) + 8;
            }

            int textLeft = 22;
            if (!string.IsNullOrEmpty(_iconKey))
            {
                int iconSize = 16;
                Rectangle iconRect = new Rectangle(21, (Height - iconSize) / 2, iconSize, iconSize);
                Color iconColor = _isActive
                    ? Theme.TextPrimary
                    : (_isHovered ? Color.FromArgb(0xD4, 0xD4, 0xD8) : Theme.TextMuted);
                Theme.DrawGlyph(g, _iconKey, iconRect, iconColor, 1.6f);
                textLeft = 45;
            }

            int textWidth = Math.Max(10, Width - textLeft - rightReserved);
            Rectangle textRect = new Rectangle(textLeft, 0, textWidth, Height);
            Font drawFont = _isActive ? Theme.FontBodyBold : Font;
            Color textColor = _isActive || _isHovered ? Theme.TextPrimary : Theme.TextSecondary;

            TextRenderer.DrawText(
                g,
                Text ?? string.Empty,
                drawFont,
                textRect,
                textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public sealed class ModernProgressBar : Control
    {
        private double _value;
        private Color _fillColor;
        private string _overlayText;

        public ModernProgressBar()
        {
            _value = 0.0;
            _fillColor = Theme.Accent;
            _overlayText = string.Empty;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            UpdateStyles();

            Font = Theme.FontMicro;
            ForeColor = Theme.TextPrimary;
            Size = new Size(240, 8);
        }

        public double Value
        {
            get { return _value; }
            set
            {
                double clamped = value;
                if (double.IsNaN(clamped) || double.IsInfinity(clamped) || clamped < 0.0)
                {
                    clamped = 0.0;
                }
                else if (clamped > 100.0)
                {
                    clamped = 100.0;
                }

                if (Math.Abs(_value - clamped) > 0.0001)
                {
                    _value = clamped;
                    Invalidate();
                }
            }
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set
            {
                if (_fillColor != value)
                {
                    _fillColor = value;
                    Invalidate();
                }
            }
        }

        public string OverlayText
        {
            get { return _overlayText; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_overlayText, next, StringComparison.Ordinal))
                {
                    _overlayText = next;
                    Invalidate();
                }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Fully painted in OnPaint to avoid flicker.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            Rectangle trackRect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            int radius = Math.Min(trackRect.Height / 2, 7);

            using (GraphicsPath trackPath = Theme.CreateRoundedRect(trackRect, radius))
            {
                using (SolidBrush trackBrush = new SolidBrush(Theme.BgSurfaceAlt))
                {
                    g.FillPath(trackBrush, trackPath);
                }

                if (_value > 0.0 && trackRect.Width > 2)
                {
                    int fillWidth = (int)Math.Round(trackRect.Width * (_value / 100.0));
                    if (fillWidth < Math.Min(trackRect.Height, 4))
                    {
                        fillWidth = Math.Min(trackRect.Width, Math.Max(2, Math.Min(trackRect.Height, 4)));
                    }

                    Rectangle fillRect = new Rectangle(trackRect.X, trackRect.Y, fillWidth, trackRect.Height + 1);
                    GraphicsState saved = g.Save();
                    try
                    {
                        g.SetClip(trackPath, CombineMode.Intersect);
                        using (GraphicsPath fillPath = Theme.CreateRoundedRect(
                            new Rectangle(trackRect.X, trackRect.Y, fillWidth, trackRect.Height),
                            radius))
                        using (LinearGradientBrush fillBrush = new LinearGradientBrush(
                            fillRect,
                            _fillColor,
                            Theme.Lighten(_fillColor, 0.16),
                            LinearGradientMode.Horizontal))
                        {
                            g.FillPath(fillBrush, fillPath);
                        }

                        if (trackRect.Height >= 6 && fillWidth > 6)
                        {
                            g.SmoothingMode = SmoothingMode.None;
                            using (Pen glowPen = new Pen(Color.FromArgb(46, 255, 255, 255), 1f))
                            {
                                g.DrawLine(glowPen, trackRect.X + 2, trackRect.Y + 1, trackRect.X + fillWidth - 2, trackRect.Y + 1);
                            }
                            g.SmoothingMode = SmoothingMode.AntiAlias;
                        }
                    }
                    finally
                    {
                        g.Restore(saved);
                    }
                }

                using (Pen borderPen = new Pen(Theme.BorderSubtle, 1f))
                {
                    g.DrawPath(borderPen, trackPath);
                }
            }

            if (!string.IsNullOrEmpty(_overlayText) && Height >= 14)
            {
                TextRenderer.DrawText(
                    g,
                    _overlayText,
                    Font,
                    ClientRectangle,
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    public sealed class ToggleSwitch : CheckBox
    {
        private const int PillWidth = 38;
        private const int PillHeight = 20;
        private const int ThumbDiameter = 14;
        private const int ThumbMargin = 3;

        private readonly Timer _animTimer;
        private float _thumbPosition;
        private bool _isHovered;
        private Color _activeColor;

        public ToggleSwitch()
        {
            _thumbPosition = 0f;
            _isHovered = false;
            _activeColor = Theme.Accent;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            UpdateStyles();

            AutoSize = false;
            Font = Theme.FontBody;
            ForeColor = Theme.TextPrimary;
            Cursor = Cursors.Hand;
            Size = new Size(42, 22);

            _animTimer = new Timer();
            _animTimer.Interval = 15;
            _animTimer.Tick += AnimTimer_Tick;
        }

        public Color ActiveColor
        {
            get { return _activeColor; }
            set
            {
                if (_activeColor != value)
                {
                    _activeColor = value;
                    Invalidate();
                }
            }
        }

        private void AnimTimer_Tick(object sender, EventArgs e)
        {
            float target = Checked ? 1f : 0f;
            float delta = target - _thumbPosition;

            if (Math.Abs(delta) <= 0.14f)
            {
                _thumbPosition = target;
                _animTimer.Stop();
            }
            else
            {
                _thumbPosition += delta * 0.38f;
            }

            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _thumbPosition = Checked ? 1f : 0f;
        }

        protected override void OnCheckedChanged(EventArgs e)
        {
            base.OnCheckedChanged(e);
            if (!IsHandleCreated || !Visible)
            {
                _thumbPosition = Checked ? 1f : 0f;
                Invalidate();
            }
            else
            {
                _animTimer.Start();
            }
        }

        protected override void OnMouseEnter(EventArgs eventargs)
        {
            base.OnMouseEnter(eventargs);
            _isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs eventargs)
        {
            base.OnMouseLeave(eventargs);
            _isHovered = false;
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            if (string.IsNullOrEmpty(Text))
            {
                return new Size(PillWidth + 4, PillHeight + 2);
            }

            Size textSize = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix);
            return new Size(PillWidth + 12 + textSize.Width, Math.Max(PillHeight + 2, textSize.Height + 4));
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Fully painted in OnPaint to prevent flicker.
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }

            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            int pillY = (Height - PillHeight) / 2;
            if (pillY < 0)
            {
                pillY = 0;
            }
            Rectangle pillRect = new Rectangle(1, pillY, PillWidth, PillHeight);

            Color trackOffBase = Color.FromArgb(0x22, 0x22, 0x29);
            Color trackOff = _isHovered && Enabled ? Color.FromArgb(0x2B, 0x2B, 0x34) : trackOffBase;
            Color trackOn = _isHovered && Enabled ? Theme.Lighten(_activeColor, 0.10) : _activeColor;
            Color trackColor = Theme.Blend(trackOff, trackOn, _thumbPosition);
            if (!Enabled)
            {
                trackColor = Theme.Blend(outerBg, trackColor, 0.45);
            }

            Color borderColor = Theme.Blend(
                _isHovered && Enabled ? Theme.BorderStrong : Theme.BorderSubtle,
                trackOn,
                _thumbPosition);
            if (Focused && ShowFocusCues && Enabled)
            {
                borderColor = Theme.BorderFocus;
            }

            using (GraphicsPath pillPath = Theme.CreateRoundedRect(pillRect, PillHeight / 2))
            {
                using (SolidBrush trackBrush = new SolidBrush(trackColor))
                {
                    g.FillPath(trackBrush, pillPath);
                }

                using (Pen borderPen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(borderPen, pillPath);
                }
            }

            float minThumbX = pillRect.X + ThumbMargin;
            float maxThumbX = pillRect.Right - ThumbMargin - ThumbDiameter;
            float thumbX = minThumbX + ((maxThumbX - minThumbX) * _thumbPosition);
            float thumbY = pillRect.Y + ((PillHeight - ThumbDiameter) / 2f);

            using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(45, 0, 0, 0)))
            {
                g.FillEllipse(shadowBrush, thumbX, thumbY + 0.8f, ThumbDiameter, ThumbDiameter);
            }

            Color thumbColor = Enabled ? Theme.TextPrimary : Theme.TextMuted;
            using (SolidBrush thumbBrush = new SolidBrush(thumbColor))
            {
                g.FillEllipse(thumbBrush, thumbX, thumbY, ThumbDiameter, ThumbDiameter);
            }

            if (!string.IsNullOrEmpty(Text))
            {
                int textX = pillRect.Right + 10;
                int textW = Math.Max(1, Width - textX);
                Rectangle textRect = new Rectangle(textX, 0, textW, Height);
                Color textColor = Enabled ? ForeColor : Theme.TextMuted;

                TextRenderer.DrawText(
                    g,
                    Text,
                    Font,
                    textRect,
                    textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _animTimer != null)
            {
                _animTimer.Stop();
                _animTimer.Tick -= AnimTimer_Tick;
                _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public sealed class PillBadge : Control
    {
        private Color _badgeColor;
        private string _badgeText;
        private bool _showDot;

        public PillBadge()
        {
            _badgeColor = Theme.Accent;
            _badgeText = string.Empty;
            _showDot = false;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            UpdateStyles();

            Font = Theme.FontMicro;
            Size = new Size(78, 22);
        }

        public Color BadgeColor
        {
            get { return _badgeColor; }
            set
            {
                if (_badgeColor != value)
                {
                    _badgeColor = value;
                    Invalidate();
                }
            }
        }

        public string BadgeText
        {
            get { return _badgeText; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_badgeText, next, StringComparison.Ordinal))
                {
                    _badgeText = next;
                    Invalidate();
                }
            }
        }

        public bool ShowDot
        {
            get { return _showDot; }
            set
            {
                if (_showDot != value)
                {
                    _showDot = value;
                    Invalidate();
                }
            }
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            string label = !string.IsNullOrEmpty(_badgeText) ? _badgeText : (Text ?? string.Empty);
            Size textSize = TextRenderer.MeasureText(
                label,
                Font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int extra = _showDot ? 28 : 18;
            return new Size(Math.Max(46, textSize.Width + extra), 22);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Fully painted in OnPaint to avoid flicker.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            int radius = rect.Height / 2;

            Color fillColor = Theme.Blend(outerBg, _badgeColor, 0.14);
            Color borderColor = Theme.Blend(outerBg, _badgeColor, 0.44);
            Color textColor = Theme.Blend(_badgeColor, Color.White, 0.42);

            using (GraphicsPath path = Theme.CreateRoundedRect(rect, radius))
            {
                using (SolidBrush fillBrush = new SolidBrush(fillColor))
                {
                    g.FillPath(fillBrush, path);
                }

                using (Pen borderPen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            string label = !string.IsNullOrEmpty(_badgeText) ? _badgeText : (Text ?? string.Empty);
            if (_showDot)
            {
                int dotSize = 6;
                int gap = 6;
                int maxTextW = Math.Max(1, Width - 16 - dotSize - gap);
                Size textSize = TextRenderer.MeasureText(
                    g,
                    label,
                    Font,
                    new Size(maxTextW, Height),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                int renderedW = Math.Min(textSize.Width, maxTextW);
                int totalW = dotSize + gap + renderedW;
                int startX = Math.Max(8, (Width - totalW) / 2);
                float dotY = (Height - dotSize) / 2f;

                using (SolidBrush haloBrush = new SolidBrush(Color.FromArgb(50, _badgeColor)))
                {
                    g.FillEllipse(haloBrush, startX - 1f, dotY - 1f, dotSize + 2f, dotSize + 2f);
                }
                using (SolidBrush dotBrush = new SolidBrush(_badgeColor))
                {
                    g.FillEllipse(dotBrush, startX, dotY, dotSize, dotSize);
                }

                int textX = startX + dotSize + gap;
                Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, Width - textX - 6), Height);
                TextRenderer.DrawText(
                    g,
                    label,
                    Font,
                    textRect,
                    textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                Rectangle textRect = new Rectangle(6, 0, Math.Max(1, Width - 12), Height);
                TextRenderer.DrawText(
                    g,
                    label,
                    Font,
                    textRect,
                    textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    public sealed class ModernInput : UserControl
    {
        private sealed class PlaceholderTextBox : TextBox
        {
            private const int WmPaint = 0x000F;
            private string _placeholderText;

            public PlaceholderTextBox()
            {
                _placeholderText = string.Empty;
            }

            public string CueText
            {
                get { return _placeholderText; }
                set
                {
                    string next = value ?? string.Empty;
                    if (!string.Equals(_placeholderText, next, StringComparison.Ordinal))
                    {
                        _placeholderText = next;
                        Invalidate();
                    }
                }
            }

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                if (string.IsNullOrEmpty(Text) && !string.IsNullOrEmpty(_placeholderText))
                {
                    Invalidate();
                }
            }

            protected override void OnGotFocus(EventArgs e)
            {
                base.OnGotFocus(e);
                if (string.IsNullOrEmpty(Text) && !string.IsNullOrEmpty(_placeholderText))
                {
                    Invalidate();
                }
            }

            protected override void OnLostFocus(EventArgs e)
            {
                base.OnLostFocus(e);
                if (string.IsNullOrEmpty(Text) && !string.IsNullOrEmpty(_placeholderText))
                {
                    Invalidate();
                }
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                bool isPaint = (m.Msg == WmPaint);
                bool isPrintClient = (m.Msg == 0x0318 && m.WParam != IntPtr.Zero);
                if ((isPaint || isPrintClient) &&
                    string.IsNullOrEmpty(Text) &&
                    !string.IsNullOrEmpty(_placeholderText) &&
                    Width > 2 &&
                    Height > 2)
                {
                    using (Graphics g = isPrintClient ? Graphics.FromHdc(m.WParam) : Graphics.FromHwnd(Handle))
                    {
                        Rectangle rect = new Rectangle(1, 0, Math.Max(1, Width - 2), Height);
                        TextRenderer.DrawText(
                            g,
                            _placeholderText,
                            Font,
                            rect,
                            Theme.TextMuted,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }
                }
            }
        }

        private readonly PlaceholderTextBox _textBox;
        private string _iconKey;
        private int _cornerRadius;
        private bool _isHovered;
        private bool _isFocused;

        public new event EventHandler TextChanged;
        public event EventHandler EnterPressed;

        public ModernInput()
        {
            _iconKey = string.Empty;
            _cornerRadius = 9;
            _isHovered = false;
            _isFocused = false;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint,
                true);
            UpdateStyles();

            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.BgInput;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontBody;
            Cursor = Cursors.IBeam;
            Size = new Size(260, 36);

            _textBox = new PlaceholderTextBox();
            _textBox.BorderStyle = BorderStyle.None;
            _textBox.BackColor = Theme.BgInput;
            _textBox.ForeColor = Theme.TextPrimary;
            _textBox.Font = Theme.FontBody;
            _textBox.TextChanged += InnerTextBox_TextChanged;
            _textBox.KeyDown += InnerTextBox_KeyDown;
            _textBox.GotFocus += InnerTextBox_GotFocus;
            _textBox.LostFocus += InnerTextBox_LostFocus;
            _textBox.MouseEnter += InnerTextBox_MouseEnter;
            _textBox.MouseLeave += InnerTextBox_MouseLeave;

            Controls.Add(_textBox);
            LayoutInnerTextBox();
        }

        public override string Text
        {
            get { return _textBox.Text; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_textBox.Text, next, StringComparison.Ordinal))
                {
                    _textBox.Text = next;
                }
            }
        }

        public string Placeholder
        {
            get { return _textBox.CueText; }
            set { _textBox.CueText = value ?? string.Empty; }
        }

        public string IconKey
        {
            get { return _iconKey; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_iconKey, next, StringComparison.Ordinal))
                {
                    _iconKey = next;
                    LayoutInnerTextBox();
                    Invalidate();
                }
            }
        }

        public bool ReadOnly
        {
            get { return _textBox.ReadOnly; }
            set
            {
                _textBox.ReadOnly = value;
                _textBox.BackColor = Theme.BgInput;
                _textBox.ForeColor = Enabled ? Theme.TextPrimary : Theme.TextMuted;
                Invalidate();
            }
        }

        public Font InputFont
        {
            get { return _textBox.Font; }
            set
            {
                if (value != null && _textBox.Font != value)
                {
                    _textBox.Font = value;
                    LayoutInnerTextBox();
                    Invalidate();
                }
            }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set
            {
                int next = value < 0 ? 0 : value;
                if (_cornerRadius != next)
                {
                    _cornerRadius = next;
                    Invalidate();
                }
            }
        }

        public TextBox InnerTextBox
        {
            get { return _textBox; }
        }

        private void LayoutInnerTextBox()
        {
            if (_textBox == null)
            {
                return;
            }

            int left = string.IsNullOrEmpty(_iconKey) ? 12 : 34;
            int right = 12;
            int boxHeight = _textBox.PreferredHeight;
            if (boxHeight < 14)
            {
                boxHeight = 16;
            }
            int top = Math.Max(2, (Height - boxHeight) / 2);
            int width = Math.Max(10, Width - left - right);

            _textBox.SetBounds(left, top, width, boxHeight);
        }

        private void InnerTextBox_TextChanged(object sender, EventArgs e)
        {
            EventHandler handler = TextChanged;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        private void InnerTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                EventHandler handler = EnterPressed;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        private void InnerTextBox_GotFocus(object sender, EventArgs e)
        {
            _isFocused = true;
            Invalidate();
        }

        private void InnerTextBox_LostFocus(object sender, EventArgs e)
        {
            _isFocused = false;
            Invalidate();
        }

        private void InnerTextBox_MouseEnter(object sender, EventArgs e)
        {
            if (!_isHovered)
            {
                _isHovered = true;
                Invalidate();
            }
        }

        private void InnerTextBox_MouseLeave(object sender, EventArgs e)
        {
            UpdateHoverFromCursor();
        }

        private void UpdateHoverFromCursor()
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            bool inside = ClientRectangle.Contains(PointToClient(Cursor.Position));
            if (_isHovered != inside)
            {
                _isHovered = inside;
                Invalidate();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInnerTextBox();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (_textBox != null)
            {
                _textBox.Font = Font;
                LayoutInnerTextBox();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (!_isHovered)
            {
                _isHovered = true;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            UpdateHoverFromCursor();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Enabled && _textBox.CanFocus)
            {
                _textBox.Focus();
            }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _textBox.BackColor = Theme.BgInput;
            _textBox.ForeColor = Enabled ? Theme.TextPrimary : Theme.TextMuted;
            Cursor = Enabled ? Cursors.IBeam : Cursors.Default;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Fully painted in OnPaint to eliminate flicker.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color borderColor;
            if (!Enabled)
            {
                borderColor = Theme.Blend(outerBg, Theme.BorderSubtle, 0.70);
            }
            else if (_isFocused)
            {
                borderColor = _textBox.ReadOnly ? Theme.BorderStrong : Theme.BorderFocus;
            }
            else if (_isHovered)
            {
                borderColor = Theme.BorderStrong;
            }
            else
            {
                borderColor = Theme.BorderSubtle;
            }

            using (GraphicsPath path = Theme.CreateRoundedRect(rect, _cornerRadius))
            {
                using (SolidBrush fillBrush = new SolidBrush(Theme.BgInput))
                {
                    g.FillPath(fillBrush, path);
                }

                using (Pen borderPen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            if (!string.IsNullOrEmpty(_iconKey))
            {
                int iconSize = 15;
                Rectangle iconRect = new Rectangle(11, (Height - iconSize) / 2, iconSize, iconSize);
                Color iconColor = !Enabled
                    ? Theme.TextMuted
                    : (_isFocused ? Theme.TextPrimary : (_isHovered ? Theme.TextSecondary : Theme.TextMuted));
                Theme.DrawGlyph(g, _iconKey, iconRect, iconColor, 1.55f);
            }
        }
    }

    public sealed class ModernDropdown : Control
    {
        private sealed class DarkDropDownRenderer : ToolStripRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(0x16, 0x16, 0x1B)))
                {
                    e.Graphics.FillRectangle(bg, e.AffectedBounds);
                }
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                Rectangle rect = new Rectangle(0, 0, Math.Max(1, e.AffectedBounds.Width - 1), Math.Max(1, e.AffectedBounds.Height - 1));
                using (Pen border = new Pen(Color.FromArgb(0x2A, 0x2A, 0x32), 1f))
                {
                    e.Graphics.DrawRectangle(border, rect);
                }
            }
        }

        private sealed class DropdownListHost : Control
        {
            private const int RowHeight = 30;
            private const int PadY = 4;
            private const int PadX = 4;
            private const int MaxVisibleRows = 10;

            private readonly List<string> _items;
            private readonly int _selectedIndex;
            private readonly Action<int> _onSelect;
            private readonly Action _onCancel;
            private int _hoveredIndex;
            private int _scrollOffset;

            public DropdownListHost(List<string> items, int selectedIndex, Font font, int minWidth, Action<int> onSelect, Action onCancel)
            {
                _items = items;
                _selectedIndex = selectedIndex;
                _onSelect = onSelect;
                _onCancel = onCancel;
                _hoveredIndex = selectedIndex;
                _scrollOffset = 0;

                SetStyle(
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.ResizeRedraw |
                    ControlStyles.UserPaint |
                    ControlStyles.Selectable,
                    true);
                UpdateStyles();

                Font = font;
                BackColor = Color.FromArgb(0x16, 0x16, 0x1B);
                Cursor = Cursors.Hand;

                int visibleCount = Math.Min(_items.Count, MaxVisibleRows);
                if (_selectedIndex >= MaxVisibleRows)
                {
                    _scrollOffset = Math.Min(_selectedIndex - (MaxVisibleRows / 2), Math.Max(0, _items.Count - MaxVisibleRows));
                }

                int maxTextWidth = 0;
                for (int i = 0; i < _items.Count; i++)
                {
                    Size measured = TextRenderer.MeasureText(
                        _items[i] ?? string.Empty,
                        Font,
                        new Size(500, RowHeight),
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    if (measured.Width > maxTextWidth)
                    {
                        maxTextWidth = measured.Width;
                    }
                }

                int extraRight = _items.Count > MaxVisibleRows ? 46 : 36;
                int popupWidth = Math.Max(minWidth, maxTextWidth + extraRight);
                int popupHeight = (visibleCount * RowHeight) + (PadY * 2);
                Size = new Size(popupWidth, Math.Max(RowHeight + (PadY * 2), popupHeight));
            }

            protected override bool IsInputKey(Keys keyData)
            {
                if (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Enter || keyData == Keys.Escape)
                {
                    return true;
                }
                return base.IsInputKey(keyData);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (_items.Count == 0)
                {
                    return;
                }

                if (e.KeyCode == Keys.Down)
                {
                    _hoveredIndex = _hoveredIndex < 0 ? 0 : Math.Min(_items.Count - 1, _hoveredIndex + 1);
                    EnsureVisible(_hoveredIndex);
                    Invalidate();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Up)
                {
                    _hoveredIndex = _hoveredIndex < 0 ? 0 : Math.Max(0, _hoveredIndex - 1);
                    EnsureVisible(_hoveredIndex);
                    Invalidate();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    int pick = _hoveredIndex >= 0 ? _hoveredIndex : _selectedIndex;
                    if (pick >= 0 && pick < _items.Count && _onSelect != null)
                    {
                        _onSelect(pick);
                    }
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    if (_onCancel != null)
                    {
                        _onCancel();
                    }
                    e.Handled = true;
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int idx = HitTestIndex(e.Y);
                if (idx != _hoveredIndex)
                {
                    _hoveredIndex = idx;
                    Invalidate();
                }
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (_hoveredIndex != -1)
                {
                    _hoveredIndex = -1;
                    Invalidate();
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left)
                {
                    int idx = HitTestIndex(e.Y);
                    if (idx >= 0 && idx < _items.Count && _onSelect != null)
                    {
                        _onSelect(idx);
                    }
                }
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                if (_items.Count <= MaxVisibleRows)
                {
                    return;
                }

                int maxScroll = _items.Count - MaxVisibleRows;
                int deltaRows = e.Delta > 0 ? -1 : 1;
                int next = _scrollOffset + deltaRows;
                if (next < 0)
                {
                    next = 0;
                }
                else if (next > maxScroll)
                {
                    next = maxScroll;
                }

                if (next != _scrollOffset)
                {
                    _scrollOffset = next;
                    Invalidate();
                }
            }

            private void EnsureVisible(int index)
            {
                if (_items.Count <= MaxVisibleRows)
                {
                    return;
                }

                if (index < _scrollOffset)
                {
                    _scrollOffset = index;
                }
                else if (index >= _scrollOffset + MaxVisibleRows)
                {
                    _scrollOffset = index - MaxVisibleRows + 1;
                }
            }

            private int HitTestIndex(int y)
            {
                if (y < PadY || y >= Height - PadY)
                {
                    return -1;
                }

                int row = (y - PadY) / RowHeight;
                int idx = _scrollOffset + row;
                if (idx >= 0 && idx < _items.Count)
                {
                    return idx;
                }
                return -1;
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                // Fully painted in OnPaint.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (SolidBrush bg = new SolidBrush(Color.FromArgb(0x16, 0x16, 0x1B)))
                {
                    g.FillRectangle(bg, ClientRectangle);
                }

                bool hasScroll = _items.Count > MaxVisibleRows;
                int scrollTrackReserve = hasScroll ? 10 : 0;
                int visibleCount = Math.Min(_items.Count - _scrollOffset, MaxVisibleRows);

                for (int row = 0; row < visibleCount; row++)
                {
                    int idx = _scrollOffset + row;
                    int y = PadY + (row * RowHeight);
                    Rectangle rowRect = new Rectangle(PadX, y, Math.Max(1, Width - (PadX * 2) - scrollTrackReserve), RowHeight - 1);

                    bool isSelected = idx == _selectedIndex;
                    bool isHovered = idx == _hoveredIndex;

                    if (isHovered || isSelected)
                    {
                        Color rowFill = isHovered
                            ? Color.FromArgb(0x23, 0x23, 0x2C)
                            : Color.FromArgb(0x1C, 0x1C, 0x24);
                        using (GraphicsPath rowPath = Theme.CreateRoundedRect(rowRect, 6))
                        using (SolidBrush rowBrush = new SolidBrush(rowFill))
                        {
                            g.FillPath(rowBrush, rowPath);
                        }
                    }

                    int textRightReserve = isSelected ? 24 : 10;
                    Rectangle textRect = new Rectangle(
                        rowRect.X + 10,
                        rowRect.Y,
                        Math.Max(1, rowRect.Width - 10 - textRightReserve),
                        rowRect.Height);

                    Font rowFont = isSelected ? Theme.FontBodyBold : Font;
                    Color textColor = isSelected || isHovered ? Theme.TextPrimary : Theme.TextSecondary;

                    TextRenderer.DrawText(
                        g,
                        _items[idx] ?? string.Empty,
                        rowFont,
                        textRect,
                        textColor,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    if (isSelected)
                    {
                        float dotSize = 6f;
                        float dotX = rowRect.Right - 14f;
                        float dotY = rowRect.Y + ((rowRect.Height - dotSize) * 0.5f);
                        using (SolidBrush glow = new SolidBrush(Color.FromArgb(55, Theme.Accent)))
                        {
                            g.FillEllipse(glow, dotX - 1.5f, dotY - 1.5f, dotSize + 3f, dotSize + 3f);
                        }
                        using (SolidBrush dot = new SolidBrush(Theme.Accent))
                        {
                            g.FillEllipse(dot, dotX, dotY, dotSize, dotSize);
                        }
                    }
                }

                if (hasScroll)
                {
                    int trackTop = PadY + 2;
                    int trackHeight = Math.Max(20, Height - (PadY * 2) - 4);
                    int thumbHeight = Math.Max(22, (int)Math.Round(trackHeight * ((double)MaxVisibleRows / _items.Count)));
                    int maxScroll = _items.Count - MaxVisibleRows;
                    int thumbY = trackTop + (int)Math.Round((trackHeight - thumbHeight) * ((double)_scrollOffset / maxScroll));
                    Rectangle thumbRect = new Rectangle(Width - 7, thumbY, 3, thumbHeight);
                    using (GraphicsPath thumbPath = Theme.CreateRoundedRect(thumbRect, 2))
                    using (SolidBrush thumbBrush = new SolidBrush(Theme.BorderStrong))
                    {
                        g.FillPath(thumbBrush, thumbPath);
                    }
                }
            }
        }

        private readonly List<string> _items;
        private int _selectedIndex;
        private int _cornerRadius;
        private bool _isHovered;
        private bool _isOpen;
        private int _lastClosedTick;
        private ToolStripDropDown _activePopup;

        public event EventHandler SelectedIndexChanged;

        public ModernDropdown()
        {
            _items = new List<string>();
            _selectedIndex = -1;
            _cornerRadius = 8;
            _isHovered = false;
            _isOpen = false;
            _lastClosedTick = 0;
            _activePopup = null;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.Selectable,
                true);
            UpdateStyles();

            Font = Theme.FontBody;
            ForeColor = Theme.TextPrimary;
            Cursor = Cursors.Hand;
            Size = new Size(180, 34);
        }

        public List<string> Items
        {
            get { return _items; }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int next = value;
                if (_items.Count == 0 || next < 0)
                {
                    next = -1;
                }
                else if (next >= _items.Count)
                {
                    next = _items.Count - 1;
                }

                if (_selectedIndex != next)
                {
                    _selectedIndex = next;
                    Invalidate();
                    RaiseSelectedIndexChanged();
                }
            }
        }

        public string SelectedText
        {
            get
            {
                if (_selectedIndex >= 0 && _selectedIndex < _items.Count)
                {
                    return _items[_selectedIndex] ?? string.Empty;
                }
                return string.Empty;
            }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set
            {
                int next = value < 0 ? 0 : value;
                if (_cornerRadius != next)
                {
                    _cornerRadius = next;
                    Invalidate();
                }
            }
        }

        public void SetItems(IList<string> items)
        {
            SetItems(items, (items != null && items.Count > 0) ? 0 : -1);
        }

        public void SetItems(IList<string> items, int selectedIndex)
        {
            ClosePopup();
            _items.Clear();
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    _items.Add(items[i] ?? string.Empty);
                }
            }

            if (_items.Count == 0 || selectedIndex < 0)
            {
                _selectedIndex = -1;
            }
            else if (selectedIndex >= _items.Count)
            {
                _selectedIndex = _items.Count - 1;
            }
            else
            {
                _selectedIndex = selectedIndex;
            }

            Invalidate();
        }

        private void RaiseSelectedIndexChanged()
        {
            EventHandler handler = SelectedIndexChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void OpenPopup()
        {
            if (!Enabled || _items.Count == 0)
            {
                return;
            }

            ClosePopup();

            DropdownListHost listHost = new DropdownListHost(
                _items,
                _selectedIndex,
                Font,
                Math.Max(Width - 2, 120),
                HandlePopupItemSelected,
                ClosePopup);

            ToolStripControlHost host = new ToolStripControlHost(listHost);
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            host.AutoSize = false;
            host.Size = listHost.Size;

            ToolStripDropDown popup = new ToolStripDropDown();
            popup.AutoClose = true;
            popup.DropShadowEnabled = true;
            popup.Padding = new Padding(1);
            popup.Margin = Padding.Empty;
            popup.BackColor = Color.FromArgb(0x16, 0x16, 0x1B);
            popup.Renderer = new DarkDropDownRenderer();
            popup.Items.Add(host);
            popup.Opened += Popup_Opened;
            popup.Closed += Popup_Closed;

            _activePopup = popup;
            _isOpen = true;
            Invalidate();

            popup.Show(this, new Point(0, Height + 4));
            if (listHost.CanFocus)
            {
                listHost.Focus();
            }
        }

        private void HandlePopupItemSelected(int index)
        {
            ClosePopup();
            SelectedIndex = index;
        }

        private void Popup_Opened(object sender, EventArgs e)
        {
            ToolStripDropDown popup = sender as ToolStripDropDown;
            if (popup != null && popup.IsHandleCreated)
            {
                Theme.ApplyPopupWindowStyle(popup.Handle);
            }
        }

        private void Popup_Closed(object sender, ToolStripDropDownClosedEventArgs e)
        {
            _isOpen = false;
            _lastClosedTick = Environment.TickCount;

            ToolStripDropDown popup = sender as ToolStripDropDown;
            if (popup != null)
            {
                popup.Opened -= Popup_Opened;
                popup.Closed -= Popup_Closed;
                if (ReferenceEquals(_activePopup, popup))
                {
                    _activePopup = null;
                }

                if (IsHandleCreated && !IsDisposed)
                {
                    BeginInvoke((System.Windows.Forms.MethodInvoker)delegate
                    {
                        if (!popup.IsDisposed)
                        {
                            popup.Dispose();
                        }
                    });
                }
                else if (!popup.IsDisposed)
                {
                    popup.Dispose();
                }
            }

            Invalidate();
        }

        private void ClosePopup()
        {
            if (_activePopup != null)
            {
                ToolStripDropDown popup = _activePopup;
                _activePopup = null;
                _isOpen = false;
                if (!popup.IsDisposed)
                {
                    popup.Close();
                }
                Invalidate();
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Left || keyData == Keys.Right)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled || _items.Count == 0)
            {
                return;
            }

            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || (e.Alt && e.KeyCode == Keys.Down))
            {
                OpenPopup();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Right)
            {
                int next = _selectedIndex < 0 ? 0 : Math.Min(_items.Count - 1, _selectedIndex + 1);
                SelectedIndex = next;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Left)
            {
                int next = _selectedIndex <= 0 ? 0 : _selectedIndex - 1;
                SelectedIndex = next;
                e.Handled = true;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled)
            {
                return;
            }

            if (CanFocus)
            {
                Focus();
            }

            int elapsed = unchecked(Environment.TickCount - _lastClosedTick);
            if (_isOpen)
            {
                ClosePopup();
            }
            else if (elapsed < 0 || elapsed > 180)
            {
                OpenPopup();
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled)
            {
                ClosePopup();
            }
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Fully painted in OnPaint to eliminate flicker.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0)
            {
                return;
            }

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color fillColor;
            Color borderColor;

            if (!Enabled)
            {
                fillColor = Theme.BgInput;
                borderColor = Theme.Blend(outerBg, Theme.BorderSubtle, 0.70);
            }
            else if (_isOpen)
            {
                fillColor = Theme.BgSurfaceAlt;
                borderColor = Theme.BorderFocus;
            }
            else if (_isHovered)
            {
                fillColor = Theme.BgSurfaceAlt;
                borderColor = Theme.BorderStrong;
            }
            else
            {
                fillColor = Theme.BgSurface;
                borderColor = Focused && ShowFocusCues ? Theme.BorderFocus : Theme.BorderSubtle;
            }

            using (GraphicsPath path = Theme.CreateRoundedRect(rect, _cornerRadius))
            {
                using (SolidBrush fillBrush = new SolidBrush(fillColor))
                {
                    g.FillPath(fillBrush, path);
                }

                if (Enabled && Width > 10 && Height > 6)
                {
                    int inset = Math.Max(3, Math.Min(_cornerRadius, Width / 4));
                    int x2 = Width - 1 - inset;
                    if (x2 > inset)
                    {
                        g.SmoothingMode = SmoothingMode.None;
                        using (Pen sheen = new Pen(Color.FromArgb(12, 255, 255, 255), 1f))
                        {
                            g.DrawLine(sheen, inset, 1, x2, 1);
                        }
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                    }
                }

                using (Pen borderPen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            string text = SelectedText;
            Color textColor = Enabled && !string.IsNullOrEmpty(text) ? Theme.TextPrimary : Theme.TextMuted;
            Rectangle textRect = new Rectangle(12, 0, Math.Max(1, Width - 38), Height);
            TextRenderer.DrawText(
                g,
                text,
                Font,
                textRect,
                textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            int iconSize = 14;
            Rectangle chevronRect = new Rectangle(Width - 24, (Height - iconSize) / 2, iconSize, iconSize);
            Color chevronColor = !Enabled
                ? Theme.TextMuted
                : (_isOpen || _isHovered ? Theme.TextPrimary : Theme.TextSecondary);
            Theme.DrawGlyph(g, "chevron-down", chevronRect, chevronColor, 1.6f);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _activePopup != null)
            {
                ToolStripDropDown popup = _activePopup;
                _activePopup = null;
                _isOpen = false;
                popup.Opened -= Popup_Opened;
                popup.Closed -= Popup_Closed;
                if (!popup.IsDisposed)
                {
                    popup.Close();
                    popup.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }

    public sealed class SegmentedControl : Control
    {
        private string[] _labels;
        private string[] _iconKeys;
        private int _selectedIndex;
        private int _hoveredIndex;
        private int _cornerRadius;

        public event EventHandler SelectedIndexChanged;

        public SegmentedControl()
        {
            _labels = new string[0];
            _iconKeys = null;
            _selectedIndex = 0;
            _hoveredIndex = -1;
            _cornerRadius = 9;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.Selectable,
                true);
            UpdateStyles();

            Font = Theme.FontBody;
            ForeColor = Theme.TextPrimary;
            Cursor = Cursors.Hand;
            Size = new Size(280, 36);
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int count = _labels.Length;
                int next = count == 0 ? -1 : Math.Max(0, Math.Min(count - 1, value));
                if (_selectedIndex != next)
                {
                    _selectedIndex = next;
                    Invalidate();
                    RaiseSelectedIndexChanged();
                }
            }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set
            {
                int next = value < 0 ? 0 : value;
                if (_cornerRadius != next)
                {
                    _cornerRadius = next;
                    Invalidate();
                }
            }
        }

        public void SetSegments(string[] labels, string[] iconKeys)
        {
            if (labels == null)
            {
                _labels = new string[0];
                _iconKeys = null;
                _selectedIndex = -1;
            }
            else
            {
                _labels = new string[labels.Length];
                for (int i = 0; i < labels.Length; i++)
                {
                    _labels[i] = labels[i] ?? string.Empty;
                }

                if (iconKeys != null)
                {
                    _iconKeys = new string[iconKeys.Length];
                    for (int i = 0; i < iconKeys.Length; i++)
                    {
                        _iconKeys[i] = iconKeys[i] ?? string.Empty;
                    }
                }
                else
                {
                    _iconKeys = null;
                }

                if (_labels.Length == 0)
                {
                    _selectedIndex = -1;
                }
                else if (_selectedIndex < 0 || _selectedIndex >= _labels.Length)
                {
                    _selectedIndex = 0;
                }
            }

            _hoveredIndex = -1;
            Invalidate();
        }

        private void RaiseSelectedIndexChanged()
        {
            EventHandler handler = SelectedIndexChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private Rectangle GetSegmentRect(int index)
        {
            int count = _labels.Length;
            if (count <= 0)
            {
                return Rectangle.Empty;
            }

            int pad = 3;
            int innerW = Math.Max(1, Width - (pad * 2) - 1);
            int innerH = Math.Max(1, Height - (pad * 2) - 1);
            int x1 = pad + ((innerW * index) / count);
            int x2 = pad + ((innerW * (index + 1)) / count);
            return new Rectangle(x1, pad, Math.Max(1, x2 - x1), innerH);
        }

        private int HitTestSegment(int x)
        {
            int count = _labels.Length;
            if (count <= 0 || Width <= 6)
            {
                return -1;
            }

            int pad = 3;
            if (x < pad || x > Width - pad)
            {
                return -1;
            }

            int innerW = Math.Max(1, Width - (pad * 2));
            int idx = ((x - pad) * count) / innerW;
            if (idx < 0)
            {
                idx = 0;
            }
            else if (idx >= count)
            {
                idx = count - 1;
            }
            return idx;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled || _labels.Length == 0)
            {
                return;
            }

            if (e.KeyCode == Keys.Right)
            {
                SelectedIndex = Math.Min(_labels.Length - 1, _selectedIndex + 1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Left)
            {
                SelectedIndex = Math.Max(0, _selectedIndex - 1);
                e.Handled = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitTestSegment(e.X);
            if (idx != _hoveredIndex)
            {
                _hoveredIndex = idx;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoveredIndex != -1)
            {
                _hoveredIndex = -1;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled)
            {
                return;
            }

            if (CanFocus)
            {
                Focus();
            }

            int idx = HitTestSegment(e.X);
            if (idx >= 0)
            {
                SelectedIndex = idx;
            }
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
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

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            Rectangle containerRect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color outerBorder = Focused && ShowFocusCues && Enabled ? Theme.BorderFocus : Theme.BorderSubtle;
            using (GraphicsPath containerPath = Theme.CreateRoundedRect(containerRect, _cornerRadius))
            {
                using (SolidBrush trackBrush = new SolidBrush(Theme.BgInput))
                {
                    g.FillPath(trackBrush, containerPath);
                }

                using (Pen borderPen = new Pen(outerBorder, 1f))
                {
                    g.DrawPath(borderPen, containerPath);
                }
            }

            int count = _labels.Length;
            int thumbRadius = Math.Max(4, _cornerRadius - 2);

            for (int i = 0; i < count; i++)
            {
                Rectangle segRect = GetSegmentRect(i);
                bool isActive = i == _selectedIndex;
                bool isHovered = Enabled && i == _hoveredIndex && !isActive;

                if (isActive)
                {
                    Color activeFill = Enabled ? Color.FromArgb(0x22, 0x22, 0x2A) : Theme.BgSurface;
                    using (GraphicsPath thumbPath = Theme.CreateRoundedRect(segRect, thumbRadius))
                    {
                        using (SolidBrush thumbBrush = new SolidBrush(activeFill))
                        {
                            g.FillPath(thumbBrush, thumbPath);
                        }

                        if (Enabled && segRect.Width > 10)
                        {
                            int inset = Math.Max(3, Math.Min(thumbRadius, segRect.Width / 4));
                            int x1 = segRect.X + inset;
                            int x2 = segRect.Right - inset;
                            if (x2 > x1)
                            {
                                g.SmoothingMode = SmoothingMode.None;
                                using (Pen sheen = new Pen(Color.FromArgb(20, 255, 255, 255), 1f))
                                {
                                    g.DrawLine(sheen, x1, segRect.Y + 1, x2, segRect.Y + 1);
                                }
                                g.SmoothingMode = SmoothingMode.AntiAlias;
                            }
                        }

                        using (Pen thumbBorder = new Pen(Enabled ? Theme.BorderStrong : Theme.BorderSubtle, 1f))
                        {
                            g.DrawPath(thumbBorder, thumbPath);
                        }
                    }
                }
                else if (isHovered)
                {
                    using (GraphicsPath hoverPath = Theme.CreateRoundedRect(segRect, thumbRadius))
                    using (SolidBrush hoverBrush = new SolidBrush(Color.FromArgb(0x16, 0x16, 0x1C)))
                    {
                        g.FillPath(hoverBrush, hoverPath);
                    }
                }

                string label = _labels[i] ?? string.Empty;
                string iconKey = (_iconKeys != null && i < _iconKeys.Length) ? (_iconKeys[i] ?? string.Empty) : string.Empty;
                bool hasIcon = !string.IsNullOrEmpty(iconKey);
                bool hasText = !string.IsNullOrEmpty(label);

                Font segFont = isActive ? Theme.FontBodyBold : Font;
                Color segTextColor;
                if (!Enabled)
                {
                    segTextColor = Theme.TextMuted;
                }
                else if (isActive)
                {
                    segTextColor = Theme.TextPrimary;
                }
                else if (isHovered)
                {
                    segTextColor = Color.FromArgb(0xD4, 0xD4, 0xD8);
                }
                else
                {
                    segTextColor = Color.FromArgb(0x8E, 0x8E, 0x98);
                }

                if (hasIcon)
                {
                    int iconSize = Math.Max(10, Math.Min(14, segRect.Height - 8));
                    if (!hasText)
                    {
                        Rectangle iconRect = new Rectangle(
                            segRect.X + ((segRect.Width - iconSize) / 2),
                            segRect.Y + ((segRect.Height - iconSize) / 2),
                            iconSize,
                            iconSize);
                        Theme.DrawGlyph(g, iconKey, iconRect, segTextColor, 1.55f);
                    }
                    else
                    {
                        int gap = 5;
                        int maxTextW = Math.Max(1, segRect.Width - 10 - iconSize - gap);
                        Size measured = TextRenderer.MeasureText(
                            g,
                            label,
                            segFont,
                            new Size(maxTextW, segRect.Height),
                            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                        int renderedW = Math.Min(measured.Width, maxTextW);
                        int totalW = iconSize + gap + renderedW;
                        int startX = Math.Max(segRect.X + 5, segRect.X + ((segRect.Width - totalW) / 2));

                        Rectangle iconRect = new Rectangle(
                            startX,
                            segRect.Y + ((segRect.Height - iconSize) / 2),
                            iconSize,
                            iconSize);
                        Theme.DrawGlyph(g, iconKey, iconRect, segTextColor, 1.55f);

                        int textX = startX + iconSize + gap;
                        Rectangle textRect = new Rectangle(textX, segRect.Y, Math.Max(1, segRect.Right - textX - 4), segRect.Height);
                        TextRenderer.DrawText(
                            g,
                            label,
                            segFont,
                            textRect,
                            segTextColor,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }
                }
                else if (hasText)
                {
                    Rectangle textRect = new Rectangle(segRect.X + 4, segRect.Y, Math.Max(1, segRect.Width - 8), segRect.Height);
                    TextRenderer.DrawText(
                        g,
                        label,
                        segFont,
                        textRect,
                        segTextColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
        }
    }

    public sealed class ModernStepper : Control
    {
        private const int WmMouseWheel = 0x020A;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private sealed class WheelForwardTextBox : TextBox
        {
            private readonly ModernStepper _owner;

            public WheelForwardTextBox(ModernStepper owner)
            {
                _owner = owner;
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WmMouseWheel)
                {
                    if (_owner != null && _owner.ForwardWheelToScrollParent(ref m))
                    {
                        return;
                    }
                    return;
                }
                base.WndProc(ref m);
            }
        }

        private decimal _minimum;
        private decimal _maximum;
        private decimal _increment;
        private decimal _value;
        private int _decimalPlaces;
        private string _suffix;
        private string _zeroLabel;
        private int _hoveredZone; // 0=none, -1=minus, 1=plus, 2=center
        private int _pressedZone;
        private bool _isEditing;
        private bool _suppressEditCommit;
        private readonly Timer _repeatTimer;
        private readonly WheelForwardTextBox _editBox;

        public event EventHandler ValueChanged;

        public ModernStepper()
        {
            _minimum = 0m;
            _maximum = 100m;
            _increment = 1m;
            _value = 0m;
            _decimalPlaces = 0;
            _suffix = string.Empty;
            _zeroLabel = string.Empty;
            _hoveredZone = 0;
            _pressedZone = 0;
            _isEditing = false;
            _suppressEditCommit = false;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.Selectable,
                true);
            UpdateStyles();

            Font = Theme.FontBodyBold;
            ForeColor = Theme.TextPrimary;
            Cursor = Cursors.Default;
            Size = new Size(146, 34);

            _repeatTimer = new Timer();
            _repeatTimer.Interval = 360;
            _repeatTimer.Tick += RepeatTimer_Tick;

            _editBox = new WheelForwardTextBox(this);
            _editBox.BorderStyle = BorderStyle.None;
            _editBox.TextAlign = HorizontalAlignment.Center;
            _editBox.BackColor = Theme.BgInput;
            _editBox.ForeColor = Theme.TextPrimary;
            _editBox.Font = Theme.FontBodyBold;
            _editBox.Visible = false;
            _editBox.TabStop = false;
            _editBox.KeyDown += EditBox_KeyDown;
            _editBox.KeyPress += EditBox_KeyPress;
            _editBox.LostFocus += EditBox_LostFocus;
            Controls.Add(_editBox);
        }

        public bool IsEditing
        {
            get { return _isEditing; }
        }

        private bool ForwardWheelToScrollParent(ref Message m)
        {
            Control current = Parent;
            while (current != null)
            {
                ScrollableControl sc = current as ScrollableControl;
                if (sc != null && sc.AutoScroll && sc.IsHandleCreated)
                {
                    SendMessage(sc.Handle, m.Msg, m.WParam, m.LParam);
                    m.Result = IntPtr.Zero;
                    return true;
                }
                current = current.Parent;
            }
            return false;
        }

        private string FormatEditableNumber()
        {
            if (_decimalPlaces > 0)
            {
                string fmt = "F" + _decimalPlaces.ToString(CultureInfo.InvariantCulture);
                return _value.ToString(fmt, CultureInfo.InvariantCulture);
            }
            return Math.Round(_value, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
        }

        private void LayoutEditBox()
        {
            int btnW = GetButtonWidth();
            int left = btnW + 4;
            int width = Math.Max(16, Width - (btnW * 2) - 8);
            int boxH = Math.Max(16, _editBox.PreferredHeight);
            int top = Math.Max(2, (Height - boxH) / 2);
            _editBox.SetBounds(left, top, width, boxH);
        }

        public void BeginInlineEdit()
        {
            BeginInlineEdit(null);
        }

        private void BeginInlineEdit(string initialTyped)
        {
            if (!Enabled || _isEditing)
            {
                return;
            }

            _pressedZone = 0;
            _repeatTimer.Stop();
            _isEditing = true;
            _suppressEditCommit = false;

            _editBox.Font = Font;
            _editBox.BackColor = Theme.BgInput;
            _editBox.ForeColor = Theme.TextPrimary;
            LayoutEditBox();

            if (!string.IsNullOrEmpty(initialTyped))
            {
                _editBox.Text = initialTyped;
                _editBox.Visible = true;
                _editBox.Focus();
                _editBox.SelectionStart = _editBox.Text.Length;
                _editBox.SelectionLength = 0;
            }
            else
            {
                _editBox.Text = FormatEditableNumber();
                _editBox.Visible = true;
                _editBox.Focus();
                _editBox.SelectAll();
            }

            Invalidate();
        }

        public bool TryCommitInputText(string rawText)
        {
            if (rawText == null)
            {
                return false;
            }

            string cleaned = rawText.Trim();
            if (cleaned.Length == 0)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(_zeroLabel) &&
                string.Equals(cleaned, _zeroLabel.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                Value = Clamp(0m);
                return true;
            }

            if (!string.IsNullOrEmpty(_suffix))
            {
                string trimmedSuffix = _suffix.Trim();
                if (trimmedSuffix.Length > 0 &&
                    cleaned.EndsWith(trimmedSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    cleaned = cleaned.Substring(0, cleaned.Length - trimmedSuffix.Length).Trim();
                }
            }

            cleaned = cleaned.Replace(',', '.');

            decimal parsed;
            if (!decimal.TryParse(
                cleaned,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out parsed))
            {
                return false;
            }

            parsed = Math.Round(parsed, _decimalPlaces, MidpointRounding.AwayFromZero);
            Value = Clamp(parsed);
            return true;
        }

        private void EndInlineEdit(bool commit)
        {
            if (!_isEditing)
            {
                return;
            }

            string text = _editBox.Text;
            _isEditing = false;
            _suppressEditCommit = true;
            try
            {
                _editBox.Visible = false;
                if (commit)
                {
                    TryCommitInputText(text);
                }
            }
            finally
            {
                _suppressEditCommit = false;
            }

            Invalidate();
        }

        private void EditBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                EndInlineEdit(true);
                if (CanFocus)
                {
                    Focus();
                }
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                EndInlineEdit(false);
                if (CanFocus)
                {
                    Focus();
                }
            }
        }

        private void EditBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar))
            {
                return;
            }

            if ((e.KeyChar == '.' || e.KeyChar == ',') && _decimalPlaces > 0)
            {
                string current = _editBox.Text ?? string.Empty;
                string selected = _editBox.SelectedText ?? string.Empty;
                string remaining = current.Length == selected.Length ? string.Empty : current;
                if (remaining.IndexOf('.') < 0 && remaining.IndexOf(',') < 0)
                {
                    return;
                }
            }

            if (e.KeyChar == '-' && _minimum < 0m && _editBox.SelectionStart == 0)
            {
                return;
            }

            e.Handled = true;
        }

        private void EditBox_LostFocus(object sender, EventArgs e)
        {
            if (!_suppressEditCommit && _isEditing)
            {
                EndInlineEdit(true);
            }
        }

        public decimal Minimum
        {
            get { return _minimum; }
            set
            {
                if (_minimum != value)
                {
                    _minimum = value;
                    if (_maximum < _minimum)
                    {
                        _maximum = _minimum;
                    }
                    ClampCurrentValue(false);
                    Invalidate();
                }
            }
        }

        public decimal Maximum
        {
            get { return _maximum; }
            set
            {
                if (_maximum != value)
                {
                    _maximum = value;
                    if (_minimum > _maximum)
                    {
                        _minimum = _maximum;
                    }
                    ClampCurrentValue(false);
                    Invalidate();
                }
            }
        }

        public decimal Increment
        {
            get { return _increment; }
            set
            {
                decimal next = value <= 0m ? 1m : value;
                if (_increment != next)
                {
                    _increment = next;
                }
            }
        }

        public decimal Value
        {
            get { return _value; }
            set
            {
                decimal clamped = Clamp(value);
                if (_value != clamped)
                {
                    _value = clamped;
                    Invalidate();
                    RaiseValueChanged();
                }
            }
        }

        public int DecimalPlaces
        {
            get { return _decimalPlaces; }
            set
            {
                int next = value < 0 ? 0 : (value > 4 ? 4 : value);
                if (_decimalPlaces != next)
                {
                    _decimalPlaces = next;
                    Invalidate();
                }
            }
        }

        public string Suffix
        {
            get { return _suffix; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_suffix, next, StringComparison.Ordinal))
                {
                    _suffix = next;
                    Invalidate();
                }
            }
        }

        public string ZeroLabel
        {
            get { return _zeroLabel; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_zeroLabel, next, StringComparison.Ordinal))
                {
                    _zeroLabel = next;
                    Invalidate();
                }
            }
        }

        private decimal Clamp(decimal raw)
        {
            if (raw < _minimum)
            {
                return _minimum;
            }
            if (raw > _maximum)
            {
                return _maximum;
            }
            return raw;
        }

        private void ClampCurrentValue(bool raiseEvent)
        {
            decimal clamped = Clamp(_value);
            if (_value != clamped)
            {
                _value = clamped;
                if (raiseEvent)
                {
                    RaiseValueChanged();
                }
            }
        }

        private void StepBy(int direction)
        {
            if (!Enabled || direction == 0)
            {
                return;
            }

            decimal next = _value + (_increment * direction);
            if (_decimalPlaces >= 0 && _decimalPlaces <= 4)
            {
                next = Math.Round(next, Math.Max(_decimalPlaces, 2), MidpointRounding.AwayFromZero);
            }
            Value = next;
        }

        private void RaiseValueChanged()
        {
            EventHandler handler = ValueChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void RepeatTimer_Tick(object sender, EventArgs e)
        {
            if (_pressedZone == 0 || !Enabled)
            {
                _repeatTimer.Stop();
                return;
            }

            _repeatTimer.Interval = 75;
            StepBy(_pressedZone);
        }

        private int GetButtonWidth()
        {
            return Math.Min(34, Math.Max(24, Height));
        }

        private int HitTestZone(int x)
        {
            int btnW = GetButtonWidth();
            if (x >= 0 && x <= btnW)
            {
                return -1;
            }
            if (x >= Width - btnW && x <= Width)
            {
                return 1;
            }
            if (x > btnW && x < Width - btnW)
            {
                return 2;
            }
            return 0;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmMouseWheel)
            {
                // Never mutate stepper value on mouse wheel; forward smoothly to parent scroll container.
                if (ForwardWheelToScrollParent(ref m))
                {
                    return;
                }
                return;
            }
            base.WndProc(ref m);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled || _isEditing)
            {
                return;
            }

            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right)
            {
                StepBy(1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left)
            {
                StepBy(-1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.F2)
            {
                BeginInlineEdit(null);
                e.Handled = true;
            }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (!Enabled || _isEditing)
            {
                return;
            }

            if (char.IsDigit(e.KeyChar) ||
                ((e.KeyChar == '.' || e.KeyChar == ',') && _decimalPlaces > 0) ||
                (e.KeyChar == '-' && _minimum < 0m))
            {
                BeginInlineEdit(e.KeyChar.ToString());
                e.Handled = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int zone = HitTestZone(e.X);
            if (zone != _hoveredZone)
            {
                _hoveredZone = zone;
                if (!Enabled)
                {
                    Cursor = Cursors.Default;
                }
                else if (zone == -1 || zone == 1)
                {
                    Cursor = Cursors.Hand;
                }
                else if (zone == 2)
                {
                    Cursor = Cursors.IBeam;
                }
                else
                {
                    Cursor = Cursors.Default;
                }
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoveredZone = 0;
            _pressedZone = 0;
            _repeatTimer.Stop();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled)
            {
                return;
            }

            int zone = HitTestZone(e.X);
            if (zone == 2)
            {
                BeginInlineEdit(null);
                return;
            }

            if (_isEditing)
            {
                EndInlineEdit(true);
            }

            if (CanFocus)
            {
                Focus();
            }

            if (zone == -1 || zone == 1)
            {
                _pressedZone = zone;
                StepBy(zone);
                _repeatTimer.Interval = 360;
                _repeatTimer.Start();
                Invalidate();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_isEditing)
            {
                LayoutEditBox();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_pressedZone != 0)
            {
                _pressedZone = 0;
                _repeatTimer.Stop();
                Invalidate();
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            _pressedZone = 0;
            _repeatTimer.Stop();
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (!Enabled)
            {
                if (_isEditing)
                {
                    EndInlineEdit(false);
                }
                _pressedZone = 0;
                _repeatTimer.Stop();
            }
            Invalidate();
        }

        private string FormatDisplayValue()
        {
            if (!string.IsNullOrEmpty(_zeroLabel) && _value == 0m)
            {
                return _zeroLabel;
            }

            string numText;
            if (_decimalPlaces > 0)
            {
                string fmt = "F" + _decimalPlaces.ToString(CultureInfo.InvariantCulture);
                numText = _value.ToString(fmt, CultureInfo.InvariantCulture);
            }
            else
            {
                numText = Math.Round(_value, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
            }

            return numText + _suffix;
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

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            int radius = 8;
            int btnW = GetButtonWidth();
            bool canDec = Enabled && _value > _minimum;
            bool canInc = Enabled && _value < _maximum;

            using (GraphicsPath path = Theme.CreateRoundedRect(rect, radius))
            {
                using (SolidBrush bgBrush = new SolidBrush(Theme.BgInput))
                {
                    g.FillPath(bgBrush, path);
                }

                GraphicsState saved = g.Save();
                try
                {
                    g.SetClip(path, CombineMode.Intersect);

                    if (canDec && (_hoveredZone == -1 || _pressedZone == -1))
                    {
                        Color leftBg = _pressedZone == -1 ? Color.FromArgb(0x23, 0x23, 0x2C) : Theme.BgSurfaceAlt;
                        using (SolidBrush lb = new SolidBrush(leftBg))
                        {
                            g.FillRectangle(lb, 0, 0, btnW, Height);
                        }
                    }

                    if (canInc && (_hoveredZone == 1 || _pressedZone == 1))
                    {
                        Color rightBg = _pressedZone == 1 ? Color.FromArgb(0x23, 0x23, 0x2C) : Theme.BgSurfaceAlt;
                        using (SolidBrush rb = new SolidBrush(rightBg))
                        {
                            g.FillRectangle(rb, Width - btnW, 0, btnW, Height);
                        }
                    }

                    g.SmoothingMode = SmoothingMode.None;
                    using (Pen divPen = new Pen(Theme.BorderSubtle, 1f))
                    {
                        g.DrawLine(divPen, btnW, 1, btnW, Height - 2);
                        g.DrawLine(divPen, Width - btnW - 1, 1, Width - btnW - 1, Height - 2);
                    }
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                }
                finally
                {
                    g.Restore(saved);
                }

                Color borderColor = !Enabled
                    ? Theme.Blend(outerBg, Theme.BorderSubtle, 0.70)
                    : (_isEditing ? Theme.Accent : (Focused && ShowFocusCues ? Theme.BorderFocus : (_hoveredZone != 0 ? Theme.BorderStrong : Theme.BorderSubtle)));

                using (Pen borderPen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            // Draw crisp vector minus sign
            Color minusColor = !canDec
                ? Theme.TextMuted
                : (_hoveredZone == -1 || _pressedZone == -1 ? Theme.TextPrimary : Theme.TextSecondary);
            float midY = Height * 0.5f;
            float leftCx = btnW * 0.5f;
            using (Pen minusPen = new Pen(minusColor, 1.6f))
            {
                minusPen.StartCap = LineCap.Round;
                minusPen.EndCap = LineCap.Round;
                g.DrawLine(minusPen, leftCx - 4.2f, midY, leftCx + 4.2f, midY);
            }

            // Draw crisp vector plus sign
            Color plusColor = !canInc
                ? Theme.TextMuted
                : (_hoveredZone == 1 || _pressedZone == 1 ? Theme.TextPrimary : Theme.TextSecondary);
            float rightCx = Width - (btnW * 0.5f);
            using (Pen plusPen = new Pen(plusColor, 1.6f))
            {
                plusPen.StartCap = LineCap.Round;
                plusPen.EndCap = LineCap.Round;
                g.DrawLine(plusPen, rightCx - 4.2f, midY, rightCx + 4.2f, midY);
                g.DrawLine(plusPen, rightCx, midY - 4.2f, rightCx, midY + 4.2f);
            }

            if (!_isEditing)
            {
                Rectangle valueRect = new Rectangle(btnW + 2, 0, Math.Max(1, Width - (btnW * 2) - 4), Height);
                Color valColor = Enabled ? Theme.TextPrimary : Theme.TextMuted;
                TextRenderer.DrawText(
                    g,
                    FormatDisplayValue(),
                    Font,
                    valueRect,
                    valColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_repeatTimer != null)
                {
                    _repeatTimer.Stop();
                    _repeatTimer.Tick -= RepeatTimer_Tick;
                    _repeatTimer.Dispose();
                }
                if (_editBox != null)
                {
                    _editBox.KeyDown -= EditBox_KeyDown;
                    _editBox.KeyPress -= EditBox_KeyPress;
                    _editBox.LostFocus -= EditBox_LostFocus;
                }
            }
            base.Dispose(disposing);
        }
    }

    public sealed class ChipToggle : Control
    {
        private bool _checked;
        private string _labelText;
        private Color _activeAccent;
        private bool _showCheckDot;
        private bool _isHovered;
        private bool _isPressed;

        public event EventHandler CheckedChanged;

        public ChipToggle()
        {
            _checked = false;
            _labelText = string.Empty;
            _activeAccent = Theme.Accent;
            _showCheckDot = true;
            _isHovered = false;
            _isPressed = false;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.Selectable,
                true);
            UpdateStyles();

            Font = Theme.FontSmall;
            ForeColor = Theme.TextSecondary;
            Cursor = Cursors.Hand;
            Size = new Size(92, 28);
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    RaiseCheckedChanged();
                }
            }
        }

        public string LabelText
        {
            get { return _labelText; }
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(_labelText, next, StringComparison.Ordinal))
                {
                    _labelText = next;
                    Invalidate();
                }
            }
        }

        public Color ActiveAccent
        {
            get { return _activeAccent; }
            set
            {
                if (_activeAccent != value)
                {
                    _activeAccent = value;
                    Invalidate();
                }
            }
        }

        public bool ShowCheckDot
        {
            get { return _showCheckDot; }
            set
            {
                if (_showCheckDot != value)
                {
                    _showCheckDot = value;
                    Invalidate();
                }
            }
        }

        private void RaiseCheckedChanged()
        {
            EventHandler handler = CheckedChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            string label = !string.IsNullOrEmpty(_labelText) ? _labelText : (Text ?? string.Empty);
            Size textSize = TextRenderer.MeasureText(
                label,
                Font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int pad = _showCheckDot ? 34 : 24;
            return new Size(Math.Max(52, textSize.Width + pad), 28);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                Checked = !Checked;
                e.Handled = true;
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
            _isPressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && Enabled)
            {
                if (CanFocus)
                {
                    Focus();
                }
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
                if (Enabled && ClientRectangle.Contains(e.Location))
                {
                    Checked = !Checked;
                }
                else
                {
                    Invalidate();
                }
            }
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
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

            Color outerBg = Theme.ResolveOuterBackColor(this);
            using (SolidBrush outerBrush = new SolidBrush(outerBg))
            {
                g.FillRectangle(outerBrush, ClientRectangle);
            }

            Rectangle rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            int radius = rect.Height / 2;

            Color fillColor;
            Color borderColor;
            Color textColor;

            if (!Enabled)
            {
                fillColor = Theme.BgSurface;
                borderColor = Theme.Blend(outerBg, Theme.BorderSubtle, 0.70);
                textColor = Theme.TextMuted;
            }
            else if (_checked)
            {
                double fillBlend = _isPressed ? 0.28 : (_isHovered ? 0.22 : 0.16);
                double borderBlend = _isHovered ? 0.80 : 0.62;
                fillColor = Theme.Blend(Theme.BgSurface, _activeAccent, fillBlend);
                borderColor = Theme.Blend(Theme.BgSurface, _activeAccent, borderBlend);
                textColor = Theme.TextPrimary;
            }
            else
            {
                fillColor = _isPressed
                    ? Color.FromArgb(0x20, 0x20, 0x28)
                    : (_isHovered ? Theme.BgSurfaceAlt : Theme.BgSurface);
                borderColor = _isHovered ? Theme.BorderStrong : Theme.BorderSubtle;
                textColor = _isHovered ? Theme.TextPrimary : Theme.TextSecondary;
            }

            if (Focused && ShowFocusCues && Enabled)
            {
                borderColor = Theme.BorderFocus;
            }

            using (GraphicsPath path = Theme.CreateRoundedRect(rect, radius))
            {
                using (SolidBrush fillBrush = new SolidBrush(fillColor))
                {
                    g.FillPath(fillBrush, path);
                }

                using (Pen borderPen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            string label = !string.IsNullOrEmpty(_labelText) ? _labelText : (Text ?? string.Empty);
            if (_checked && _showCheckDot)
            {
                int dotSize = 6;
                int gap = 6;
                int maxTextW = Math.Max(1, Width - 16 - dotSize - gap);
                Size measured = TextRenderer.MeasureText(
                    g,
                    label,
                    Font,
                    new Size(maxTextW, Height),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                int renderedW = Math.Min(measured.Width, maxTextW);
                int totalW = dotSize + gap + renderedW;
                int startX = Math.Max(9, (Width - totalW) / 2);
                float dotY = (Height - dotSize) * 0.5f;

                Color dotColor = Enabled ? _activeAccent : Theme.TextMuted;
                if (Enabled)
                {
                    using (SolidBrush glow = new SolidBrush(Color.FromArgb(65, dotColor)))
                    {
                        g.FillEllipse(glow, startX - 2f, dotY - 2f, dotSize + 4f, dotSize + 4f);
                    }
                }
                using (SolidBrush dotBrush = new SolidBrush(dotColor))
                {
                    g.FillEllipse(dotBrush, startX, dotY, dotSize, dotSize);
                }

                int textX = startX + dotSize + gap;
                Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, Width - textX - 8), Height);
                TextRenderer.DrawText(
                    g,
                    label,
                    Font,
                    textRect,
                    textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                Rectangle textRect = new Rectangle(8, 0, Math.Max(1, Width - 16), Height);
                TextRenderer.DrawText(
                    g,
                    label,
                    Font,
                    textRect,
                    textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    public static class ControlStyler
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        public static void StyleTextBox(TextBox tb)
        {
            if (tb == null)
            {
                return;
            }

            tb.BackColor = Theme.BgInput;
            tb.ForeColor = Theme.TextPrimary;
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.Font = Theme.FontBody;
        }

        public static void StyleComboBox(ComboBox cb)
        {
            if (cb == null)
            {
                return;
            }

            cb.BackColor = Theme.BgInput;
            cb.ForeColor = Theme.TextPrimary;
            cb.FlatStyle = FlatStyle.Flat;
            cb.Font = Theme.FontBody;
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
            cb.DrawMode = DrawMode.OwnerDrawFixed;
            cb.ItemHeight = 24;

            cb.DrawItem -= ComboBox_DrawItem;
            cb.DrawItem += ComboBox_DrawItem;
        }

        public static void StyleNumericUpDown(NumericUpDown nud)
        {
            if (nud == null)
            {
                return;
            }

            nud.BackColor = Theme.BgInput;
            nud.ForeColor = Theme.TextPrimary;
            nud.BorderStyle = BorderStyle.FixedSingle;
            nud.Font = Theme.FontBody;
        }

        public static void StyleCheckBox(CheckBox cb)
        {
            if (cb == null)
            {
                return;
            }

            cb.ForeColor = Theme.TextPrimary;
            cb.Font = Theme.FontBody;
            cb.Cursor = Cursors.Hand;

            if (!(cb is ToggleSwitch))
            {
                cb.FlatStyle = FlatStyle.Flat;
                cb.BackColor = Color.Transparent;
            }
        }

        public static void StylePanelScroll(Panel p)
        {
            if (p == null)
            {
                return;
            }

            p.AutoScroll = true;

            try
            {
                PropertyInfo prop = typeof(Control).GetProperty(
                    "DoubleBuffered",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (prop != null)
                {
                    prop.SetValue(p, true, null);
                }
            }
            catch
            {
                // Ignore if reflection is restricted.
            }

            p.HandleCreated -= ScrollPanel_HandleCreated;
            p.HandleCreated += ScrollPanel_HandleCreated;

            if (p.IsHandleCreated)
            {
                ApplyDarkScrollbar(p.Handle);
            }
        }

        private static void ScrollPanel_HandleCreated(object sender, EventArgs e)
        {
            Control ctrl = sender as Control;
            if (ctrl != null && ctrl.IsHandleCreated)
            {
                ApplyDarkScrollbar(ctrl.Handle);
            }
        }

        private static void ApplyDarkScrollbar(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return;
            }

            try
            {
                SetWindowTheme(handle, "DarkMode_Explorer", null);
            }
            catch
            {
                // Safe fallback on OS builds without DarkMode_Explorer scrollbar support.
            }
        }

        private static void ComboBox_DrawItem(object sender, DrawItemEventArgs e)
        {
            ComboBox cb = sender as ComboBox;
            if (cb == null)
            {
                return;
            }

            bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool isComboEdit = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;

            Color bgColor;
            if (isComboEdit)
            {
                bgColor = Theme.BgInput;
            }
            else if (isSelected)
            {
                bgColor = Theme.BgSurfaceAlt;
            }
            else
            {
                bgColor = Theme.BgSurface;
            }

            using (SolidBrush bgBrush = new SolidBrush(bgColor))
            {
                e.Graphics.FillRectangle(bgBrush, e.Bounds);
            }

            if (e.Index >= 0 && e.Index < cb.Items.Count)
            {
                string itemText = cb.GetItemText(cb.Items[e.Index]);
                Color textColor = cb.Enabled ? Theme.TextPrimary : Theme.TextMuted;
                Rectangle textRect = new Rectangle(
                    e.Bounds.X + 6,
                    e.Bounds.Y,
                    Math.Max(1, e.Bounds.Width - 10),
                    e.Bounds.Height);

                TextRenderer.DrawText(
                    e.Graphics,
                    itemText ?? string.Empty,
                    cb.Font,
                    textRect,
                    textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }
}
