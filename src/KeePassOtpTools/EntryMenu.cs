// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace KeePassOtpTools
{
    internal sealed class MenuIcons : IDisposable
    {
        public readonly Image Copy = MenuIconFactory.CreateClipboardIcon();
        public readonly Image Show = MenuIconFactory.CreateCodeIcon();
        public readonly Image Settings = MenuIconFactory.CreateSettingsIcon();
        public readonly Image Setup = MenuIconFactory.CreateKeyIcon();
        public readonly Image Qr = MenuIconFactory.CreateQrIcon();
        public readonly Image Convert = MenuIconFactory.CreateConvertIcon();

        public void Dispose()
        {
            foreach (Image image in new[] { Copy, Show, Settings, Setup, Qr, Convert }) image.Dispose();
        }
    }

    /// <summary>
    /// Ein Satz OTP-Menüpunkte. KeePass fragt das Eintragsmenü zweimal ab (Hauptmenü
    /// "Eintrag" und Kontextmenü), deshalb gibt es pro Menü eine eigene Instanz.
    /// KeePass fügt nur den Anker "OTP-Code kopieren" ein, die beiden Geschwister
    /// ergänzt diese Klasse. Der Zustand wird erst beim Öffnen des Menüs bestimmt.
    /// </summary>
    internal sealed class EntryMenu
    {
        private readonly ToolStripMenuItem _copy;
        private readonly ToolStripMenuItem _show;
        private readonly ToolStripMenuItem _settings;
        private readonly ToolStripMenuItem _setup;
        private readonly ToolStripMenuItem _qr;
        private readonly Action<EntryMenu> _updateState;
        private ToolStripDropDown _owner;

        public ToolStripMenuItem Anchor { get { return _copy; } }

        public EntryMenu(MenuIcons icons, EventHandler copy, EventHandler show, EventHandler setup,
            EventHandler qr, Action<EntryMenu> updateState)
        {
            _updateState = updateState;
            _copy = new ToolStripMenuItem("OTP-Code kopieren", icons.Copy, copy);
            _show = new ToolStripMenuItem("OTP-Code anzeigen", icons.Show, show);
            _setup = new ToolStripMenuItem("OTP-Key einrichten...", icons.Setup, setup);
            _qr = new ToolStripMenuItem("OTP-QR anzeigen...", icons.Qr, qr);
            _settings = new ToolStripMenuItem("OTP-Einstellungen", icons.Settings);
            _settings.DropDownItems.Add(_setup);
            _settings.DropDownItems.Add(_qr);
        }

        /// <summary>Ergänzt die Geschwistereinträge, sobald KeePass den Anker eingefügt hat.</summary>
        public bool TryAttach()
        {
            if (_owner != null) return true;
            ToolStripDropDown owner = _copy.Owner as ToolStripDropDown;
            if (owner == null) return false;

            int index = owner.Items.IndexOf(_copy);
            owner.Items.Insert(index + 1, _show);
            owner.Items.Insert(index + 2, _settings);
            owner.Opening += OnOpening;
            _owner = owner;
            return true;
        }

        public void Detach()
        {
            if (_owner != null)
            {
                _owner.Opening -= OnOpening;
                _owner.Items.Remove(_show);
                _owner.Items.Remove(_settings);
                _owner = null;
            }
            foreach (ToolStripMenuItem item in new[] { _copy, _show, _settings, _setup, _qr }) item.Image = null;
            _show.Dispose();
            _settings.Dispose();
        }

        public void SetState(bool singleEntry, bool hasOtpData)
        {
            _copy.Enabled = _show.Enabled = _qr.Enabled = hasOtpData;
            _settings.Enabled = _setup.Enabled = singleEntry;
        }

        private void OnOpening(object sender, CancelEventArgs e)
        {
            _updateState(this);
        }
    }
}
