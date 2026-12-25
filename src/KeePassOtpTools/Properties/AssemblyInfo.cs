// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Reflection;
using System.Runtime.InteropServices;

// Wichtig: KeePass erkennt Plugins am Produktnamen "KeePass Plugin". Der Titel ist der
// Schluessel fuer die Update-Pruefung und muss mit VersionInfo.txt uebereinstimmen.
[assembly: AssemblyTitle("KeePassOtpTools")]
[assembly: AssemblyProduct("KeePass Plugin")]
[assembly: AssemblyDescription("TOTP-Codes kopieren und anzeigen, OTP-Keys einrichten, QR-Codes anzeigen und alte otp-Felder konvertieren.")]
[assembly: AssemblyCompany("Stefan Hartung")]
[assembly: AssemblyCopyright("Copyright © 2026 Stefan Hartung")]
[assembly: AssemblyMetadata("License", "GPL-3.0-or-later")]
[assembly: ComVisible(false)]

[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
