using System;
using System.Drawing;
using System.Drawing.Imaging;
using Armorsan.Physics;

namespace Armorsan.UI
{
    public enum SimViewMode
    {
        Normal = 0,
        Heat = 1,
        Speed = 2,
        Damage = 3,
        XRay = 4
    }

    /// <summary>
    /// Shared software pixel framebuffer renderer used by both interactive SimCanvas
    /// and 1,000,000-particle offline Render Mode.
    /// </summary>
    public static class SimRenderer
    {
        public static Bitmap RenderWorldToBitmap(
            ParticleWorld world,
            SimViewMode viewMode,
            bool showGrid,
            float camX,
            float camY,
            float ppm,
            int w,
            int h,
            int[] scratchBuf = null)
        {
            if (w <= 0) w = 1;
            if (h <= 0) h = 1;
            int[] buf = (scratchBuf != null && scratchBuf.Length >= w * h) ? scratchBuf : new int[w * h];
            RenderWorldIntoBuffer(world, viewMode, showGrid, camX, camY, ppm, buf, w, h);
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            CopyBufferToBitmap(buf, w, h, bmp);
            return bmp;
        }

        public static void CopyBufferToBitmap(int[] buf, int w, int h, Bitmap bmp)
        {
            BitmapData bdata = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                System.Runtime.InteropServices.Marshal.Copy(buf, 0, bdata.Scan0, w * h);
            }
            finally
            {
                bmp.UnlockBits(bdata);
            }
        }

        public static unsafe void RenderWorldIntoBuffer(
            ParticleWorld world,
            SimViewMode viewMode,
            bool showGrid,
            float camX,
            float camY,
            float ppm,
            int[] pixelBuf,
            int w,
            int h)
        {
            if (w <= 0 || h <= 0 || pixelBuf == null || pixelBuf.Length < w * h) return;

            int bgArgb = unchecked((int)0xFF0B0E13);
            int total = w * h;
            for (int i = 0; i < total; i++) pixelBuf[i] = bgArgb;

            if (showGrid)
            {
                DrawGridIntoBuffer(pixelBuf, w, h, camX, camY, ppm);
            }

            if (world != null)
            {
                RenderParticles(world, viewMode, camX, camY, ppm, pixelBuf, w, h);
                if (world.HasGasOrFireballs)
                {
                    RenderGasLayerBilinear(world, camX, camY, ppm, pixelBuf, w, h);
                }
            }
        }

        public static void DrawGridIntoBuffer(int[] pixelBuf, int w, int h, float camX, float camY, float ppm)
        {
            float minorM = ppm >= 1400f ? 0.01f : (ppm >= 700f ? 0.02f : (ppm >= 380f ? 0.05f : (ppm >= 180f ? 0.10f : 0.25f)));
            float majorM = minorM * 5f;
            float invPpm = 1.0f / Math.Max(1f, ppm);
            float leftW = camX - w * 0.5f * invPpm;
            float rightW = camX + w * 0.5f * invPpm;
            float topW = camY + h * 0.5f * invPpm;
            float botW = camY - h * 0.5f * invPpm;

            int minorCol = unchecked((int)0xFF131923);
            int majorCol = unchecked((int)0xFF1C2534);

            float sx = (float)Math.Floor(leftW / minorM) * minorM;
            for (float wx = sx; wx <= rightW; wx += minorM)
            {
                int px = (int)(w * 0.5f + (wx - camX) * ppm);
                if (px < 0 || px >= w) continue;
                bool isMajor = Math.Abs(Math.Round(wx / majorM) * majorM - wx) < 1e-4f;
                int col = isMajor ? majorCol : minorCol;
                for (int y = 0; y < h; y++) pixelBuf[y * w + px] = col;
            }

            float sy = (float)Math.Floor(botW / minorM) * minorM;
            for (float wy = sy; wy <= topW; wy += minorM)
            {
                int py = (int)(h * 0.5f - (wy - camY) * ppm);
                if (py < 0 || py >= h) continue;
                bool isMajor = Math.Abs(Math.Round(wy / majorM) * majorM - wy) < 1e-4f;
                int col = isMajor ? majorCol : minorCol;
                int row = py * w;
                for (int x = 0; x < w; x++) pixelBuf[row + x] = col;
            }
        }

