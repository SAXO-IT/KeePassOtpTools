// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using KeePassLib;
using KeePassLib.Collections;
using KeePassLib.Security;

namespace KeePassOtpTools
{
    /// <summary>
    /// Lesen, Prüfen, Berechnen und Speichern von TOTP-Daten. Die Klasse hat keine
    /// Abhängigkeit zur Oberfläche und wird von den Tests direkt eingebunden.
    /// Nicht unterstützte Angaben führen immer zu einer Fehlermeldung und nie zu
    /// einem stillschweigenden Ersatzwert, weil sonst falsche Codes entstünden.
    /// </summary>
    internal static class OtpEngine
    {
        internal const string FieldSecretUtf8 = "TimeOtp-Secret";
        internal const string FieldSecretHex = "TimeOtp-Secret-Hex";
        internal const string FieldSecretBase32 = "TimeOtp-Secret-Base32";
        internal const string FieldSecretBase64 = "TimeOtp-Secret-Base64";
        internal const string FieldAlgorithm = "TimeOtp-Algorithm";
        internal const string FieldLength = "TimeOtp-Length";
        internal const string FieldPeriod = "TimeOtp-Period";
        internal const string FieldLegacy = "otp";
        internal const string FieldIssuer = "OtpTools-Issuer";
        internal const string FieldAccount = "OtpTools-Account";

        internal const int MinDigits = 1;
        internal const int MaxDigits = 8; // Obergrenze von KeePass (HmacOtp)
        internal const int DefaultDigits = 6;
        internal const int MaxPeriod = 86400;
        internal const int DefaultPeriod = 30;
        internal const string DefaultAlgorithm = "SHA1";

        private const int MinTypedKeyLength = 8;
        private const string UriScheme = "otpauth://";

        // Reihenfolge wie in KeePass (EntryUtil.GetOtpSecret): Bei mehreren
        // Secret-Feldern muss dasselbe Feld gewinnen wie bei {TIMEOTP}.
        private static readonly string[] NativeSecretFields =
        {
            FieldSecretUtf8, FieldSecretHex, FieldSecretBase32, FieldSecretBase64
        };

        private static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        // ----- Lesen -------------------------------------------------------------

        /// <summary>Prüft nur, ob OTP-Felder vorhanden sind. Entschlüsselt keine Secrets.</summary>
        public static bool HasOtpData(PwEntry entry)
        {
            return HasNativeOtp(entry) || HasLegacyOtp(entry);
        }

        public static bool HasNativeOtp(PwEntry entry)
        {
            foreach (string field in NativeSecretFields)
                if (IsFilled(entry, field)) return true;
            return false;
        }

        public static bool HasLegacyOtp(PwEntry entry)
        {
            return IsFilled(entry, FieldLegacy);
        }

        public static bool TryRead(PwEntry entry, out OtpConfiguration configuration, out string error)
        {
            if (HasNativeOtp(entry)) return TryReadNative(entry, out configuration, out error);
            return TryReadLegacy(entry, out configuration, out error);
        }

        public static bool TryReadNative(PwEntry entry, out OtpConfiguration configuration, out string error)
        {
            return Guard(delegate
            {
                OtpConfiguration c = new OtpConfiguration();
                ReadNativeSecret(entry, c);
                c.Algorithm = ParseAlgorithm(ReadField(entry, FieldAlgorithm));
                c.Digits = ParseNativeNumber(ReadField(entry, FieldLength), DefaultDigits, MaxDigits, "Die Stellenzahl");
                c.Period = ParseNativeNumber(ReadField(entry, FieldPeriod), DefaultPeriod, MaxPeriod, "Der Zeitraum");
                ApplyStoredLabels(entry, c);
                return c;
            }, out configuration, out error);
        }

        public static bool TryReadLegacy(PwEntry entry, out OtpConfiguration configuration, out string error)
        {
            return Guard(delegate
            {
                string value = ReadField(entry, FieldLegacy).Trim();
                if (value.Length == 0)
                    throw new FormatException("Für diesen Eintrag ist kein OTP-Key eingerichtet.");

                OtpConfiguration c = ParseValue(value);
                ApplyStoredLabels(entry, c);
                return c;
            }, out configuration, out error);
        }

