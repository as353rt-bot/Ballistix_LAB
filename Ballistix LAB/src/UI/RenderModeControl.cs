using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Armorsan.Physics;

namespace Armorsan.UI
{
    internal sealed class BakedRenderFrame
    {
        public byte[] PngBytes;
        public SimTelemetry Telemetry;
    }

    internal sealed class RenderTimelineBar : Control
    {
        public int FrameCount;
        public int CurrentFrame;
        public int BakedCount;
        public Action<int> OnScrubFrame;

        private bool _dragging;

        public RenderTimelineBar()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                ScrubAtX(e.X);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) ScrubAtX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        private void ScrubAtX(int x)
        {
            int maxIdx = Math.Max(0, BakedCount - 1);
            if (maxIdx <= 0) return;
            int pad = 12;
            int usableW = Math.Max(1, Width - pad * 2);
            float t = Math.Max(0f, Math.Min(1f, (x - pad) / (float)usableW));
            int totalSlots = Math.Max(BakedCount, FrameCount);
            int idx = (int)Math.Round(t * Math.Max(1, totalSlots - 1));
            idx = Math.Max(0, Math.Min(maxIdx, idx));
            if (OnScrubFrame != null) OnScrubFrame(idx);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(14, 18, 26));

            int pad = 12;
            int trackW = Math.Max(10, Width - pad * 2);
            int trackY = Height / 2 - 4;
            int trackH = 8;

            using (SolidBrush bg = new SolidBrush(Color.FromArgb(30, 39, 54)))
            {
                g.FillRectangle(bg, pad, trackY, trackW, trackH);
            }

