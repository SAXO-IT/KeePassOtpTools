// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Reflection;
using KeePassLib;
using KeePassLib.Cryptography;
using KeePassLib.Keys;
using KeePassLib.Security;
using KeePassLib.Serialization;

namespace KeePassOtpTools.Tests
{
    /// <summary>Tests ohne Testframework, damit sie unter Windows und Mono gleich laufen.</summary>
    internal static class Program
    {
        private const string Key20 = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"; // "12345678901234567890"
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            Rfc6238Vectors();
            Base32RoundTrip();
            NativeFields();
            LegacyFormats();
            LegacyRejections();
            SetupInput();
            ActivationUri();
            Saving();
            Conversion();
            ParityWithKeePass();
            Console.WriteLine("{0} bestanden, {1} fehlgeschlagen", _passed, _failed);
            return (_failed == 0) ? 0 : 1;
        }

        private static void Rfc6238Vectors()
        {
            string[] seeds = { "12345678901234567890", "12345678901234567890123456789012",
                "1234567890123456789012345678901234567890123456789012345678901234" };
            string[] algorithms = { "SHA1", "SHA256", "SHA512" };
            long[] times = { 59, 1111111109, 1111111111, 1234567890, 2000000000, 20000000000 };
            string[,] expected =
            {
                { "94287082", "46119246", "90693936" }, { "07081804", "68084774", "25091201" },
                { "14050471", "67062674", "99943326" }, { "89005924", "91819424", "93441116" },
                { "69279037", "90698825", "38618901" }, { "65353130", "77737706", "47863826" }
            };
            for (int a = 0; a < 3; ++a)
                for (int t = 0; t < times.Length; ++t)
                    Equal("RFC 6238 " + algorithms[a] + " t=" + times[t], expected[t, a], OtpEngine.Generate(new OtpConfiguration
                    {
                        SecretBytes = System.Text.Encoding.ASCII.GetBytes(seeds[a]),
                        Algorithm = algorithms[a], Digits = 8, Period = 30
                    }, At(times[t])));
        }

        private static void Base32RoundTrip()
        {
            Random random = new Random(42);
            for (int length = 2; length <= 70; ++length)
            {
                byte[] data = new byte[length];
                random.NextBytes(data);
                string text = OtpEngine.EncodeBase32(data);
                OtpConfiguration c = Read(Entry("TimeOtp-Secret-Base32", text));
                Check("Base32 Länge " + length, Convert.ToBase64String(data) == Convert.ToBase64String(c.SecretBytes));
            }
        }

        private static void NativeFields()
        {
            Describe("nativ Standardwerte", "SHA1/6/30", Entry("TimeOtp-Secret-Base32", Key20));
            Describe("nativ vollständig", "SHA512/8/60", Entry("TimeOtp-Secret-Base32", Key20,
                "TimeOtp-Algorithm", "HMAC-SHA-512", "TimeOtp-Length", "8", "TimeOtp-Period", "60"));
            Describe("nativ 5 Stellen", "SHA1/5/30", Entry("TimeOtp-Secret-Base32", Key20, "TimeOtp-Length", "5"));
            Describe("nativ Länge unlesbar wie KeePass", "SHA1/6/30", Entry("TimeOtp-Secret-Base32", Key20, "TimeOtp-Length", "x"));

            foreach (string[] f in new[] { new[] { "TimeOtp-Secret", "12345678901234567890" },
                new[] { "TimeOtp-Secret-Hex", "3132333435363738393031323334353637383930" },
                new[] { "TimeOtp-Secret-Base64", "MTIzNDU2Nzg5MDEyMzQ1Njc4OTA=" },
                new[] { "timeotp-secret-base32", "gezd gnbv-gy3t qojq gezd gnbv gy3t qojq" } })
                Equal("nativ " + f[0], Key20, Read(Entry(f[0], f[1])).SecretBase32);

            Equal("KeePass-Reihenfolge der Secret-Felder", Key20,
                Read(Entry("TimeOtp-Secret-Base32", "JBSWY3DPEHPK3PXP", "TimeOtp-Secret", "12345678901234567890")).SecretBase32);
            Equal("kurzes natives Secret", 4, Read(Entry("TimeOtp-Secret-Hex", "01020304")).SecretBytes.Length);

            Rejected("nativ 10 Stellen", "Stellenzahl", Entry("TimeOtp-Secret-Base32", Key20, "TimeOtp-Length", "10"));
            Rejected("nativ MD5", "Algorithmus", Entry("TimeOtp-Secret-Base32", Key20, "TimeOtp-Algorithm", "HMAC-MD5"));
            Rejected("nativ defektes Base32", "TimeOtp-Secret-Base32", Entry("TimeOtp-Secret-Base32", "0189!"));
            Rejected("nativ defektes Hex", "TimeOtp-Secret-Hex", Entry("TimeOtp-Secret-Hex", "ABC"));
            Rejected("ohne OTP", "kein OTP-Key", Entry());
            Check("HasOtpData leer", !OtpEngine.HasOtpData(Entry("otp", "")) && !OtpEngine.HasOtpData(null));
        }