        /// <summary>
        /// Wertet die Eingabe des Einrichtungsdialogs aus: Base32-Key oder otpauth-URI.
        /// Bei einer URI haben deren Angaben Vorrang vor den übergebenen Werten.
        /// </summary>
        public static bool TryParseSetupInput(string input, string algorithm, int digits, int period,
            out OtpConfiguration configuration, out string error)
        {
            return Guard(delegate
            {
                string value = (input ?? string.Empty).Trim();
                if (value.Length == 0)
                    throw new FormatException("Bitte einen Base32-OTP-Key oder eine otpauth://totp/-URI eingeben.");
                if (IsOtpAuthUri(value)) return ParseOtpAuthUri(value);

                string secret = NormalizeBase32(value);
                if (secret.Length < MinTypedKeyLength)
                    throw new FormatException("Der OTP-Key ist kein gültiger Base32-Key. " +
                        "Erlaubt sind die Buchstaben A–Z und die Ziffern 2–7, mindestens " +
                        MinTypedKeyLength.ToString(CultureInfo.InvariantCulture) + " Zeichen.");

                return Create(secret, ParseAlgorithm(algorithm), CheckDigits(digits), CheckPeriod(period));
            }, out configuration, out error);
        }

        internal static bool IsOtpAuthUri(string value)
        {
            return value != null && value.TrimStart().StartsWith(UriScheme, StringComparison.OrdinalIgnoreCase);
        }

        private delegate OtpConfiguration ConfigurationFactory();

        private static bool Guard(ConfigurationFactory factory, out OtpConfiguration configuration, out string error)
        {
            configuration = null;
            error = null;
            try
            {
                configuration = factory();
                return true;
            }
            catch (FormatException ex) { error = ex.Message; }
            catch (ArgumentException ex) { error = ex.Message; }
            catch (OverflowException ex) { error = ex.Message; }
            return false;
        }

        private static void ReadNativeSecret(PwEntry entry, OtpConfiguration target)
        {
            foreach (string field in NativeSecretFields)
            {
                string value = ReadField(entry, field);
                if (value.Length == 0) continue;

                byte[] secret;
                try
                {
                    if (field == FieldSecretUtf8) secret = new UTF8Encoding(false).GetBytes(value);
                    else if (field == FieldSecretHex) secret = DecodeHex(value);
                    else if (field == FieldSecretBase64) secret = Convert.FromBase64String(value);
                    else secret = DecodeBase32(value);
                }
                catch (FormatException)
                {
                    throw new FormatException("Das Feld '" + field + "' enthält keinen gültigen OTP-Key.");
                }

                if (secret.Length == 0)
                    throw new FormatException("Das Feld '" + field + "' enthält keinen gültigen OTP-Key.");

                target.SecretBytes = secret;
                target.SecretBase32 = (field == FieldSecretBase32) ? NormalizeBase32(value) : EncodeBase32(secret);
                return;
            }
            throw new FormatException("Für diesen Eintrag ist kein OTP-Key eingerichtet.");
        }

        private static OtpConfiguration ParseValue(string value)
        {
            if (IsOtpAuthUri(value)) return ParseOtpAuthUri(value);

            Dictionary<string, string> query = ParseQuery(value);
            string secret = Get(query, "key") ?? Get(query, "secret");
            if (secret != null) return ParseParameters(query, secret);

            string raw = NormalizeBase32(value);
            if (raw.Length >= MinTypedKeyLength)
                return Create(raw, DefaultAlgorithm, DefaultDigits, DefaultPeriod);

            throw new FormatException("Die OTP-Daten im Feld 'otp' konnten nicht gelesen werden.");
        }

        private static OtpConfiguration ParseOtpAuthUri(string value)
        {
            string rest = value.Trim().Substring(UriScheme.Length);
            int fragment = rest.IndexOf('#');
            if (fragment >= 0) rest = rest.Substring(0, fragment);
            int question = rest.IndexOf('?');
            string path = (question >= 0) ? rest.Substring(0, question) : rest;
            string queryText = (question >= 0) ? rest.Substring(question + 1) : string.Empty;

            int slash = path.IndexOf('/');
            string type = (slash >= 0) ? path.Substring(0, slash) : path;
            string label = (slash >= 0) ? Unescape(path.Substring(slash + 1)).Trim() : string.Empty;
            CheckType(type);

            Dictionary<string, string> query = ParseQuery(queryText);
            string secret = Get(query, "secret");
            if (secret == null)
                throw new FormatException("Die otpauth://-URI enthält keinen secret-Parameter.");

            OtpConfiguration c = ParseParameters(query, secret);

            int colon = label.IndexOf(':');
            if (c.Issuer == null && colon > 0) c.Issuer = NullIfBlank(label.Substring(0, colon));
            c.Account = NullIfBlank((colon >= 0) ? label.Substring(colon + 1) : label);
            return c;
        }