        private static unsafe void RenderParticles(
            ParticleWorld world,
            SimViewMode viewMode,
            float camX,
            float camY,
            float ppm,
            int[] pixelBuf,
            int w,
            int h)
        {
            int count = world.Count;
            float spacingPx = world.H * ppm;
            bool useSinglePx = spacingPx <= 0.94f;
            bool useBox2x2 = !useSinglePx && spacingPx <= 1.75f;
            float pRadPx = Math.Max(1.0f, world.ParticleRadius * ppm * 1.15f);
            int halfSz = Math.Max(0, Math.Min(8, (int)Math.Round(pRadPx - 0.35f)));
            int pad = useSinglePx ? 0 : (useBox2x2 ? 1 : halfSz);
            float halfW = w * 0.5f;
            float halfH = h * 0.5f;

            fixed (int* pBuf = pixelBuf)
            {
                int* dstBuf = pBuf;
                for (int i = 0; i < count; i++)
                {
                    if (world.Spent[i] != 0) continue;
                    int sx = (int)(halfW + (world.X[i] - camX) * ppm);
                    int sy = (int)(halfH - (world.Y[i] - camY) * ppm);
                    if (sx < -pad || sx >= w + pad || sy < -pad || sy >= h + pad) continue;

                    int col = ComputeParticleColor(world, viewMode, i);

                    if (useSinglePx || (!useBox2x2 && halfSz == 0))
                    {
                        if (sx >= 0 && sx < w && sy >= 0 && sy < h)
                        {
                            pBuf[sy * w + sx] = col;
                        }
                    }
                    else if (useBox2x2)
                    {
                        int x0 = Math.Max(0, sx);
                        int x1 = Math.Min(w - 1, sx + 1);
                        int y0 = Math.Max(0, sy);
                        int y1 = Math.Min(h - 1, sy + 1);
                        for (int py = y0; py <= y1; py++)
                        {
                            int pRow = py * w;
                            for (int px = x0; px <= x1; px++)
                            {
                                pBuf[pRow + px] = col;
                            }
                        }
                    }
                    else
                    {
                        int x0 = Math.Max(0, sx - halfSz);
                        int x1 = Math.Min(w - 1, sx + halfSz);
                        int y0 = Math.Max(0, sy - halfSz);
                        int y1 = Math.Min(h - 1, sy + halfSz);
                        for (int py = y0; py <= y1; py++)
                        {
                            int pRow = py * w;
                            for (int px = x0; px <= x1; px++)
                            {
                                pBuf[pRow + px] = col;
                            }
                        }
                    }
                }
            }
        }