        private static void LegacyFormats()
        {
            OtpConfiguration c = Read(Entry("otp", "otpauth://totp/ACME%20Co:frank%40example.org?secret=" + Key20 +
                "&issuer=ACME%20Co&algorithm=SHA256&digits=8&period=60"));
            Equal("URI Werte", "SHA256/8/60", Text(c));
            Equal("URI Herausgeber", "ACME Co", c.Issuer);
            Equal("URI Konto", "frank@example.org", c.Account);

            c = Read(Entry("otp", "otpauth://totp/GitHub:me?secret=" + Key20));
            Equal("Herausgeber aus Label", "GitHub", c.Issuer);
            c = Read(Entry("otp", "otpauth://totp/me?secret=" + Key20 + "&issuer=A+B"));
            Equal("Plus als Leerzeichen", "A B", c.Issuer);
            Equal("Konto ohne Herausgeber", "me", c.Account);
            c = Read(Entry("otp", "otpauth://totp/?secret=" + Key20));
            Check("leeres Label", c.Issuer == null && c.Account == null);

            Describe("KeeOtp minimal", "SHA1/6/30", Entry("otp", "key=" + Key20));
            Describe("KeeOtp vollständig", "SHA256/8/60", Entry("otp", "key=" + Key20 + "&step=60&size=8&otpHashMode=Sha256"));
            Describe("KeeOtp type=Totp", "SHA512/6/30", Entry("otp", "key=" + Key20 + "&type=Totp&counter=3&otpHashMode=Sha512"));
            Equal("KeeOtp Padding %3d", "AEBAG", Read(Entry("otp", "key=AEBAG%3d%3d%3d")).SecretBase32);
            Equal("KeeOtp2 Hex", Key20, Read(Entry("otp", "key=3132333435363738393031323334353637383930&encoding=Hex")).SecretBase32);
            Equal("KeeOtp2 Base64 mit Plus", "+/8=", Convert.ToBase64String(Read(Entry("otp", "key=+/8=&encoding=Base64")).SecretBytes));
            Equal("reines Base32", Key20, Read(Entry("otp", "GEZD GNBV GY3T QOJQ GEZD GNBV GY3T QOJQ")).SecretBase32);
            Equal("reines Base32 mit Padding", "JBSWY3DPEE", Read(Entry("OTP", "JBSWY3DPEE======")).SecretBase32);
        }

        private static void LegacyRejections()
        {
            Rejected("otpauth HOTP", "HOTP", Entry("otp", "otpauth://hotp/A:b?secret=" + Key20 + "&counter=1"));
            Rejected("KeeOtp HOTP", "HOTP", Entry("otp", "key=" + Key20 + "&type=Hotp&counter=5"));
            Rejected("Steam (KeePassXC)", "Steam", Entry("otp", "otpauth://totp/Steam:g?secret=" + Key20 + "&encoder=steam&digits=5"));
            Rejected("Steam (KeeOtp2)", "Steam", Entry("otp", "key=" + Key20 + "&type=Steam"));
            Rejected("MD5", "MD5", Entry("otp", "otpauth://totp/A?secret=" + Key20 + "&algorithm=MD5"));
            Rejected("12 Stellen", "Stellenzahl", Entry("otp", "key=" + Key20 + "&size=12"));
            Rejected("Zeitraum 0", "Zeitraum", Entry("otp", "otpauth://totp/A?secret=" + Key20 + "&period=0"));
            Rejected("URI ohne secret", "secret", Entry("otp", "otpauth://totp/A?issuer=B"));
            Rejected("fremder Typ", "Typ", Entry("otp", "otpauth://totpx/A?secret=" + Key20));
            Rejected("Unsinn", "otp", Entry("otp", "kein key!"));
        }

