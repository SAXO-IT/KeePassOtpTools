%global plugin      KeePassOtpTools
%global qr_version  1.6.0
%global plugin_dir  %{_prefix}/lib/keepass/Plugins

# Reines .NET-Paket: keine Debug-Symbole, QRCoder ist nur intern gebuendelt.
%global debug_package %{nil}
%global __provides_exclude ^mono\\(QRCoder\\)
%global __requires_exclude ^mono\\((QRCoder|KeePass)\\)

Name:           keepass-otptools
Version:        1.0.0
Release:        1%{?dist}
Summary:        TOTP tools for the KeePass password manager
Summary(de):    TOTP-Werkzeuge für den Passwortmanager KeePass

License:        GPL-3.0-or-later AND MIT
URL:            https://github.com/SAXO-IT/%{plugin}
Source0:        %{url}/archive/v%{version}/%{plugin}-%{version}.tar.gz
Source1:        https://api.nuget.org/v3-flatcontainer/qrcoder/%{qr_version}/qrcoder.%{qr_version}.nupkg

BuildArch:      noarch
ExclusiveArch:  %{mono_arches} noarch

BuildRequires:  keepass >= 2.57.1
BuildRequires:  mono-devel
BuildRequires:  mono-winforms
BuildRequires:  unzip
Requires:       keepass >= 2.57.1
Provides:       bundled(QRCoder) = %{qr_version}

%description
KeePassOtpTools adds TOTP commands to the KeePass entry menu: copy and show
the current code, set up a key, show it as a QR code, and convert legacy "otp"
fields of a whole database to the native KeePass TOTP fields.

%description -l de
KeePassOtpTools ergänzt das Eintragsmenü von KeePass um TOTP-Befehle: aktuellen
Code kopieren und anzeigen, Key einrichten, als QR-Code anzeigen sowie alte
otp-Felder einer Datenbank in die nativen KeePass-TOTP-Felder konvertieren.

%prep
%autosetup -n %{plugin}-%{version}

%build
QRCODER_NUPKG=%{SOURCE1} sh ./build-linux.sh --test %{_prefix}/lib/keepass

%install
install -d %{buildroot}%{plugin_dir}/%{plugin}
install -p -m 0644 dist/linux/%{plugin}/KeePassOtpTools.dll dist/linux/%{plugin}/QRCoder.dll \
    %{buildroot}%{plugin_dir}/%{plugin}/

%files
%license LICENSE.txt NOTICE.txt
%doc README.md CHANGELOG.md
# Das KeePass-Paket legt das Verzeichnis Plugins nicht an.
%dir %{plugin_dir}
%{plugin_dir}/%{plugin}

%changelog
* Fri Dec 25 2026 Stefan Hartung - 1.0.0-1
- Erstes Fedora-Paket
