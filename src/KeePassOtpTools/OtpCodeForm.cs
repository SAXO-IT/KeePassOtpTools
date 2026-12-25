// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Windows.Forms;
using KeePass.UI;

namespace KeePassOtpTools
{
    internal sealed class OtpCodeForm : OtpDialogForm
    {
        private readonly OtpConfiguration _configuration;
        private readonly OtpCodeDisplay _codeDisplay;
        private readonly Label _countdownLabel;
        private readonly ProgressBar _progress;
        private readonly Timer _timer;
        private long _lastStep = -1;
        private int _lastRemaining = -1;

        public OtpCodeForm(string entryTitle, OtpConfiguration configuration, Action<string> copyAction)
            : base(string.IsNullOrWhiteSpace(entryTitle) ? "OTP-Code" : "OTP-Code – " + entryTitle,
                new Size(760, 450), new Size(660, 400))
        {
            if (configuration == null) throw new ArgumentNullException("configuration");
            if (copyAction == null) throw new ArgumentNullException("copyAction");
            _configuration = configuration.Clone();

            TableLayoutPanel content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Margin = Padding.Empty
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));

            Label caption = new Label
            {
                Text = "Aktueller TOTP-Code",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            };
            FontUtil.AssignDefaultBold(caption);

            _codeDisplay = new OtpCodeDisplay
            {
                Dock = DockStyle.Fill,
                MinimumSize = new Size(0, 150),
                Margin = new Padding(0, 0, 0, 12),
                TabStop = false
            };
            _countdownLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            };
            _progress = new ProgressBar
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Maximum = _configuration.Period
            };

            content.Controls.Add(caption, 0, 0);
            content.Controls.Add(_codeDisplay, 0, 1);
            content.Controls.Add(_countdownLabel, 0, 2);
            content.Controls.Add(_progress, 0, 3);

            Button close = MakeButton("Schließen", 130);
            close.DialogResult = DialogResult.OK;
            Button copy = MakeButton("Kopieren", 130);
            copy.Click += delegate
            {
                UpdateSnapshot();
                copyAction(_codeDisplay.Code);
            };
            BuildShell(content, close, copy);
            AcceptButton = close;
            CancelButton = close;

            _timer = new Timer { Interval = 250 };
            _timer.Tick += delegate { UpdateSnapshot(); };
        }

        public override bool CanCloseWithoutDataLoss { get { return true; } }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            UpdateSnapshot();
            _timer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            base.OnFormClosed(e);
        }

        private void UpdateSnapshot()
        {
            DateTime now = DateTime.UtcNow;

            // Den HMAC nur beim Wechsel des Zeitschritts neu berechnen.
            long step = OtpEngine.GetTimeStep(_configuration, now);
            if (step != _lastStep)
            {
                _codeDisplay.Code = OtpEngine.Generate(_configuration, now);
                _lastStep = step;
            }

            int remaining = OtpEngine.GetRemainingSeconds(_configuration, now);
            if (remaining == _lastRemaining) return;
            _lastRemaining = remaining;
            _countdownLabel.Text = "Noch " + remaining + (remaining == 1 ? " Sekunde gültig" : " Sekunden gültig");
            _progress.Value = Math.Min(_progress.Maximum, remaining);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                _configuration.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Zeichnet den OTP-Code selbst und passt die Schriftgröße an die verfügbare Fläche an.
    /// Das verhindert abgeschnittene Ziffern bei hoher DPI- oder Textskalierung.
    /// </summary>
    internal sealed class OtpCodeDisplay : Control
    {
        private const float PreferredFontSizePt = 48F;
        private const float MinimumFontSizePt = 18F;
        private const TextFormatFlags MeasureFlags = TextFormatFlags.SingleLine |
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        private string _code = string.Empty;
        private Font _fittedFont;
        private Size _fittedFor;
        private int _fittedLength;

        public OtpCodeDisplay()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        public string Code
        {
            get { return _code; }
            set
            {
                string newValue = value ?? string.Empty;
                if (string.Equals(_code, newValue, StringComparison.Ordinal)) return;
                _code = newValue;
                AccessibleName = newValue;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_code.Length == 0) return;

            Rectangle bounds = ClientRectangle;
            bounds.Inflate(-DpiUtil.ScaleIntX(14), -DpiUtil.ScaleIntY(12));
            if (bounds.Width <= 0 || bounds.Height <= 0) return;

            TextRenderer.DrawText(e.Graphics, _code, GetFittedFont(e.Graphics, bounds.Size), bounds, ForeColor,
                MeasureFlags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private Font GetFittedFont(Graphics graphics, Size available)
        {
            // Dicktengleiche Schrift: Die Breite hängt nur von der Stellenzahl ab.
            if (_fittedFont != null && _fittedFor == available && _fittedLength == _code.Length)
                return _fittedFont;

            ReleaseFont();
            float size = PreferredFontSizePt;
            while (true)
            {
                Font candidate = CreateCodeFont(size);
                Size measured = TextRenderer.MeasureText(graphics, _code, candidate,
                    new Size(int.MaxValue, int.MaxValue), MeasureFlags);
                if (size <= MinimumFontSizePt ||
                    (measured.Width <= available.Width && measured.Height <= available.Height))
                {
                    _fittedFont = candidate;
                    break;
                }
                candidate.Dispose();
                size -= 2F;
            }

            _fittedFor = available;
            _fittedLength = _code.Length;
            return _fittedFont;
        }

        private static Font CreateCodeFont(float size)
        {
            return new Font(FontFamily.GenericMonospace, size, FontStyle.Bold, GraphicsUnit.Point);
        }

        private void ReleaseFont()
        {
            if (_fittedFont != null) _fittedFont.Dispose();
            _fittedFont = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ReleaseFont();
            base.Dispose(disposing);
        }
    }
}