            int total = Math.Max(1, Math.Max(FrameCount, BakedCount));
            if (BakedCount > 0)
            {
                float bakedFrac = total > 1 ? Math.Min(1f, (BakedCount - 1) / (float)(total - 1)) : 1f;
                int bakedW = Math.Max(4, (int)(trackW * bakedFrac));
                using (SolidBrush bakedBr = new SolidBrush(Color.FromArgb(38, 92, 128)))
                {
                    g.FillRectangle(bakedBr, pad, trackY, bakedW, trackH);
                }

                float curFrac = total > 1 ? Math.Min(1f, CurrentFrame / (float)(total - 1)) : 0f;
                int curPx = pad + (int)(trackW * curFrac);
                using (SolidBrush curBr = new SolidBrush(Color.FromArgb(56, 189, 248)))
                {
                    g.FillRectangle(curBr, pad, trackY, Math.Max(2, curPx - pad), trackH);
                }

                // Frame tick marks
                int step = Math.Max(1, total / 40);
                using (Pen tp = new Pen(Color.FromArgb(65, 86, 114), 1f))
                {
                    for (int f = 0; f < total; f += step)
                    {
                        float uf = total > 1 ? f / (float)(total - 1) : 0f;
                        int tx = pad + (int)(trackW * uf);
                        g.DrawLine(tp, tx, trackY - 3, tx, trackY + trackH + 3);
                    }
                }

                // Playhead handle
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(245, 165, 38)))
                using (Pen hp = new Pen(Color.White, 1.5f))
                {
                    g.FillEllipse(hb, curPx - 7, trackY + trackH / 2 - 7, 14, 14);
                    g.DrawEllipse(hp, curPx - 7, trackY + trackH / 2 - 7, 14, 14);
                }
            }
        }
    }

    internal sealed class RenderViewportBox : Control
    {
        public Bitmap FrameImage;
        public string StatusOverlayTitle = "";
        public string StatusOverlaySub = "";
        public bool IsPreviewOnly = true;

        private readonly Font _fontBig = new Font("Segoe UI", 10.0f, FontStyle.Bold);
        private readonly Font _fontSmall = new Font("Consolas", 8.6f, FontStyle.Regular);

        public RenderViewportBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(11, 14, 19);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.FromArgb(11, 14, 19));
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            if (FrameImage != null)
            {
                float scale = Math.Min((float)Width / Math.Max(1, FrameImage.Width), (float)Height / Math.Max(1, FrameImage.Height));
                int dw = Math.Max(1, (int)(FrameImage.Width * scale));
                int dh = Math.Max(1, (int)(FrameImage.Height * scale));
                int dx = (Width - dw) / 2;
                int dy = (Height - dh) / 2;

                g.InterpolationMode = scale > 1.05f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                g.DrawImage(FrameImage, dx, dy, dw, dh);
            }

            if (!string.IsNullOrEmpty(StatusOverlayTitle))
            {
                SizeF sz = g.MeasureString(StatusOverlayTitle, _fontBig);
                SizeF sz2 = string.IsNullOrEmpty(StatusOverlaySub) ? SizeF.Empty : g.MeasureString(StatusOverlaySub, _fontSmall);
                int boxW = (int)Math.Max(sz.Width, sz2.Width) + 26;
                int boxH = string.IsNullOrEmpty(StatusOverlaySub) ? 34 : 56;
                using (SolidBrush br = new SolidBrush(Color.FromArgb(205, 13, 18, 26)))
                using (Pen bp = new Pen(IsPreviewOnly ? Color.FromArgb(95, 229, 155, 37) : Color.FromArgb(110, 56, 189, 248), 1f))
                {
                    g.FillRectangle(br, 14, 14, boxW, boxH);
                    g.DrawRectangle(bp, 14, 14, boxW, boxH);
                }
                using (SolidBrush tb = new SolidBrush(IsPreviewOnly ? Color.FromArgb(245, 175, 50) : Color.FromArgb(145, 220, 255)))
                {
                    g.DrawString(StatusOverlayTitle, _fontBig, tb, 26, 20);
                }
                if (!string.IsNullOrEmpty(StatusOverlaySub))
                {
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(205, 218, 232)))
                    {
                        g.DrawString(StatusOverlaySub, _fontSmall, sb, 26, 42);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fontBig.Dispose();
                _fontSmall.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public sealed class RenderModeControl : UserControl
    {
        private static readonly Color BgVoid = Color.FromArgb(11, 14, 19);
        private static readonly Color BgPanel = Color.FromArgb(19, 24, 34);
        private static readonly Color BgCard = Color.FromArgb(26, 33, 46);
        private static readonly Color BorderCol = Color.FromArgb(44, 58, 79);
        private static readonly Color TextMain = Color.FromArgb(230, 237, 243);
        private static readonly Color TextMuted = Color.FromArgb(145, 163, 184);
        private static readonly Color AccentAmber = Color.FromArgb(229, 155, 37);
        private static readonly Color AccentCyan = Color.FromArgb(56, 189, 248);
        private static readonly Color AccentGreen = Color.FromArgb(52, 211, 153);
        private static readonly Color AccentRed = Color.FromArgb(225, 82, 82);

        private RenderViewportBox _viewport;
        private Panel _transportBar;
        private RenderTimelineBar _timeline;
        private Panel _sidebar;

        private ComboBox _cmbArmorKind;
        private NumericUpDown _numThickMm;
        private NumericUpDown _numSlopeDeg;
        private ComboBox _cmbShell;
        private Label _lblShellInfo;
        private NumericUpDown _numVelMS;
        private NumericUpDown _numAngleDeg;
        private NumericUpDown _numCalMm;
        private NumericUpDown _numLenMm;
        private NumericUpDown _numFuzeMs;

        private ComboBox _cmbViewMode;
        private ComboBox _cmbFrameCount;
        private ComboBox _cmbStepDt;
        private ComboBox _cmbRes;
        private AnimatedButton _btnStartStopRender;
        private ProgressBar _progressBar;
        private Label _lblRenderProgress;
        private Label _lblRenderTelemetry;

        private AnimatedButton _btnPlay;
        private AnimatedButton _btnFirst;
        private AnimatedButton _btnPrev;
        private AnimatedButton _btnNext;
        private AnimatedButton _btnLast;
        private AnimatedButton _btnLoop;
        private AnimatedButton _btnSpd025;
        private AnimatedButton _btnSpd05;
        private AnimatedButton _btnSpd1;
        private AnimatedButton _btnSpd2;
        private AnimatedButton _btnSavePng;
        private Label _lblFrameInfo;

        private readonly List<BakedRenderFrame> _frames = new List<BakedRenderFrame>();
        private Bitmap _currentDisplayBmp;
        private int _displayedFrameIdx = -1;
        private int _targetTotalFrames = 120;
        private bool _isPlaying = false;
        private bool _loopPlayback = true;
        private double _playbackFpsMul = 1.0;
        private double _playbackAccumS = 0.0;
        private DateTime _lastTickUtc = DateTime.UtcNow;

        private Thread _workerThread;
        private volatile bool _isRendering = false;
        private volatile bool _cancelRequested = false;
        private int _renderedWidth = 1280;
        private int _renderedHeight = 720;

        private readonly System.Windows.Forms.Timer _uiTimer = new System.Windows.Forms.Timer();
        private bool _suppressPreviewRebuild = false;

        public bool IsRendering { get { return _isRendering; } }

        public RenderModeControl()
        {
            BackColor = BgVoid;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9.0f);

            BuildLayout();
            PopulateSelectors();
            BuildInstantPreviewFrame();

            _uiTimer.Interval = 25;
            _uiTimer.Tick += OnPlaybackTick;
            _uiTimer.Start();
        }

        public void SetInitialShell(int shellCatalogIndex)
        {
            if (shellCatalogIndex >= 0 && shellCatalogIndex < _cmbShell.Items.Count)
            {
                _cmbShell.SelectedIndex = shellCatalogIndex;
            }
        }

        public void RefreshLocalization()
        {
            if (_isRendering) return;
            int armorIdx = _cmbArmorKind != null ? _cmbArmorKind.SelectedIndex : 0;
            int shellIdx = _cmbShell != null ? _cmbShell.SelectedIndex : 0;
            int modeIdx = _cmbViewMode != null ? _cmbViewMode.SelectedIndex : 0;
            int frameIdx = _cmbFrameCount != null ? _cmbFrameCount.SelectedIndex : 1;
            int dtIdx = _cmbStepDt != null ? _cmbStepDt.SelectedIndex : 0;
            int resIdx = _cmbRes != null ? _cmbRes.SelectedIndex : 1;
            decimal thick = _numThickMm != null ? _numThickMm.Value : 90;
            decimal slope = _numSlopeDeg != null ? _numSlopeDeg.Value : 0;

            _sidebar.Controls.Clear();
            _transportBar.Controls.Clear();
            BuildSidebarControls();
            BuildTransportControls();
            PopulateSelectors();

            _suppressPreviewRebuild = true;
            if (armorIdx >= 0 && armorIdx < _cmbArmorKind.Items.Count) _cmbArmorKind.SelectedIndex = armorIdx;
            if (shellIdx >= 0 && shellIdx < _cmbShell.Items.Count) _cmbShell.SelectedIndex = shellIdx;
            if (modeIdx >= 0 && modeIdx < _cmbViewMode.Items.Count) _cmbViewMode.SelectedIndex = modeIdx;
            if (frameIdx >= 0 && frameIdx < _cmbFrameCount.Items.Count) _cmbFrameCount.SelectedIndex = frameIdx;
            if (dtIdx >= 0 && dtIdx < _cmbStepDt.Items.Count) _cmbStepDt.SelectedIndex = dtIdx;
            if (resIdx >= 0 && resIdx < _cmbRes.Items.Count) _cmbRes.SelectedIndex = resIdx;
            _numThickMm.Value = thick;
            _numSlopeDeg.Value = slope;
            SyncShellControlsFromCatalog(_cmbShell.SelectedIndex);
            _suppressPreviewRebuild = false;
            BuildInstantPreviewFrame();
        }

        private void BuildLayout()
        {
            _sidebar = new Panel();
            _sidebar.Dock = DockStyle.Right;
            _sidebar.Width = 348;
            _sidebar.BackColor = BgPanel;
            _sidebar.AutoScroll = true;
            _sidebar.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(BorderCol, 1f))
                {
                    pe.Graphics.DrawLine(p, 0, 0, 0, _sidebar.Height);
                }
            };
            Controls.Add(_sidebar);

            _transportBar = new Panel();
            _transportBar.Dock = DockStyle.Bottom;
            _transportBar.Height = 86;
            _transportBar.BackColor = BgPanel;
            _transportBar.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(BorderCol, 1f))
                {
                    pe.Graphics.DrawLine(p, 0, 0, _transportBar.Width, 0);
                }
            };
            Controls.Add(_transportBar);

            _viewport = new RenderViewportBox();
            _viewport.Dock = DockStyle.Fill;
            Controls.Add(_viewport);
            _viewport.BringToFront();

            BuildSidebarControls();
            BuildTransportControls();
        }

        private void BuildSidebarControls()
        {
            int y = 10;
            AddSideHeader(Loc.T("1. БРОНЯ КРУПНЫМ ПЛАНОМ", "1. CLOSE-UP ARMOR"), ref y);

            Label lDesc = new Label();
            lDesc.Text = Loc.T(
                "Только бронепреграда и снаряд (без танков и людей). Просчёт ~1 000 000 частиц.",
                "Armor plate & shell only (no tank/crew). High-precision ~1,000,000 particle simulation.");
            lDesc.Location = new Point(12, y);
            lDesc.Size = new Size(306, 42);
            lDesc.ForeColor = TextMuted;
            lDesc.Font = new Font("Segoe UI", 8.0f);
            _sidebar.Controls.Add(lDesc);
            y += 44;

            _cmbArmorKind = MakeCombo(y);
            _cmbArmorKind.SelectedIndexChanged += delegate { OnConfigChanged(); };
            _sidebar.Controls.Add(_cmbArmorKind);
            y += 30;

            _numThickMm = AddNumRow(Loc.T("Толщина брони (мм):", "Armor thickness (mm):"), 25, 240, 5, 0, ref y);
            _numThickMm.Value = 90;
            _numThickMm.ValueChanged += delegate { OnConfigChanged(); };

            _numSlopeDeg = AddNumRow(Loc.T("Наклон плиты (°):", "Plate slope (deg):"), 0, 70, 5, 0, ref y);
            _numSlopeDeg.Value = 0;
            _numSlopeDeg.ValueChanged += delegate { OnConfigChanged(); };

            y += 6;
            AddSideHeader(Loc.T("2. СНАРЯД КРУПНЫМ ПЛАНОМ", "2. CLOSE-UP PROJECTILE"), ref y);

            _cmbShell = MakeCombo(y);
            _cmbShell.SelectedIndexChanged += delegate { OnShellPresetChanged(); };
            _sidebar.Controls.Add(_cmbShell);
            y += 28;

            _lblShellInfo = new Label();
            _lblShellInfo.Location = new Point(12, y);
            _lblShellInfo.Size = new Size(308, 108);
            _lblShellInfo.BackColor = BgCard;
            _lblShellInfo.ForeColor = Color.FromArgb(175, 210, 242);
            _lblShellInfo.Font = new Font("Segoe UI", 7.8f);
            _lblShellInfo.Padding = new Padding(6, 5, 6, 5);
            _lblShellInfo.BorderStyle = BorderStyle.FixedSingle;
            _sidebar.Controls.Add(_lblShellInfo);
            y += 114;

            _numVelMS = AddNumRow(Loc.T("Скорость (м/с):", "Velocity (m/s):"), 100, 4500, 25, 0, ref y);
            _numVelMS.ValueChanged += delegate { OnConfigChanged(); };

            _numAngleDeg = AddNumRow(Loc.T("Угол полёта (°):", "Flight angle (deg):"), -40, 40, 1, 1, ref y);
            _numAngleDeg.Value = 0;
            _numAngleDeg.ValueChanged += delegate { OnConfigChanged(); };

            _numCalMm = AddNumRow(Loc.T("Калибр (мм):", "Caliber (mm):"), 5, 900, 2, 0, ref y);
            _numCalMm.ValueChanged += delegate { OnConfigChanged(); };

            _numLenMm = AddNumRow(Loc.T("Длина снаряда (мм):", "Shell length (mm):"), 10, 4000, 10, 0, ref y);
            _numLenMm.ValueChanged += delegate { OnConfigChanged(); };

            _numFuzeMs = AddNumRow(Loc.T("Взрыватель (мс):", "Fuze delay (ms):"), 0, 100, 0.05m, 2, ref y);
            _numFuzeMs.ValueChanged += delegate { OnConfigChanged(); };

            y += 6;
            AddSideHeader(Loc.T("3. ОФФЛАЙН-РЕНДЕР (~1 000 000 Ч.)", "3. OFFLINE RENDER (~1,000,000 P.)"), ref y);

            _cmbViewMode = MakeCombo(y);
            _cmbViewMode.Items.AddRange(new object[]
            {
                Loc.T("Обычный (металл и огонь)", "Normal (metal & fire)"),
                Loc.T("Тепловизор (температура)", "Thermal (temperature)"),
                Loc.T("Скорость частиц (м/с)", "Particle speed (m/s)"),
                Loc.T("Повреждения (трещины/связи)", "Damage (cracks/bonds)"),
                Loc.T("Рентген (материалы и ВВ)", "X-Ray (materials & HE)")
            });
            _cmbViewMode.SelectedIndex = 0;
            _cmbViewMode.SelectedIndexChanged += delegate { OnConfigChanged(); };
            _sidebar.Controls.Add(_cmbViewMode);
            y += 30;

            _cmbFrameCount = MakeCombo(y);
            _cmbFrameCount.Items.AddRange(new object[]
            {
                Loc.T("60 кадров (быстро)", "60 frames (fast)"),
                Loc.T("100 кадров (оптимально)", "100 frames (optimal)"),
                Loc.T("140 кадров (подробно)", "140 frames (detailed)"),
                Loc.T("200 кадров (полный пролёт)", "200 frames (full pass)")
            });
            _cmbFrameCount.SelectedIndex = 1;
            _sidebar.Controls.Add(_cmbFrameCount);
            y += 30;

            _cmbStepDt = MakeCombo(y);
            _cmbStepDt.Items.AddRange(new object[]
            {
                Loc.T("Шаг кадра: Авто (под скорость)", "Frame step: Auto (by speed)"),
                Loc.T("Шаг кадра: 2 мкс (ультра-замедл.)", "Frame step: 2 us (ultra-slow)"),
                Loc.T("Шаг кадра: 4 мкс (рекомендуется)", "Frame step: 4 us (recommended)"),
                Loc.T("Шаг кадра: 6 мкс (быстрое время)", "Frame step: 6 us (faster time)"),
                Loc.T("Шаг кадра: 10 мкс (длинный интервал)", "Frame step: 10 us (long interval)")
            });
            _cmbStepDt.SelectedIndex = 0;
            _sidebar.Controls.Add(_cmbStepDt);
            y += 30;

            _cmbRes = MakeCombo(y);
            _cmbRes.Items.AddRange(new object[]
            {
                Loc.T("Разрешение: 960 x 540 (Быстро)", "Resolution: 960 x 540 (Fast)"),
                Loc.T("Разрешение: 1280 x 720 (HD, реком.)", "Resolution: 1280 x 720 (HD, rec.)"),
                Loc.T("Разрешение: 1600 x 900 (HD+ детали)", "Resolution: 1600 x 900 (HD+ detail)")
            });
            _cmbRes.SelectedIndex = 1;
            _cmbRes.SelectedIndexChanged += delegate { OnConfigChanged(); };
            _sidebar.Controls.Add(_cmbRes);
            y += 34;

            _btnStartStopRender = MakeBtn(Loc.T("ЗАПУСТИТЬ РЕНДЕР (1М ЧАСТИЦ)", "START RENDER (1M PARTICLES)"), 12, y, 308, 42, Color.FromArgb(30, 82, 52), AccentGreen);
            _btnStartStopRender.Font = new Font("Segoe UI", 9.4f, FontStyle.Bold);
            _btnStartStopRender.Click += delegate { OnStartStopRenderClicked(); };
            _sidebar.Controls.Add(_btnStartStopRender);
            y += 50;

            _progressBar = new ProgressBar();
            _progressBar.Location = new Point(12, y);
            _progressBar.Size = new Size(308, 16);
            _progressBar.Minimum = 0;
            _progressBar.Maximum = 100;
            _sidebar.Controls.Add(_progressBar);
            y += 22;

            _lblRenderProgress = new Label();
            _lblRenderProgress.Location = new Point(12, y);
            _lblRenderProgress.Size = new Size(308, 36);
            _lblRenderProgress.ForeColor = AccentCyan;
            _lblRenderProgress.Font = new Font("Consolas", 8.2f, FontStyle.Bold);
            _lblRenderProgress.Text = Loc.T("Нажмите РЕНДЕР для просчёта 1 000 000 частиц", "Press START RENDER to bake 1,000,000 particles");
            _sidebar.Controls.Add(_lblRenderProgress);
            y += 42;

            AddSideHeader(Loc.T("4. ТЕЛЕМЕТРИЯ КАДРА", "4. FRAME TELEMETRY"), ref y);

            _lblRenderTelemetry = new Label();
            _lblRenderTelemetry.Location = new Point(12, y);
            _lblRenderTelemetry.Size = new Size(308, 210);
            _lblRenderTelemetry.BackColor = BgCard;
            _lblRenderTelemetry.ForeColor = TextMain;
            _lblRenderTelemetry.Font = new Font("Consolas", 8.3f);
            _lblRenderTelemetry.Padding = new Padding(8);
            _lblRenderTelemetry.Text = Loc.T("Предпросмотр компоновки.\nПосле рендера здесь будет телеметрия каждого кадра.", "Layout preview.\nPer-frame telemetry will appear here after rendering.");
            _sidebar.Controls.Add(_lblRenderTelemetry);
        }

        private void BuildTransportControls()
        {
            _timeline = new RenderTimelineBar();
            _timeline.Dock = DockStyle.Top;
            _timeline.Height = 32;
            _timeline.OnScrubFrame = delegate(int idx)
            {
                _isPlaying = false;
                ShowBakedFrame(idx);
                RefreshPlaybackButtons();
            };
            _transportBar.Controls.Add(_timeline);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.FlowDirection = FlowDirection.LeftToRight;
            row.WrapContents = false;
            row.Padding = new Padding(8, 8, 8, 6);
            row.BackColor = BgPanel;
            _transportBar.Controls.Add(row);
            row.BringToFront();

            _btnPlay = MakeBtn(Loc.T("СМОТРЕТЬ", "PLAY"), 94, 34, Color.FromArgb(30, 68, 108), AccentCyan);
            _btnPlay.Margin = new Padding(2, 0, 6, 0);
            _btnPlay.Click += delegate { TogglePlayback(); };
            row.Controls.Add(_btnPlay);

            _btnFirst = MakeBtn("|<", 34, 34, BgCard, AccentCyan);
            _btnFirst.Margin = new Padding(2, 0, 2, 0);
            _btnFirst.Click += delegate { JumpFrame(0); };
            row.Controls.Add(_btnFirst);

            _btnPrev = MakeBtn("<", 34, 34, BgCard, AccentCyan);
            _btnPrev.Margin = new Padding(2, 0, 2, 0);
            _btnPrev.Click += delegate { JumpFrame(_displayedFrameIdx - 1); };
            row.Controls.Add(_btnPrev);

            _btnNext = MakeBtn(">", 34, 34, BgCard, AccentCyan);
            _btnNext.Margin = new Padding(2, 0, 2, 0);
            _btnNext.Click += delegate { JumpFrame(_displayedFrameIdx + 1); };
            row.Controls.Add(_btnNext);

            _btnLast = MakeBtn(">|", 34, 34, BgCard, AccentCyan);
            _btnLast.Margin = new Padding(2, 0, 8, 0);
            _btnLast.Click += delegate { JumpFrame(_frames.Count - 1); };
            row.Controls.Add(_btnLast);

            _btnLoop = MakeBtn(Loc.T("Повтор", "Loop"), 68, 34, BgCard, AccentGreen);
            _btnLoop.Margin = new Padding(2, 0, 8, 0);
            _btnLoop.IsSelected = true;
            _btnLoop.Click += delegate
            {
                _loopPlayback = !_loopPlayback;
                RefreshPlaybackButtons();
            };
            row.Controls.Add(_btnLoop);

            _btnSpd025 = MakeBtn("0.25x", 56, 34, BgCard, AccentAmber);
            _btnSpd025.Margin = new Padding(2, 0, 2, 0);
            _btnSpd025.Click += delegate { SetPlaybackSpeed(0.25); };
            _btnSpd05 = MakeBtn("0.5x", 50, 34, BgCard, AccentAmber);
            _btnSpd05.Margin = new Padding(2, 0, 2, 0);
            _btnSpd05.Click += delegate { SetPlaybackSpeed(0.5); };
            _btnSpd1 = MakeBtn("1x", 38, 34, BgCard, AccentAmber);
            _btnSpd1.Margin = new Padding(2, 0, 2, 0);
            _btnSpd1.Click += delegate { SetPlaybackSpeed(1.0); };
            _btnSpd2 = MakeBtn("2x", 38, 34, BgCard, AccentAmber);
            _btnSpd2.Margin = new Padding(2, 0, 8, 0);
            _btnSpd2.Click += delegate { SetPlaybackSpeed(2.0); };
            row.Controls.Add(_btnSpd025);
            row.Controls.Add(_btnSpd05);
            row.Controls.Add(_btnSpd1);
            row.Controls.Add(_btnSpd2);

            _btnSavePng = MakeBtn(Loc.T("Сохранить PNG", "Save PNG"), 132, 34, BgCard, AccentCyan);
            _btnSavePng.Margin = new Padding(2, 0, 10, 0);
            _btnSavePng.Click += delegate { SaveCurrentFramePng(); };
            row.Controls.Add(_btnSavePng);

            _lblFrameInfo = new Label();
            _lblFrameInfo.AutoSize = false;
            _lblFrameInfo.Size = new Size(220, 34);
            _lblFrameInfo.ForeColor = TextMain;
            _lblFrameInfo.Font = new Font("Consolas", 8.6f, FontStyle.Bold);
            _lblFrameInfo.TextAlign = ContentAlignment.MiddleLeft;
            _lblFrameInfo.Text = Loc.T("Нет отрендеренных кадров", "No rendered frames yet");
            row.Controls.Add(_lblFrameInfo);

            RefreshPlaybackButtons();
        }

        private void PopulateSelectors()
        {
            _suppressPreviewRebuild = true;
            _cmbArmorKind.Items.Clear();
            foreach (SceneAssembler.MacroArmorKind k in Enum.GetValues(typeof(SceneAssembler.MacroArmorKind)))
            {
                _cmbArmorKind.Items.Add(Loc.MacroArmorName(k));
            }
            _cmbArmorKind.SelectedIndex = 0;

            _cmbShell.Items.Clear();
            for (int i = 0; i < ShellCatalog.All.Count; i++)
            {
                _cmbShell.Items.Add(Loc.ShellName(ShellCatalog.All[i]));
            }
            // Default to iconic 88 mm APHE or APFSDS
            int defIdx = 0;
            for (int i = 0; i < ShellCatalog.All.Count; i++)
            {
                if (ShellCatalog.All[i].Id == "aphe_88_pzgr39") { defIdx = i; break; }
            }
            _cmbShell.SelectedIndex = defIdx;
            SyncShellControlsFromCatalog(defIdx);
            _suppressPreviewRebuild = false;
        }

        private void SyncShellControlsFromCatalog(int idx)
        {
            if (idx < 0 || idx >= ShellCatalog.All.Count) return;
            ShellSpec s = ShellCatalog.All[idx];
            _numVelMS.Value = Math.Max(_numVelMS.Minimum, Math.Min(_numVelMS.Maximum, (decimal)s.VelocityMS));
            _numCalMm.Value = Math.Max(_numCalMm.Minimum, Math.Min(_numCalMm.Maximum, (decimal)s.CaliberMm));
            _numLenMm.Value = Math.Max(_numLenMm.Minimum, Math.Min(_numLenMm.Maximum, (decimal)s.LengthMm));
            bool hasFuze = (s.HasExplosiveCore || s.Type == AmmoType.APHE ||
                s.Type == AmmoType.HE || s.Type == AmmoType.HESH || s.Type == AmmoType.HEAT);
            float fMs = s.GetEffectiveFuzeDelayS() * 1000f;
            _numFuzeMs.Enabled = hasFuze;
            _numFuzeMs.Value = Math.Max(_numFuzeMs.Minimum, Math.Min(_numFuzeMs.Maximum, (decimal)fMs));
            if (_lblShellInfo != null)
            {
                _lblShellInfo.Text = string.Format(
                    Loc.T("Состав: {0}\nПробитие (RHA): {1}\nВзрыватель ({2}): {3}",
                          "Composition: {0}\nPenetration (RHA): {1}\nFuze ({2}): {3}"),
                    Loc.ShellComp(s),
                    !string.IsNullOrEmpty(s.PenetrationRhaRu) ? s.PenetrationRhaRu : Loc.T("расчётное", "computed"),
                    s.FuzeNameRu ?? "—",
                    hasFuze ? string.Format(Loc.T("{0:F2} мс ({1:F5} с, чувств. {2:F0} мм)", "{0:F2} ms ({1:F5} s, sens. {2:F0} mm)"), fMs, fMs * 0.001f, s.ArmorSensitivityMm) : Loc.T("нет", "none"));
            }
        }

        private void OnShellPresetChanged()
        {
            if (_cmbShell.SelectedIndex < 0 || _cmbShell.SelectedIndex >= ShellCatalog.All.Count) return;
            _suppressPreviewRebuild = true;
            SyncShellControlsFromCatalog(_cmbShell.SelectedIndex);
            _suppressPreviewRebuild = false;
            OnConfigChanged();
        }

        private void OnConfigChanged()
        {
            if (_suppressPreviewRebuild || _isRendering) return;
            BuildInstantPreviewFrame();
        }

        private SceneAssembler.MacroRenderConfig ReadConfigFromUi(int particleBudget)
        {
            SceneAssembler.MacroRenderConfig cfg = new SceneAssembler.MacroRenderConfig();
            cfg.ArmorKind = (SceneAssembler.MacroArmorKind)Math.Max(0, _cmbArmorKind.SelectedIndex);
            cfg.ArmorThicknessMm = (float)_numThickMm.Value;
            cfg.ArmorSlopeDeg = (float)_numSlopeDeg.Value;
            cfg.ShellIndex = Math.Max(0, _cmbShell.SelectedIndex);
            cfg.VelocityOverrideMS = (float)_numVelMS.Value;
            cfg.AngleOverrideDeg = (float)_numAngleDeg.Value;
            cfg.CaliberOverrideMm = (float)_numCalMm.Value;
            cfg.LengthOverrideMm = (float)_numLenMm.Value;
            cfg.FuzeDelayOverrideMs = _numFuzeMs.Enabled ? (float)_numFuzeMs.Value : -1f;
            cfg.TargetParticles = particleBudget;
            return cfg;
        }

        private void GetRenderResolution(out int w, out int h)
        {
            int idx = _cmbRes != null ? _cmbRes.SelectedIndex : 1;
            if (idx == 0) { w = 960; h = 540; }
            else if (idx == 2) { w = 1600; h = 900; }
            else { w = 1280; h = 720; }
        }

        private SimViewMode GetSelectedViewMode()
        {
            int idx = _cmbViewMode != null ? _cmbViewMode.SelectedIndex : 0;
            if (idx < 0 || idx > 4) idx = 0;
            return (SimViewMode)idx;
        }

        private int GetSelectedFrameCount()
        {
            int idx = _cmbFrameCount != null ? _cmbFrameCount.SelectedIndex : 1;
            if (idx == 0) return 60;
            if (idx == 2) return 140;
            if (idx == 3) return 200;
            return 100;
        }

        private double GetSelectedFrameDtS(ShellSpec shell, float spanW)
        {
            int idx = _cmbStepDt != null ? _cmbStepDt.SelectedIndex : 0;
            if (idx == 1) return 0.000002;
            if (idx == 2) return 0.000004;
            if (idx == 3) return 0.000006;
            if (idx == 4) return 0.000010;

            int totalF = GetSelectedFrameCount();
            float vel = Math.Max(180f, (float)_numVelMS.Value);
            double totalTravelM = Math.Max(0.28f, spanW * 0.78f);
            double autoDt = (totalTravelM / vel) / Math.Max(40, totalF - 8);
            if (shell.Type == AmmoType.HEAT || shell.Type == AmmoType.HESH)
            {
                autoDt = Math.Max(0.0000025, Math.Min(0.0000055, autoDt));
            }
            return Math.Max(0.0000015, Math.Min(0.0000080, autoDt));
        }

        private void BuildInstantPreviewFrame()
        {
            if (_isRendering) return;
            _isPlaying = false;
            ClearBakedFrames();

            // Lightweight ~26k preview for instant UI responsiveness before user starts the 1M offline render
            SceneAssembler.MacroRenderConfig cfg = ReadConfigFromUi(26000);
            ParticleWorld prevWorld = new ParticleWorld();
            SceneAssembler.MacroCameraFit cam;
            SceneAssembler.AssembleMacroRenderScene(prevWorld, cfg, out cam);

            int rw, rh;
            GetRenderResolution(out rw, out rh);
            float ppm = FitPpmForSize(cam, rw, rh);
            Bitmap bmp = SimRenderer.RenderWorldToBitmap(prevWorld, GetSelectedViewMode(), true, cam.CamX, cam.CamY, ppm, rw, rh);

            SetViewportBitmap(bmp);
            _viewport.IsPreviewOnly = true;
            _viewport.StatusOverlayTitle = Loc.T(
                "ПРЕДПРОСМОТР СЦЕНЫ (КРУПНЫЙ ПЛАН: ТОЛЬКО БРОНЯ И СНАРЯД)",
                "SCENE PREVIEW (CLOSE-UP: ARMOR & SHELL ONLY)");
            _viewport.StatusOverlaySub = string.Format(
                Loc.T("При запуске: 1 000 000 частиц | Толщина: {0:F0} мм | Наклон: {1:F0}°",
                      "On start: 1,000,000 particles | Thickness: {0:F0} mm | Slope: {1:F0}°"),
                cfg.ArmorThicknessMm, cfg.ArmorSlopeDeg);
            _viewport.Invalidate();

            _lblFrameInfo.Text = Loc.T("Нажмите «ЗАПУСТИТЬ РЕНДЕР» справа", "Press «START RENDER» on the right");
            _lblRenderProgress.Text = Loc.T("Готово к оффлайн-рендеру 1 000 000 частиц", "Ready for 1,000,000 particle offline render");
            ShellSpec curS = ShellCatalog.All[cfg.ShellIndex];
            string fuzeInfo = cfg.FuzeDelayOverrideMs >= 0f
                ? string.Format(Loc.T("{0:F2} мс ({1:F5} с)", "{0:F2} ms ({1:F5} s)"), cfg.FuzeDelayOverrideMs, cfg.FuzeDelayOverrideMs * 0.001f)
                : Loc.T("нет (кинетический)", "none (kinetic)");
            _lblRenderTelemetry.Text = string.Format(
                Loc.T("Сцена макро-рендера:\nПреграда: {0}\nТолщина: {1:F0} мм | Наклон: {2:F0}°\nСнаряд: {3}\nКалибр: {4:F0} мм | Длина: {5:F0} мм\nСкорость: {6:F0} м/с | Взрыватель: {7}\n\nБез танков и людей (~1М частиц).",
                      "Macro Render Scene:\nTarget: {0}\nThickness: {1:F0} mm | Slope: {2:F0}°\nShell: {3}\nCaliber: {4:F0} mm | Length: {5:F0} mm\nVelocity: {6:F0} m/s | Fuze: {7}\n\nNo tank/crew (~1M particles)."),
                Loc.MacroArmorName(cfg.ArmorKind),
                cfg.ArmorThicknessMm,
                cfg.ArmorSlopeDeg,
                Loc.ShellName(curS),
                cfg.CaliberOverrideMm,
                cfg.LengthOverrideMm,
                cfg.VelocityOverrideMS,
                fuzeInfo);
            RefreshPlaybackButtons();
        }

        private static float FitPpmForSize(SceneAssembler.MacroCameraFit cam, int w, int h)
        {
            float sx = (w * 0.90f) / Math.Max(0.15f, cam.FocusSpanW);
            float sy = (h * 0.88f) / Math.Max(0.15f, cam.FocusSpanH);
            return Math.Min(sx, sy);
        }

        private void OnStartStopRenderClicked()
        {
            if (_isRendering)
            {
                _cancelRequested = true;
                _btnStartStopRender.Enabled = false;
                _lblRenderProgress.Text = Loc.T("Остановка после текущего кадра...", "Stopping after current frame...");
                return;
            }
            StartOfflineRender();
        }

        private void StartOfflineRender()
        {
            _isPlaying = false;
            _cancelRequested = false;
            _isRendering = true;
            ClearBakedFrames();

            SceneAssembler.MacroRenderConfig cfg = ReadConfigFromUi(1000000);
            GetRenderResolution(out _renderedWidth, out _renderedHeight);
            int totalFrames = GetSelectedFrameCount();
            _targetTotalFrames = totalFrames;
            ShellSpec refShell = ShellCatalog.All[cfg.ShellIndex];
            SimViewMode viewMode = GetSelectedViewMode();

            _timeline.FrameCount = totalFrames;
            _timeline.BakedCount = 0;
            _timeline.CurrentFrame = 0;
            _timeline.Invalidate();

            _progressBar.Value = 0;
            _progressBar.Maximum = totalFrames;
            SetSidebarEditEnabled(false);

            _btnStartStopRender.Text = Loc.T("ОСТАНОВИТЬ (СМОТРЕТЬ ГОТОВОЕ)", "STOP (VIEW BAKED FRAMES)");
            _btnStartStopRender.BaseColor = Color.FromArgb(105, 32, 32);
            _btnStartStopRender.AccentColor = AccentRed;
            _lblRenderProgress.Text = Loc.T("Сборка ~1 000 000 частиц и связей...", "Assembling ~1,000,000 particles & bonds...");

            int rw = _renderedWidth;
            int rh = _renderedHeight;
            double velOverride = cfg.VelocityOverrideMS;

            _workerThread = new Thread(delegate()
            {
                ParticleWorld w = null;
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    w = new ParticleWorld();
                    w.EnableGravity = false; // Microsecond macro timescales have negligible gravity sag
                    SceneAssembler.MacroCameraFit cam;
                    SceneAssembler.AssembleMacroRenderScene(w, cfg, out cam);
                    double frameDtS = GetSelectedFrameDtS(refShell, cam.FocusSpanW);
                    float ppm = FitPpmForSize(cam, rw, rh);
                    int[] pixelScratch = new int[rw * rh];
                    int actualParticles = w.Count;

                    for (int f = 0; f < totalFrames; f++)
                    {
                        if (_cancelRequested) break;

                        if (f > 0)
                        {
                            w.Step(frameDtS);
                        }

                        SimRenderer.RenderWorldIntoBuffer(w, viewMode, true, cam.CamX, cam.CamY, ppm, pixelScratch, rw, rh);
                        SimTelemetry tel = w.GatherTelemetry();

                        Bitmap previewBmp = new Bitmap(rw, rh, PixelFormat.Format32bppArgb);
                        SimRenderer.CopyBufferToBitmap(pixelScratch, rw, rh, previewBmp);

                        BakedRenderFrame bf = new BakedRenderFrame
                        {
                            Telemetry = tel
                        };
                        using (Bitmap pngBmp = new Bitmap(rw, rh, PixelFormat.Format32bppArgb))
                        {
                            SimRenderer.CopyBufferToBitmap(pixelScratch, rw, rh, pngBmp);
                            using (MemoryStream ms = new MemoryStream())
                            {
                                pngBmp.Save(ms, ImageFormat.Png);
                                bf.PngBytes = ms.ToArray();
                            }
                        }

                        int frameIdx = f;
                        double elapsedS = sw.Elapsed.TotalSeconds;
                        double secPerFrame = elapsedS / Math.Max(1, f + 1);
                        double etaS = secPerFrame * Math.Max(0, totalFrames - (f + 1));

                        BeginInvoke(new Action(delegate()
                        {
                            if (IsDisposed) { previewBmp.Dispose(); return; }
                            _frames.Add(bf);
                            _displayedFrameIdx = frameIdx;
                            SetViewportBitmap(previewBmp);
                            _viewport.IsPreviewOnly = false;
                            _viewport.StatusOverlayTitle = string.Format(Loc.T("РЕНДЕР 1М: КАДР {0} / {1} ({2:N0} ч.)", "1M RENDER: FRAME {0} / {1} ({2:N0} p.)"),
                                frameIdx + 1, totalFrames, actualParticles);
                            _viewport.StatusOverlaySub = string.Format(Loc.T("t = {0:F1} мкс | Ост. ~{1:F0} с | Связей порвано: {2:N0}", "t = {0:F1} us | ETA ~{1:F0} s | Broken bonds: {2:N0}"),
                                tel.SimTimeUs, etaS, tel.BrokenBonds);
                            _viewport.Invalidate();

                            _progressBar.Value = Math.Min(_progressBar.Maximum, frameIdx + 1);
                            _lblRenderProgress.Text = string.Format(Loc.T("Кадр {0}/{1} | {2:N0} ч. | ~{3:F0} сек ост.", "Frame {0}/{1} | {2:N0} p. | ~{3:F0}s left"),
                                frameIdx + 1, totalFrames, actualParticles, etaS);
                            _timeline.BakedCount = _frames.Count;
                            _timeline.CurrentFrame = frameIdx;
                            _timeline.Invalidate();
                            UpdateTelemetryText(tel, actualParticles, frameIdx + 1, _frames.Count);
                            _lblFrameInfo.Text = string.Format(Loc.T("Кадр {0}/{1} | t={2:F1} мкс", "Frame {0}/{1} | t={2:F1} us"),
                                frameIdx + 1, totalFrames, tel.SimTimeUs);
                        }));
                    }
                }
                catch (Exception ex)
                {
                    string errMsg = ex.Message;
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke(new Action(delegate()
                        {
                            _lblRenderProgress.Text = "Ошибка рендера: " + errMsg;
                        }));
                    }
                }
                finally
                {
                    w = null;
                    GC.Collect();
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke(new Action(delegate()
                        {
                            FinishOfflineRender();
                        }));
                    }
                }
            });
            _workerThread.IsBackground = true;
            _workerThread.Name = "Armorsan1MOfflineRender";
            _workerThread.Start();
        }

        private void FinishOfflineRender()
        {
            _isRendering = false;
            _cancelRequested = false;
            SetSidebarEditEnabled(true);
            _btnStartStopRender.Enabled = true;
            _btnStartStopRender.Text = Loc.T("ПЕРЕРЕНДЕРИТЬ (1М ЧАСТИЦ)", "RE-RENDER (1M PARTICLES)");
            _btnStartStopRender.BaseColor = Color.FromArgb(30, 82, 52);
            _btnStartStopRender.AccentColor = AccentGreen;

            if (_frames.Count > 0)
            {
                _lblRenderProgress.Text = string.Format(Loc.T("Готово! Снято {0} кадров ({1:N0} частиц).", "Done! Baked {0} frames ({1:N0} particles)."),
                    _frames.Count, _frames[0].Telemetry.TotalParticles);
                ShowBakedFrame(0);
                _isPlaying = true;
                _lastTickUtc = DateTime.UtcNow;
                _playbackAccumS = 0.0;
            }
            RefreshPlaybackButtons();
        }

        public void CancelActiveRender()
        {
            if (_isRendering)
            {
                _cancelRequested = true;
            }
            _isPlaying = false;
        }

        private void ClearBakedFrames()
        {
            _frames.Clear();
            _displayedFrameIdx = -1;
            _timeline.BakedCount = 0;
            _timeline.CurrentFrame = 0;
            _timeline.Invalidate();
        }

        private void SetSidebarEditEnabled(bool enabled)
        {
            _cmbArmorKind.Enabled = enabled;
            _numThickMm.Enabled = enabled;
            _numSlopeDeg.Enabled = enabled;
            _cmbShell.Enabled = enabled;
            _numVelMS.Enabled = enabled;
            _numAngleDeg.Enabled = enabled;
            _numCalMm.Enabled = enabled;
            _numLenMm.Enabled = enabled;
            bool hasFuze = enabled;
            if (_cmbShell.SelectedIndex >= 0 && _cmbShell.SelectedIndex < ShellCatalog.All.Count)
            {
                ShellSpec ss = ShellCatalog.All[_cmbShell.SelectedIndex];
                hasFuze = enabled && (ss.HasExplosiveCore || ss.Type == AmmoType.APHE ||
                    ss.Type == AmmoType.HE || ss.Type == AmmoType.HESH || ss.Type == AmmoType.HEAT);
            }
            _numFuzeMs.Enabled = hasFuze;
            _cmbViewMode.Enabled = enabled;
            _cmbFrameCount.Enabled = enabled;
            _cmbStepDt.Enabled = enabled;
            _cmbRes.Enabled = enabled;
        }

        private void SetViewportBitmap(Bitmap bmp)
        {
            Bitmap old = _currentDisplayBmp;
            _currentDisplayBmp = bmp;
            _viewport.FrameImage = bmp;
            if (old != null) old.Dispose();
        }

        private void ShowBakedFrame(int idx)
        {
            if (_frames.Count == 0) return;
            idx = Math.Max(0, Math.Min(_frames.Count - 1, idx));
            _displayedFrameIdx = idx;

            BakedRenderFrame bf = _frames[idx];
            using (MemoryStream ms = new MemoryStream(bf.PngBytes, false))
            {
                Bitmap bmp = new Bitmap(ms);
                SetViewportBitmap(bmp);
            }

            _viewport.IsPreviewOnly = false;
            _viewport.StatusOverlayTitle = string.Format(Loc.T("1M МАКРО-АНИМАЦИЯ • КАДР {0} / {1} ({2:N0} ч.)", "1M MACRO ANIMATION • FRAME {0} / {1} ({2:N0} p.)"),
                idx + 1, _frames.Count, bf.Telemetry.TotalParticles);
            _viewport.StatusOverlaySub = string.Format(Loc.T("t = {0:F1} мкс | v = {1:F0} м/с | Разрушено связей: {2:N0}", "t = {0:F1} us | v = {1:F0} m/s | Broken bonds: {2:N0}"),
                bf.Telemetry.SimTimeUs, bf.Telemetry.ProjectileSpeedMS, bf.Telemetry.BrokenBonds);
            _viewport.Invalidate();

            _timeline.BakedCount = _frames.Count;
            _timeline.FrameCount = _frames.Count;
            _timeline.CurrentFrame = idx;
            _timeline.Invalidate();

            _lblFrameInfo.Text = string.Format(Loc.T("Кадр {0}/{1} | t={2:F1} мкс | {3:N0} ч.", "Frame {0}/{1} | t={2:F1} us | {3:N0} p."),
                idx + 1, _frames.Count, bf.Telemetry.SimTimeUs, bf.Telemetry.TotalParticles);
            UpdateTelemetryText(bf.Telemetry, bf.Telemetry.TotalParticles, idx + 1, _frames.Count);
        }

        private void UpdateTelemetryText(SimTelemetry tel, int totalP, int frameNum, int totalF)
        {
            string fuzeStr = string.IsNullOrEmpty(tel.FuzeStatusRu) ? "—" : Loc.TranslateFuzeStatus(tel.FuzeStatusRu);
            _lblRenderTelemetry.Text = string.Format(
                Loc.T("Кадр: {0} / {1}\nВремя: {2:F1} мкс | Частиц: {3:N0}\nАктивных (Wake): {4:N0}\nСтатус: {5}\nВзрыватель: {14}\nСкорость снаряда: {6:F0} -> {7:F0} м/с\nКинетич. энергия: {8:F0} -> {9:F0} кДж\nПроникновение: {10:F1} мм\nРазорвано связей: {11:N0}\nМакс. темп.: {12:F0} °C | {13:F1} МПа",
                      "Frame: {0} / {1}\nTime: {2:F1} us | Particles: {3:N0}\nActive (Wake): {4:N0}\nStatus: {5}\nFuze: {14}\nShell velocity: {6:F0} -> {7:F0} m/s\nKinetic energy: {8:F0} -> {9:F0} kJ\nPenetration: {10:F1} mm\nBroken bonds: {11:N0}\nMax temp: {12:F0} °C | {13:F1} MPa"),
                frameNum, totalF,
                tel.SimTimeUs, totalP,
                tel.AwakeParticles,
                Loc.TranslateVerdict(tel.VerdictRu),
                tel.InitialProjectileSpeedMS, tel.ProjectileSpeedMS,
                tel.InitialKineticKJ, tel.ProjectileKineticKJ,
                tel.PenetrationDepthMm,
                tel.BrokenBonds,
                tel.MaxTempC, tel.PeakPressureMPa,
                fuzeStr);
        }

        private void OnPlaybackTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double dt = (now - _lastTickUtc).TotalSeconds;
            _lastTickUtc = now;
            if (!_isPlaying || _isRendering || _frames.Count <= 1) return;
            if (dt > 0.1) dt = 0.1;

            // Nominal playback speed: 24 frames/sec * speed multiplier
            double frameDur = 1.0 / (24.0 * _playbackFpsMul);
            _playbackAccumS += dt;
            if (_playbackAccumS >= frameDur)
            {
                _playbackAccumS -= frameDur;
                int next = _displayedFrameIdx + 1;
                if (next >= _frames.Count)
                {
                    if (_loopPlayback) next = 0;
                    else { next = _frames.Count - 1; _isPlaying = false; RefreshPlaybackButtons(); }
                }
                ShowBakedFrame(next);
            }
        }

        public void TogglePlayback()
        {
            if (_isRendering || _frames.Count == 0) return;
            if (!_isPlaying && _displayedFrameIdx >= _frames.Count - 1)
            {
                ShowBakedFrame(0);
            }
            _isPlaying = !_isPlaying;
            _lastTickUtc = DateTime.UtcNow;
            _playbackAccumS = 0.0;
            RefreshPlaybackButtons();
        }

        private void JumpFrame(int idx)
        {
            if (_isRendering || _frames.Count == 0) return;
            _isPlaying = false;
            ShowBakedFrame(idx);
            RefreshPlaybackButtons();
        }

        private void SetPlaybackSpeed(double spd)
        {
            _playbackFpsMul = spd;
            RefreshPlaybackButtons();
        }

        private void SaveCurrentFramePng()
        {
            if (_frames.Count == 0 || _displayedFrameIdx < 0 || _displayedFrameIdx >= _frames.Count) return;
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "PNG изображение|*.png";
                sfd.FileName = string.Format("armorsan_1M_frame_{0:D4}.png", _displayedFrameIdx + 1);
                if (sfd.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    File.WriteAllBytes(sfd.FileName, _frames[_displayedFrameIdx].PngBytes);
                }
            }
        }

        private void RefreshPlaybackButtons()
        {
            bool hasFrames = _frames.Count > 0 && !_isRendering;
            _btnPlay.Enabled = hasFrames;
            _btnFirst.Enabled = hasFrames;
            _btnPrev.Enabled = hasFrames;
            _btnNext.Enabled = hasFrames;
            _btnLast.Enabled = hasFrames;
            _btnSavePng.Enabled = hasFrames;

            if (_isPlaying)
            {
                _btnPlay.Text = Loc.T("ПАУЗА", "PAUSE");
                _btnPlay.BaseColor = Color.FromArgb(106, 68, 24);
                _btnPlay.AccentColor = AccentAmber;
            }
            else
            {
                _btnPlay.Text = Loc.T("СМОТРЕТЬ", "PLAY");
                _btnPlay.BaseColor = Color.FromArgb(30, 68, 108);
                _btnPlay.AccentColor = AccentCyan;
            }

            _btnLoop.IsSelected = _loopPlayback;
            _btnSpd025.IsSelected = Math.Abs(_playbackFpsMul - 0.25) < 0.01;
            _btnSpd05.IsSelected = Math.Abs(_playbackFpsMul - 0.50) < 0.01;
            _btnSpd1.IsSelected = Math.Abs(_playbackFpsMul - 1.00) < 0.01;
            _btnSpd2.IsSelected = Math.Abs(_playbackFpsMul - 2.00) < 0.01;
        }

        // UI helper builders matching MainForm styling
        private void AddSideHeader(string text, ref int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(12, y);
            l.Size = new Size(306, 20);
            l.ForeColor = AccentAmber;
            l.Font = new Font("Segoe UI", 8.6f, FontStyle.Bold);
            _sidebar.Controls.Add(l);
            y += 23;
        }

        private static ComboBox MakeCombo(int y)
        {
            ComboBox c = new ComboBox();
            c.Location = new Point(12, y);
            c.Width = 308;
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.BackColor = BgCard;
            c.ForeColor = TextMain;
            c.Font = new Font("Segoe UI", 8.8f);
            return c;
        }

        private NumericUpDown AddNumRow(string label, decimal min, decimal max, decimal inc, int dec, ref int y)
        {
            Label l = new Label();
            l.Text = label;
            l.Location = new Point(12, y + 3);
            l.Size = new Size(198, 20);
            l.ForeColor = TextMain;
            l.Font = new Font("Segoe UI", 8.6f);

            NumericUpDown n = new NumericUpDown();
            n.Location = new Point(214, y);
            n.Width = 106;
            n.Minimum = min;
            n.Maximum = max;
            n.Increment = inc;
            n.DecimalPlaces = dec;
            n.BackColor = BgCard;
            n.ForeColor = TextMain;
            n.BorderStyle = BorderStyle.FixedSingle;
            n.Font = new Font("Consolas", 9.0f);

            _sidebar.Controls.Add(l);
            _sidebar.Controls.Add(n);
            y += 28;
            return n;
        }

        private static AnimatedButton MakeBtn(string text, int x, int y, int w, int h, Color bg, Color accent)
        {
            AnimatedButton b = new AnimatedButton();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.BaseColor = bg;
            b.AccentColor = accent;
            b.CornerRadius = 6;
            b.Font = new Font("Segoe UI", 8.4f, FontStyle.Bold);
            return b;
        }

        private static AnimatedButton MakeBtn(string text, int w, int h, Color bg, Color accent)
        {
            return MakeBtn(text, 0, 0, w, h, bg, accent);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _cancelRequested = true;
                _uiTimer.Stop();
                _uiTimer.Dispose();
                if (_currentDisplayBmp != null) _currentDisplayBmp.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
