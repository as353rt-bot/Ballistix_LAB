using System;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows.Controls;

namespace Armorsan.UI
{
    internal sealed class IntroForm : Form
    {
        private readonly ElementHost _host;
        private readonly MediaElement _media;
        private bool _closing;

        public IntroForm(string videoPath)
        {
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            BackColor = Color.Black;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Cursor.Hide();

            _media = new MediaElement
            {
                LoadedBehavior = MediaState.Manual,
                UnloadedBehavior = MediaState.Stop,
                Stretch = System.Windows.Media.Stretch.Uniform,
                Volume = 1.0,
                Source = new Uri(videoPath, UriKind.Absolute)
            };
            _media.MediaEnded += (s, e) => CloseIntro();
            _media.MediaFailed += (s, e) => CloseIntro();

            _host = new ElementHost
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                Child = _media
            };
            Controls.Add(_host);

            Shown += (s, e) =>
            {
                try
                {
                    _media.Play();
                }
                catch
                {
                    CloseIntro();
                }
            };

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
                    CloseIntro();
            };
            MouseDown += (s, e) => CloseIntro();
            FormClosed += (s, e) =>
            {
                try { Cursor.Show(); } catch { }
                try { _media.Stop(); _media.Close(); } catch { }
            };
        }

        private void CloseIntro()
        {
            if (_closing) return;
            _closing = true;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(Close));
            }
            else
            {
                Close();
            }
        }
    }
}
