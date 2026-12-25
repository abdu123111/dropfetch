using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using DropFetch.Core;

namespace DropFetch.Services
{
    public sealed class ClipboardWatcher : IDisposable
    {
        private const int WM_CLIPBOARDUPDATE = 0x031D;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AddClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        private IntPtr _windowHandle;
        private bool _isAttached;
        private bool _enabled;
        private bool _disposed;
        private string _lastEmittedUrl;
        private string _ignoredUrl;

        public event Action<string> MediaUrlCopied;

        public ClipboardWatcher()
        {
            _windowHandle = IntPtr.Zero;
            _isAttached = false;
            _enabled = true;
            _disposed = false;
            _lastEmittedUrl = string.Empty;
            _ignoredUrl = string.Empty;
        }

        public bool Enabled
        {
            get { return _enabled; }
            set { _enabled = value; }
        }

        public void Attach(IntPtr windowHandle)
        {
            if (_disposed || windowHandle == IntPtr.Zero)
            {
                return;
            }

            if (_isAttached && _windowHandle == windowHandle)
            {
                return;
            }

            if (_isAttached)
            {
                Detach();
            }

            try
            {
                if (AddClipboardFormatListener(windowHandle))
                {
                    _windowHandle = windowHandle;
                    _isAttached = true;
                }
            }
            catch
            {
                _windowHandle = IntPtr.Zero;
                _isAttached = false;
            }
        }

        public void Detach()
        {
            if (!_isAttached || _windowHandle == IntPtr.Zero)
            {
                return;
            }

            IntPtr hwnd = _windowHandle;
            _windowHandle = IntPtr.Zero;
            _isAttached = false;

            try
            {
                RemoveClipboardFormatListener(hwnd);
            }
            catch
            {
                // Window handle may already be destroyed during shutdown.
            }
        }

        public bool HandleWndProc(ref Message m)
        {
            if (m.Msg != WM_CLIPBOARDUPDATE)
            {
                return false;
            }

            if (_disposed || !_enabled)
            {
                return false;
            }

            string text = ReadClipboardTextSafe();
            if (string.IsNullOrWhiteSpace(text))
            {
                _lastEmittedUrl = string.Empty;
                return true;
            }

            string candidate = text.Trim();
            if (candidate.Length > 2048 || candidate.IndexOf('\n') >= 0 || candidate.IndexOf('\r') >= 0)
            {
                _lastEmittedUrl = string.Empty;
                return true;
            }

            if (!PlatformDetector.IsSupportedClipboardUrl(candidate))
            {
                _lastEmittedUrl = string.Empty;
                return true;
            }

            if (!string.IsNullOrEmpty(_ignoredUrl) &&
                string.Equals(candidate, _ignoredUrl, StringComparison.Ordinal))
            {
                _ignoredUrl = string.Empty;
                _lastEmittedUrl = candidate;
                return true;
            }

            if (string.Equals(candidate, _lastEmittedUrl, StringComparison.Ordinal))
            {
                return true;
            }

            _lastEmittedUrl = candidate;

            Action<string> handler = MediaUrlCopied;
            if (handler != null)
            {
                handler(candidate);
            }

            return true;
        }

        public void IgnoreNextUrl(string url)
        {
            _ignoredUrl = url != null ? url.Trim() : string.Empty;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _enabled = false;
            Detach();
        }

        private static string ReadClipboardTextSafe()
        {
            try
            {
                if (!Clipboard.ContainsText())
                {
                    return string.Empty;
                }

                string value = Clipboard.GetText();
                return value ?? string.Empty;
            }
            catch
            {
                // Another application may currently lock the Windows clipboard.
                return string.Empty;
            }
        }
    }
}
