// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Windows.Forms;
using KeePass.UI;

namespace KeePassOtpTools
{
    /// <summary>
    /// Gemeinsame Basis der Plugin-Dialoge. Meldet jeden Dialog beim KeePass-Fenstermanager
    /// an. Nur dadurch schließt die automatische Sperre offene Dialoge mit, und nur dadurch
    /// gelten "Immer im Vordergrund", Schriftart, Bildschirmaufnahmeschutz und die
    /// Mono-Anpassungen von KeePass auch hier.
    /// </summary>
    internal abstract class OtpDialogForm : Form, IGwmWindow
    {
        protected OtpDialogForm(string title, Size clientSize, Size minimumSize)
        {
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            ShowInTaskbar = false;
            // Reihenfolge beibehalten: Sie bestimmt, wann WinForms die DPI-Skalierung anwendet.
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = clientSize;
            MinimumSize = minimumSize;
        }

        /// <summary>true, wenn KeePass den Dialog beim Sperren schließen darf.</summary>
        public abstract bool CanCloseWithoutDataLoss { get; }

        protected override void OnLoad(EventArgs e)
        {
            GlobalWindowManager.AddWindow(this, this);
            if (Owner != null) Icon = Owner.Icon;

            Rectangle area = Screen.FromControl((Control)Owner ?? this).WorkingArea;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));

            base.OnLoad(e); // .NET zentriert hier über dem Hauptfenster
            KeepOnScreen();
        }

        protected override void OnShown(EventArgs e)
        {
            KeepOnScreen(); // Mono zentriert erst nach OnLoad
            base.OnShown(e);
        }

        private void KeepOnScreen()
        {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            Location = new Point(
                Math.Max(area.Left, Math.Min(Left, area.Right - Width)),
                Math.Max(area.Top, Math.Min(Top, area.Bottom - Height)));
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            GlobalWindowManager.RemoveWindow(this);
        }

        /// <summary>Inhaltsbereich oben, fest sichtbare Schaltflächenleiste unten.</summary>
        protected void BuildShell(Control content, params Button[] buttonsFromRight)
        {
            TableLayoutPanel shell = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20),
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty
            };
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            FlowLayoutPanel bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Margin = new Padding(0, 16, 0, 0),
                Padding = new Padding(0, 4, 0, 0)
            };
            foreach (Button button in buttonsFromRight)
            {
                button.Margin = new Padding((bar.Controls.Count == buttonsFromRight.Length - 1) ? 0 : 10, 0, 0, 0);
                bar.Controls.Add(button);
            }

            shell.Controls.Add(content, 0, 0);
            shell.Controls.Add(bar, 0, 1);
            Controls.Add(shell);
        }

        protected static Button MakeButton(string text, int minimumWidth)
        {
            return new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(minimumWidth, 40),
                Padding = new Padding(12, 4, 12, 4)
            };
        }

        protected static Label MakeFieldLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 8, 12, 10)
            };
        }

        protected static Panel MakeScrollHost()
        {
            return new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
        }
    }
}
