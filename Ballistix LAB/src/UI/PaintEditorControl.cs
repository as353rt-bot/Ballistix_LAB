using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Armorsan.Physics;

namespace Armorsan.UI
{
    public enum PaintTool
    {
        Brush = 0,
        Line = 1,
        Rect = 2,
        Ellipse = 3,
        Bucket = 4,
        Pick = 5
    }

    public sealed class PaintEditorControl : Control
    {
        public PixelGridBlueprint Blueprint;
        public MaterialKind ActiveMaterial = MaterialKind.RhaSteel;
        public PaintTool ActiveTool = PaintTool.Brush;
        public int NibSize = 3;
        public bool MirrorX = false;
        public bool ShowGrid = true;
        public bool IsProjectileEditor = false;

        public Action<MaterialKind> OnMaterialPicked;
        public Action OnBlueprintChanged;

        private float _camCellX;
        private float _camCellY;
        private float _pxPerCell = 6.0f;

        private bool _isPainting;
        private bool _isErasing;
        private bool _isPanning;
        private Point _lastMouse;
        private Point _strokeStartCell;
        private Point _strokeCurCell;
        private Point _lastPaintedCell;
        private readonly List<byte[]> _undoStack = new List<byte[]>();

        private readonly Font _fontSmall = new Font("Consolas", 8.2f);
        private Bitmap _bmpCache;
        private int[] _bmpBuf;

        public PaintEditorControl()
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

        public void SetBlueprint(PixelGridBlueprint bp)
        {
            Blueprint = bp;
            _undoStack.Clear();
            FitView();
            Invalidate();
        }

        public void FitView()
        {
            if (Blueprint == null || Width <= 20 || Height <= 20) return;
            _camCellX = Blueprint.Width * 0.5f;
            _camCellY = Blueprint.Height * 0.5f;
            float zx = (Width * 0.86f) / Math.Max(1, Blueprint.Width);
            float zy = (Height * 0.84f) / Math.Max(1, Blueprint.Height);
            _pxPerCell = Math.Max(0.35f, Math.Min(32.0f, Math.Min(zx, zy)));
            Invalidate();
        }

        public void PushUndo()
        {
            if (Blueprint == null) return;
            if (_undoStack.Count >= 35) _undoStack.RemoveAt(0);
            _undoStack.Add((byte[])Blueprint.Cells.Clone());
        }

        public void Undo()
        {
            if (Blueprint == null || _undoStack.Count == 0) return;
            int last = _undoStack.Count - 1;
            Blueprint.Cells = _undoStack[last];
            _undoStack.RemoveAt(last);
            if (OnBlueprintChanged != null) OnBlueprintChanged();
            Invalidate();
        }

        public Point ScreenToCell(Point p)
        {
            int cx = (int)Math.Floor(_camCellX + (p.X - Width * 0.5f) / _pxPerCell);
            int cy = (int)Math.Floor(_camCellY - (p.Y - Height * 0.5f) / _pxPerCell);
            return new Point(cx, cy);
        }

        public PointF CellToScreen(float cx, float cy)
        {
            float sx = Width * 0.5f + (cx - _camCellX) * _pxPerCell;
            float sy = Height * 0.5f - (cy - _camCellY) * _pxPerCell;
            return new PointF(sx, sy);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            _lastMouse = e.Location;
            if (Blueprint == null) return;

            if (e.Button == MouseButtons.Middle)
            {
                _isPanning = true;
                Cursor = Cursors.SizeAll;
                return;
            }

            Point cell = ScreenToCell(e.Location);

            if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right)
            {
                if (ActiveTool == PaintTool.Pick && e.Button == MouseButtons.Left)
                {
                    MaterialKind picked = Blueprint.Get(cell.X, cell.Y);
                    if (picked != MaterialKind.Empty)
                    {
                        ActiveMaterial = picked;
                        if (OnMaterialPicked != null) OnMaterialPicked(picked);
                    }
                    return;
                }

                if (ActiveTool == PaintTool.Bucket)
                {
                    PushUndo();
                    FloodFill(cell.X, cell.Y, e.Button == MouseButtons.Right ? MaterialKind.Empty : ActiveMaterial);
                    if (OnBlueprintChanged != null) OnBlueprintChanged();
                    Invalidate();
                    return;
                }

                PushUndo();
                _isPainting = true;
                _isErasing = (e.Button == MouseButtons.Right);
                _strokeStartCell = cell;
                _strokeCurCell = cell;
                _lastPaintedCell = cell;

                if (ActiveTool == PaintTool.Brush)
                {
                    StampNib(cell.X, cell.Y, _isErasing ? MaterialKind.Empty : ActiveMaterial);
                }
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isPanning)
            {
                _camCellX -= (e.X - _lastMouse.X) / _pxPerCell;
                _camCellY += (e.Y - _lastMouse.Y) / _pxPerCell;
                _lastMouse = e.Location;
                Invalidate();
                return;
            }

