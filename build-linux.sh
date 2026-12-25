#!/bin/sh
# Baut KeePassOtpTools mit dem Mono-Compiler gegen das installierte KeePass.
#
#   ./build-linux.sh [--test] [KeePass-Verzeichnis]
#
# Ohne Angabe wird KeePass in den ueblichen Verzeichnissen gesucht.
# QRCODER_NUPKG=/pfad/qrcoder.1.6.0.nupkg verhindert den Download (z. B. im RPM-Build).
set -eu

root=$(cd "$(dirname "$0")" && pwd)
qr_version=1.6.0
qr_sha256=d84bffe9decf1fa2b8755610407959f998209029c3b6b95a1b282ceb9983a36f

run_tests=0
if [ "${1:-}" = "--test" ]; then run_tests=1; shift; fi

keepass_dir=${1:-}
if [ -z "$keepass_dir" ]; then
    for dir in /usr/lib/keepass /usr/lib/keepass2 /usr/share/keepass; do
        if [ -f "$dir/KeePass.exe" ]; then keepass_dir=$dir; break; fi
    done
fi
if [ ! -f "$keepass_dir/KeePass.exe" ]; then
    echo "KeePass.exe nicht gefunden. Bitte das KeePass-Verzeichnis angeben." >&2
    exit 1
fi
for tool in mcs unzip sha256sum; do
    command -v "$tool" >/dev/null || { echo "'$tool' fehlt. Fedora: sudo dnf install mono-devel mono-winforms unzip" >&2; exit 1; }
done

work="$root/artifacts/linux"
dist="$root/dist/linux/KeePassOtpTools"
mkdir -p "$work" "$dist"

nupkg=${QRCODER_NUPKG:-$work/qrcoder.$qr_version.nupkg}
if [ ! -f "$nupkg" ]; then
    curl -fsSL -o "$nupkg" "https://api.nuget.org/v3-flatcontainer/qrcoder/$qr_version/qrcoder.$qr_version.nupkg"
fi
echo "$qr_sha256  $nupkg" | sha256sum -c --quiet -
unzip -qojd "$dist" "$nupkg" lib/net40/QRCoder.dll
chmod 644 "$dist/QRCoder.dll"

echo "Baue gegen $keepass_dir/KeePass.exe"
src="$root/src/KeePassOtpTools"
mcs -nologo -langversion:7.2 -optimize+ -debug- -warnaserror+ -target:library \
    -out:"$dist/KeePassOtpTools.dll" \
    -r:"$keepass_dir/KeePass.exe" -r:"$dist/QRCoder.dll" \
    -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll \
    "$src"/*.cs "$src"/Properties/AssemblyInfo.cs
cp "$root/LICENSE.txt" "$root/NOTICE.txt" "$dist/"
cp "$root/packaging/linux/install.sh" "$root/dist/linux/"

if [ "$run_tests" = 1 ]; then
    mkdir -p "$work/tests"
    cp "$keepass_dir/KeePass.exe" "$work/tests/"
    mcs -nologo -langversion:7.2 -warnaserror+ -out:"$work/tests/KeePassOtpTools.Tests.exe" \
        -r:"$work/tests/KeePass.exe" -r:System.dll -r:System.Core.dll \
        "$root"/tests/KeePassOtpTools.Tests/*.cs "$src/OtpEngine.cs" "$src/OtpConfiguration.cs"
    mono "$work/tests/KeePassOtpTools.Tests.exe"
fi

echo "Fertig: $dist"
