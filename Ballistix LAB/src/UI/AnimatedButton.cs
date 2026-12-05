using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Armorsan.UI
{
    /// <summary>
    /// Custom rounded button with smooth hover glow, tactile press displacement,
    /// and radial click ripple driven by a single shared UI-thread 60 FPS heartbeat.
    /// </summary>
    public class AnimatedButton : Control
    {
        private static readonly List<AnimatedButton> _activeButtons = new List<AnimatedButton>();
        private static Timer _animTimer;

        private float _hoverAmt = 0f;
        private float _targetHover = 0f;
        private float _pressAmt = 0f;
        private float _targetPress = 0f;
        private float _rippleProg = 1.0f;
        private int _rippleX = -1;
        private int _rippleY = -1;
        private bool _isSelected = false;

        public Color BaseColor = Color.FromArgb(25, 34, 49);
        public Color AccentColor = Color.FromArgb(62, 134, 219);
        public Color BorderColor = Color.FromArgb(52, 68, 94);
        public Color SelectedBaseColor = Color.FromArgb(30, 62, 102);
        public int CornerRadius = 7;
        public bool SubtleScaleOnPress = true;
        public string SubtitleText = "";
        public ContentAlignment TextAlign = ContentAlignment.MiddleCenter;

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    Invalidate();
                }
            }
        }

        public AnimatedButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable |
                ControlStyles.SupportsTransparentBackColor,
                true);

            Cursor = Cursors.Hand;
            ForeColor = Color.FromArgb(232, 239, 248);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            Size = new Size(132, 34);
        }

        public void PerformClick()
        {
            if (!Enabled) return;
            TriggerRipple(Width / 2, Height / 2);
            OnClick(EventArgs.Empty);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _activeButtons.Remove(this);
            }
            base.Dispose(disposing);
        }

        private void StartAnimation()
        {
            if (!_activeButtons.Contains(this))
            {
                _activeButtons.Add(this);
            }
            if (_animTimer == null)
            {
                _animTimer = new Timer();
                _animTimer.Interval = 16;
                _animTimer.Tick += OnGlobalAnimTick;
            }
            if (!_animTimer.Enabled)
            {
                _animTimer.Start();
            }
        }

        private static void OnGlobalAnimTick(object sender, EventArgs e)
        {
            for (int i = _activeButtons.Count - 1; i >= 0; i--)
            {
                AnimatedButton btn = _activeButtons[i];
                if (btn.IsDisposed)
                {
                    _activeButtons.RemoveAt(i);
                    continue;
                }

                bool more = btn.TickAnimation();
                if (!more)
                {
                    _activeButtons.RemoveAt(i);
                }
            }
            if (_activeButtons.Count == 0 && _animTimer != null)
            {
                _animTimer.Stop();
            }
        }

        private bool TickAnimation()
        {
            bool active = false;

            float dH = _targetHover - _hoverAmt;
            if (Math.Abs(dH) > 0.01f)
            {
                _hoverAmt += dH * 0.28f;
                active = true;
            }
            else
            {
                _hoverAmt = _targetHover;
            }

            float dP = _targetPress - _pressAmt;
            if (Math.Abs(dP) > 0.01f)
            {
                _pressAmt += dP * 0.42f;
                active = true;
            }
            else
            {
                _pressAmt = _targetPress;
            }

            if (_rippleProg < 1.0f)
            {
                _rippleProg += 0.065f;
                if (_rippleProg >= 1.0f) _rippleProg = 1.0f;
                else active = true;
            }

            Invalidate();
            return active;
        }

        private void TriggerRipple(int x, int y)
        {
            _rippleX = x;
            _rippleY = y;
            _rippleProg = 0.0f;
            StartAnimation();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _targetHover = 1.0f;
            StartAnimation();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _targetHover = 0.0f;
            _targetPress = 0.0f;
            StartAnimation();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _targetPress = 1.0f;
                TriggerRipple(e.X, e.Y);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _targetPress = 0.0f;
            StartAnimation();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && Enabled)
            {
                _targetPress = 1.0f;
                PerformClick();
                e.Handled = true;
            }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            _targetPress = 0.0f;
            StartAnimation();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        private static Color LerpColor(Color a, Color b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            int r = (int)(a.R + (b.R - a.R) * t);
            int g = (int)(a.G + (b.G - a.G) * t);
            int bl = (int)(a.B + (b.B - a.B) * t);
            int al = (int)(a.A + (b.A - a.A) * t);
            return Color.FromArgb(al, r, g, bl);
        }

        protected static GraphicsPath BuildRoundedRect(RectangleF r, float radius)
        {
            GraphicsPath gp = new GraphicsPath();
            float d = Math.Max(2f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            float pressOffset = _pressAmt * 1.8f;
            float inset = SubtleScaleOnPress ? (_pressAmt * 0.8f) : 0f;
            RectangleF rect = new RectangleF(
                1.0f + inset,
                1.0f + pressOffset * 0.5f,
                Math.Max(8f, Width - 2.5f - inset * 2f),
                Math.Max(8f, Height - 3.0f - inset));

            Color curBase = _isSelected ? SelectedBaseColor : BaseColor;
            if (!Enabled)
            {
                curBase = LerpColor(curBase, Color.FromArgb(22, 26, 34), 0.55f);
            }
            else
            {
                curBase = LerpColor(curBase, AccentColor, _hoverAmt * 0.22f);
                curBase = LerpColor(curBase, Color.Black, _pressAmt * 0.24f);
            }

            Color topCol = LerpColor(curBase, Color.White, 0.08f + _hoverAmt * 0.06f);
            Color botCol = LerpColor(curBase, Color.Black, 0.14f);
            Color edgeCol = _isSelected
                ? LerpColor(AccentColor, Color.White, 0.28f)
                : LerpColor(BorderColor, AccentColor, _hoverAmt * 0.85f);

            using (GraphicsPath path = BuildRoundedRect(rect, CornerRadius))
            {
                // Soft drop shadow beneath button
                if (Enabled && _pressAmt < 0.85f)
                {
                    RectangleF shRect = new RectangleF(rect.X, rect.Y + 1.8f, rect.Width, rect.Height);
                    using (GraphicsPath shPath = BuildRoundedRect(shRect, CornerRadius))
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb((int)(90 * (1f - _pressAmt)), 4, 7, 12)))
                    {
                        g.FillPath(sb, shPath);
                    }
                }

                // Vertical surface gradient
                using (LinearGradientBrush bg = new LinearGradientBrush(rect, topCol, botCol, LinearGradientMode.Vertical))
                {
                    g.FillPath(bg, path);
                }

                // Radial click ripple inside clipped button
                if (_rippleProg < 1.0f && _rippleX >= 0)
                {
                    Region prevClip = g.Clip;
                    g.SetClip(path, CombineMode.Intersect);
                    float maxR = (float)Math.Sqrt(Width * Width + Height * Height) * 0.95f;
                    float r = Math.Max(6f, maxR * _rippleProg);
                    int alpha = (int)(110f * (1.0f - _rippleProg));
                    if (alpha > 1)
                    {
                        using (SolidBrush rb = new SolidBrush(Color.FromArgb(alpha, LerpColor(AccentColor, Color.White, 0.5f))))
                        {
                            g.FillEllipse(rb, _rippleX - r, _rippleY - r + pressOffset * 0.5f, r * 2f, r * 2f);
                        }
                    }
                    g.Clip = prevClip;
                }

                // Active / Hover glow inner highlight line at top
                if (Enabled)
                {
                    int specAlpha = _isSelected ? 75 : (int)(26 + _hoverAmt * 38);
                    using (Pen specPen = new Pen(Color.FromArgb(specAlpha, 255, 255, 255), 1.0f))
                    {
                        g.DrawLine(specPen, rect.X + CornerRadius, rect.Y + 1.0f, rect.Right - CornerRadius, rect.Y + 1.0f);
                    }
                }

                // Crisp border
                using (Pen borderPen = new Pen(edgeCol, _isSelected ? 1.5f : 1.0f))
                {
                    g.DrawPath(borderPen, path);
                }

                // Selected accent bottom pill bar
                if (_isSelected)
                {
                    using (SolidBrush bar = new SolidBrush(LerpColor(AccentColor, Color.White, 0.25f)))
                    {
                        float bw = Math.Min(rect.Width * 0.55f, rect.Width - 14f);
                        g.FillRectangle(bar, rect.X + (rect.Width - bw) * 0.5f, rect.Bottom - 3.0f, bw, 2.2f);
                    }
                }
            }

            // Text rendering (title + optional subtitle)
            Color textCol = Enabled ? ForeColor : Color.FromArgb(110, 122, 138);
            RectangleF textBounds = new RectangleF(rect.X + 4f, rect.Y + 2f + pressOffset * 0.35f, Math.Max(4f, rect.Width - 8f), Math.Max(4f, rect.Height - 4f));

            using (StringFormat sf = new StringFormat())
            {
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                if (TextAlign == ContentAlignment.MiddleLeft)
                {
                    sf.Alignment = StringAlignment.Near;
                    sf.LineAlignment = StringAlignment.Center;
                }
                else
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                }

                if (string.IsNullOrEmpty(SubtitleText))
                {
                    using (SolidBrush tb = new SolidBrush(textCol))
                    {
                        g.DrawString(Text, Font, tb, textBounds, sf);
                    }
                }
                else
                {
                    RectangleF topT = new RectangleF(textBounds.X, textBounds.Y + 2f, textBounds.Width, textBounds.Height * 0.50f);
                    RectangleF subT = new RectangleF(textBounds.X, textBounds.Y + textBounds.Height * 0.48f, textBounds.Width, textBounds.Height * 0.48f);
                    using (SolidBrush tb = new SolidBrush(textCol))
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(172, 188, 210)))
                    using (Font subFont = new Font("Segoe UI", Math.Max(7.4f, Font.Size - 2.3f), FontStyle.Regular))
                    {
                        g.DrawString(Text, Font, tb, topT, sf);
                        g.DrawString(SubtitleText, subFont, sb, subT, sf);
                    }
                }
            }
        }
    }
}
