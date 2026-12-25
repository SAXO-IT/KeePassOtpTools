#!/bin/sh
# Installiert KeePassOtpTools in ein vorhandenes KeePass 2.x unter Linux (Mono).
#
#   sudo ./install.sh [KeePass-Verzeichnis]
#   sudo ./install.sh --uninstall [KeePass-Verzeichnis]
#
# Unter Fedora ist das RPM-Paket der bessere Weg.
set -eu

here=$(cd "$(dirname "$0")" && pwd)
uninstall=0
if [ "${1:-}" = "--uninstall" ]; then uninstall=1; shift; fi

keepass_dir=${1:-}
if [ -z "$keepass_dir" ]; then
    # Fedora, Debian/Ubuntu, Arch
    for dir in /usr/lib/keepass /usr/lib/keepass2 /usr/share/keepass; do
        if [ -f "$dir/KeePass.exe" ]; then keepass_dir=$dir; break; fi
    done
fi
if [ ! -f "$keepass_dir/KeePass.exe" ]; then
    echo "KeePass.exe nicht gefunden. Bitte das KeePass-Verzeichnis angeben." >&2
    exit 1
fi

target="$keepass_dir/Plugins/KeePassOtpTools"
if [ "$uninstall" = 1 ]; then
    for file in KeePassOtpTools.dll QRCoder.dll LICENSE.txt NOTICE.txt; do rm -f "$target/$file"; done
    if [ -d "$target" ]; then rmdir "$target"; fi
    echo "Entfernt: $target"
    exit 0
fi

install -d "$target"
install -m 0644 "$here/KeePassOtpTools/KeePassOtpTools.dll" "$here/KeePassOtpTools/QRCoder.dll" \
    "$here/KeePassOtpTools/LICENSE.txt" "$here/KeePassOtpTools/NOTICE.txt" "$target/"
echo "Installiert: $target"
echo "Bitte KeePass neu starten."
