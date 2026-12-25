// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using KeePass.App;
using KeePass.Forms;
using KeePass.Plugins;
using KeePass.Util;
using KeePass.Util.Spr;
using KeePassLib;
using KeePassLib.Utility;

namespace KeePassOtpTools
{
    /// <summary>
    /// TOTP-Funktionen direkt im Eintragsmenü sowie die datenbankweite Konvertierung
    /// alter otp-Felder. Läuft unter Windows und Mono/Linux ab KeePass 2.57.1. Neuere
    /// KeePass-Schnittstellen deshalb nur nach Anhebung der Mindestversion verwenden.
    /// </summary>
    public sealed class KeePassOtpToolsExt : Plugin
    {
        private const string PluginName = "KeePassOtpTools";
        private const int MaxReportedEntries = 10;

        private readonly List<EntryMenu> _entryMenus = new List<EntryMenu>();
        private IPluginHost _host;
        private MenuIcons _icons;
        private ToolStripMenuItem _mainItem;
        private ToolStripMenuItem _convertItem;

        public override Image SmallIcon
        {
            get { return (_icons != null) ? _icons.Setup : null; }
        }

        public override string UpdateUrl
        {
            get { return "https://raw.githubusercontent.com/SAXO-IT/KeePassOtpTools/main/VersionInfo.txt"; }
        }

        public override bool Initialize(IPluginHost host)
        {
            if (host == null) return false;
            _host = host;
            _icons = new MenuIcons();
            PluginDependencyResolver.Install();
            Application.Idle += OnFirstIdle;
            return true;
        }

        public override void Terminate()
        {
            Application.Idle -= OnFirstIdle;
            PluginDependencyResolver.Uninstall();

            foreach (EntryMenu menu in _entryMenus) menu.Detach();
            _entryMenus.Clear();
            if (_mainItem != null) _mainItem.Image = null;
            if (_convertItem != null) _convertItem.Image = null;
            _mainItem = null;
            _convertItem = null;

            if (_icons != null) _icons.Dispose();
            _icons = null;
            _host = null;
        }

        // KeePass ruft diese Methode für das Eintragsmenü zweimal auf und erwartet
        // jedes Mal ein neues Objekt.
        public override ToolStripMenuItem GetMenuItem(PluginMenuType t)
        {
            if (t == PluginMenuType.Main)
            {
                _convertItem = new ToolStripMenuItem("Alte otp-Felder der Datenbank konvertieren...",
                    _icons.Convert, OnConvertLegacyOtp);
                _mainItem = new ToolStripMenuItem(PluginName, _icons.Settings);
                _mainItem.DropDownItems.Add(_convertItem);
                _mainItem.DropDownOpening += delegate { _convertItem.Enabled = _host.Database.IsOpen; };
                return _mainItem;
            }

            if (t == PluginMenuType.Entry)
            {
                EntryMenu menu = new EntryMenu(_icons, OnCopyCode, OnShowCode, OnSetup, OnShowQr, UpdateMenuState);
                _entryMenus.Add(menu);
                return menu.Anchor;
            }

            return null;
        }

        /// <summary>
        /// KeePass hängt die Menüpunkte erst nach GetMenuItem ein. Die Geschwister werden
        /// deshalb beim ersten Leerlauf ergänzt; danach ist kein Idle-Ereignis mehr nötig.
        /// </summary>
        private void OnFirstIdle(object sender, EventArgs e)
        {
            bool complete = _entryMenus.Count > 0;
            foreach (EntryMenu menu in _entryMenus) complete &= menu.TryAttach();
            if (complete) Application.Idle -= OnFirstIdle;
        }

        private void UpdateMenuState(EntryMenu menu)
        {
            PwEntry entry = GetSingleSelectedEntry();
            menu.SetState(entry != null, OtpEngine.HasOtpData(entry));
        }

        // ----- Befehle -----------------------------------------------------------

        private void OnCopyCode(object sender, EventArgs e)
        {
            Run("Der OTP-Code konnte nicht kopiert werden.", delegate(PwEntry entry, PwDatabase database)
            {
                using (OtpConfiguration configuration = ReadOrWarn(entry))
                {
                    if (configuration == null || !AppPolicy.Try(AppPolicyId.CopyToClipboard)) return;

                    // Wie KeePass' eigenes "TOTP kopieren": beachtet auch die Optionen zum
                    // Minimieren bzw. In-den-Hintergrund-Legen nach dem Kopieren.
                    MainForm window = _host.MainWindow;
                    ReportCopy(ClipboardUtil.CopyAndMinimize(OtpEngine.Generate(configuration, DateTime.UtcNow),
                        true, window, entry, database));
                }
            });
        }

