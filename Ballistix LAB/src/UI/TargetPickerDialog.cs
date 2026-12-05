using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Armorsan.Physics;

namespace Armorsan.UI
{
    public static class BlueprintPreviewRenderer
    {
        private static readonly Dictionary<string, Bitmap> _cache = new Dictionary<string, Bitmap>();

        public static Bitmap GetCachedPresetThumbnail(TargetPreset preset, int width, int height)
        {
            string key = preset.Id + "_" + width + "x" + height;
            Bitmap bmp;
            if (_cache.TryGetValue(key, out bmp)) return bmp;
            PixelGridBlueprint bp = preset.BuildBlueprint(false);
            bmp = RenderThumbnail(bp, width, height);
            _cache[key] = bmp;
            return bmp;
        }

        public static Bitmap RenderThumbnail(PixelGridBlueprint bp, int width, int height)
        {
            Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            if (bp == null || bp.Width <= 0 || bp.Height <= 0) return bmp;

            int[] pixels = new int[width * height];
            const int bgCol = unchecked((int)0xFF101622);
            const int gridCol = unchecked((int)0xFF182233);
            const int groundCol = unchecked((int)0xFF283A52);

            for (int y = 0; y < height; y++)
            {
                bool gy = (y % 20 == 0);
                int row = y * width;
                for (int x = 0; x < width; x++)
                {
                    pixels[row + x] = (gy || (x % 20 == 0)) ? gridCol : bgCol;
                }
            }

            // Compute tight non-empty bounds of blueprint so miniature fills box crisply
            int minGx = bp.Width, maxGx = -1, minGy = bp.Height, maxGy = -1;
            for (int y = 0; y < bp.Height; y++)
            {
                int r = y * bp.Width;
                for (int x = 0; x < bp.Width; x++)
                {
                    if (bp.Cells[r + x] != 0)
                    {
                        if (x < minGx) minGx = x;
                        if (x > maxGx) maxGx = x;
                        if (y < minGy) minGy = y;
                        if (y > maxGy) maxGy = y;
                    }
                }
            }

            if (maxGx >= minGx && maxGy >= minGy)
            {
                int spanX = Math.Max(1, maxGx - minGx + 1);
                int spanY = Math.Max(1, maxGy - minGy + 1);
                float padX = width * 0.06f;
                float padY = height * 0.10f;
                float scale = Math.Min((width - padX * 2f) / spanX, (height - padY * 2f) / spanY);
                float drawW = spanX * scale;
                float drawH = spanY * scale;
                float offX = (width - drawW) * 0.5f;
                float offY = (height - drawH) * 0.5f;

                int groundPy = Math.Min(height - 2, (int)(offY + drawH) + 1);
                int groundRow = groundPy * width;
                for (int x = 6; x < width - 6; x++) pixels[groundRow + x] = groundCol;

                int x0 = Math.Max(0, (int)Math.Floor(offX));
                int x1 = Math.Min(width - 1, (int)Math.Ceiling(offX + drawW));
                int y0 = Math.Max(0, (int)Math.Floor(offY));
                int y1 = Math.Min(height - 1, (int)Math.Ceiling(offY + drawH));

                // Super-sample 2x2 per output pixel so thin walls & wheels stay crisp
                for (int py = y0; py <= y1; py++)
                {
                    int row = py * width;
                    // Bitmap top py=0 corresponds to blueprint top maxGy (flip Y)
                    float gyBase = maxGy - ((py - offY) / scale);
                    for (int px = x0; px <= x1; px++)
                    {
                        float gxBase = minGx + ((px - offX) / scale);
                        MaterialKind chosen = MaterialKind.Empty;
                        for (int sy = 0; sy < 2 && chosen == MaterialKind.Empty; sy++)
                        {
                            int gy = (int)(gyBase - sy * (0.4f / Math.Max(0.1f, scale)));
                            if (gy < minGy || gy > maxGy) continue;
                            for (int sx = 0; sx < 2; sx++)
                            {
                                int gx = (int)(gxBase + sx * (0.4f / Math.Max(0.1f, scale)));
                                if (gx < minGx || gx > maxGx) continue;
                                byte b = bp.Cells[gy * bp.Width + gx];
                                if (b != 0)
                                {
                                    chosen = (MaterialKind)b;
                                    break;
                                }
                            }
                        }

                        if (chosen != MaterialKind.Empty)
                        {
                            MaterialSpec ms = MaterialCatalog.Get(chosen);
                            pixels[row + px] = ms.BaseColor.ToArgb();
                        }
                    }
                }
            }

            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(pixels, 0, bd.Scan0, pixels.Length);
            bmp.UnlockBits(bd);
            return bmp;
        }
    }