        private static void SetupInput()
        {
            OtpConfiguration c;
            string error;
            Check("Setup Base32", OtpEngine.TryParseSetupInput(" jbsw y3dp ehpk 3pxp ", "SHA512", 7, 45, out c, out error));
            Equal("Setup Werte", "SHA512/7/45", Text(c));
            Check("Setup URI", OtpEngine.TryParseSetupInput("OTPAUTH://TOTP/F:i?secret=" + Key20 + "&digits=8", "SHA512", 7, 45, out c, out error));
            Equal("Setup URI hat Vorrang", "SHA1/8/30", Text(c));
            foreach (string bad in new[] { "", "ABC", "JBSWY3DP0189", "otpauth://hotp/a?secret=" + Key20, "https://example.org" })
                Check("Setup abgelehnt: " + bad, !OtpEngine.TryParseSetupInput(bad, "SHA1", 6, 30, out c, out error) && !string.IsNullOrEmpty(error));
        }

        private static void ActivationUri()
        {
            OtpConfiguration c = Read(Entry("TimeOtp-Secret-Base32", Key20, "TimeOtp-Algorithm", "HMAC-SHA-256", "TimeOtp-Length", "8"));
            string uri = OtpEngine.BuildActivationUri(c, "Müller & Söhne: Shop", "a+b@example.org");
            OtpConfiguration back;
            string error;
            Check("URI wieder lesbar", OtpEngine.TryParseSetupInput(uri, "SHA1", 6, 30, out back, out error));
            Equal("URI Werte erhalten", Text(c), Text(back));
            Equal("URI Herausgeber erhalten", "Müller & Söhne: Shop", back.Issuer);
        }

        private static void Saving()
        {
            PwDatabase db = NewDatabase();
            PwEntry entry = Entry("TimeOtp-Secret-Base32", Key20);
            db.RootGroup.AddEntry(entry, true);
            db.Modified = false;

            OtpConfiguration c = Read(entry);
            Check("Speichern ohne Änderung", !OtpEngine.SaveNative(entry, db, c) && entry.History.UCount == 0 && !db.Modified);

            c.Digits = 8;
            Check("Speichern mit Änderung", OtpEngine.SaveNative(entry, db, c) && entry.History.UCount == 1 && db.Modified);
            Equal("Länge geschrieben", "8", entry.Strings.ReadSafe("TimeOtp-Length"));
            Check("Secret geschützt", entry.Strings.Get("TimeOtp-Secret-Base32").IsProtected);
            Check("Titel nicht als Herausgeber festgeschrieben", !entry.Strings.Exists("OtpTools-Issuer"));

            Check("Beschriftung", OtpEngine.SaveLabels(entry, db, "Firma", null) && entry.History.UCount == 2);
            Check("Beschriftung unverändert", !OtpEngine.SaveLabels(entry, db, "Firma", ""));
            c = Read(entry);
            Equal("Beschriftung gelesen", "Firma", c.Issuer);
            OtpConfiguration raw;
            string error;
            OtpEngine.TryParseSetupInput("JBSWY3DPEHPK3PXP", "SHA1", 6, 30, out raw, out error);
            OtpEngine.SaveNative(entry, db, raw);
            Equal("Beschriftung bleibt bei neuem Key", "Firma", entry.Strings.ReadSafe("OtpTools-Issuer"));

            PwEntry hex = Entry("TimeOtp-Secret-Hex", "3132333435363738");
            db.RootGroup.AddEntry(hex, true);
            OtpEngine.SaveNative(hex, db, raw);
            Check("altes Secret-Feld ersetzt", !hex.Strings.Exists("TimeOtp-Secret-Hex"));
            db.Close();

            bool thrown = false;
            try { OtpEngine.SaveLabels(entry, db, "X", "Y"); }
            catch (InvalidOperationException) { thrown = true; }
            Check("Geschlossene Datenbank wird abgelehnt", thrown);
        }