        /// <summary>
        /// Gemeinsame Auswertung für otpauth-URIs und das KeeOtp-Format
        /// (key, type, step, size, otpHashMode, encoding, encoder).
        /// </summary>
        private static OtpConfiguration ParseParameters(Dictionary<string, string> query, string secret)
        {
            string type = Get(query, "type");
            if (type != null) CheckType(type);
            string encoder = Get(query, "encoder");
            if (encoder != null) CheckType(encoder);

            string encoding = (Get(query, "encoding") ?? "base32").Trim().ToUpperInvariant();
            byte[] bytes;
            string base32;
            if (encoding == "BASE32")
            {
                bytes = DecodeBase32(secret);
                base32 = NormalizeBase32(secret);
            }
            else
            {
                if (encoding == "HEX") bytes = DecodeHex(secret);
                else if (encoding == "BASE64") bytes = Convert.FromBase64String(secret);
                else if (encoding == "UTF8" || encoding == "UTF-8") bytes = new UTF8Encoding(false).GetBytes(secret);
                else throw new FormatException("Die Secret-Kodierung '" + encoding + "' wird nicht unterstützt.");
                base32 = EncodeBase32(bytes);
            }
            if (bytes.Length == 0) throw new FormatException("Der OTP-Key ist ungültig.");

            string issuer = null;
            string rawIssuer;
            // '+' steht in Query-Werten häufig für ein Leerzeichen, im Secret (Base64) dagegen nicht.
            if (query.TryGetValue("issuer", out rawIssuer)) issuer = NullIfBlank(Unescape(rawIssuer.Replace('+', ' ')));

            return new OtpConfiguration
            {
                SecretBase32 = base32,
                SecretBytes = bytes,
                Algorithm = ParseAlgorithm(Get(query, "algorithm") ?? Get(query, "otpHashMode")),
                Digits = ParseNumber(Get(query, "digits") ?? Get(query, "size"), DefaultDigits, MinDigits, MaxDigits, "Die Stellenzahl"),
                Period = ParseNumber(Get(query, "period") ?? Get(query, "step"), DefaultPeriod, 1, MaxPeriod, "Der Zeitraum"),
                Issuer = issuer
            };
        }

        private static void CheckType(string type)
        {
            string t = (type ?? string.Empty).Trim().ToUpperInvariant();
            if (t == "TOTP") return;
            if (t == "HOTP")
                throw new FormatException("Der Eintrag verwendet HOTP (zählerbasierte Codes). Unterstützt wird nur TOTP.");
            if (t == "STEAM")
                throw new FormatException("Der Eintrag verwendet Steam-Guard-Codes. Dieses Format kann KeePass nicht nativ erzeugen.");
            throw new FormatException("Der OTP-Typ '" + type + "' wird nicht unterstützt.");
        }

        private static OtpConfiguration Create(string base32, string algorithm, int digits, int period)
        {
            return new OtpConfiguration
            {
                SecretBase32 = base32,
                SecretBytes = DecodeBase32(base32),
                Algorithm = algorithm,
                Digits = digits,
                Period = period
            };
        }

        private static void ApplyStoredLabels(PwEntry entry, OtpConfiguration c)
        {
            c.Issuer = NullIfBlank(ReadField(entry, FieldIssuer)) ?? c.Issuer;
            c.Account = NullIfBlank(ReadField(entry, FieldAccount)) ?? c.Account;
        }

        // ----- Codes und QR-URI --------------------------------------------------

        public static long GetTimeStep(OtpConfiguration configuration, DateTime utcNow)
        {
            return GetUnixSeconds(utcNow) / configuration.Period;
        }

        public static int GetRemainingSeconds(OtpConfiguration configuration, DateTime utcNow)
        {
            return configuration.Period - (int)(GetUnixSeconds(utcNow) % configuration.Period);
        }

        private static long GetUnixSeconds(DateTime utcNow)
        {
            return Math.Max(0L, (utcNow.ToUniversalTime() - UnixEpoch).Ticks / TimeSpan.TicksPerSecond);
        }