        private void OnShowCode(object sender, EventArgs e)
        {
            Run("Der OTP-Code konnte nicht angezeigt werden.", delegate(PwEntry entry, PwDatabase database)
            {
                using (OtpConfiguration configuration = ReadOrWarn(entry))
                {
                    if (configuration == null) return;
                    Action<string> copy = delegate(string code)
                    {
                        if (AppPolicy.Try(AppPolicyId.CopyToClipboard))
                            ReportCopy(ClipboardUtil.Copy(code, false, true, entry, database, _host.MainWindow.Handle));
                    };
                    using (OtpCodeForm form = new OtpCodeForm(GetTitle(entry), configuration, copy))
                        form.ShowDialog(_host.MainWindow);
                }
            });
        }

        private void OnSetup(object sender, EventArgs e)
        {
            Run("Die OTP-Einstellungen konnten nicht gespeichert werden.", delegate(PwEntry entry, PwDatabase database)
            {
                OtpConfiguration existing = OtpEngine.HasOtpData(entry) ? ReadOrWarn(entry) : null;
                using (existing)
                using (OtpSetupForm form = new OtpSetupForm(GetTitle(entry), existing))
                {
                    if (form.ShowDialog(_host.MainWindow) != DialogResult.OK) return;
                    using (OtpConfiguration result = form.ResultConfiguration)
                        if (OtpEngine.SaveNative(entry, database, result)) RefreshMainWindow();
                }
            });
        }

        private void OnShowQr(object sender, EventArgs e)
        {
            Run("Der OTP-QR-Code konnte nicht angezeigt werden.", delegate(PwEntry entry, PwDatabase database)
            {
                using (OtpConfiguration configuration = ReadOrWarn(entry))
                {
                    // Der QR-Code enthält das Secret im Klartext.
                    if (configuration == null || !AppPolicy.Try(AppPolicyId.UnhidePasswords)) return;

                    string title = Resolve(entry, database, PwDefs.TitleField);
                    string user = Resolve(entry, database, PwDefs.UserNameField);
                    string issuer = configuration.Issuer ?? FirstFilled(title, "KeePass");
                    string account = configuration.Account ?? FirstFilled(user, title, "Konto");

                    using (OtpQrForm form = new OtpQrForm(GetTitle(entry), configuration, issuer, account))
                    {
                        if (form.ShowDialog(_host.MainWindow) != DialogResult.OK) return;

                        // Vom Titel bzw. Benutzernamen abgeleitete Vorgaben nicht festschreiben.
                        if (OtpEngine.SaveLabels(entry, database,
                            form.IssuerChanged ? form.Issuer : configuration.Issuer,
                            form.AccountChanged ? form.Account : configuration.Account)) RefreshMainWindow();
                    }
                }
            });
        }

        private void OnConvertLegacyOtp(object sender, EventArgs e)
        {
            PwDatabase database = _host.Database;
            if (!database.IsOpen) return;

            List<KeyValuePair<PwEntry, OtpConfiguration>> candidates = new List<KeyValuePair<PwEntry, OtpConfiguration>>();
            try
            {
                List<string> rejected = new List<string>();
                int alreadyNative = 0;
                foreach (PwEntry entry in database.RootGroup.GetEntries(true))
                {
                    if (!OtpEngine.HasLegacyOtp(entry)) continue;
                    if (OtpEngine.HasNativeOtp(entry)) { ++alreadyNative; continue; }

                    OtpConfiguration configuration;
                    string error;
                    if (OtpEngine.TryReadLegacy(entry, out configuration, out error))
                        candidates.Add(new KeyValuePair<PwEntry, OtpConfiguration>(entry, configuration));
                    else rejected.Add(GetTitle(entry) + ": " + error);
                }

                int total = candidates.Count + alreadyNative + rejected.Count;
                if (total == 0)
                {
                    MessageService.ShowInfoEx(PluginName, "In dieser Datenbank wurden keine alten 'otp'-Felder gefunden.");
                    return;
                }

                string summary = "Gefundene alte 'otp'-Felder: " + total + MessageService.NewLine +
                    "Konvertierbar: " + candidates.Count + MessageService.NewLine +
                    "Bereits native OTP-Felder vorhanden: " + alreadyNative + MessageService.NewLine +
                    "Nicht konvertierbar: " + rejected.Count + FormatRejected(rejected);

                if (candidates.Count == 0)
                {
                    MessageService.ShowInfoEx(PluginName, summary);
                    return;
                }

                if (!MessageService.AskYesNo(summary + MessageService.NewParagraph +
                    "Bei der Konvertierung werden die nativen KeePass-Felder angelegt und das alte Feld 'otp' " +
                    "aus dem jeweiligen Eintrag entfernt. Vor jeder Änderung wird ein Historien-Stand angelegt. " +
                    "Nicht konvertierbare Einträge bleiben unverändert." + MessageService.NewParagraph +
                    "Konvertierung jetzt starten?", PluginName, false, MessageBoxIcon.Warning)) return;

                int converted = 0;
                List<string> failed = new List<string>();
                foreach (KeyValuePair<PwEntry, OtpConfiguration> candidate in candidates)
                {
                    try
                    {
                        OtpEngine.ConvertLegacyToNative(candidate.Key, database, candidate.Value);
                        ++converted;
                    }
                    catch (Exception ex) { failed.Add(GetTitle(candidate.Key) + ": " + ex.Message); }
                }

                if (converted > 0) RefreshMainWindow();
                MessageService.ShowInfoEx(PluginName, "Konvertierung abgeschlossen." + MessageService.NewParagraph +
                    "Erfolgreich konvertiert: " + converted + MessageService.NewLine +
                    "Unverändert (bereits nativ): " + alreadyNative + MessageService.NewLine +
                    "Unverändert (nicht konvertierbar): " + rejected.Count + MessageService.NewLine +
                    "Fehlgeschlagen: " + failed.Count + FormatRejected(failed));
            }
            catch (Exception ex)
            {
                MessageService.ShowWarning("Die OTP-Konvertierung ist fehlgeschlagen.", ex);
            }
            finally
            {
                foreach (KeyValuePair<PwEntry, OtpConfiguration> candidate in candidates) candidate.Value.Dispose();
            }
        }