        private static void Conversion()
        {
            PwDatabase db = NewDatabase();
            PwEntry entry = Entry("otp", "key=" + Key20 + "&step=60&size=8&otpHashMode=Sha256");
            db.RootGroup.AddEntry(entry, true);
            OtpConfiguration before = Read(entry);
            string code = OtpEngine.Generate(before, At(1111111109));
            OtpEngine.ConvertLegacyToNative(entry, db, before);
            Check("otp entfernt", !entry.Strings.Exists("otp"));
            Check("Historie enthält otp", entry.History.GetAt(0).Strings.Exists("otp"));
            Equal("Algorithmus übernommen", "HMAC-SHA-256", entry.Strings.ReadSafe("TimeOtp-Algorithm"));
            Equal("Code vor und nach Konvertierung", code, OtpEngine.Generate(Read(entry), At(1111111109)));
            Check("keine erfundene Beschriftung", !entry.Strings.Exists("OtpTools-Issuer") && !entry.Strings.Exists("OtpTools-Account"));
            db.Close();
        }

        /// <summary>Vergleicht mit KeePass' internem TOTP-Generator, sofern per Reflection erreichbar.</summary>
        private static void ParityWithKeePass()
        {
            MethodInfo method = typeof(HmacOtp).GetMethod("GenerateTimeOtp", BindingFlags.Static | BindingFlags.NonPublic);
            if (method == null) { Console.WriteLine("Hinweis: KeePass-Vergleich übersprungen."); return; }

            Random random = new Random(7);
            foreach (string algorithm in new[] { "SHA1", "SHA256", "SHA512" })
                for (int digits = 1; digits <= 8; ++digits)
                    for (int i = 0; i < 25; ++i)
                    {
                        byte[] secret = new byte[random.Next(1, 80)];
                        random.NextBytes(secret);
                        int period = random.Next(1, 120);
                        DateTime time = At(random.Next());
                        OtpConfiguration c = new OtpConfiguration { SecretBytes = secret, Algorithm = algorithm, Digits = digits, Period = period };
                        object native = method.Invoke(null, new object[] { secret, (DateTime?)time, (uint)period, (uint)digits,
                            OtpEngine.ToKeePassAlgorithm(algorithm) });
                        Equal("KeePass-Vergleich " + algorithm + "/" + digits + "/" + period, (string)native, OtpEngine.Generate(c, time));
                    }
        }

        // ----- Hilfsfunktionen ---------------------------------------------------

        private static DateTime At(long unixSeconds)
        {
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(unixSeconds);
        }

        private static PwDatabase NewDatabase()
        {
            CompositeKey key = new CompositeKey();
            key.AddUserKey(new KcpPassword("test"));
            PwDatabase db = new PwDatabase();
            db.New(IOConnectionInfo.FromPath(Path.Combine(Path.GetTempPath(), "KeePassOtpTools.Tests.kdbx")), key);
            return db;
        }

        private static PwEntry Entry(params string[] fields)
        {
            PwEntry entry = new PwEntry(true, true);
            entry.Strings.Set("Title", new ProtectedString(false, "Titel"));
            for (int i = 0; i < fields.Length; i += 2)
                entry.Strings.Set(fields[i], new ProtectedString(true, fields[i + 1]));
            return entry;
        }

        private static OtpConfiguration Read(PwEntry entry)
        {
            OtpConfiguration c;
            string error;
            return OtpEngine.TryRead(entry, out c, out error) ? c : new OtpConfiguration { SecretBase32 = "FEHLER: " + error, SecretBytes = new byte[0] };
        }

        private static string Text(OtpConfiguration c)
        {
            return c.Algorithm + "/" + c.Digits + "/" + c.Period;
        }

        private static void Describe(string name, string expected, PwEntry entry)
        {
            Equal(name, expected, Text(Read(entry)));
        }

        private static void Rejected(string name, string messagePart, PwEntry entry)
        {
            OtpConfiguration c;
            string error;
            bool ok = OtpEngine.TryRead(entry, out c, out error);
            Check("abgelehnt: " + name + " (" + error + ")", !ok && c == null && error.Contains(messagePart));
        }

        private static void Equal(string name, object expected, object actual)
        {
            Check(name + ": erwartet '" + expected + "', erhalten '" + actual + "'", Equals(expected, actual));
        }

        private static void Check(string name, bool condition)
        {
            if (condition) { ++_passed; return; }
            ++_failed;
            Console.WriteLine("FEHLER  " + name);
        }
    }
}