            Point cell = ScreenToCell(e.Location);
            _strokeCurCell = cell;

            if (_isPainting && Blueprint != null)
            {
                if (ActiveTool == PaintTool.Brush)
                {
                    if (ModifierKeys.HasFlag(Keys.Shift))
                    {
                        // Preview straight stroke without baking until MouseUp
                    }
                    else
                    {
                        DrawCellLine(_lastPaintedCell, cell, _isErasing ? MaterialKind.Empty : ActiveMaterial);
                        _lastPaintedCell = cell;
                    }
                }
                Invalidate();
            }
            _lastMouse = e.Location;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isPanning)
            {
                _isPanning = false;
                Cursor = Cursors.Default;
                return;
            }
            if (_isPainting && Blueprint != null)
            {
                MaterialKind mat = _isErasing ? MaterialKind.Empty : ActiveMaterial;
                Point endCell = ApplyShiftConstraint(_strokeStartCell, _strokeCurCell);

                if (ActiveTool == PaintTool.Brush && ModifierKeys.HasFlag(Keys.Shift))
                {
                    DrawCellLine(_strokeStartCell, endCell, mat);
                }
                else if (ActiveTool == PaintTool.Line)
                {
                    DrawCellLine(_strokeStartCell, endCell, mat);
                }
                else if (ActiveTool == PaintTool.Rect)
                {
                    DrawCellRect(_strokeStartCell, endCell, mat);
                }
                else if (ActiveTool == PaintTool.Ellipse)
                {
                    DrawCellEllipse(_strokeStartCell, endCell, mat);
                }

                _isPainting = false;
                if (OnBlueprintChanged != null) OnBlueprintChanged();
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            float bx = _camCellX + (e.X - Width * 0.5f) / _pxPerCell;
            float by = _camCellY - (e.Y - Height * 0.5f) / _pxPerCell;
            float factor = e.Delta > 0 ? 1.18f : (1.0f / 1.18f);
            _pxPerCell = Math.Max(0.35f, Math.Min(48.0f, _pxPerCell * factor));
            float ax = _camCellX + (e.X - Width * 0.5f) / _pxPerCell;
            float ay = _camCellY - (e.Y - Height * 0.5f) / _pxPerCell;
            _camCellX += (bx - ax);
            _camCellY += (by - ay);
            Invalidate();
        }

        private Point ApplyShiftConstraint(Point a, Point b)
        {
            if (!ModifierKeys.HasFlag(Keys.Shift)) return b;
            int dx = b.X - a.X;
            int dy = b.Y - a.Y;
            if (ActiveTool == PaintTool.Rect || ActiveTool == PaintTool.Ellipse)
            {
                int side = Math.Max(Math.Abs(dx), Math.Abs(dy));
                return new Point(a.X + Math.Sign(dx) * side, a.Y + Math.Sign(dy) * side);
            }
            double ang = Math.Atan2(dy, dx);
            double snap = Math.Round(ang / (Math.PI / 4.0)) * (Math.PI / 4.0);
            double len = Math.Sqrt(dx * dx + dy * dy);
            return new Point(a.X + (int)Math.Round(Math.Cos(snap) * len), a.Y + (int)Math.Round(Math.Sin(snap) * len));
        }

