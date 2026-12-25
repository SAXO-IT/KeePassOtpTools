# KeePassOtpTools

TOTP-Werkzeuge für den Passwortmanager [KeePass 2.x](https://keepass.info/), für Windows und Linux.

- aktuellen TOTP-Code direkt aus dem Eintragsmenü kopieren oder groß mit Restlaufzeit anzeigen
- OTP-Key per Base32 oder `otpauth://`-URI einrichten
- OTP-Key als QR-Code anzeigen, um ihn auf ein Smartphone zu übertragen
- alte `otp`-Felder einer ganzen Datenbank in die nativen KeePass-Felder konvertieren

Gespeichert wird ausschließlich in den nativen KeePass-TOTP-Feldern. KeePass' eigener Platzhalter `{TIMEOTP}` liefert daher dieselben Codes, auch ohne Plugin.

*English: TOTP tools for KeePass 2.x on Windows and Linux. Copy or show codes, set up keys, display QR codes and migrate legacy `otp` fields to KeePass' native TOTP fields. The user interface is in German.*

## Voraussetzungen

| | Windows | Linux |
|---|---|---|
| KeePass | 2.57.1 oder neuer | 2.57.1 oder neuer |
| Laufzeit | .NET Framework 4.8 | Mono mit WinForms |
| Architektur | x86, x64, ARM64 | alle, für die es Mono gibt |

Unter Linux getestet mit den Originalpaketen dieser Distributionen:

| Distribution | KeePass | Mono |
|---|---|---|
| Fedora 44 | 2.62 | 6.14.1 |
| AlmaLinux 10 mit EPEL | 2.60 | 6.14.1 |
| AlmaLinux 9 mit EPEL | 2.57.1 | 6.12.0 |

## Installation

Die fertigen Dateien liegen unter [Releases](https://github.com/SAXO-IT/KeePassOtpTools/releases). KeePass vorher beenden.

### Windows

`KeePassOtpTools-<Version>-windows.zip` entpacken und den Ordner `KeePassOtpTools` nach `C:\Program Files\KeePass Password Safe 2\Plugins\` kopieren. `KeePassOtpTools.dll` und `QRCoder.dll` müssen im selben Ordner bleiben.

### Fedora und AlmaLinux

Das RPM setzt auf dem [KeePass-Paket von Fedora](https://packages.fedoraproject.org/pkgs/keepass/keepass/) auf und installiert es bei Bedarf mit:

```sh
sudo dnf install epel-release    # nur AlmaLinux
sudo dnf install ./keepass-otptools-<Version>-1.fc44.noarch.rpm
```

Für AlmaLinux 10 das Paket mit `el10` im Namen verwenden, für AlmaLinux 9 das mit `el9`.

### Andere Linux-Distributionen

```sh
tar xf KeePassOtpTools-<Version>-linux.tar.gz
cd KeePassOtpTools-<Version>-linux
sudo ./install.sh
```

Das Skript findet KeePass in `/usr/lib/keepass`, `/usr/lib/keepass2` und `/usr/share/keepass`. Für andere Orte, etwa die portable Version, das Verzeichnis angeben: `./install.sh ~/KeePass`. Entfernen mit `sudo ./install.sh --uninstall`.

## Bedienung

Die Befehle stehen im Menü **Eintrag** und im Kontextmenü eines Eintrags:

| Befehl | Funktion |
|---|---|
| **OTP-Code kopieren** | Kopiert den aktuellen Code. Es gelten die KeePass-Einstellungen zum Leeren der Zwischenablage. |
| **OTP-Code anzeigen** | Zeigt Code und Restlaufzeit, aktualisiert sich automatisch. |
| **OTP-Einstellungen → OTP-Key einrichten** | Nimmt einen Base32-Key oder eine `otpauth://totp/`-URI an. SHA-1, SHA-256 und SHA-512, 6 bis 8 Stellen, Zeitraum frei wählbar. |
| **OTP-Einstellungen → OTP-QR anzeigen** | Zeigt den QR-Code. Herausgeber und Konto lassen sich für die Beschriftung anpassen. |

### Alte otp-Felder konvertieren

**Extras → KeePassOtpTools → Alte otp-Felder der Datenbank konvertieren** liest folgende Formate im Feld `otp`:

- `otpauth://totp/…`-URIs, zum Beispiel aus KeePassXC
- das Format der Plugins KeeOtp und KeeOtp2 (`key=…&step=…&size=…&otpHashMode=…`)
- reine Base32-Keys

Vor dem Start zeigt das Plugin, welche Einträge es konvertieren kann und welche nicht. Jeder konvertierte Eintrag bekommt vorher einen Historien-Stand. Einträge mit HOTP, Steam Guard oder anderen Angaben, die KeePass nicht nativ abbilden kann, bleiben unverändert.

### Verwendete Felder

| Feld | Inhalt |
|---|---|
| `TimeOtp-Secret-Base32` | OTP-Key, geschützt gespeichert |
| `TimeOtp-Algorithm`, `TimeOtp-Length`, `TimeOtp-Period` | Algorithmus, Stellenzahl, Zeitraum |
| `OtpTools-Issuer`, `OtpTools-Account` | Beschriftung für den QR-Code, nur falls ausdrücklich angegeben |

## Sicherheit

- Wer den OTP-Key oder den QR-Code kennt, kann den zweiten Faktor nachbauen. Beides ist so vertraulich wie das Kennwort.
- Offene Dialoge des Plugins schließen sich, wenn KeePass die Datenbank automatisch sperrt. Nur ungespeicherte Änderungen halten die Sperre auf, wie bei den KeePass-eigenen Dialogen.
- Die KeePass-Richtlinien „Unhide Passwords“ (Key und QR-Code anzeigen) und „Copy“ (Code kopieren) werden beachtet.
- Liegen Kennwort und OTP-Key in derselben Datenbank, schützt der zweite Faktor nicht mehr, sobald jemand die geöffnete Datenbank in die Hände bekommt.

## Selbst bauen

### Windows

Benötigt wird das .NET SDK ab Version 8.

```powershell
.\build.ps1 -Test
.\build.ps1 -KeePassDir "D:\Tools\KeePass"
```

Ergebnis: `dist\windows\KeePassOtpTools\`. Die DLL läuft in der KeePass-Version, gegen die sie gebaut wurde, und in allen neueren. Die Release-Dateien werden deshalb gegen 2.57.1 gebaut.

### Linux

```sh
sudo dnf install keepass mono-devel mono-winforms unzip
./build-linux.sh --test
```

Ergebnis: `dist/linux/`. Die Spec-Datei für das RPM liegt unter `packaging/fedora/`.

### Neue Version veröffentlichen

1. Versionsnummer anpassen in `src/KeePassOtpTools/Properties/AssemblyInfo.cs`, `packaging/fedora/keepass-otptools.spec` und `CHANGELOG.md`.
2. Auf GitHub unter **Releases → Draft a new release** den Tag anlegen, zum Beispiel `v1.0.1`, und veröffentlichen. GitHub Actions baut und testet unter Windows, Fedora und AlmaLinux und hängt danach alle Pakete, die Prüfsummen und den Abschnitt aus dem Changelog an. Wird stattdessen nur ein Tag übertragen, entsteht ein Release-Entwurf.
3. `VersionInfo.txt` anpassen, sobald die Dateien online sind. Diese Datei liest die Update-Prüfung von KeePass.

## Lizenz

Copyright © 2026 Stefan Hartung. [GNU GPL Version 3 oder später](LICENSE.txt). Hinweise zu QRCoder und KeePass stehen in [NOTICE.txt](NOTICE.txt).

KeePassOtpTools ist ein eigenständiges Plugin und kein offizielles Produkt des KeePass-Projekts. „QR Code“ ist eine eingetragene Marke der DENSO WAVE INCORPORATED.
