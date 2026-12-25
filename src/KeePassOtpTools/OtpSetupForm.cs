// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Windows.Forms;
using KeePass.App;
using KeePass.UI;
using KeePassLib.Utility;

namespace KeePassOtpTools
{
    internal sealed class OtpSetupForm : OtpDialogForm
    {
        private static readonly string[] Algorithms = { "SHA1", "SHA256", "SHA512" };

        private readonly TextBox _keyBox;
        private readonly CheckBox _showKey;
        private readonly ComboBox _algorithm;
        private readonly NumericUpDown _digits;
        private readonly NumericUpDown _period;
        private bool _changed;
        private bool _loading;

        /// <summary>Nach DialogResult.OK gesetzt. Der Aufrufer gibt das Objekt frei.</summary>
        public OtpConfiguration ResultConfiguration { get; private set; }

        public OtpSetupForm(string entryTitle, OtpConfiguration existing)
            : base(string.IsNullOrWhiteSpace(entryTitle) ? "OTP-Key einrichten" : "OTP-Key einrichten – " + entryTitle,
                new Size(860, 600), new Size(720, 520))
        {
            Panel scrollHost = MakeScrollHost();
            TableLayoutPanel content = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 7,
                Margin = Padding.Empty,
                Padding = new Padding(0, 0, 8, 12)
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190F));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < content.RowCount; ++i)
                content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label intro = new Label
            {
                Text = "Base32-Key oder vollständige otpauth://totp/-URI eingeben. " +
                    "Bei einer URI werden Algorithmus, Stellenzahl und Zeitraum aus der URI übernommen.",
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 20)
            };
            content.Controls.Add(intro, 0, 0);
            content.SetColumnSpan(intro, 2);

            content.Controls.Add(MakeFieldLabel("OTP-Key / URI:"), 0, 1);
            _keyBox = new TextBox
            {
                Dock = DockStyle.Top,
                UseSystemPasswordChar = true,
                Margin = new Padding(0, 4, 0, 10)
            };
            FontUtil.AssignDefaultMono(_keyBox, true);
            content.Controls.Add(_keyBox, 1, 1);

            _showKey = new CheckBox
            {
                Text = "Key anzeigen",
                AutoSize = true,
                Margin = new Padding(0, 3, 0, 18)
            };
            content.Controls.Add(_showKey, 1, 2);

            content.Controls.Add(MakeFieldLabel("Algorithmus:"), 0, 3);
            _algorithm = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 4, 0, 10)
            };
            foreach (string algorithm in Algorithms) _algorithm.Items.Add(OtpEngine.ToKeePassAlgorithm(algorithm));
            _algorithm.SelectedIndex = 0;
            content.Controls.Add(_algorithm, 1, 3);

            content.Controls.Add(MakeFieldLabel("Stellenzahl:"), 0, 4);
            _digits = MakeNumber(6, OtpEngine.MaxDigits, OtpEngine.DefaultDigits);
            _digits.Margin = new Padding(0, 4, 0, 10);
            content.Controls.Add(_digits, 1, 4);

            content.Controls.Add(MakeFieldLabel("Zeitraum:"), 0, 5);
            FlowLayoutPanel periodPanel = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 4, 0, 10)
            };
            _period = MakeNumber(1, OtpEngine.MaxPeriod, OtpEngine.DefaultPeriod);
            _period.Margin = Padding.Empty;
            periodPanel.Controls.Add(_period);
            periodPanel.Controls.Add(new Label
            {
                Text = "Sekunden",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(10, 5, 0, 0)
            });
            content.Controls.Add(periodPanel, 1, 5);

            Label note = new Label
            {
                Text = "Der Key wird geschützt im nativen KeePass-Feld TimeOtp-Secret-Base32 gespeichert. " +
                    "Vor der Änderung legt das Plugin einen Eintragshistorien-Stand an.",
                AutoSize = true,
                Dock = DockStyle.Fill,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 18, 0, 0)
            };
            content.Controls.Add(note, 0, 6);
            content.SetColumnSpan(note, 2);

            // Umbruchbreite an den sichtbaren Bereich binden (DPI-Skalierung, Größenänderung).
            scrollHost.Layout += delegate
            {
                Size wrap = new Size(Math.Max(300, scrollHost.ClientSize.Width - 28), 0);
                intro.MaximumSize = wrap;
                note.MaximumSize = wrap;
            };
            scrollHost.Controls.Add(content);

            Button save = MakeButton("Speichern", 130);
            save.Click += OnSave;
            Button cancel = MakeButton("Abbrechen", 130);
            cancel.DialogResult = DialogResult.Cancel;
            BuildShell(scrollHost, save, cancel);
            CancelButton = cancel;
            AcceptButton = save;

            if (existing != null)
            {
                _keyBox.Text = existing.SecretBase32;
                ShowParameters(existing);
            }

            _keyBox.TextChanged += OnKeyChanged;
            _showKey.CheckedChanged += OnShowKeyChanged;
            _algorithm.SelectedIndexChanged += OnValueChanged;
            _digits.ValueChanged += OnValueChanged;
            _period.ValueChanged += OnValueChanged;
        }

        public override bool CanCloseWithoutDataLoss { get { return !_changed; } }

        private static NumericUpDown MakeNumber(int minimum, int maximum, int value)
        {
            return new NumericUpDown { Minimum = minimum, Maximum = maximum, Value = value, Width = 110 };
        }

        private void ShowParameters(OtpConfiguration c)
        {
            _algorithm.SelectedIndex = Array.IndexOf(Algorithms, c.Algorithm);
            if (c.Digits < _digits.Minimum) _digits.Minimum = c.Digits;
            _digits.Value = c.Digits;
            _period.Value = c.Period;
        }

        private void OnValueChanged(object sender, EventArgs e)
        {
            if (!_loading) _changed = true;
        }

        private void OnKeyChanged(object sender, EventArgs e)
        {
            _changed = true;

            // Bei einer URI gelten deren Werte: anzeigen und gegen Bearbeitung sperren.
            bool isUri = OtpEngine.IsOtpAuthUri(_keyBox.Text);
            _algorithm.Enabled = _digits.Enabled = _period.Enabled = !isUri;
            if (!isUri) return;

            OtpConfiguration parsed;
            string error;
            if (!TryParse(out parsed, out error)) return;
            using (parsed)
            {
                _loading = true;
                try { ShowParameters(parsed); }
                finally { _loading = false; }
            }
        }

        private void OnShowKeyChanged(object sender, EventArgs e)
        {
            if (_showKey.Checked && !AppPolicy.Try(AppPolicyId.UnhidePasswords))
            {
                _showKey.Checked = false;
                return;
            }
            _keyBox.UseSystemPasswordChar = !_showKey.Checked;
        }

        private bool TryParse(out OtpConfiguration parsed, out string error)
        {
            return OtpEngine.TryParseSetupInput(_keyBox.Text, Algorithms[_algorithm.SelectedIndex],
                decimal.ToInt32(_digits.Value), decimal.ToInt32(_period.Value), out parsed, out error);
        }

        private void OnSave(object sender, EventArgs e)
        {
            OtpConfiguration parsed;
            string error;
            if (!TryParse(out parsed, out error))
            {
                MessageService.ShowWarning(error);
                _keyBox.Focus();
                return;
            }

            ResultConfiguration = parsed;
            DialogResult = DialogResult.OK;
        }
    }
}
