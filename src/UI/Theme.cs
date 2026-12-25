using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using DropFetch.Core;

namespace DropFetch.UI
{
    public static class Theme
    {
        public static readonly Color BgWindow;
        public static readonly Color BgSidebar;
        public static readonly Color BgSurface;
        public static readonly Color BgSurfaceAlt;
        public static readonly Color BgInput;
        public static readonly Color BorderSubtle;
        public static readonly Color BorderStrong;
        public static readonly Color BorderFocus;
        public static readonly Color TextPrimary;
        public static readonly Color TextSecondary;
        public static readonly Color TextMuted;
        public static readonly Color Accent;
        public static readonly Color AccentHover;
        public static readonly Color CtaPrimary;
        public static readonly Color CtaPrimaryHover;
        public static readonly Color CtaPrimaryText;
        public static readonly Color Success;
        public static readonly Color Warning;
        public static readonly Color Danger;

        public static readonly Font FontHero;
        public static readonly Font FontTitle;
        public static readonly Font FontHeading;
        public static readonly Font FontBody;
        public static readonly Font FontBodyBold;
        public static readonly Font FontSmall;
        public static readonly Font FontMicro;
        public static readonly Font FontMono;

        private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwaBorderColor = 34;
        private const int DwmwaCaptionColor = 35;
        private const int DwmwcpRound = 2;
        private const int DwmwcpRoundSmall = 3;

        [StructLayout(LayoutKind.Sequential)]
        private struct DwmMargins
        {
            public int LeftWidth;
            public int RightWidth;
            public int TopHeight;
            public int BottomHeight;
        }

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref DwmMargins pMarInset);

