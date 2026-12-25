// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Reflection;

namespace KeePassOtpTools
{
    /// <summary>
    /// Findet QRCoder.dll im Plugin-Verzeichnis. Beantwortet bewusst nur Anfragen nach
    /// dieser einen Bibliothek, um andere Plugins nicht zu beeinflussen.
    /// </summary>
    internal static class PluginDependencyResolver
    {
        private const string LibraryName = "QRCoder";

        public static string PluginDirectory
        {
            get { return Path.GetDirectoryName(typeof(PluginDependencyResolver).Assembly.Location); }
        }

        public static void Install()
        {
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        }

        public static void Uninstall()
        {
            AppDomain.CurrentDomain.AssemblyResolve -= Resolve;
        }

        private static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            if (new AssemblyName(args.Name).Name != LibraryName) return null;
            string candidate = Path.Combine(PluginDirectory, LibraryName + ".dll");
            return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
        }
    }
}