        // ----- Hilfsfunktionen ---------------------------------------------------

        /// <summary>
        /// Gemeinsamer Rahmen der Eintragsbefehle. Meldungen laufen über den KeePass-eigenen
        /// MessageService, damit die automatische Sperre offene Meldungen erkennt.
        /// </summary>
        private void Run(string failure, Action<PwEntry, PwDatabase> command)
        {
            PwEntry entry = GetSingleSelectedEntry();
            if (entry == null)
            {
                MessageService.ShowInfoEx(PluginName, "Bitte genau einen KeePass-Eintrag auswählen.");
                return;
            }

            try { command(entry, _host.Database); }
            catch (FileNotFoundException ex)
            {
                MessageService.ShowWarning(failure, "Eine Datei des Plugins fehlt: " + ex.Message,
                    "Plugin-Verzeichnis: " + PluginDependencyResolver.PluginDirectory);
            }
            catch (Exception ex) { MessageService.ShowWarning(failure, ex); }
        }

        private PwEntry GetSingleSelectedEntry()
        {
            if (_host.MainWindow.GetSelectedEntriesCount() != 1) return null; // 0, wenn keine Datenbank offen ist
            return _host.MainWindow.GetSelectedEntries()[0];
        }

        private static OtpConfiguration ReadOrWarn(PwEntry entry)
        {
            OtpConfiguration configuration;
            string error;
            if (OtpEngine.TryRead(entry, out configuration, out error)) return configuration;
            MessageService.ShowInfoEx(PluginName, error);
            return null;
        }

        private void ReportCopy(bool copied)
        {
            if (copied) _host.MainWindow.StartClipboardCountdown();
            else MessageService.ShowWarning("Der OTP-Code konnte nicht in die Zwischenablage kopiert werden.");
        }

        private void RefreshMainWindow()
        {
            _host.MainWindow.RefreshEntriesList();
            _host.MainWindow.UpdateUI(false, null, false, null, false, null, true);
        }

        private static string GetTitle(PwEntry entry)
        {
            return entry.Strings.ReadSafe(PwDefs.TitleField);
        }

        /// <summary>Löst Feldreferenzen wie {REF:U@I:...} auf, bevor sie in den QR-Code gelangen.</summary>
        private static string Resolve(PwEntry entry, PwDatabase database, string field)
        {
            return SprEngine.Compile(entry.Strings.ReadSafe(field),
                new SprContext(entry, database, SprCompileFlags.Deref));
        }

        private static string FirstFilled(params string[] values)
        {
            foreach (string value in values)
                if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
            return string.Empty;
        }

        private static string FormatRejected(List<string> lines)
        {
            if (lines.Count == 0) return string.Empty;
            StringBuilder sb = new StringBuilder();
            sb.Append(MessageService.NewLine);
            for (int i = 0; i < lines.Count && i < MaxReportedEntries; ++i)
                sb.Append(MessageService.NewLine).Append("• ").Append(lines[i]);
            if (lines.Count > MaxReportedEntries)
                sb.Append(MessageService.NewLine).Append("… und ").Append(lines.Count - MaxReportedEntries).Append(" weitere");
            return sb.ToString();
        }
    }
}