        private void StampNib(int cx, int cy, MaterialKind mat)
        {
            int r = Math.Max(0, NibSize / 2);
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy <= r * r + r)
                    {
                        Blueprint.Set(cx + dx, cy + dy, mat);
                        if (MirrorX) Blueprint.Set(Blueprint.Width - 1 - (cx + dx), cy + dy, mat);
                    }
                }
            }
        }

        private void DrawCellLine(Point a, Point b, MaterialKind mat)
        {
            int steps = Math.Max(1, Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = (int)Math.Round(a.X + (b.X - a.X) * t);
                int y = (int)Math.Round(a.Y + (b.Y - a.Y) * t);
                StampNib(x, y, mat);
            }
        }

        private void DrawCellRect(Point a, Point b, MaterialKind mat)
        {
            int x0 = Math.Min(a.X, b.X);
            int x1 = Math.Max(a.X, b.X);
            int y0 = Math.Min(a.Y, b.Y);
            int y1 = Math.Max(a.Y, b.Y);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Blueprint.Set(x, y, mat);
                    if (MirrorX) Blueprint.Set(Blueprint.Width - 1 - x, y, mat);
                }
            }
        }

        private void DrawCellEllipse(Point a, Point b, MaterialKind mat)
        {
            float cx = 0.5f * (a.X + b.X);
            float cy = 0.5f * (a.Y + b.Y);
            float rx = Math.Max(1f, Math.Abs(b.X - a.X) * 0.5f);
            float ry = Math.Max(1f, Math.Abs(b.Y - a.Y) * 0.5f);
            int x0 = (int)Math.Floor(cx - rx);
            int x1 = (int)Math.Ceiling(cx + rx);
            int y0 = (int)Math.Floor(cy - ry);
            int y1 = (int)Math.Ceiling(cy + ry);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    if (nx * nx + ny * ny <= 1.0f)
                    {
                        Blueprint.Set(x, y, mat);
                        if (MirrorX) Blueprint.Set(Blueprint.Width - 1 - x, y, mat);
                    }
                }
            }
        }

        private void FloodFill(int sx, int sy, MaterialKind mat)
        {
            FloodFillSingle(sx, sy, mat);
            if (MirrorX)
            {
                int mx = Blueprint.Width - 1 - sx;
                if (mx != sx) FloodFillSingle(mx, sy, mat);
            }
        }

        private void FloodFillSingle(int sx, int sy, MaterialKind mat)
        {
            if (sx < 0 || sx >= Blueprint.Width || sy < 0 || sy >= Blueprint.Height) return;
            MaterialKind target = Blueprint.Get(sx, sy);
            if (target == mat) return;

            Blueprint.Set(sx, sy, mat);
            Queue<Point> q = new Queue<Point>();
            q.Enqueue(new Point(sx, sy));
            while (q.Count > 0)
            {
                Point p = q.Dequeue();
                TryFillEnqueue(p.X + 1, p.Y, target, mat, q);
                TryFillEnqueue(p.X - 1, p.Y, target, mat, q);
                TryFillEnqueue(p.X, p.Y + 1, target, mat, q);
                TryFillEnqueue(p.X, p.Y - 1, target, mat, q);
            }
        }

        private void TryFillEnqueue(int x, int y, MaterialKind target, MaterialKind fill, Queue<Point> q)
        {
            if (x < 0 || x >= Blueprint.Width || y < 0 || y >= Blueprint.Height) return;
            if (Blueprint.Get(x, y) != target) return;
            Blueprint.Set(x, y, fill);
            q.Enqueue(new Point(x, y));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_bmpCache != null) { _bmpCache.Dispose(); _bmpCache = null; }
                _fontSmall.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.Clear(Color.FromArgb(11, 14, 19));

            if (Blueprint == null) return;

            // Sheet frame
            PointF bl = CellToScreen(0, 0);
            PointF tr = CellToScreen(Blueprint.Width, Blueprint.Height);
            float sw = tr.X - bl.X;
            float sh = bl.Y - tr.Y;

            using (SolidBrush sheetBg = new SolidBrush(Color.FromArgb(16, 21, 29)))
            using (Pen sheetBorder = new Pen(Color.FromArgb(70, 95, 130), 1.5f))
            {
                g.FillRectangle(sheetBg, bl.X, tr.Y, sw, sh);
                g.DrawRectangle(sheetBorder, bl.X, tr.Y, sw, sh);
            }

            // Visible cell window bounds (for grid lines)
            int minCx = Math.Max(0, ScreenToCell(new Point(0, Height)).X - 1);
            int maxCx = Math.Min(Blueprint.Width - 1, ScreenToCell(new Point(Width, 0)).X + 1);
            int minCy = Math.Max(0, ScreenToCell(new Point(0, Height)).Y - 1);
            int maxCy = Math.Min(Blueprint.Height - 1, ScreenToCell(new Point(Width, 0)).Y + 1);

            // Fast bitmap blit of all blueprint cells (O(1) GDI draw even on 1M-cell full tank cutaways)
            int bpW = Blueprint.Width;
            int bpH = Blueprint.Height;
            if (_bmpCache == null || _bmpCache.Width != bpW || _bmpCache.Height != bpH)
            {
                if (_bmpCache != null) _bmpCache.Dispose();
                _bmpCache = new Bitmap(bpW, bpH, PixelFormat.Format32bppArgb);
                _bmpBuf = new int[bpW * bpH];
            }
            for (int y = 0; y < bpH; y++)
            {
                int srcRow = y * bpW;
                int dstRow = (bpH - 1 - y) * bpW;
                for (int x = 0; x < bpW; x++)
                {
                    byte mk = Blueprint.Cells[srcRow + x];
                    _bmpBuf[dstRow + x] = (mk == 0) ? 0 : MaterialCatalog.Get((MaterialKind)mk).BaseColor.ToArgb();
                }
            }
            BitmapData bdata = _bmpCache.LockBits(new Rectangle(0, 0, bpW, bpH), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                Marshal.Copy(_bmpBuf, 0, bdata.Scan0, _bmpBuf.Length);
            }
            finally
            {
                _bmpCache.UnlockBits(bdata);
            }
            InterpolationMode prevInterp = g.InterpolationMode;
            PixelOffsetMode prevOffset = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(_bmpCache, bl.X, tr.Y, sw, sh);
            g.InterpolationMode = prevInterp;
            g.PixelOffsetMode = prevOffset;

            // Grid overlay when zoomed in
            if (ShowGrid && _pxPerCell >= 4.5f)
            {
                using (Pen gp = new Pen(Color.FromArgb(28, 120, 150, 190), 1f))
                {
                    for (int x = minCx; x <= maxCx + 1; x++)
                    {
                        float px = Width * 0.5f + (x - _camCellX) * _pxPerCell;
                        g.DrawLine(gp, px, tr.Y, px, bl.Y);
                    }
                    for (int y = minCy; y <= maxCy + 1; y++)
                    {
                        float py = Height * 0.5f - (y - _camCellY) * _pxPerCell;
                        g.DrawLine(gp, bl.X, py, tr.X, py);
                    }
                }
            }

            // Shape preview while dragging
            if (_isPainting && ActiveTool != PaintTool.Brush)
            {
                Point endC = ApplyShiftConstraint(_strokeStartCell, _strokeCurCell);
                PointF pA = CellToScreen(_strokeStartCell.X + 0.5f, _strokeStartCell.Y + 0.5f);
                PointF pB = CellToScreen(endC.X + 0.5f, endC.Y + 0.5f);
                using (Pen pp = new Pen(Color.FromArgb(220, 245, 165, 45), 2f))
                {
                    if (ActiveTool == PaintTool.Line) g.DrawLine(pp, pA, pB);
                    else if (ActiveTool == PaintTool.Rect)
                    {
                        g.DrawRectangle(pp, Math.Min(pA.X, pB.X), Math.Min(pA.Y, pB.Y), Math.Abs(pB.X - pA.X), Math.Abs(pB.Y - pA.Y));
                    }
                    else if (ActiveTool == PaintTool.Ellipse)
                    {
                        g.DrawEllipse(pp, Math.Min(pA.X, pB.X), Math.Min(pA.Y, pB.Y), Math.Abs(pB.X - pA.X), Math.Abs(pB.Y - pA.Y));
                    }
                }
            }

            string info = string.Format(
                Loc.T("Лист: {0}×{1} яч. ({2:F0}×{3:F0} мм, 1 яч.={4:F1}мм) · ЛКМ: рисовать · ПКМ: ластик · СКМ: камера · Ctrl+Z: отмена",
                      "Sheet: {0}×{1} cells ({2:F0}×{3:F0} mm, 1 cell={4:F1}mm) · LMB: draw · RMB: erase · MMB: pan · Ctrl+Z: undo"),
                Blueprint.Width, Blueprint.Height, Blueprint.Width * Blueprint.CellSizeMm, Blueprint.Height * Blueprint.CellSizeMm, Blueprint.CellSizeMm);
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(190, 12, 16, 22)))
            using (SolidBrush fg = new SolidBrush(Color.FromArgb(205, 220, 235)))
            {
                g.FillRectangle(bg, 10, 8, Width - 20, 22);
                g.DrawString(info, _fontSmall, fg, 16, 11);
            }
        }
    }
}