    public sealed class TargetPickerDialog : Form
    {
        private readonly TargetCardControl[] _cards;
        private readonly Panel _scrollPanel;
        private readonly AnimatedButton[] _filterButtons;
        private readonly Label _lblSelected;
        private readonly AnimatedButton _btnConfirm;
        private int _selectedIndex;
        private int _activeFilter = 0; // 0=All, 1=MBT, 2=WW2/IFV, 3=Labs

        public int SelectedIndex
        {
            get { return _selectedIndex; }
        }

        public TargetPickerDialog(int currentSelection)
        {
            _selectedIndex = Math.Max(0, Math.Min(SceneAssembler.AllTargets.Count - 1, currentSelection));

            Text = Loc.T("Ballistix LAB — Выбор техники и бронепреграды", "Ballistix LAB — Select Vehicle & Armor Target");
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(1180, 740);
            BackColor = Color.FromArgb(13, 17, 24);
            ForeColor = Color.FromArgb(232, 238, 246);
            Font = new Font("Segoe UI", 9.5f);

            // Header section
            Panel header = new Panel();
            header.SetBounds(0, 0, 1180, 74);
            header.BackColor = Color.FromArgb(17, 23, 33);
            Controls.Add(header);

            Label title = new Label();
            title.Text = Loc.T("ГАЛЕРЕЯ ТЕХНИКИ И БРОНЕПРЕГРАД", "VEHICLES & ARMOR TARGET GALLERY");
            title.Font = new Font("Segoe UI", 12.0f, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(238, 244, 252);
            title.SetBounds(18, 10, 560, 26);
            header.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = Loc.T("Нажмите на карточку для выбора (или двойной клик для быстрой загрузки)", "Click a card to select (or double-click to load immediately)");
            subtitle.Font = new Font("Segoe UI", 8.8f);
            subtitle.ForeColor = Color.FromArgb(148, 166, 192);
            subtitle.SetBounds(18, 40, 580, 20);
            header.Controls.Add(subtitle);

            string[] filters = {
                Loc.T("Все (", "All (") + SceneAssembler.AllTargets.Count + ")",
                Loc.T("ОБТ", "MBT"),
                Loc.T("ВМВ / БМП", "WW2 / IFV"),
                Loc.T("Стенды", "Test Rigs")
            };
            int[] filterWidths = { 96, 76, 126, 100 };
            _filterButtons = new AnimatedButton[filters.Length];
            int fx = 744;
            for (int i = 0; i < filters.Length; i++)
            {
                int idx = i;
                AnimatedButton fb = new AnimatedButton();
                fb.Text = filters[i];
                fb.Font = new Font("Segoe UI", 8.6f, FontStyle.Bold);
                fb.SetBounds(fx, 19, filterWidths[i], 34);
                fb.IsSelected = (i == 0);
                fb.AccentColor = Color.FromArgb(68, 148, 232);
                fb.Click += delegate { ApplyFilter(idx); };
                header.Controls.Add(fb);
                _filterButtons[i] = fb;
                fx += filterWidths[i] + 8;
            }

            // Scrollable card area
            _scrollPanel = new Panel();
            _scrollPanel.SetBounds(10, 82, 1160, 580);
            _scrollPanel.AutoScroll = true;
            _scrollPanel.BackColor = Color.FromArgb(13, 17, 24);
            Controls.Add(_scrollPanel);

            IList<TargetPreset> all = SceneAssembler.AllTargets;
            _cards = new TargetCardControl[all.Count];
            for (int i = 0; i < all.Count; i++)
            {
                int idx = i;
                TargetPreset preset = all[i];
                Bitmap thumb = BlueprintPreviewRenderer.GetCachedPresetThumbnail(preset, 224, 134);

                TargetCardControl card = new TargetCardControl(preset, thumb);
                card.IsSelected = (i == _selectedIndex);
                card.Click += delegate { SelectCard(idx, false); };
                card.DoubleClick += delegate { SelectCard(idx, true); };
                _cards[i] = card;
                _scrollPanel.Controls.Add(card);
            }

            LayoutCards();

            // Footer action bar
            Panel footer = new Panel();
            footer.SetBounds(0, 666, 1180, 74);
            footer.BackColor = Color.FromArgb(17, 23, 33);
            Controls.Add(footer);

            _lblSelected = new Label();
            _lblSelected.SetBounds(20, 15, 760, 44);
            _lblSelected.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _lblSelected.ForeColor = Color.FromArgb(165, 205, 248);
            footer.Controls.Add(_lblSelected);

            AnimatedButton btnCancel = new AnimatedButton();
            btnCancel.Text = Loc.T("Отмена", "Cancel");
            btnCancel.SetBounds(808, 16, 120, 40);
            btnCancel.BaseColor = Color.FromArgb(30, 38, 50);
            btnCancel.AccentColor = Color.FromArgb(130, 145, 168);
            btnCancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            footer.Controls.Add(btnCancel);

            _btnConfirm = new AnimatedButton();
            _btnConfirm.Text = Loc.T("ВЫБРАТЬ И ЗАГРУЗИТЬ", "SELECT & LOAD");
            _btnConfirm.SetBounds(940, 16, 220, 40);
            _btnConfirm.BaseColor = Color.FromArgb(34, 92, 58);
            _btnConfirm.AccentColor = Color.FromArgb(62, 184, 110);
            _btnConfirm.Click += delegate
            {
                DialogResult = DialogResult.OK;
                Close();
            };
            footer.Controls.Add(_btnConfirm);

            UpdateFooterText();
        }

        private void ApplyFilter(int filterIdx)
        {
            _activeFilter = filterIdx;
            for (int i = 0; i < _filterButtons.Length; i++)
            {
                _filterButtons[i].IsSelected = (i == filterIdx);
            }
            LayoutCards();
        }

        private bool MatchesFilter(TargetPreset p)
        {
            if (_activeFilter == 0) return true;
            if (_activeFilter == 1) return p.CategoryRu.Contains("ОБТ");
            if (_activeFilter == 2) return p.CategoryRu.Contains("ВМВ") || p.CategoryRu.Contains("БМП") || p.CategoryRu.Contains("БТР") || p.CategoryRu.Contains("ББМ");
            return p.CategoryRu.Contains("стенд") || p.CategoryRu.Contains("Стенд");
        }

        private void LayoutCards()
        {
            _scrollPanel.SuspendLayout();
            int col = 0;
            int row = 0;
            const int cardW = 554;
            const int cardH = 186;
            const int gapX = 14;
            const int gapY = 12;

            for (int i = 0; i < _cards.Length; i++)
            {
                TargetCardControl c = _cards[i];
                bool vis = MatchesFilter(c.Preset);
                c.Visible = vis;
                if (!vis) continue;

                int x = 8 + col * (cardW + gapX);
                int y = 6 + row * (cardH + gapY);
                c.SetBounds(x, y, cardW, cardH);

                col++;
                if (col >= 2)
                {
                    col = 0;
                    row++;
                }
            }
            _scrollPanel.ResumeLayout();
        }

        private void SelectCard(int idx, bool acceptImmediately)
        {
            _selectedIndex = idx;
            for (int i = 0; i < _cards.Length; i++)
            {
                _cards[i].IsSelected = (i == idx);
            }
            UpdateFooterText();
            if (acceptImmediately)
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        private void UpdateFooterText()
        {
            TargetPreset p = SceneAssembler.AllTargets[_selectedIndex];
            _lblSelected.Text = Loc.T("Выбрано: ", "Selected: ") + Loc.TargetName(p) + "\n" + Loc.TargetSummary(p);
        }
    }

    internal sealed class TargetCardControl : Control
    {
        public readonly TargetPreset Preset;
        private readonly Bitmap _thumb;
        private readonly Timer _anim;
        private bool _isSelected;
        private float _hoverAmt;
        private float _targetHover;
        private float _pressAmt;
        private float _targetPress;
        private float _ripple = 1f;
        private int _rx;
        private int _ry;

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

        public TargetCardControl(TargetPreset preset, Bitmap thumb)
        {
            Preset = preset;
            _thumb = thumb;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            Cursor = Cursors.Hand;
            _anim = new Timer();
            _anim.Interval = 16;
            _anim.Tick += OnAnimTick;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _anim != null)
            {
                _anim.Stop();
                _anim.Dispose();
            }
            base.Dispose(disposing);
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            bool more = false;
            float dh = _targetHover - _hoverAmt;
            if (Math.Abs(dh) > 0.01f) { _hoverAmt += dh * 0.25f; more = true; }
            else _hoverAmt = _targetHover;

            float dp = _targetPress - _pressAmt;
            if (Math.Abs(dp) > 0.01f) { _pressAmt += dp * 0.4f; more = true; }
            else _pressAmt = _targetPress;

            if (_ripple < 1.0f)
            {
                _ripple += 0.06f;
                if (_ripple >= 1.0f) _ripple = 1.0f;
                else more = true;
            }

            Invalidate();
            if (!more) _anim.Stop();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _targetHover = 1f;
            _anim.Start();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _targetHover = 0f;
            _targetPress = 0f;
            _anim.Start();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _targetPress = 1f;
                _rx = e.X;
                _ry = e.Y;
                _ripple = 0f;
                _anim.Start();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _targetPress = 0f;
            _anim.Start();
        }

        private static GraphicsPath RoundPath(RectangleF r, float radius)
        {
            GraphicsPath gp = new GraphicsPath();
            float d = radius * 2f;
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

            float dy = _pressAmt * 1.6f;
            RectangleF rect = new RectangleF(2f, 2f + dy, Width - 5f, Height - 5f);

            Color accent = Color.FromArgb(66, 152, 240);
            Color bgTop = _isSelected ? Color.FromArgb(28, 52, 84) : Color.FromArgb(24, 32, 46);
            Color bgBot = _isSelected ? Color.FromArgb(20, 36, 58) : Color.FromArgb(18, 24, 34);
            if (_hoverAmt > 0.01f && !_isSelected)
            {
                bgTop = Color.FromArgb(
                    (int)(bgTop.R + 10 * _hoverAmt),
                    (int)(bgTop.G + 14 * _hoverAmt),
                    (int)(bgTop.B + 22 * _hoverAmt));
            }

            Color borderCol = _isSelected
                ? Color.FromArgb(95, 178, 255)
                : Color.FromArgb(
                    (int)(46 + _hoverAmt * 42),
                    (int)(62 + _hoverAmt * 66),
                    (int)(86 + _hoverAmt * 102));

            using (GraphicsPath path = RoundPath(rect, 9f))
            {
                using (LinearGradientBrush lgb = new LinearGradientBrush(rect, bgTop, bgBot, LinearGradientMode.Vertical))
                {
                    g.FillPath(lgb, path);
                }

                if (_ripple < 1.0f)
                {
                    Region prev = g.Clip;
                    g.SetClip(path, CombineMode.Intersect);
                    float maxR = (float)Math.Sqrt(Width * Width + Height * Height);
                    float r = Math.Max(8f, maxR * _ripple);
                    int alpha = (int)(75f * (1f - _ripple));
                    using (SolidBrush rb = new SolidBrush(Color.FromArgb(alpha, 150, 210, 255)))
                    {
                        g.FillEllipse(rb, _rx - r, _ry - r, r * 2f, r * 2f);
                    }
                    g.Clip = prev;
                }

                using (Pen bp = new Pen(borderCol, _isSelected ? 1.8f : 1.1f))
                {
                    g.DrawPath(bp, path);
                }
            }

            // Cutaway Thumbnail Box on left
            Rectangle thumbRect = new Rectangle(12, 14 + (int)dy, 224, 134);
            if (_thumb != null)
            {
                g.DrawImage(_thumb, thumbRect);
            }
            using (Pen tp = new Pen(_isSelected ? Color.FromArgb(92, 168, 240) : Color.FromArgb(44, 58, 80), 1f))
            {
                g.DrawRectangle(tp, thumbRect);
            }

            // Text area on right
            int tx = 246;
            int tw = Width - tx - 14;

            // Category pill
            using (GraphicsPath pill = RoundPath(new RectangleF(tx, 14 + dy, 172f, 20f), 4f))
            using (SolidBrush pb = new SolidBrush(_isSelected ? Color.FromArgb(42, 102, 168) : Color.FromArgb(34, 48, 68)))
            using (Font catFont = new Font("Segoe UI", 7.4f, FontStyle.Bold))
            using (SolidBrush cb = new SolidBrush(Color.FromArgb(182, 216, 252)))
            using (StringFormat csf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.FillPath(pb, pill);
                g.DrawString(Loc.TargetCategory(Preset).ToUpperInvariant(), catFont, cb, new RectangleF(tx, 14 + dy, 172f, 20f), csf);
            }

            if (_isSelected)
            {
                using (Font chkF = new Font("Segoe UI", 7.6f, FontStyle.Bold))
                using (SolidBrush chkB = new SolidBrush(Color.FromArgb(110, 236, 156)))
                {
                    g.DrawString(Loc.T("ВЫБРАНО", "SELECTED"), chkF, chkB, Width - 74f, 16f + dy);
                }
            }

            using (Font titleF = new Font("Segoe UI", 8.9f, FontStyle.Bold))
            using (SolidBrush titleB = new SolidBrush(Color.FromArgb(242, 247, 255)))
            {
                g.DrawString(Loc.TargetName(Preset), titleF, titleB, new RectangleF(tx, 38 + dy, tw, 24));
            }

            using (Font specF = new Font("Segoe UI", 7.7f, FontStyle.Bold))
            using (SolidBrush specB = new SolidBrush(Color.FromArgb(124, 190, 248)))
            {
                g.DrawString(Loc.TargetSummary(Preset), specF, specB, new RectangleF(tx, 63 + dy, tw, 34));
            }

            using (Font descF = new Font("Segoe UI", 7.6f))
            using (SolidBrush descB = new SolidBrush(Color.FromArgb(166, 180, 202)))
            {
                g.DrawString(Loc.TargetDesc(Preset), descF, descB, new RectangleF(tx, 99 + dy, tw, 76));
            }
        }
    }
}