        private static unsafe void RenderGasLayerBilinear(
            ParticleWorld world,
            float camX,
            float camY,
            float ppm,
            int[] pixelBuf,
            int w,
            int h)
        {
            if (world.GasMaxGx < world.GasMinGx || world.GasMaxGy < world.GasMinGy) return;

            int gw = world.GasW;
            int gh = world.GasH;
            float cellM = world.GasCell;
            float invCell = 1.0f / cellM;
            float ox = world.OriginX;
            float oy = world.OriginY;
            float halfW = w * 0.5f;
            float halfH = h * 0.5f;
            float invPpm = 1.0f / ppm;

            int minGx = Math.Max(0, world.GasMinGx - 1);
            int maxGx = Math.Min(gw - 1, world.GasMaxGx + 1);
            int minGy = Math.Max(0, world.GasMinGy - 1);
            int maxGy = Math.Min(gh - 1, world.GasMaxGy + 1);

            float wx0 = ox + minGx * cellM;
            float wx1 = ox + (maxGx + 1) * cellM;
            float wy0 = oy + minGy * cellM;
            float wy1 = oy + (maxGy + 1) * cellM;

            int x0 = Math.Max(0, (int)Math.Floor(halfW + (wx0 - camX) * ppm));
            int x1 = Math.Min(w - 1, (int)Math.Ceiling(halfW + (wx1 - camX) * ppm));
            int y0 = Math.Max(0, (int)Math.Floor(halfH - (wy1 - camY) * ppm));
            int y1 = Math.Min(h - 1, (int)Math.Ceiling(halfH - (wy0 - camY) * ppm));
            if (x1 < x0 || y1 < y0) return;

            fixed (int* pBuf = pixelBuf)
            fixed (float* pGas = world.GasEnergy)
            {
                for (int py = y0; py <= y1; py++)
                {
                    float wy = camY - (py - halfH) * invPpm;
                    float fy = (wy - oy) * invCell - 0.5f;
                    int gy0 = (int)Math.Floor(fy);
                    float ty = fy - gy0;
                    int gy1 = gy0 + 1;
                    if (gy0 < 0) gy0 = 0;
                    else if (gy0 >= gh) gy0 = gh - 1;
                    if (gy1 < 0) gy1 = 0;
                    else if (gy1 >= gh) gy1 = gh - 1;

                    int r0 = gy0 * gw;
                    int r1 = gy1 * gw;
                    int pRow = py * w;
                    float omtY = 1.0f - ty;

                    for (int px = x0; px <= x1; px++)
                    {
                        float wx = camX + (px - halfW) * invPpm;
                        float fx = (wx - ox) * invCell - 0.5f;
                        int gx0 = (int)Math.Floor(fx);
                        float tx = fx - gx0;
                        int gx1 = gx0 + 1;
                        if (gx0 < 0) gx0 = 0;
                        else if (gx0 >= gw) gx0 = gw - 1;
                        if (gx1 < 0) gx1 = 0;
                        else if (gx1 >= gw) gx1 = gw - 1;

                        float eTop = pGas[r0 + gx0] * (1.0f - tx) + pGas[r0 + gx1] * tx;
                        float eBot = pGas[r1 + gx0] * (1.0f - tx) + pGas[r1 + gx1] * tx;
                        float e = eTop * omtY + eBot * ty;
                        float pressurePa = e / Math.Max(1e-12f, world.GasCellVolume);
                        if (pressurePa <= 35000f) continue;

                        float t = (float)Math.Sqrt(pressurePa / 38000000.0f);
                        if (t > 1.0f) t = 1.0f;

                        float fr, fg, fb;
                        FireRamp(t, out fr, out fg, out fb);
                        float veil = Math.Min(0.45f, t * 0.78f);
                        float addK = t * t * t * 0.52f;
                        float invV = 1.0f - veil;

                        int cur = pBuf[pRow + px];
                        int cr = (int)(((cur >> 16) & 0xFF) * invV + fr * (veil + addK));
                        int cg = (int)(((cur >> 8) & 0xFF) * invV + fg * (veil + addK));
                        int cb = (int)((cur & 0xFF) * invV + fb * (veil + addK));
                        if (cr > 255) cr = 255;
                        if (cg > 255) cg = 255;
                        if (cb > 255) cb = 255;
                        pBuf[pRow + px] = unchecked((int)0xFF000000) | (cr << 16) | (cg << 8) | cb;
                    }
                }
            }
        }

        private static void FireRamp(float t, out float r, out float g, out float b)
        {
            if (t < 0.25f)
            {
                float k = t * 4.0f;
                r = 26f + (140f - 26f) * k;
                g = 23f + (26f - 23f) * k;
                b = 26f + (6f - 26f) * k;
            }
            else if (t < 0.52f)
            {
                float k = (t - 0.25f) / 0.27f;
                r = 140f + (255f - 140f) * k;
                g = 26f + (112f - 26f) * k;
                b = 6f + (16f - 6f) * k;
            }
            else if (t < 0.78f)
            {
                float k = (t - 0.52f) / 0.26f;
                r = 255f;
                g = 112f + (218f - 112f) * k;
                b = 16f + (92f - 16f) * k;
            }
            else
            {
                float k = (t - 0.78f) / 0.22f;
                r = 255f;
                g = 218f + (252f - 218f) * k;
                b = 92f + (238f - 92f) * k;
            }
        }

