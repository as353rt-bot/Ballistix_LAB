using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;
using Armorsan.Physics;

namespace Armorsan.UI
{
    public sealed class SimCanvas : Control
    {
        public ParticleWorld World;
        public ShellSpec ActiveShell;
        public SimViewMode ViewMode = SimViewMode.Normal;
        public bool HasStarted = false;
        public bool IsPaused = true;
        public bool ShowGrid = true;

        // Camera (world meters -> screen pixels)
        public float CamX = 0.25f;
        public float CamY = 0.02f;
        public float PixelsPerMeter = 360f;

        // Callbacks
        public Action OnShellEdited;
        public Action OnFireToggleRequested;

        // Interaction state
        private bool _isPanning;
        private bool _draggingBody;
        private bool _draggingHandle;
        private Point _lastMouse;
        private float _dragOffsetX;
        private float _dragOffsetY;
        private ProbeInfo _hoverProbe = new ProbeInfo();

        private Bitmap _frameBmp;
        private int[] _pixelBuf;
        private readonly Font _fontSmall = new Font("Consolas", 8.2f, FontStyle.Regular);
        private readonly Font _fontBold = new Font("Segoe UI", 8.8f, FontStyle.Bold);

        public SimCanvas()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            BackColor = Color.FromArgb(11, 14, 19);
            DoubleBuffered = true;
        }

        public void FitCameraToWorld()
        {
            if (World == null || Width <= 10 || Height <= 10) return;
            float minX = 1e6f, maxX = -1e6f, minY = 1e6f, maxY = -1e6f;
            for (int i = 0; i < World.Count; i++)
            {
                if (World.X[i] < minX) minX = World.X[i];
                if (World.X[i] > maxX) maxX = World.X[i];
                if (World.Y[i] < minY) minY = World.Y[i];
                if (World.Y[i] > maxY) maxY = World.Y[i];
            }
            if (maxX <= minX)
            {
                CamX = 0f;
                CamY = 0f;
                PixelsPerMeter = 320f;
                return;
            }
            float spanX = Math.Max(0.45f, (maxX - minX) * 1.12f);
            float spanY = Math.Max(0.35f, (maxY - minY) * 1.24f);
            CamX = 0.5f * (minX + maxX);
            CamY = 0.5f * (minY + maxY);
            float ppmX = (Width * 0.90f) / spanX;
            float ppmY = (Height * 0.86f) / spanY;
            PixelsPerMeter = Math.Max(50f, Math.Min(2200f, Math.Min(ppmX, ppmY)));
            Invalidate();
        }

        public PointF WorldToScreen(float wx, float wy)
        {
            float sx = Width * 0.5f + (wx - CamX) * PixelsPerMeter;
            float sy = Height * 0.5f - (wy - CamY) * PixelsPerMeter;
            return new PointF(sx, sy);
        }

        public void ScreenToWorld(Point p, out float wx, out float wy)
        {
            wx = CamX + (p.X - Width * 0.5f) / PixelsPerMeter;
            wy = CamY - (p.Y - Height * 0.5f) / PixelsPerMeter;
        }

        private PointF GetArrowHandleScreen()
        {
            if (ActiveShell == null) return PointF.Empty;
            float rad = ActiveShell.AngleDeg * (float)(Math.PI / 180.0);
            float arrowLenM = Math.Max(0.14f, Math.Min(0.65f, ActiveShell.VelocityMS / 3200f + 0.10f));
            float hx = ActiveShell.PosX + (float)Math.Cos(rad) * arrowLenM;
            float hy = ActiveShell.PosY + (float)Math.Sin(rad) * arrowLenM;
            return WorldToScreen(hx, hy);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            _lastMouse = e.Location;

            if (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Right)
            {
                _isPanning = true;
                Cursor = Cursors.SizeAll;
                return;
        }

            if (e.Button == MouseButtons.Left && ActiveShell != null && !HasStarted)
            {
                PointF hPt = GetArrowHandleScreen();
                float distHandle = (float)Math.Sqrt((e.X - hPt.X) * (e.X - hPt.X) + (e.Y - hPt.Y) * (e.Y - hPt.Y));
                if (distHandle <= 18f)
                {
                    _draggingHandle = true;
                    Cursor = Cursors.Hand;
                    return;
            }

                PointF bodyPt = WorldToScreen(ActiveShell.PosX, ActiveShell.PosY);
                float bodySpanPx = Math.Max(26f, ActiveShell.LengthMm * 0.0006f * PixelsPerMeter);
                float distBody = (float)Math.Sqrt((e.X - bodyPt.X) * (e.X - bodyPt.X) + (e.Y - bodyPt.Y) * (e.Y - bodyPt.Y));
                if (distBody <= bodySpanPx)
                {
                    float wx, wy;
                    ScreenToWorld(e.Location, out wx, out wy);
                    _draggingBody = true;
                    _dragOffsetX = ActiveShell.PosX - wx;
                    _dragOffsetY = ActiveShell.PosY - wy;
                    Cursor = Cursors.SizeAll;
                    return;
            }
        }
            else if (e.Button == MouseButtons.Left)
            {
                _isPanning = true;
                Cursor = Cursors.SizeAll;
        }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isPanning)
            {
                int dx = e.X - _lastMouse.X;
                int dy = e.Y - _lastMouse.Y;
                CamX -= dx / PixelsPerMeter;
                CamY += dy / PixelsPerMeter;
                _lastMouse = e.Location;
                Invalidate();
                return;
        }