        /// <summary>TOTP nach RFC 6238.</summary>
        public static string Generate(OtpConfiguration configuration, DateTime utcNow)
        {
            if (configuration == null) throw new ArgumentNullException("configuration");
            if (configuration.SecretBytes == null || configuration.SecretBytes.Length == 0)
                throw new ArgumentException("Die OTP-Konfiguration ist unvollständig.", "configuration");

            long counter = GetTimeStep(configuration, utcNow);
            byte[] message = new byte[8];
            for (int i = 7; i >= 0; --i)
            {
                message[i] = (byte)(counter & 0xff);
                counter >>= 8;
            }

            byte[] hash;
            using (HMAC hmac = CreateHmac(configuration.Algorithm, configuration.SecretBytes))
                hash = hmac.ComputeHash(message);

            int offset = hash[hash.Length - 1] & 0x0f;
            int binary = ((hash[offset] & 0x7f) << 24) | (hash[offset + 1] << 16) |
                (hash[offset + 2] << 8) | hash[offset + 3];

            int modulus = 1;
            for (int i = 0; i < configuration.Digits; ++i) modulus *= 10;
            return (binary % modulus).ToString(CultureInfo.InvariantCulture).PadLeft(configuration.Digits, '0');
        }

        public static string BuildActivationUri(OtpConfiguration configuration, string issuer, string account)
        {
            if (configuration == null) throw new ArgumentNullException("configuration");
            string escapedIssuer = Uri.EscapeDataString((issuer ?? string.Empty).Trim());
            return "otpauth://totp/" + escapedIssuer + ":" + Uri.EscapeDataString((account ?? string.Empty).Trim()) +
                "?secret=" + configuration.SecretBase32 +
                "&issuer=" + escapedIssuer +
                "&algorithm=" + configuration.Algorithm +
                "&digits=" + configuration.Digits.ToString(CultureInfo.InvariantCulture) +
                "&period=" + configuration.Period.ToString(CultureInfo.InvariantCulture);
        }

        private static HMAC CreateHmac(string algorithm, byte[] key)
        {
            if (algorithm == "SHA1") return new HMACSHA1(key);
            if (algorithm == "SHA256") return new HMACSHA256(key);
            if (algorithm == "SHA512") return new HMACSHA512(key);
            throw new ArgumentException("Unbekannter OTP-Algorithmus.", "algorithm");
        }

        // ----- Speichern ---------------------------------------------------------

        /// <summary>
        /// Schreibt die nativen KeePass-Felder. Bereits hinterlegte Beschriftungen bleiben
        /// erhalten, sofern die neue Konfiguration keine eigenen mitbringt.
        /// </summary>
        /// <returns>false, wenn sich nichts geändert hat und der Eintrag unberührt blieb.</returns>
        public static bool SaveNative(PwEntry entry, PwDatabase database, OtpConfiguration configuration)
        {
            OtpConfiguration current;
            string ignored;
            bool sameParameters = false;
            if (HasNativeOtp(entry) && TryReadNative(entry, out current, out ignored))
                using (current) sameParameters = current.HasSameParameters(configuration);

            return Modify(entry, database, delegate(ProtectedStringDictionary fields)
            {
                if (!sameParameters) WriteNativeFields(fields, configuration);
                if (configuration.Issuer != null) SetLabel(fields, FieldIssuer, configuration.Issuer);
                if (configuration.Account != null) SetLabel(fields, FieldAccount, configuration.Account);
            });
        }

        /// <summary>Speichert ausschließlich Herausgeber und Konto für die QR-Beschriftung.</summary>
        public static bool SaveLabels(PwEntry entry, PwDatabase database, string issuer, string account)
        {
            return Modify(entry, database, delegate(ProtectedStringDictionary fields)
            {
                SetLabel(fields, FieldIssuer, issuer);
                SetLabel(fields, FieldAccount, account);
            });
        }

        /// <summary>Überführt ein altes otp-Feld in die nativen Felder und entfernt es.</summary>
        public static void ConvertLegacyToNative(PwEntry entry, PwDatabase database, OtpConfiguration configuration)
        {
            Modify(entry, database, delegate(ProtectedStringDictionary fields)
            {
                WriteNativeFields(fields, configuration);
                SetLabel(fields, FieldIssuer, configuration.Issuer);
                SetLabel(fields, FieldAccount, configuration.Account);
                RemoveField(fields, FieldLegacy);
            });
        }