        static Theme()
        {
            BgWindow = Color.FromArgb(0x09, 0x09, 0x0B);
            BgSidebar = Color.FromArgb(0x0D, 0x0D, 0x10);
            BgSurface = Color.FromArgb(0x13, 0x13, 0x17);
            BgSurfaceAlt = Color.FromArgb(0x1A, 0x1A, 0x20);
            BgInput = Color.FromArgb(0x0C, 0x0C, 0x0F);
            BorderSubtle = Color.FromArgb(0x22, 0x22, 0x28);
            BorderStrong = Color.FromArgb(0x32, 0x32, 0x3B);
            BorderFocus = Color.FromArgb(0xE4, 0xE4, 0xE7);
            TextPrimary = Color.FromArgb(0xFA, 0xFA, 0xFA);
            TextSecondary = Color.FromArgb(0xA1, 0xA1, 0xAA);
            TextMuted = Color.FromArgb(0x63, 0x63, 0x6E);
            Accent = Color.FromArgb(0xFF, 0x4F, 0x5E);
            AccentHover = Color.FromArgb(0xFF, 0x6B, 0x78);
            CtaPrimary = Color.FromArgb(0xFA, 0xFA, 0xFA);
            CtaPrimaryHover = Color.FromArgb(0xE4, 0xE4, 0xE7);
            CtaPrimaryText = Color.FromArgb(0x09, 0x09, 0x0B);
            Success = Color.FromArgb(0x22, 0xC5, 0x5E);
            Warning = Color.FromArgb(0xF5, 0x9E, 0x0B);
            Danger = Color.FromArgb(0xEF, 0x44, 0x44);

            FontHero = new Font("Segoe UI", 17f, FontStyle.Bold, GraphicsUnit.Point);
            FontTitle = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Point);
            FontHeading = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Point);
            FontBody = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            FontBodyBold = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point);
            FontSmall = new Font("Segoe UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            FontMicro = new Font("Segoe UI", 8f, FontStyle.Bold, GraphicsUnit.Point);
            FontMono = new Font("Consolas", 9f, FontStyle.Regular, GraphicsUnit.Point);
        }

        public static void ApplyDarkTitleBar(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return;
            }

            try
            {
                int useDark = 1;
                int hr = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));
                if (hr != 0)
                {
                    DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeBefore20H1, ref useDark, sizeof(int));
                }

                // Match Windows 11 title bar caption and frame to obsidian palette (COLORREF 0x00BBGGRR).
                int captionColorRef = ToColorRef(BgWindow);
                DwmSetWindowAttribute(handle, DwmwaCaptionColor, ref captionColorRef, sizeof(int));

                int borderColorRef = ToColorRef(BorderSubtle);
                DwmSetWindowAttribute(handle, DwmwaBorderColor, ref borderColorRef, sizeof(int));
            }
            catch
            {
                // Safely ignore on unsupported OS versions or headless contexts.
            }
        }

        public static void ApplyFramelessWindowStyle(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return;
            }

            try
            {
                int useDark = 1;
                int hr = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));
                if (hr != 0)
                {
                    DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeBefore20H1, ref useDark, sizeof(int));
                }

                int cornerPreference = DwmwcpRound;
                DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref cornerPreference, sizeof(int));

                int borderColorRef = ToColorRef(BorderSubtle);
                DwmSetWindowAttribute(handle, DwmwaBorderColor, ref borderColorRef, sizeof(int));

                DwmMargins margins = new DwmMargins();
                margins.LeftWidth = 0;
                margins.RightWidth = 0;
                margins.TopHeight = 0;
                margins.BottomHeight = 1;
                DwmExtendFrameIntoClientArea(handle, ref margins);
            }
            catch
            {
                // Safely ignore on unsupported OS versions or headless contexts.
            }
        }

        internal static void ApplyPopupWindowStyle(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return;
            }

            try
            {
                int useDark = 1;
                int hr = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));
                if (hr != 0)
                {
                    DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeBefore20H1, ref useDark, sizeof(int));
                }

                int cornerPreference = DwmwcpRoundSmall;
                DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref cornerPreference, sizeof(int));

                int borderColorRef = ToColorRef(Color.FromArgb(0x2A, 0x2A, 0x32));
                DwmSetWindowAttribute(handle, DwmwaBorderColor, ref borderColorRef, sizeof(int));
            }
            catch
            {
                // Safely ignore on unsupported OS versions or headless contexts.
            }
        }

        public static Color GetPlatformColor(MediaPlatform platform)
        {
            switch (platform)
            {
                case MediaPlatform.YouTube:
                    return Color.FromArgb(0xEF, 0x44, 0x44);
                case MediaPlatform.TikTok:
                    return Color.FromArgb(0x06, 0xD6, 0xD6);
                case MediaPlatform.TwitterX:
                    return Color.FromArgb(0x38, 0xA3, 0xE8);
                case MediaPlatform.Twitch:
                    return Color.FromArgb(0x91, 0x46, 0xFF);
                case MediaPlatform.Instagram:
                    return Color.FromArgb(0xF4, 0x5B, 0x7A);
                case MediaPlatform.Reddit:
                    return Color.FromArgb(0xFF, 0x57, 0x22);
                case MediaPlatform.SoundCloud:
                    return Color.FromArgb(0xF5, 0x9E, 0x0B);
                case MediaPlatform.Kick:
                    return Color.FromArgb(0x53, 0xFC, 0x18);
                case MediaPlatform.Generic:
                default:
                    return Accent;
            }
        }

        public static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return path;
            }

            int maxRadius = Math.Min(rect.Width, rect.Height) / 2;
            int r = radius;
            if (r > maxRadius)
            {
                r = maxRadius;
            }

            if (r <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            int diameter = r * 2;
            Rectangle arc = new Rectangle(rect.X, rect.Y, diameter, diameter);

            path.AddArc(arc, 180, 90);
            arc.X = rect.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = rect.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = rect.X;
            path.AddArc(arc, 90, 90);

            path.CloseFigure();
            return path;
        }

        internal static GraphicsPath CreateRoundedRectF(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (rect.Width <= 0f || rect.Height <= 0f)
            {
                return path;
            }

            float maxRadius = Math.Min(rect.Width, rect.Height) * 0.5f;
            float r = radius > maxRadius ? maxRadius : radius;
            if (r <= 0.1f)
            {
                path.AddRectangle(rect);
                return path;
            }

            float diameter = r * 2f;
            RectangleF arc = new RectangleF(rect.X, rect.Y, diameter, diameter);

            path.AddArc(arc, 180f, 90f);
            arc.X = rect.Right - diameter;
            path.AddArc(arc, 270f, 90f);
            arc.Y = rect.Bottom - diameter;
            path.AddArc(arc, 0f, 90f);
            arc.X = rect.X;
            path.AddArc(arc, 90f, 90f);

            path.CloseFigure();
            return path;
        }

        private struct GlyphGrid
        {
            public readonly float Ox;
            public readonly float Oy;
            public readonly float S;

            public GlyphGrid(Rectangle bounds)
            {
                float size = Math.Min(bounds.Width, bounds.Height);
                Ox = bounds.X + ((bounds.Width - size) * 0.5f);
                Oy = bounds.Y + ((bounds.Height - size) * 0.5f);
                S = size / 24f;
            }

            public PointF P(float x, float y)
            {
                return new PointF(Ox + (x * S), Oy + (y * S));
            }

            public RectangleF R(float x, float y, float w, float h)
            {
                return new RectangleF(Ox + (x * S), Oy + (y * S), w * S, h * S);
            }
        }

        public static void DrawGlyph(Graphics g, string iconKey, Rectangle bounds, Color color, float strokeWidth = 1.6f)
        {
            if (g == null || string.IsNullOrEmpty(iconKey) || bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            string key = iconKey.Trim().ToLowerInvariant();
            GlyphGrid grid = new GlyphGrid(bounds);
            float effectiveStroke = strokeWidth > 0.4f ? strokeWidth : 1.4f;

            GraphicsState saved = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                using (Pen pen = new Pen(color, effectiveStroke))
                using (SolidBrush brush = new SolidBrush(color))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;

                    switch (key)
                    {
                        case "download":
                            DrawDownloadGlyph(g, pen, grid);
                            break;
                        case "queue":
                            DrawQueueGlyph(g, pen, brush, grid);
                            break;
                        case "scissors":
                            DrawScissorsGlyph(g, pen, grid);
                            break;
                        case "history":
                            DrawHistoryGlyph(g, pen, grid);
                            break;
                        case "settings":
                            DrawSettingsGlyph(g, pen, grid);
                            break;
                        case "link":
                            DrawLinkGlyph(g, pen, grid);
                            break;
                        case "paste":
                            DrawPasteGlyph(g, pen, grid);
                            break;
                        case "batch":
                            DrawBatchGlyph(g, pen, grid);
                            break;
                        case "search":
                            DrawSearchGlyph(g, pen, grid);
                            break;
                        case "folder":
                            DrawFolderGlyph(g, pen, grid);
                            break;
                        case "play":
                            DrawPlayGlyph(g, pen, grid);
                            break;
                        case "copy":
                            DrawCopyGlyph(g, pen, grid);
                            break;
                        case "trash":
                            DrawTrashGlyph(g, pen, grid);
                            break;
                        case "retry":
                            DrawRetryGlyph(g, pen, grid);
                            break;
                        case "cancel":
                            DrawCancelGlyph(g, pen, grid);
                            break;
                        case "check":
                            DrawCheckGlyph(g, pen, grid);
                            break;
                        case "alert":
                            DrawAlertGlyph(g, pen, brush, grid);
                            break;
                        case "spark":
                            DrawSparkGlyph(g, pen, grid);
                            break;
                        case "upload":
                            DrawUploadGlyph(g, pen, grid);
                            break;
                        case "sliders":
                            DrawSlidersGlyph(g, pen, grid);
                            break;
                        case "chevron-down":
                            DrawChevronDownGlyph(g, pen, grid);
                            break;
                        case "win-min":
                            DrawWinMinGlyph(g, pen, grid);
                            break;
                        case "win-max":
                            DrawWinMaxGlyph(g, pen, grid);
                            break;
                        case "win-close":
                            DrawWinCloseGlyph(g, pen, grid);
                            break;
                        case "brand":
                            DrawBrandGlyph(g, pen, grid);
                            break;
                        default:
                            g.DrawEllipse(pen, grid.R(6f, 6f, 12f, 12f));
                            break;
                    }
                }
            }
            finally
            {
                g.Restore(saved);
            }
        }

        private static void DrawDownloadGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawLine(pen, grid.P(12f, 3.8f), grid.P(12f, 14.8f));
            g.DrawLines(pen, new PointF[] { grid.P(7.5f, 10.3f), grid.P(12f, 14.8f), grid.P(16.5f, 10.3f) });
            g.DrawLines(pen, new PointF[]
            {
                grid.P(4f, 15.2f),
                grid.P(4f, 18.4f),
                grid.P(5.6f, 20f),
                grid.P(18.4f, 20f),
                grid.P(20f, 18.4f),
                grid.P(20f, 15.2f)
            });
        }

        private static void DrawQueueGlyph(Graphics g, Pen pen, SolidBrush brush, GlyphGrid grid)
        {
            float d = 2.3f;
            float r = d * 0.5f;
            g.FillEllipse(brush, grid.R(5f - r, 6.5f - r, d, d));
            g.FillEllipse(brush, grid.R(5f - r, 12f - r, d, d));
            g.FillEllipse(brush, grid.R(5f - r, 17.5f - r, d, d));

            g.DrawLine(pen, grid.P(9.2f, 6.5f), grid.P(20f, 6.5f));
            g.DrawLine(pen, grid.P(9.2f, 12f), grid.P(20f, 12f));
            g.DrawLine(pen, grid.P(9.2f, 17.5f), grid.P(16.5f, 17.5f));
        }

        private static void DrawScissorsGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawEllipse(pen, grid.R(3.5f, 3.5f, 6f, 6f));
            g.DrawEllipse(pen, grid.R(3.5f, 14.5f, 6f, 6f));
            g.DrawLine(pen, grid.P(8.8f, 15.2f), grid.P(20f, 4.5f));
            g.DrawLine(pen, grid.P(8.8f, 8.8f), grid.P(12.2f, 12.1f));
            g.DrawLine(pen, grid.P(14.8f, 14.7f), grid.P(20f, 19.5f));
        }

        private static void DrawHistoryGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawArc(pen, grid.R(3.5f, 3.5f, 17f, 17f), 210f, 295f);
            g.DrawLines(pen, new PointF[] { grid.P(4.4f, 3.8f), grid.P(4.5f, 8.0f), grid.P(8.7f, 8.0f) });
            g.DrawLines(pen, new PointF[] { grid.P(12f, 7.5f), grid.P(12f, 12f), grid.P(15.5f, 14f) });
        }

        private static void DrawSettingsGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawEllipse(pen, grid.R(9.2f, 9.2f, 5.6f, 5.6f));
            g.DrawEllipse(pen, grid.R(5.5f, 5.5f, 13f, 13f));

            for (int i = 0; i < 8; i++)
            {
                double angle = (i * Math.PI) / 4.0;
                float cos = (float)Math.Cos(angle);
                float sin = (float)Math.Sin(angle);
                g.DrawLine(
                    pen,
                    grid.P(12f + (cos * 6.8f), 12f + (sin * 6.8f)),
                    grid.P(12f + (cos * 9.6f), 12f + (sin * 9.6f)));
            }
        }

        private static void DrawLinkGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawArc(pen, grid.R(2.5f, 7f, 10f, 10f), 90f, 180f);
            g.DrawLine(pen, grid.P(7.5f, 7f), grid.P(9.5f, 7f));
            g.DrawLine(pen, grid.P(7.5f, 17f), grid.P(9.5f, 17f));

            g.DrawArc(pen, grid.R(11.5f, 7f, 10f, 10f), -90f, 180f);
            g.DrawLine(pen, grid.P(14.5f, 7f), grid.P(16.5f, 7f));
            g.DrawLine(pen, grid.P(14.5f, 17f), grid.P(16.5f, 17f));

            g.DrawLine(pen, grid.P(8.5f, 12f), grid.P(15.5f, 12f));
        }

        private static void DrawPasteGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            using (GraphicsPath clipPath = CreateRoundedRectF(grid.R(8.5f, 2.6f, 7f, 3.6f), 1.5f * grid.S))
            {
                g.DrawPath(pen, clipPath);
            }

            g.DrawLines(pen, new PointF[]
            {
                grid.P(8.5f, 4.6f),
                grid.P(6.5f, 4.6f),
                grid.P(5f, 6.1f),
                grid.P(5f, 19f),
                grid.P(6.5f, 20.5f),
                grid.P(17.5f, 20.5f),
                grid.P(19f, 19f),
                grid.P(19f, 6.1f),
                grid.P(17.5f, 4.6f),
                grid.P(15.5f, 4.6f)
            });

            g.DrawLine(pen, grid.P(9f, 11.5f), grid.P(15f, 11.5f));
            g.DrawLine(pen, grid.P(9f, 15.5f), grid.P(13.5f, 15.5f));
        }

        private static void DrawBatchGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawPolygon(pen, new PointF[]
            {
                grid.P(12f, 3.5f),
                grid.P(20.5f, 8f),
                grid.P(12f, 12.5f),
                grid.P(3.5f, 8f)
            });
            g.DrawLines(pen, new PointF[]
            {
                grid.P(3.5f, 12.5f),
                grid.P(12f, 17f),
                grid.P(20.5f, 12.5f)
            });
            g.DrawLines(pen, new PointF[]
            {
                grid.P(3.5f, 16.5f),
                grid.P(12f, 21f),
                grid.P(20.5f, 16.5f)
            });
        }

        private static void DrawSearchGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawEllipse(pen, grid.R(3.5f, 3.5f, 13f, 13f));
            g.DrawLine(pen, grid.P(14.8f, 14.8f), grid.P(20.5f, 20.5f));
        }

        private static void DrawFolderGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawPolygon(pen, new PointF[]
            {
                grid.P(3.5f, 6.5f),
                grid.P(4.8f, 5.2f),
                grid.P(10.0f, 5.2f),
                grid.P(12.2f, 8.2f),
                grid.P(19.2f, 8.2f),
                grid.P(20.5f, 9.5f),
                grid.P(20.5f, 17.5f),
                grid.P(19.2f, 18.8f),
                grid.P(4.8f, 18.8f),
                grid.P(3.5f, 17.5f)
            });
        }

        private static void DrawPlayGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawPolygon(pen, new PointF[]
            {
                grid.P(7f, 4.6f),
                grid.P(19.5f, 12f),
                grid.P(7f, 19.4f)
            });
        }

        private static void DrawCopyGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            using (GraphicsPath front = CreateRoundedRectF(grid.R(9f, 9f, 11f, 11f), 2.2f * grid.S))
            {
                g.DrawPath(pen, front);
            }

            g.DrawLines(pen, new PointF[]
            {
                grid.P(5.8f, 15f),
                grid.P(4.6f, 15f),
                grid.P(4f, 14.2f),
                grid.P(4f, 5.4f),
                grid.P(5.4f, 4f),
                grid.P(14.2f, 4f),
                grid.P(15f, 4.8f),
                grid.P(15f, 5.8f)
            });
        }

        private static void DrawTrashGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawLine(pen, grid.P(4f, 6.5f), grid.P(20f, 6.5f));
            g.DrawLines(pen, new PointF[]
            {
                grid.P(9f, 6.5f),
                grid.P(9f, 4.2f),
                grid.P(15f, 4.2f),
                grid.P(15f, 6.5f)
            });
            g.DrawLines(pen, new PointF[]
            {
                grid.P(6f, 6.5f),
                grid.P(7f, 19.8f),
                grid.P(17f, 19.8f),
                grid.P(18f, 6.5f)
            });
            g.DrawLine(pen, grid.P(10f, 10.5f), grid.P(10f, 16.2f));
            g.DrawLine(pen, grid.P(14f, 10.5f), grid.P(14f, 16.2f));
        }

        private static void DrawRetryGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawArc(pen, grid.R(4f, 4f, 16f, 16f), 25f, 295f);
            g.DrawLines(pen, new PointF[]
            {
                grid.P(18.5f, 3.2f),
                grid.P(18.5f, 7.5f),
                grid.P(14.2f, 7.5f)
            });
        }

        private static void DrawCancelGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawLine(pen, grid.P(6f, 6f), grid.P(18f, 18f));
            g.DrawLine(pen, grid.P(18f, 6f), grid.P(6f, 18f));
        }

        private static void DrawCheckGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawLines(pen, new PointF[]
            {
                grid.P(4.5f, 12.5f),
                grid.P(9.5f, 17.5f),
                grid.P(19.5f, 6.5f)
            });
        }

        private static void DrawAlertGlyph(Graphics g, Pen pen, SolidBrush brush, GlyphGrid grid)
        {
            g.DrawEllipse(pen, grid.R(3.5f, 3.5f, 17f, 17f));
            g.DrawLine(pen, grid.P(12f, 7.8f), grid.P(12f, 13.0f));
            g.FillEllipse(brush, grid.R(11.0f, 15.6f, 2.0f, 2.0f));
        }

        private static void DrawSparkGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            using (GraphicsPath star = new GraphicsPath())
            {
                star.AddBezier(grid.P(11.2f, 3.2f), grid.P(11.2f, 9.2f), grid.P(13.8f, 12f), grid.P(19.6f, 12f));
                star.AddBezier(grid.P(19.6f, 12f), grid.P(13.8f, 12f), grid.P(11.2f, 14.8f), grid.P(11.2f, 20.8f));
                star.AddBezier(grid.P(11.2f, 20.8f), grid.P(11.2f, 14.8f), grid.P(8.6f, 12f), grid.P(2.8f, 12f));
                star.AddBezier(grid.P(2.8f, 12f), grid.P(8.6f, 12f), grid.P(11.2f, 9.2f), grid.P(11.2f, 3.2f));
                star.CloseFigure();
                g.DrawPath(pen, star);
            }

            g.DrawLine(pen, grid.P(19f, 3.4f), grid.P(19f, 7.2f));
            g.DrawLine(pen, grid.P(17.1f, 5.3f), grid.P(20.9f, 5.3f));
        }

        private static void DrawUploadGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawLine(pen, grid.P(12f, 14.8f), grid.P(12f, 4.0f));
            g.DrawLines(pen, new PointF[] { grid.P(7.5f, 8.5f), grid.P(12f, 4.0f), grid.P(16.5f, 8.5f) });
            g.DrawLines(pen, new PointF[]
            {
                grid.P(4f, 15.2f),
                grid.P(4f, 18.4f),
                grid.P(5.6f, 20f),
                grid.P(18.4f, 20f),
                grid.P(20f, 18.4f),
                grid.P(20f, 15.2f)
            });
        }

        private static void DrawSlidersGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawLine(pen, grid.P(3.5f, 6f), grid.P(8.5f, 6f));
            g.DrawEllipse(pen, grid.R(8.5f, 4f, 4f, 4f));
            g.DrawLine(pen, grid.P(12.5f, 6f), grid.P(20.5f, 6f));

            g.DrawLine(pen, grid.P(3.5f, 12f), grid.P(14.5f, 12f));
            g.DrawEllipse(pen, grid.R(14.5f, 10f, 4f, 4f));
            g.DrawLine(pen, grid.P(18.5f, 12f), grid.P(20.5f, 12f));

            g.DrawLine(pen, grid.P(3.5f, 18f), grid.P(6.5f, 18f));
            g.DrawEllipse(pen, grid.R(6.5f, 16f, 4f, 4f));
            g.DrawLine(pen, grid.P(10.5f, 18f), grid.P(20.5f, 18f));
        }

        private static void DrawChevronDownGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawLines(pen, new PointF[]
            {
                grid.P(6.5f, 9.5f),
                grid.P(12f, 15f),
                grid.P(17.5f, 9.5f)
            });
        }

        private static void DrawWinMinGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawLine(pen, grid.P(6f, 12.5f), grid.P(18f, 12.5f));
        }

        private static void DrawWinMaxGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            using (GraphicsPath box = CreateRoundedRectF(grid.R(6.5f, 6.5f, 11f, 11f), 1.6f * grid.S))
            {
                g.DrawPath(pen, box);
            }
        }

        private static void DrawWinCloseGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            g.DrawLine(pen, grid.P(7f, 7f), grid.P(17f, 17f));
            g.DrawLine(pen, grid.P(17f, 7f), grid.P(7f, 17f));
        }

        private static void DrawBrandGlyph(Graphics g, Pen pen, GlyphGrid grid)
        {
            using (GraphicsPath drop = new GraphicsPath())
            {
                drop.AddBezier(
                    grid.P(12f, 2.5f),
                    grid.P(7.2f, 7.5f),
                    grid.P(4.8f, 10.6f),
                    grid.P(4.8f, 14f));
                drop.AddArc(grid.R(4.8f, 6.8f, 14.4f, 14.4f), 180f, -180f);
                drop.AddBezier(
                    grid.P(19.2f, 14f),
                    grid.P(19.2f, 10.6f),
                    grid.P(16.8f, 7.5f),
                    grid.P(12f, 2.5f));
                drop.CloseFigure();
                g.DrawPath(pen, drop);
            }

            g.DrawLine(pen, grid.P(12f, 9.6f), grid.P(12f, 16.8f));
            g.DrawLines(pen, new PointF[]
            {
                grid.P(9.2f, 14.0f),
                grid.P(12f, 16.8f),
                grid.P(14.8f, 14.0f)
            });
        }

        internal static Color Blend(Color baseColor, Color overlayColor, double amount)
        {
            double t = amount;
            if (t < 0.0)
            {
                t = 0.0;
            }
            else if (t > 1.0)
            {
                t = 1.0;
            }

            int r = (int)Math.Round(baseColor.R + ((overlayColor.R - baseColor.R) * t));
            int g = (int)Math.Round(baseColor.G + ((overlayColor.G - baseColor.G) * t));
            int b = (int)Math.Round(baseColor.B + ((overlayColor.B - baseColor.B) * t));
            return Color.FromArgb(255, ClampByte(r), ClampByte(g), ClampByte(b));
        }

        internal static Color Lighten(Color color, double amount)
        {
            return Blend(color, Color.White, amount);
        }

        internal static Color Darken(Color color, double amount)
        {
            return Blend(color, Color.Black, amount);
        }

        internal static Color ResolveOuterBackColor(Control control)
        {
            Control current = control != null ? control.Parent : null;
            while (current != null)
            {
                if (current.BackColor != Color.Transparent && current.BackColor.A == 255)
                {
                    return current.BackColor;
                }
                current = current.Parent;
            }
            return BgWindow;
        }

        private static int ToColorRef(Color color)
        {
            return (color.B << 16) | (color.G << 8) | color.R;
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
    }
}
