// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using KeePass.UI;

namespace KeePassOtpTools
{
    internal static class MenuIconFactory
    {
        public static Image CreateClipboardIcon() { return Draw(IconKind.Clipboard); }
        public static Image CreateCodeIcon() { return Draw(IconKind.Code); }
        public static Image CreateSettingsIcon() { return Draw(IconKind.Settings); }
        public static Image CreateKeyIcon() { return Draw(IconKind.Key); }
        public static Image CreateQrIcon() { return Draw(IconKind.Qr); }
        public static Image CreateConvertIcon() { return Draw(IconKind.Convert); }

        private static Bitmap Draw(IconKind kind)
        {
            // KeePass erwartet Menüsymbole in DPI-skalierter Größe. Gezeichnet wird im 16er-Raster.
            int width = DpiUtil.ScaleIntX(16);
            int height = DpiUtil.ScaleIntY(16);
            Bitmap bmp = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                g.ScaleTransform(width / 16F, height / 16F);
                Color ink = Color.FromArgb(55, 65, 81);
                Color accent = Color.FromArgb(30, 105, 170);
                using (Pen pen = new Pen(ink, 1.35F))
                using (Pen accentPen = new Pen(accent, 1.5F))
                using (Brush inkBrush = new SolidBrush(ink))
                using (Brush accentBrush = new SolidBrush(accent))
                using (Brush paperBrush = new SolidBrush(Color.White))
                {
                    switch (kind)
                    {
                        case IconKind.Clipboard:
                            g.FillRectangle(paperBrush, 3.5F, 3.5F, 8.5F, 10F);
                            g.DrawRectangle(pen, 3.5F, 3.5F, 8.5F, 10F);
                            g.FillRectangle(accentBrush, 5.5F, 1.5F, 4.5F, 3F);
                            g.DrawLine(pen, 5.5F, 7F, 10.5F, 7F);
                            g.DrawLine(pen, 5.5F, 9.5F, 9.5F, 9.5F);
                            break;
                        case IconKind.Code:
                            g.DrawEllipse(accentPen, 2F, 2F, 12F, 12F);
                            g.DrawLine(pen, 8F, 4.5F, 8F, 8F);
                            g.DrawLine(pen, 8F, 8F, 10.5F, 9.5F);
                            g.FillEllipse(inkBrush, 7F, 7F, 2F, 2F);
                            break;
                        case IconKind.Settings:
                            g.DrawEllipse(pen, 4F, 4F, 8F, 8F);
                            g.DrawEllipse(accentPen, 6.3F, 6.3F, 3.4F, 3.4F);
                            for (int i = 0; i < 8; ++i)
                            {
                                double a = i * Math.PI / 4.0;
                                float x1 = 8F + (float)Math.Cos(a) * 5.3F;
                                float y1 = 8F + (float)Math.Sin(a) * 5.3F;
                                float x2 = 8F + (float)Math.Cos(a) * 7F;
                                float y2 = 8F + (float)Math.Sin(a) * 7F;
                                g.DrawLine(pen, x1, y1, x2, y2);
                            }
                            break;
                        case IconKind.Key:
                            g.DrawEllipse(accentPen, 1.8F, 4.2F, 6F, 6F);
                            g.DrawLine(pen, 7.2F, 8F, 14F, 8F);
                            g.DrawLine(pen, 11F, 8F, 11F, 11F);
                            g.DrawLine(pen, 13F, 8F, 13F, 10F);
                            break;
                        case IconKind.Qr:
                            DrawFinder(g, pen, 1.5F, 1.5F);
                            DrawFinder(g, pen, 9.5F, 1.5F);
                            DrawFinder(g, pen, 1.5F, 9.5F);
                            g.FillRectangle(accentBrush, 9.5F, 9.5F, 2F, 2F);
                            g.FillRectangle(inkBrush, 12.5F, 9.5F, 2F, 5F);
                            g.FillRectangle(inkBrush, 9.5F, 12.5F, 2F, 2F);
                            break;
                        case IconKind.Convert:
                            accentPen.EndCap = LineCap.ArrowAnchor;
                            g.DrawLine(accentPen, 2F, 5F, 12.5F, 5F);
                            accentPen.EndCap = LineCap.Flat;
                            accentPen.StartCap = LineCap.ArrowAnchor;
                            g.DrawLine(accentPen, 3.5F, 11F, 14F, 11F);
                            accentPen.StartCap = LineCap.Flat;
                            break;
                    }
                }
            }
            return bmp;
        }

        private static void DrawFinder(Graphics g, Pen pen, float x, float y)
        {
            g.DrawRectangle(pen, x, y, 5F, 5F);
            using (Brush b = new SolidBrush(pen.Color))
                g.FillRectangle(b, x + 1.7F, y + 1.7F, 1.6F, 1.6F);
        }

        private enum IconKind
        {
            Clipboard,
            Code,
            Settings,
            Key,
            Qr,
            Convert
        }
    }
}