        private static int ComputeParticleColor(ParticleWorld world, SimViewMode viewMode, int i)
        {
            float tK = world.TempK[i];
            MaterialSpec spec = MaterialCatalog.Get(world.MatId[i]);

            int r, g, b;
            if (viewMode == SimViewMode.Heat)
            {
                float norm = Math.Max(0f, Math.Min(1f, (tK - 293f) / 1800f));
                Ironbow(norm, out r, out g, out b);
            }
            else if (viewMode == SimViewMode.Speed)
            {
                float spd = (float)Math.Sqrt(world.VX[i] * world.VX[i] + world.VY[i] * world.VY[i]);
                float norm = Math.Max(0f, Math.Min(1f, spd / 1800f));
                SpeedColormap(norm, out r, out g, out b);
            }
            else if (viewMode == SimViewMode.Damage)
            {
                int bonds = world.PBondCount[i];
                float dmg = world.Damage[i];
                if (bonds == 0 && spec.Phase == MaterialPhase.Solid)
                {
                    r = 255; g = 65; b = 55;
                }
                else if (dmg > 0.05f)
                {
                    float u = Math.Min(1f, dmg * 1.8f);
                    r = (int)(75 + 180 * u);
                    g = (int)(130 + 60 * (1f - u));
                    b = (int)(175 * (1f - u));
                }
                else
                {
                    r = 52; g = 74; b = 98;
                }
            }
            else if (viewMode == SimViewMode.XRay)
            {
                if (spec.IsExplosive || spec.IsModuleAmmo) { r = 255; g = 148; b = 45; }
                else if (spec.IsModuleCrew)
                {
                    r = spec.Kind == MaterialKind.CrewBone ? 235 : (spec.Kind == MaterialKind.CrewOrgan ? 245 : 70);
                    g = spec.Kind == MaterialKind.CrewBone ? 245 : (spec.Kind == MaterialKind.CrewOrgan ? 65 : 195);
                    b = spec.Kind == MaterialKind.CrewBone ? 255 : (spec.Kind == MaterialKind.CrewOrgan ? 95 : 230);
                }
                else if (spec.IsModuleFuel) { r = 235; g = 185; b = 55; }
                else if (world.Tag[i] == (byte)BodyTag.Projectile) { r = 135; g = 240; b = 255; }
                else
                {
                    float densNorm = Math.Min(1f, spec.Density / 9000f);
                    r = (int)(45 + 95 * densNorm);
                    g = (int)(62 + 105 * densNorm);
                    b = (int)(86 + 115 * densNorm);
                }
                if (tK > 750f)
                {
                    float glow = Math.Min(1f, (tK - 750f) / 1400f);
                    r = Math.Min(255, r + (int)(200 * glow));
                    g = Math.Min(255, g + (int)(140 * glow));
                }
            }
            else
            {
                float jitter = 1.0f + ((world.ColorJitter[i] / 255.0f) - 0.5f) * 0.13f;
                r = (int)(spec.BaseColor.R * jitter);
                g = (int)(spec.BaseColor.G * jitter);
                b = (int)(spec.BaseColor.B * jitter);

                if (world.PBondCount[i] < 4 && spec.Phase == MaterialPhase.Solid)
                {
                    r = (int)(r * 0.92f);
                    g = (int)(g * 0.92f);
                    b = (int)(b * 0.92f);
                }

                if (tK > 720f)
                {
                    float glow = Math.Min(1.0f, (tK - 720f) / 2100f);
                    int tr = 255;
                    int tg = glow < 0.45f ? (int)(90 + 280 * glow) : (int)(215 + 40 * glow);
                    int tb = glow < 0.65f ? 20 : (int)(20 + 235 * ((glow - 0.65f) / 0.35f));
                    r = (int)(r * (1f - glow) + tr * glow);
                    g = (int)(g * (1f - glow) + tg * glow);
                    b = (int)(b * (1f - glow) + tb * glow);
                }
            }

            r = r < 0 ? 0 : (r > 255 ? 255 : r);
            g = g < 0 ? 0 : (g > 255 ? 255 : g);
            b = b < 0 ? 0 : (b > 255 ? 255 : b);
            return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
        }

        private static void Ironbow(float t, out int r, out int g, out int b)
        {
            if (t < 0.33f)
            {
                float u = t / 0.33f;
                r = (int)(20 + 130 * u); g = 18; b = (int)(55 + 125 * u);
            }
            else if (t < 0.66f)
            {
                float u = (t - 0.33f) / 0.33f;
                r = (int)(150 + 105 * u); g = (int)(18 + 115 * u); b = (int)(180 * (1f - u));
            }
            else
            {
                float u = (t - 0.66f) / 0.34f;
                r = 255; g = (int)(133 + 122 * u); b = (int)(240 * u);
            }
        }

        private static void SpeedColormap(float t, out int r, out int g, out int b)
        {
            if (t < 0.4f)
            {
                float u = t / 0.4f;
                r = (int)(30 + 25 * u); g = (int)(60 + 170 * u); b = (int)(120 + 135 * u);
            }
            else if (t < 0.75f)
            {
                float u = (t - 0.4f) / 0.35f;
                r = (int)(55 + 200 * u); g = (int)(230 + 10 * u); b = (int)(255 - 200 * u);
            }
            else
            {
                float u = (t - 0.75f) / 0.25f;
                r = 255; g = (int)(240 - 140 * u); b = (int)(55 + 180 * u);
            }
        }
    }
}