        /// <summary>
        /// Gleiche Vorgehensweise wie der KeePass-Dialog "OTP-Generator-Einstellungen":
        /// auf einer Kopie arbeiten und nur bei echten Änderungen Historie anlegen.
        /// </summary>
        private static bool Modify(PwEntry entry, PwDatabase database, Action<ProtectedStringDictionary> change)
        {
            if (entry == null) throw new ArgumentNullException("entry");
            if (database == null) throw new ArgumentNullException("database");
            if (!database.IsOpen)
                throw new InvalidOperationException("Die Datenbank ist nicht mehr geöffnet.");

            ProtectedStringDictionary fields = entry.Strings.CloneDeep();
            change(fields);
            if (fields.EqualsDictionary(entry.Strings, PwCompareOptions.NullEmptyEquivStd, MemProtCmpMode.CustomOnly))
                return false;

            entry.CreateBackup(database);
            entry.Strings = fields;
            entry.Touch(true, false);
            database.Modified = true;
            return true;
        }

        private static void WriteNativeFields(ProtectedStringDictionary fields, OtpConfiguration c)
        {
            if (c == null || string.IsNullOrEmpty(c.SecretBase32))
                throw new ArgumentException("Die OTP-Konfiguration ist unvollständig.", "c");

            foreach (string field in NativeSecretFields) RemoveField(fields, field);
            RemoveField(fields, FieldAlgorithm);
            RemoveField(fields, FieldLength);
            RemoveField(fields, FieldPeriod);

            fields.Set(FieldSecretBase32, new ProtectedString(true, c.SecretBase32));
            fields.Set(FieldAlgorithm, new ProtectedString(false, ToKeePassAlgorithm(c.Algorithm)));
            fields.Set(FieldLength, new ProtectedString(false, c.Digits.ToString(CultureInfo.InvariantCulture)));
            fields.Set(FieldPeriod, new ProtectedString(false, c.Period.ToString(CultureInfo.InvariantCulture)));
        }

        private static void SetLabel(ProtectedStringDictionary fields, string name, string value)
        {
            string label = NullIfBlank(value);
            if (label == null) RemoveField(fields, name);
            else fields.Set(name, new ProtectedString(false, label));
        }

        // ----- Feldzugriff -------------------------------------------------------

        private static bool IsFilled(PwEntry entry, string key)
        {
            ProtectedString value = FindField(entry, key);
            return value != null && !value.IsEmpty;
        }

        private static string ReadField(PwEntry entry, string key)
        {
            ProtectedString value = FindField(entry, key);
            return (value != null) ? value.ReadString() : string.Empty;
        }

