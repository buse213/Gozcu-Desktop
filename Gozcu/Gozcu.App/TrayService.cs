using System;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Gozcu.App
{
    /// <summary>
    /// Sistem tepsisi (sağ alt köşe) simgesi ve menüsü. GOZ-08 (US-016).
    /// </summary>
    internal sealed class TrayService : IDisposable
    {
        private readonly Forms.NotifyIcon notifyIcon;

        public event Action? OpenRequested;
        public event Action? ExitRequested;

        public TrayService()
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Gözcü'yü Aç", null, (_, _) => OpenRequested?.Invoke());
            menu.Items.Add("Çıkış", null, (_, _) => ExitRequested?.Invoke());

            notifyIcon = new Forms.NotifyIcon
            {
                Icon = LoadAppIcon(),
                Text = "Gözcü",
                ContextMenuStrip = menu,
                Visible = false
            };
            notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke();
        }

        /// <summary>Tepside uygulamanın kendi simgesi görünsün; okunamazsa Windows'un kalkan simgesi.</summary>
        private static Drawing.Icon LoadAppIcon()
        {
            try
            {
                return Environment.ProcessPath is { } exe
                    ? Drawing.Icon.ExtractAssociatedIcon(exe) ?? Drawing.SystemIcons.Shield
                    : Drawing.SystemIcons.Shield;
            }
            catch (Exception)
            {
                return Drawing.SystemIcons.Shield;
            }
        }

        public void Show() => notifyIcon.Visible = true;

        public void ShowBalloon(string title, string text)
            => notifyIcon.ShowBalloonTip(5000, title, text, Forms.ToolTipIcon.Info);

        public void Dispose()
        {
            // Simge görünür kalıp "hayalet" olmasın
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
        }
    }
}