            float wx, wy;
            ScreenToWorld(e.Location, out wx, out wy);

            if (_draggingBody && ActiveShell != null && !HasStarted)
            {
                ActiveShell.PosX = wx + _dragOffsetX;
                ActiveShell.PosY = wy + _dragOffsetY;
                if (OnShellEdited != null) OnShellEdited();
                Invalidate();
        }
            else if (_draggingHandle && ActiveShell != null && !HasStarted)
            {
                float dx = wx - ActiveShell.PosX;
                float dy = wy - ActiveShell.PosY;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                if (dist > 0.03f)
                {
                    float deg = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                    if (ModifierKeys.HasFlag(Keys.Shift))
                    {
                        deg = (float)(Math.Round(deg / 15.0) * 15.0);
                }
                    ActiveShell.AngleDeg = deg;
                    float spd = (dist - 0.10f) * 3200f;
                    ActiveShell.VelocityMS = Math.Max(150f, Math.Min(2600f, (float)Math.Round(spd / 10.0) * 10f));
                    if (OnShellEdited != null) OnShellEdited();
                    Invalidate();
            }
        }
            else
            {
                if (World != null)
                {
                    _hoverProbe = World.ProbeAt(wx, wy);
                    if (!HasStarted && ActiveShell != null)
                    {
                        PointF hPt = GetArrowHandleScreen();
                        PointF bPt = WorldToScreen(ActiveShell.PosX, ActiveShell.PosY);
                        float dh = (float)Math.Sqrt((e.X - hPt.X) * (e.X - hPt.X) + (e.Y - hPt.Y) * (e.Y - hPt.Y));
                        float db = (float)Math.Sqrt((e.X - bPt.X) * (e.X - bPt.X) + (e.Y - bPt.Y) * (e.Y - bPt.Y));
                        float bodySpanPx = Math.Max(26f, ActiveShell.LengthMm * 0.0006f * PixelsPerMeter);
                        Cursor = (dh <= 18f || db <= bodySpanPx) ? Cursors.Hand : Cursors.Default;
                }
                    else
                    {
                        Cursor = Cursors.Cross;
                }
                    Invalidate();
            }
        }