        /// <summary>Exakter Feldname zuerst (wie KeePass), sonst ohne Groß-/Kleinschreibung.</summary>
        private static ProtectedString FindField(PwEntry entry, string key)
        {
            if (entry == null) return null;
            ProtectedString exact = entry.Strings.Get(key);
            if (exact != null) return exact;
            foreach (KeyValuePair<string, ProtectedString> pair in entry.Strings)
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)) return pair.Value;
            return null;
        }

        private static void RemoveField(ProtectedStringDictionary fields, string key)
        {
            foreach (string name in fields.GetKeys())
                if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase)) fields.Remove(name);
        }

        // ----- Werte prüfen und umwandeln ----------------------------------------

        private static string ParseAlgorithm(string value)
        {
            string s = (value ?? string.Empty).Trim().ToUpperInvariant().Replace("-", string.Empty).Replace("_", string.Empty);
            if (s.StartsWith("HMAC", StringComparison.Ordinal)) s = s.Substring(4);
            if (s.Length == 0) return DefaultAlgorithm;
            if (s == "SHA1" || s == "SHA256" || s == "SHA512") return s;
            throw new FormatException("Der OTP-Algorithmus '" + value + "' wird nicht unterstützt.");
        }

        internal static string ToKeePassAlgorithm(string algorithm)
        {
            if (algorithm == "SHA256") return "HMAC-SHA-256";
            if (algorithm == "SHA512") return "HMAC-SHA-512";
            return "HMAC-SHA-1";
        }

        /// <summary>Wie KeePass: leere, unlesbare oder Null-Werte bedeuten den Standardwert.</summary>
        private static int ParseNativeNumber(string value, int fallback, int max, string name)
        {
            uint parsed;
            if (!uint.TryParse(value, out parsed) || parsed == 0) return fallback;
            if (parsed > (uint)max) throw OutOfRange(name, value, 1, max);
            return (int)parsed;
        }

        private static int ParseNumber(string value, int fallback, int min, int max, string name)
        {
            if (value == null) return fallback;
            int parsed;
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ||
                parsed < min || parsed > max) throw OutOfRange(name, value, min, max);
            return parsed;
        }

        private static int CheckDigits(int digits)
        {
            if (digits < MinDigits || digits > MaxDigits)
                throw OutOfRange("Die Stellenzahl", digits.ToString(CultureInfo.InvariantCulture), MinDigits, MaxDigits);
            return digits;
        }

        private static int CheckPeriod(int period)
        {
            if (period < 1 || period > MaxPeriod)
                throw OutOfRange("Der Zeitraum", period.ToString(CultureInfo.InvariantCulture), 1, MaxPeriod);
            return period;
        }

        private static FormatException OutOfRange(string name, string value, int min, int max)
        {
            return new FormatException(string.Format(CultureInfo.InvariantCulture,
                "{0} '{1}' ist ungültig. Unterstützt werden Werte von {2} bis {3}.", name, value, min, max));
        }

        private static Dictionary<string, string> ParseQuery(string text)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int question = text.IndexOf('?');
            if (question >= 0) text = text.Substring(question + 1);

            foreach (string part in text.Split('&'))
            {
                int equals = part.IndexOf('=');
                if (equals <= 0) continue;
                string key = Unescape(part.Substring(0, equals)).Trim();
                if (key.Length > 0) result[key] = part.Substring(equals + 1);
            }
            return result;
        }

        private static string Get(Dictionary<string, string> query, string key)
        {
            string raw;
            return query.TryGetValue(key, out raw) ? NullIfBlank(Unescape(raw)) : null;
        }

        private static string Unescape(string value)
        {
            try { return Uri.UnescapeDataString(value); }
            catch (UriFormatException) { return value; }
        }

        private static string NullIfBlank(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        /// <summary>Entfernt Leerzeichen, Bindestriche und Padding. Liefert bei ungültigen Zeichen einen Leerstring.</summary>
        internal static string NormalizeBase32(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            StringBuilder sb = new StringBuilder(value.Length);
            foreach (char c in value.ToUpperInvariant())
            {
                if (char.IsWhiteSpace(c) || c == '-' || c == '=') continue;
                if ((c >= 'A' && c <= 'Z') || (c >= '2' && c <= '7')) sb.Append(c);
                else return string.Empty;
            }
            return sb.ToString();
        }

        private static byte[] DecodeBase32(string value)
        {
            string s = NormalizeBase32(value);
            if (s.Length < 2) throw new FormatException("Der OTP-Key ist kein gültiger Base32-Key.");

            byte[] bytes = new byte[s.Length * 5 / 8];
            int buffer = 0, bits = 0, n = 0;
            foreach (char c in s)
            {
                buffer = (buffer << 5) | ((c >= 'A') ? (c - 'A') : (c - '2' + 26));
                bits += 5;
                if (bits < 8) continue;
                bits -= 8;
                bytes[n++] = (byte)(buffer >> bits);
                buffer &= (1 << bits) - 1;
            }
            return bytes;
        }

        internal static string EncodeBase32(byte[] data)
        {
            const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
            StringBuilder sb = new StringBuilder((data.Length * 8 + 4) / 5);
            int buffer = 0, bits = 0;
            foreach (byte b in data)
            {
                buffer = (buffer << 8) | b;
                bits += 8;
                while (bits >= 5)
                {
                    bits -= 5;
                    sb.Append(alphabet[(buffer >> bits) & 0x1f]);
                    buffer &= (1 << bits) - 1;
                }
            }
            if (bits > 0) sb.Append(alphabet[(buffer << (5 - bits)) & 0x1f]);
            return sb.ToString();
        }

        private static byte[] DecodeHex(string value)
        {
            StringBuilder hex = new StringBuilder(value.Length);
            foreach (char c in value)
                if (!char.IsWhiteSpace(c) && c != '-') hex.Append(c);
            if ((hex.Length & 1) != 0) throw new FormatException("Der OTP-Key ist kein gültiger Hex-Key.");

            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; ++i)
                if (!byte.TryParse(hex.ToString(i * 2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out bytes[i]))
                    throw new FormatException("Der OTP-Key ist kein gültiger Hex-Key.");
            return bytes;
        }
    }
}
