// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using KeePass.UI;
using QRCoder;

namespace KeePassOtpTools
{
    internal sealed class OtpQrForm : OtpDialogForm
    {
        private readonly PictureBox _picture;
        private readonly TextBox _issuerBox;
        private readonly TextBox _accountBox;
        private readonly Label _statusLabel;
        private readonly Button _saveButton;
        private readonly OtpConfiguration _configuration;
        private readonly string _initialIssuer;
        private readonly string _initialAccount;

        public string Issuer { get { return _issuerBox.Text.Trim(); } }
        public string Account { get { return _accountBox.Text.Trim(); } }
        public bool IssuerChanged { get { return Issuer != _initialIssuer; } }
        public bool AccountChanged { get { return Account != _initialAccount; } }

        public OtpQrForm(string entryTitle, OtpConfiguration configuration, string issuer, string account)
            : base(string.IsNullOrWhiteSpace(entryTitle) ? "OTP-QR anzeigen" : "OTP-QR – " + entryTitle,
                new Size(820, 900), new Size(700, 700))
        {
            if (configuration == null) throw new ArgumentNullException("configuration");
            _configuration = configuration.Clone();
            _initialIssuer = (issuer ?? string.Empty).Trim();
            _initialAccount = (account ?? string.Empty).Trim();

            Panel scrollHost = MakeScrollHost();
            TableLayoutPanel content = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 4,
                Margin = Padding.Empty,
                Padding = new Padding(0, 0, 8, 12)
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < content.RowCount; ++i)
                content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label title = new Label
            {
                Text = "OTP-Aktivierungs-Code:",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 12)
            };
            FontUtil.AssignDefaultBold(title);

            _picture = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Size = new Size(450, 450),
                Anchor = AnchorStyles.None,
                Margin = new Padding(0, 0, 0, 14)
            };

            GroupBox metadata = new GroupBox
            {
                Text = "QR-Code-Daten",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(14),
                Margin = new Padding(0, 0, 0, 12)
            };
            TableLayoutPanel fields = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 4,
                Margin = Padding.Empty
            };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170F));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < fields.RowCount; ++i)
                fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            TextBox keyBox = new TextBox
            {
                Text = _configuration.SecretBase32,
                ReadOnly = true,
                BackColor = SystemColors.Window
            };
            FontUtil.AssignDefaultMono(keyBox, true);
            _issuerBox = new TextBox { Text = _initialIssuer };
            _accountBox = new TextBox { Text = _initialAccount };

            AddField(fields, 0, "OTP-Key:", keyBox);
            AddField(fields, 1, "Herausgeber:", _issuerBox);
            AddField(fields, 2, "Konto / Benutzer:", _accountBox);

            Label setupHint = new Label
            {
                Text = "Key, Algorithmus, Stellenzahl und Zeitraum werden unter „OTP-Key einrichten“ verwaltet.",
                AutoSize = true,
                Dock = DockStyle.Fill,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 8, 0, 2)
            };
            fields.Controls.Add(setupHint, 1, 3);
            metadata.Controls.Add(fields);

            _statusLabel = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 8)
            };

            scrollHost.Layout += delegate
            {
                int width = scrollHost.ClientSize.Width;
                setupHint.MaximumSize = new Size(Math.Max(280, width - 220), 0);
                _statusLabel.MaximumSize = new Size(Math.Max(300, width - 28), 0);
            };

            content.Controls.Add(title, 0, 0);
            content.Controls.Add(_picture, 0, 1);
            content.Controls.Add(metadata, 0, 2);
            content.Controls.Add(_statusLabel, 0, 3);
            scrollHost.Controls.Add(content);

            _saveButton = MakeButton("Änderungen speichern", 150);
            _saveButton.DialogResult = DialogResult.OK;
            Button close = MakeButton("Schließen", 150);
            close.DialogResult = DialogResult.Cancel;
            BuildShell(scrollHost, _saveButton, close);
            CancelButton = close;
            ActiveControl = _issuerBox;

            _issuerBox.TextChanged += delegate { RefreshQr(); };
            _accountBox.TextChanged += delegate { RefreshQr(); };
            RefreshQr();
        }

        public override bool CanCloseWithoutDataLoss
        {
            get { return !IssuerChanged && !AccountChanged; }
        }

        private static void AddField(TableLayoutPanel panel, int row, string caption, TextBox box)
        {
            box.Dock = DockStyle.Top;
            box.Margin = new Padding(0, 4, 0, 8);
            panel.Controls.Add(MakeFieldLabel(caption), 0, row);
            panel.Controls.Add(box, 1, row);
        }

        private void RefreshQr()
        {
            string error = null;
            Image image = null;
            if (Issuer.Length == 0) error = "Bitte einen Herausgeber angeben.";
            else if (Account.Length == 0) error = "Bitte ein Konto oder einen Benutzernamen angeben.";
            else
            {
                try { image = CreateQrBitmap(OtpEngine.BuildActivationUri(_configuration, Issuer, Account)); }
                catch (QRCoder.Exceptions.DataTooLongException)
                {
                    error = "Herausgeber und Konto sind zu lang für einen QR-Code.";
                }
            }

            Image old = _picture.Image;
            _picture.Image = image;
            if (old != null) old.Dispose();

            _statusLabel.Text = error ?? "Der QR-Code wird bei Änderungen von Herausgeber oder Konto automatisch aktualisiert.";
            _statusLabel.ForeColor = (error != null) ? Color.Firebrick : SystemColors.GrayText;
            _saveButton.Enabled = error == null && !CanCloseWithoutDataLoss;
        }

        private static Image CreateQrBitmap(string activationUri)
        {
            using (QRCodeGenerator generator = new QRCodeGenerator())
            using (QRCodeData data = generator.CreateQrCode(activationUri, QRCodeGenerator.ECCLevel.M))
            using (PngByteQRCode qr = new PngByteQRCode(data))
            using (MemoryStream stream = new MemoryStream(qr.GetGraphic(14), false))
            using (Image temp = Image.FromStream(stream))
                return new Bitmap(temp);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Image image = _picture.Image;
                _picture.Image = null;
                if (image != null) image.Dispose();
                _configuration.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
