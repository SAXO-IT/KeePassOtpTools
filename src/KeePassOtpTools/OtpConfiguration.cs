// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using KeePassLib.Utility;

namespace KeePassOtpTools
{
    /// <summary>
    /// Vollständig geprüfte TOTP-Konfiguration. Enthält das Secret im Klartext und
    /// sollte deshalb nach Gebrauch mit Dispose freigegeben werden.
    /// </summary>
    internal sealed class OtpConfiguration : IDisposable
    {
        public string SecretBase32 { get; set; }
        public byte[] SecretBytes { get; set; }

        /// <summary>SHA1, SHA256 oder SHA512.</summary>
        public string Algorithm { get; set; }
        public int Digits { get; set; }
        public int Period { get; set; }

        /// <summary>Ausdrücklich hinterlegter Herausgeber oder null.</summary>
        public string Issuer { get; set; }
        /// <summary>Ausdrücklich hinterlegtes Konto oder null.</summary>
        public string Account { get; set; }

        public OtpConfiguration Clone()
        {
            OtpConfiguration copy = (OtpConfiguration)MemberwiseClone();
            if (SecretBytes != null) copy.SecretBytes = (byte[])SecretBytes.Clone();
            return copy;
        }

        public bool HasSameParameters(OtpConfiguration other)
        {
            return other != null && Digits == other.Digits && Period == other.Period &&
                string.Equals(Algorithm, other.Algorithm, StringComparison.Ordinal) &&
                SecretBytes != null && other.SecretBytes != null &&
                MemUtil.ArraysEqual(SecretBytes, other.SecretBytes);
        }

        public void Dispose()
        {
            if (SecretBytes != null) MemUtil.ZeroByteArray(SecretBytes);
            SecretBytes = null;
            SecretBase32 = null;
        }
    }
}