            _lastMouse = e.Location;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _isPanning = false;
            _draggingBody = false;
            _draggingHandle = false;
            Cursor = Cursors.Default;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            float bx, by;
            ScreenToWorld(e.Location, out bx, out by);
            float factor = e.Delta > 0 ? 1.15f : (1.0f / 1.15f);
            PixelsPerMeter = Math.Max(50f, Math.Min(2800f, PixelsPerMeter * factor));
            float ax, ay;
            ScreenToWorld(e.Location, out ax, out ay);
            CamX += (bx - ax);
            CamY += (by - ay);
            Invalidate();
        }

        protected override unsafe void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int w = Width;
            int h = Height;
            if (w <= 4 || h <= 4) return;

            EnsureBuffers(w, h);

            SimRenderer.RenderWorldIntoBuffer(World, ViewMode, ShowGrid, CamX, CamY, PixelsPerMeter, _pixelBuf, w, h);
            SimRenderer.CopyBufferToBitmap(_pixelBuf, w, h, _frameBmp);

            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImageUnscaled(_frameBmp, 0, 0);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // Draw ground baseline beneath roadwheels (Y = 0)
            PointF gl = WorldToScreen(-5f, -0.004f);
            using (Pen gp = new Pen(Color.FromArgb(72, 96, 126), 1.2f))
            {
                gp.DashStyle = DashStyle.Dash;
                g.DrawLine(gp, 0, gl.Y, w, gl.Y);
        }

            // Before shot starts: draw ArmorSandbox-style movable projectile gizmo + orange velocity arrow!
            if (!HasStarted && ActiveShell != null)
            {
                DrawMovableProjectileGizmo(g);
        }

            // Hover Particle Probe tooltip at bottom-left
            DrawHoverProbeHud(g, h);
        }

        private void EnsureBuffers(int w, int h)
        {
            if (_frameBmp == null || _frameBmp.Width != w || _frameBmp.Height != h)
            {
                if (_frameBmp != null) _frameBmp.Dispose();
                _frameBmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                _pixelBuf = new int[w * h];
        }
        }

        private void DrawMovableProjectileGizmo(Graphics g)
        {
            PointF bodyPt = WorldToScreen(ActiveShell.PosX, ActiveShell.PosY);
            PointF handlePt = GetArrowHandleScreen();

            // Subtle grab ring around projectile center
            using (Pen ringPen = new Pen(Color.FromArgb(180, 229, 155, 37), 1.6f))
            {
                g.DrawEllipse(ringPen, bodyPt.X - 11, bodyPt.Y - 11, 22, 22);
        }

            // Orange velocity & aim vector arrow (Armor Sandbox style, NO laser!)
            using (Pen arrowPen = new Pen(Color.FromArgb(245, 240, 145, 30), 2.8f))
            {
                arrowPen.EndCap = LineCap.ArrowAnchor;
                g.DrawLine(arrowPen, bodyPt, handlePt);
        }

            // Draggable amber handle orb
            using (SolidBrush hb = new SolidBrush(Color.FromArgb(255, 245, 160, 35)))
            using (Pen hp = new Pen(Color.White, 1.5f))
            {
                g.FillEllipse(hb, handlePt.X - 6.5f, handlePt.Y - 6.5f, 13f, 13f);
                g.DrawEllipse(hp, handlePt.X - 6.5f, handlePt.Y - 6.5f, 13f, 13f);
        }

            string info = string.Format(Loc.T("{0:F0} м/с · {1:F1}°", "{0:F0} m/s · {1:F1}°"), ActiveShell.VelocityMS, ActiveShell.AngleDeg);
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(190, 14, 18, 26)))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(255, 230, 165)))
            {
                SizeF sz = g.MeasureString(info, _fontSmall);
                float tx = handlePt.X - sz.Width * 0.5f;
                float ty = handlePt.Y + 11;
                g.FillRectangle(bg, tx - 4, ty - 2, sz.Width + 8, sz.Height + 4);
                g.DrawString(info, _fontSmall, tb, tx, ty);
        }

            string hint = Loc.T(
                "Перетаскивайте снаряд (ЛКМ) · Тяните оранжевый маркер для угла и скорости · ПКМ: камера · Колесо: зум",
                "Drag shell (LMB) · Drag orange handle for angle & velocity · RMB: pan · Wheel: zoom");
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(170, 12, 16, 22)))
            using (SolidBrush fg = new SolidBrush(Color.FromArgb(195, 210, 230)))
            {
                g.FillRectangle(bg, 10, 8, Width - 20, 22);
                g.DrawString(hint, _fontSmall, fg, 16, 11);
        }
        }

        private void DrawHoverProbeHud(Graphics g, int h)
        {
            if (!_hoverProbe.Valid) return;
            string matName = Loc.MaterialName(MaterialCatalog.Get(_hoverProbe.MatId));
            string txt = string.Format(Loc.T("{0} | {1:F0} °C | {2:F0} м/с | связей: {3}", "{0} | {1:F0} °C | {2:F0} m/s | bonds: {3}"),
                matName, _hoverProbe.TempC, _hoverProbe.SpeedMS, _hoverProbe.IntactBonds);
            SizeF sz = g.MeasureString(txt, _fontSmall);
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(205, 14, 18, 26)))
            using (Pen bd = new Pen(Color.FromArgb(65, 90, 125), 1f))
            using (SolidBrush fg = new SolidBrush(Color.FromArgb(225, 235, 248)))
            {
                g.FillRectangle(bg, 10, h - 32, sz.Width + 14, 24);
                g.DrawRectangle(bd, 10, h - 32, sz.Width + 14, 24);
                g.DrawString(txt, _fontSmall, fg, 17, h - 27);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_frameBmp != null) { _frameBmp.Dispose(); _frameBmp = null; }
                _fontSmall.Dispose();
                _fontBold.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
