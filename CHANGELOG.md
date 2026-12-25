# Changelog

## 1.0.0

Erste öffentliche Version. Geprüft mit KeePass 2.62, lauffähig ab KeePass 2.57.1.
Die folgenden Punkte beziehen sich auf die interne Vorversion.

### Neu

- Linux-Unterstützung mit RPM-Paketen für Fedora und AlmaLinux 9 und 10 sowie einem Installationsskript für andere Distributionen
- läuft jetzt auch in KeePass für x86 und ARM64 (bisher nur x64)
- Update-Prüfung über KeePass (**Extras → Nach Updates suchen**)
- Beim Einrichten per URI zeigt der Dialog die übernommenen Werte sofort an
- Einträge ab 1 Stelle und Zeiträume bis 86.400 Sekunden, soweit KeePass sie unterstützt

### Sicherheit

- Die automatische Sperre schloss die Datenbank, ließ aber geöffnete Plugin-Dialoge mit OTP-Key und QR-Code sichtbar stehen. Die Dialoge schließen sich jetzt mit.
- Der KeePass-Schutz gegen Bildschirmaufnahmen gilt jetzt auch für die Plugin-Dialoge.
- Key und QR-Code werden nicht angezeigt, wenn die Richtlinie „Unhide Passwords“ es verbietet.
- OTP-Secrets werden nicht mehr laufend im Leerlauf entschlüsselt, sondern nur noch bei Bedarf, und danach aus dem Speicher gelöscht, soweit .NET das zulässt.

### Behoben

- Die Konvertierung machte aus HOTP-, Steam- und MD5-Einträgen still SHA-1-TOTP-Einträge mit falschen Codes und entfernte das Original aus dem Eintrag. Solche Einträge bleiben jetzt unverändert und werden aufgelistet.
- Bei KeeOtp-Einträgen wurden `otpHashMode` (SHA-256/SHA-512) und `encoding` ignoriert. Dadurch entstanden falsche Codes.
- Ungültige Angaben zu Stellenzahl, Zeitraum oder Algorithmus wurden still durch Standardwerte ersetzt. Jetzt erscheint eine Meldung.
- Im Hauptmenü **Eintrag** fehlten zwei der drei Befehle, der dritte war dauerhaft ausgegraut.
- Bei mehreren Secret-Feldern im selben Eintrag wird jetzt dasselbe verwendet wie bei `{TIMEOTP}`.
- Speichern ohne Änderung erzeugt keinen Historien-Stand mehr und markiert die Datenbank nicht als geändert.
- Eintragstitel und Benutzername werden nicht mehr ungefragt als Herausgeber und Konto gespeichert.
- Feldreferenzen (`{REF:…}`) in Titel und Benutzername werden für den QR-Code aufgelöst.
- Keine doppelte Fehlermeldung mehr, wenn eine Richtlinie das Kopieren verbietet.

### Geändert

- Der Menüeintrag unter **Extras** heißt jetzt „KeePassOtpTools“. Die Namensregeln von KeePass erlauben „KeePass“ als einzelnes Wort in Plugin-Namen nicht.
- **OTP-Code kopieren** beachtet die KeePass-Optionen zum Minimieren nach dem Kopieren.
- Menüsymbole werden passend zur DPI-Skalierung gezeichnet.
- Dialoge passen sich an kleine Bildschirme an.

## Interne Vorversion

Nicht veröffentlicht. Für KeePass 2.61 unter Windows x64.
