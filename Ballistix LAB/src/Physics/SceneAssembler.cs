using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Armorsan.Physics
{
    public enum CrewPosture
    {
        SeatedUpright,
        ReclinedDriver
    }

    public enum AmmoStowageKind
    {
        Floor,
        Sponson,
        Carousel,
        Bustle
    }

    /// <summary>
    /// Editable 2D cell canvas for building high-precision armor cutaways or custom projectiles.
    /// World metric helpers convert (x, y) in meters onto the cell grid (x=0 left, y=0 ground).
    /// </summary>
    public sealed class PixelGridBlueprint
    {
        public string NameRu = "Пользовательский чертёж";
        public int Width;
        public int Height;
        public float CellSizeMm;
        public byte[] Cells; // MaterialKind IDs
        public bool AnchorBottom = true;
        public bool AnchorSides = false;

        public PixelGridBlueprint(int w, int h, float cellSizeMm)
        {
            Width = w;
            Height = h;
            CellSizeMm = cellSizeMm;
            Cells = new byte[w * h];
        }

        public void Set(int x, int y, MaterialKind mat)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            Cells[y * Width + x] = (byte)mat;
        }

        public MaterialKind Get(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return MaterialKind.Empty;
            return (MaterialKind)Cells[y * Width + x];
        }

        public void FillRect(int x0, int y0, int x1, int y1, MaterialKind mat)
        {
            int xa = Math.Max(0, Math.Min(x0, x1));
            int xb = Math.Min(Width - 1, Math.Max(x0, x1));
            int ya = Math.Max(0, Math.Min(y0, y1));
            int yb = Math.Min(Height - 1, Math.Max(y0, y1));
            byte b = (byte)mat;
            for (int y = ya; y <= yb; y++)
            {
                int row = y * Width;
                for (int x = xa; x <= xb; x++) Cells[row + x] = b;
            }
        }

        public void FillWorldRect(float originX, float originY, float cx, float cy, float wM, float hM, float angleDeg, MaterialKind mat)
        {
            float rad = -angleDeg * (float)(Math.PI / 180.0);
            float cosA = (float)Math.Cos(rad);
            float sinA = (float)Math.Sin(rad);
            float hw = wM * 0.5f;
            float hh = hM * 0.5f;
            float cellM = CellSizeMm * 0.001f;

            float bound = (float)Math.Sqrt(hw * hw + hh * hh) + cellM * 2f;
            int minX = Math.Max(0, (int)Math.Floor((cx - bound - originX) / cellM));
            int maxX = Math.Min(Width - 1, (int)Math.Ceiling((cx + bound - originX) / cellM));
            int minY = Math.Max(0, (int)Math.Floor((cy - bound - originY) / cellM));
            int maxY = Math.Min(Height - 1, (int)Math.Ceiling((cy + bound - originY) / cellM));
            byte b = (byte)mat;

            for (int iy = minY; iy <= maxY; iy++)
            {
                float wy = originY + (iy + 0.5f) * cellM;
                int row = iy * Width;
                for (int ix = minX; ix <= maxX; ix++)
                {
                    float wx = originX + (ix + 0.5f) * cellM;
                    float dx = wx - cx;
                    float dy = wy - cy;
                    float lx = dx * cosA - dy * sinA;
                    float ly = dx * sinA + dy * cosA;
                    if (Math.Abs(lx) <= hw && Math.Abs(ly) <= hh)
                    {
                        Cells[row + ix] = b;
                    }
                }
            }
        }

        public void FillWorldSegment(float x0, float y0, float x1, float y1, float thicknessM, MaterialKind mat)
        {
            float dx = x1 - x0;
            float dy = y1 - y0;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6f)
            {
                FillWorldEllipse(0f, 0f, x0, y0, thicknessM * 0.5f, thicknessM * 0.5f, mat);
                return;
            }
            float nx = -dy / len * (thicknessM * 0.5f);
            float ny = dx / len * (thicknessM * 0.5f);
            FillWorldPolygon(
                new float[] { x0 - nx, x1 - nx, x1 + nx, x0 + nx },
                new float[] { y0 - ny, y1 - ny, y1 + ny, y0 + ny },
                mat);
        }

        public void FillWorldCapsule(float x0, float y0, float x1, float y1, float radiusM, MaterialKind mat)
        {
            float cellM = CellSizeMm * 0.001f;
            float dx = x1 - x0;
            float dy = y1 - y0;
            float lenSq = dx * dx + dy * dy;
            if (lenSq < 1e-8f)
            {
                FillWorldEllipse(0f, 0f, x0, y0, radiusM, radiusM, mat);
                return;
            }
            float pad = radiusM + cellM * 1.5f;
            int minX = Math.Max(0, (int)Math.Floor((Math.Min(x0, x1) - pad) / cellM));
            int maxX = Math.Min(Width - 1, (int)Math.Ceiling((Math.Max(x0, x1) + pad) / cellM));
            int minY = Math.Max(0, (int)Math.Floor((Math.Min(y0, y1) - pad) / cellM));
            int maxY = Math.Min(Height - 1, (int)Math.Ceiling((Math.Max(y0, y1) + pad) / cellM));
            float rSq = radiusM * radiusM;
            byte b = (byte)mat;

            for (int iy = minY; iy <= maxY; iy++)
            {
                float wy = (iy + 0.5f) * cellM;
                int row = iy * Width;
                for (int ix = minX; ix <= maxX; ix++)
                {
                    float wx = (ix + 0.5f) * cellM;
                    float t = ((wx - x0) * dx + (wy - y0) * dy) / lenSq;
                    if (t < 0f) t = 0f;
                    else if (t > 1f) t = 1f;
                    float ex = x0 + t * dx - wx;
                    float ey = y0 + t * dy - wy;
                    if (ex * ex + ey * ey <= rSq) Cells[row + ix] = b;
                }
            }
        }

        public void FillWorldEllipse(float originX, float originY, float cx, float cy, float rxM, float ryM, MaterialKind mat)
        {
            if (rxM <= 1e-5f || ryM <= 1e-5f) return;
            float cellM = CellSizeMm * 0.001f;
            int minX = Math.Max(0, (int)Math.Floor((cx - rxM - originX) / cellM));
            int maxX = Math.Min(Width - 1, (int)Math.Ceiling((cx + rxM - originX) / cellM));
            int minY = Math.Max(0, (int)Math.Floor((cy - ryM - originY) / cellM));
            int maxY = Math.Min(Height - 1, (int)Math.Ceiling((cy + ryM - originY) / cellM));
            float invRxSq = 1.0f / (rxM * rxM);
            float invRySq = 1.0f / (ryM * ryM);
            byte b = (byte)mat;

            for (int iy = minY; iy <= maxY; iy++)
            {
                float dy = (originY + (iy + 0.5f) * cellM) - cy;
                float dyTerm = dy * dy * invRySq;
                int row = iy * Width;
                for (int ix = minX; ix <= maxX; ix++)
                {
                    float dx = (originX + (ix + 0.5f) * cellM) - cx;
                    if (dx * dx * invRxSq + dyTerm <= 1.0f) Cells[row + ix] = b;
                }
            }
        }

        public void FillWorldPolygon(float[] xs, float[] ys, MaterialKind mat)
        {
            if (xs == null || ys == null || xs.Length < 3 || xs.Length != ys.Length) return;
            float minWX = xs[0], maxWX = xs[0], minWY = ys[0], maxWY = ys[0];
            for (int i = 1; i < xs.Length; i++)
            {
                if (xs[i] < minWX) minWX = xs[i];
                if (xs[i] > maxWX) maxWX = xs[i];
                if (ys[i] < minWY) minWY = ys[i];
                if (ys[i] > maxWY) maxWY = ys[i];
            }
            float cellM = CellSizeMm * 0.001f;
            int minX = Math.Max(0, (int)Math.Floor(minWX / cellM));
            int maxX = Math.Min(Width - 1, (int)Math.Ceiling(maxWX / cellM));
            int minY = Math.Max(0, (int)Math.Floor(minWY / cellM));
            int maxY = Math.Min(Height - 1, (int)Math.Ceiling(maxWY / cellM));
            byte b = (byte)mat;
            int n = xs.Length;

            for (int iy = minY; iy <= maxY; iy++)
            {
                float wy = (iy + 0.5f) * cellM;
                int row = iy * Width;
                for (int ix = minX; ix <= maxX; ix++)
                {
                    float wx = (ix + 0.5f) * cellM;
                    bool inside = false;
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        float yi = ys[i], yj = ys[j];
                        if (((yi > wy) != (yj > wy)) &&
                            (wx < (xs[j] - xs[i]) * (wy - yi) / ((yj - yi) + 1e-12f) + xs[i]))
                        {
                            inside = !inside;
                        }
                    }
                    if (inside) Cells[row + ix] = b;
                }
            }
        }

        public int CountNonEmptyCells()
        {
            int c = 0;
            for (int i = 0; i < Cells.Length; i++)
            {
                if (Cells[i] != 0) c++;
            }
            return c;
        }

        public PixelGridBlueprint Clone()
        {
            PixelGridBlueprint c = new PixelGridBlueprint(Width, Height, CellSizeMm);
            c.NameRu = NameRu;
            c.AnchorBottom = AnchorBottom;
            c.AnchorSides = AnchorSides;
            Array.Copy(Cells, c.Cells, Cells.Length);
            return c;
        }
    }

    public sealed class TargetPreset
    {
        public string Id;
        public string NameRu;
        public string CategoryRu;
        public string ArmorSummaryRu;
        public string DescriptionRu;
        public float RecommendedShellX;
        public float RecommendedShellY;
        public float RecommendedShellAngle;
        public Func<bool, PixelGridBlueprint> BuildBlueprint;
    }

    // =========================================================================
    // MITERED CUTAWAY GEOMETRY DESCRIPTORS (REAL TANK DIMENSIONS IN MM)
    // =========================================================================

    internal sealed class ArmorLayerSpec
    {
        public float ThicknessMm;
        public float GapMm;
        public MaterialKind Mat;
        public ArmorLayerSpec(float tMm, MaterialKind m, float gapMm = 0f)
        {
            ThicknessMm = tMm;
            Mat = m;
            GapMm = gapMm;
        }
    }

    internal sealed class ArmorRunSpec
    {
        public float ToX;
        public float ToY;
        public float ThicknessMm;
        public MaterialKind Mat;
        public List<ArmorLayerSpec> Layers;

        public ArmorRunSpec(float toX, float toY, float tMm, MaterialKind m)
        {
            ToX = toX;
            ToY = toY;
            ThicknessMm = tMm;
            Mat = m;
        }

        public ArmorRunSpec(float toX, float toY, List<ArmorLayerSpec> layers)
        {
            ToX = toX;
            ToY = toY;
            Layers = layers;
            float sum = 0f;
            for (int i = 0; i < layers.Count; i++) sum += layers[i].ThicknessMm + layers[i].GapMm;
            ThicknessMm = sum;
            Mat = layers.Count > 0 ? layers[0].Mat : MaterialKind.RhaSteel;
        }
    }

    internal sealed class AppliqueSpec
    {
        public bool OnTurret;
        public float FromX, FromY, ToX, ToY;
        public float StandoffMm;
        public List<ArmorLayerSpec> Layers;
    }

    internal sealed class GunChamberSpec
    {
        public float FromMm, LengthMm, HeightMm;
    }

    internal sealed class GunSectionSpec
    {
        public float LengthMm, DiameterMm;
        public MaterialKind Mat;
        public float CoreDiamMm;
        public MaterialKind CoreMat;
        public List<GunChamberSpec> Chambers;
    }

    internal sealed class SolidPolySpec
    {
        public bool OnTurret;
        public MaterialKind Mat;
        public float[] Xs;
        public float[] Ys;
    }

    public static class SceneAssembler
    {
        private static readonly List<TargetPreset> _presets = new List<TargetPreset>();

        static SceneAssembler()
        {
            _presets.Add(new TargetPreset
            {
                Id = "t72b_era",
                NameRu = "Т-72Б / Т-90 (ДЗ + Композит)",
                CategoryRu = "Современный ОБТ",
                ArmorSummaryRu = "68° ВЛД с текстолитом • ДЗ с двойными пластинами • Карусель АЗ • В-84",
                DescriptionRu = "Разрез Т-72Б: наклонная ВЛД с текстолитом, 5 блоков ДЗ «Контакт-5/Реликт», литая башня с наполнителем, 125-мм ствол и карусель АЗ.",
                RecommendedShellX = 2.38f,
                RecommendedShellY = 0.72f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildT72EraBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "t72b_composite",
                NameRu = "Т-72А/Б (Композит без ДЗ)",
                CategoryRu = "Современный ОБТ",
                ArmorSummaryRu = "68° ВЛД 60 RHA + 105 стеклотекстолит + 50 RHA • Литая башня • 125 мм",
                DescriptionRu = "Т-72 с многослойным отражающим пакетом ВЛД без динамической защиты — удобно сравнивать работу кумулятивных струй с ДЗ и без неё.",
                RecommendedShellX = 2.40f,
                RecommendedShellY = 0.72f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildT72CompositeBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "leopard2a6",
                NameRu = "Leopard 2A6 (Клюв NERA)",
                CategoryRu = "Современный ОБТ",
                ArmorSummaryRu = "Стреловидный клюв NERA • Бронешторка БК с вышибной крышей • 120 мм L/55",
                DescriptionRu = "Точный разрез Leopard 2A6: разнесённые пластины NERA на корпусе и клюве башни, 4.5-метровый ствол L/55, вышибная боеукладка кормовой ниши и доп. БК у мехвода.",
                RecommendedShellX = 2.75f,
                RecommendedShellY = 0.68f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildLeopard2A6Blueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "m1a2_abrams",
                NameRu = "M1A2 SEP v3 (DU-Чобхэм)",
                CategoryRu = "Современный ОБТ",
                ArmorSummaryRu = "Пакет DU + NERA в башне и НЛД • Вышибная БК сзади • 120 мм M256",
                DescriptionRu = "Точный разрез M1A2 Abrams: пологая 82° ВЛД, урано-керамический пакет в НЛД и скулах башни, изолированная БК с вышибной панелью и турбина AGT1500.",
                RecommendedShellX = 1.25f,
                RecommendedShellY = 0.62f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildM1A2AbramsBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "challenger2",
                NameRu = "Challenger 2 (Чобхэм)",
                CategoryRu = "Современный ОБТ",
                ArmorSummaryRu = "Al₂O₃ керамика + резина + арамид • Мокрая БК под башней • 120 мм",
                DescriptionRu = "Британский ОБТ Challenger 2: массивный керамико-арамидный бронепакет в носу и маске, раздельное заряжание в охлаждаемых водяных рубашках под погоном башни.",
                RecommendedShellX = 3.15f,
                RecommendedShellY = 0.78f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildChallenger2Blueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "t55",
                NameRu = "Т-55 (Холодная война)",
                CategoryRu = "ОБТ Холодной войны",
                ArmorSummaryRu = "100 мм ВЛД 60° • Литая полусферическая башня 200 мм • 100 мм Д-10Т",
                DescriptionRu = "Разрез Т-55 из Armor Sandbox: наклонный лоб 100 мм RHA, классическая округлая литая башня, пушка Д-10Т, баки-стеллажи в носу/корме и БК на полу.",
                RecommendedShellX = 2.48f,
                RecommendedShellY = 0.72f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildT55Blueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "m103",
                NameRu = "M103 (Тяжёлый танк, 1957)",
                CategoryRu = "ОБТ Холодной войны",
                ArmorSummaryRu = "Литой «щучий» нос 127 мм (60°) • Литая башня 127–254 мм • 120 мм M58",
                DescriptionRu = "Американский тяжёлый танк: длинноствольная 120-мм пушка с раздельным заряжанием, мощная литая ВЛД, огромный литой щит орудия и бензиновый двигатель.",
                RecommendedShellX = 4.02f,
                RecommendedShellY = 0.96f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildM103Blueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "tiger1",
                NameRu = "PzKpfw VI «Tiger I» (ВМВ)",
                CategoryRu = "Тяжёлый танк ВМВ",
                ArmorSummaryRu = "100 мм вертикальный лоб RHA • Литая маска 200 мм • 88 мм KwK 36",
                DescriptionRu = "Тяжёлый танк Tiger I: 100-мм лобовой лист, 88-мм орудие с двухкамерным дульным тормозом, спонсонная боеукладка по бортам, мехвод, наводчик и задний бензиновый V12.",
                RecommendedShellX = 2.40f,
                RecommendedShellY = 1.15f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildTiger1Blueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "panther_g",
                NameRu = "PzKpfw V «Panther» Ausf. G (ВМВ)",
                CategoryRu = "Средний танк ВМВ",
                ArmorSummaryRu = "80 мм ВЛД под 55° • Башня 110 мм + Литая маска 100 мм • 75 мм L/70",
                DescriptionRu = "Разрез «Пантеры» Ausf. G: наклонная 80-мм броня под 55°, длинноствольная 75-мм пушка KwK 42 с дульным тормозом, полукруглая маска и БК в спонсонах.",
                RecommendedShellX = 1.56f,
                RecommendedShellY = 0.97f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildPantherGBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "is2",
                NameRu = "ИС-2 обр. 1944 (Тяжёлый танк ВМВ)",
                CategoryRu = "Тяжёлый танк ВМВ",
                ArmorSummaryRu = "120 мм литая ВЛД (60°) • Маска 100 мм • 122 мм Д-25Т с дульным тормозом",
                DescriptionRu = "Тяжёлый танк прорыва ИС-2: 120-мм наклонный литой лоб корпуса, округлая башня и мощнейшее 122-мм орудие Д-25Т с боекомплектом раздельного заряжания.",
                RecommendedShellX = 2.66f,
                RecommendedShellY = 0.94f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildIs2Blueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "t34_85",
                NameRu = "Т-34-85 (ВМВ)",
                CategoryRu = "Средний танк ВМВ",
                ArmorSummaryRu = "45 мм HHA под 60° • Литая башня 90 мм • 85 мм ЗиС-С-53 • Дизель В-2",
                DescriptionRu = "Разрез Т-34-85: рациональный наклон 45-мм катаной высокотвёрдой брони (эффект нормализации), литая 90-мм башня с маской, напольная БК и кормовой дизель.",
                RecommendedShellX = 1.48f,
                RecommendedShellY = 0.72f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildT3485Blueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "t34_76",
                NameRu = "Т-34-76 обр. 1942 (ВМВ)",
                CategoryRu = "Средний танк ВМВ",
                ArmorSummaryRu = "45 мм HHA под 60° • Шестигранная башня 52 мм • 76,2 мм Ф-34",
                DescriptionRu = "Классический Т-34 с 76-мм орудием Ф-34 и литой башней-«гайкой» 52 мм на наклонном 45-мм корпусе с дизелем В-2.",
                RecommendedShellX = 0.86f,
                RecommendedShellY = 0.72f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildT3476Blueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "sherman_m4a3",
                NameRu = "M4A3 (76) W Sherman (ВМВ)",
                CategoryRu = "Средний танк ВМВ",
                ArmorSummaryRu = "63 мм лоб RHA (47°) • Литая коробка дифференциала • Мокрая БК",
                DescriptionRu = "Американский Sherman 76W: литой носовой кожух дифференциала, башня со стволом с дульным тормозом, водяная «мокрая» укладка на полу и бензиновый двигатель.",
                RecommendedShellX = 0.85f,
                RecommendedShellY = 0.85f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildShermanBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "bmp1_ifv",
                NameRu = "БМП-1 (Лёгкая броня + Топливо-двери)",
                CategoryRu = "БМП / Лёгкая броня",
                ArmorSummaryRu = "19 мм HHA нос • МТО спереди • АЗ • Кормовые топливные двери",
                DescriptionRu = "Советская БМП: тонкий клиновидный нос с двигателем ВПЕРЕДИ мехвода, низкая 73-мм башня с каруселью и полые кормовые двери, заполненные жидким дизелем.",
                RecommendedShellX = -0.35f,
                RecommendedShellY = 0.65f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildBmp1Blueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "m113_apc",
                NameRu = "M113 БТР (Алюминий 5083)",
                CategoryRu = "БТР / Лёгкая броня",
                ArmorSummaryRu = "38 мм Al-5083 (45°) • Волноотбойный щит • Двигатель спереди • 12,7 мм",
                DescriptionRu = "Лёгкий десантный БТР целиком из сварного алюминия 5083: наглядно видны вязкое разрушение, пробоины и нагрев алюминиевой брони в сравнении со сталью.",
                RecommendedShellX = -0.35f,
                RecommendedShellY = 0.80f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildM113Blueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "x_caudal",
                NameRu = "«Каудал» (Экспериментальный ОБТ)",
                CategoryRu = "Экспериментальный ОБТ",
                ArmorSummaryRu = "Разнесённая ВЛД 35 HHA + 100 мм воздух + 120 RHA (70°) • Вышибная БК",
                DescriptionRu = "Концепт из Armor Sandbox: низкий приземистый корпус, разнесённая сталь с воздушным зазором для срыва наконечника без керамики и 120-мм орудие.",
                RecommendedShellX = 2.26f,
                RecommendedShellY = 0.72f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildCaudalBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "x_ferrolho",
                NameRu = "«Затвор» (Экспериментальный ОБТ)",
                CategoryRu = "Экспериментальный ОБТ",
                ArmorSummaryRu = "Длинный полый нос 75 мм (70°) • Смещённая башня 200 мм • 105 мм",
                DescriptionRu = "Экспериментальная компоновка из Armor Sandbox: экипаж убран в корму за пустую переднюю секцию — сама длина носа работает как броня.",
                RecommendedShellX = 1.56f,
                RecommendedShellY = 0.85f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildFerrolhoBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "x_ariete",
                NameRu = "«Таран» (Сверхтяжёлый ОБТ)",
                CategoryRu = "Экспериментальный ОБТ",
                ArmorSummaryRu = "250 мм ВЛД (60 HHA + 190 RHA 60°) • Башня 420 мм + Маска 340 мм • 130 мм",
                DescriptionRu = "Тяжёлый контрольный образец из Armor Sandbox: монолитная стальная защита экстремальной толщины и 130-мм пушка.",
                RecommendedShellX = 3.86f,
                RecommendedShellY = 0.80f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildArieteBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "x_vespa",
                NameRu = "«Оса» (Экспериментальная ББМ)",
                CategoryRu = "Лёгкая ББМ / Эксперимент",
                ArmorSummaryRu = "20 мм HHA экран + 90 мм зазор + 60 мм Al-5083 (72°) • Мокрая БК • 76 мм",
                DescriptionRu = "Лёгкая алюминиевая машина со стальным срывным экраном под 72° в носу и мокрыми ящиками боекомплекта.",
                RecommendedShellX = 1.38f,
                RecommendedShellY = 0.78f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildVespaBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "concrete_bunker",
                NameRu = "Стенд: Бетонный бункер + Пороховой склад",
                CategoryRu = "Баллистический стенд",
                ArmorSummaryRu = "220 мм железобетон с арматурой • Внутреннее помещение • Склад пороха",
                DescriptionRu = "Укреплённая железобетонная стена ДОТа из Armor Sandbox с пороховым погребом за ней — лучшая цель для 380 мм «Штурмтигра» и 800 мм «Густава».",
                RecommendedShellX = -0.35f,
                RecommendedShellY = 0.48f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildConcreteBunkerBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "era_over_rha",
                NameRu = "Стенд: Кассета ДЗ (ERA) + 90 мм RHA",
                CategoryRu = "Баллистический стенд",
                ArmorSummaryRu = "Сверхвысокое разрешение ~2.0 мм • ДЗ + стальная плита RHA + бак",
                DescriptionRu = "Крупный масштаб: стальная кассета со взрывчаткой ДЗ перед плитой 90 мм RHA и топливным баком. Видно метание пластин и пробитие.",
                RecommendedShellX = -0.36f,
                RecommendedShellY = 0.34f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildEraOverRhaBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "composite_sandwich",
                NameRu = "Стенд: Композит HHA + SiC + Арамид + RHA",
                CategoryRu = "Баллистический стенд",
                ArmorSummaryRu = "4-слойный бронепакет высокого разрешения (~1.7 мм/частица)",
                DescriptionRu = "Многослойный бронепакет: лицевая калёная сталь, хрупкая керамика карбида кремния и вязкий арамидный подбой.",
                RecommendedShellX = -0.38f,
                RecommendedShellY = 0.32f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildCompositeBlueprint
            });

            _presets.Add(new TargetPreset
            {
                Id = "sloped_rha_ammo",
                NameRu = "Стенд: Наклонная плита 90 мм (60°) + БК",
                CategoryRu = "Баллистический стенд",
                ArmorSummaryRu = "Тест рикошета и нормализации • Стеллаж унитарных снарядов",
                DescriptionRu = "Испытательный стенд для проверки рикошета, нормализации бронебойных и ОБПС с детонацией боеукладки за бронёй.",
                RecommendedShellX = -0.38f,
                RecommendedShellY = 0.36f,
                RecommendedShellAngle = 0.0f,
                BuildBlueprint = BuildSlopedRhaAmmoBlueprint
            });
        }

        public static IList<TargetPreset> AllTargets
        {
            get { return _presets; }
        }

        /// <summary>
        /// Assembles high-density continuum particles (~115,000-125,000 on tanks, ~34k-45k on small armor labs)
        /// using exact solid-cell area sampling and WakeGrid domain setup.
        /// </summary>
        public static void AssembleScene(ParticleWorld world, PixelGridBlueprint bp, ShellSpec shell, float qualityFactor)
        {
            float baseCellM = bp.CellSizeMm * 0.001f;
            float qf = Math.Max(0.60f, qualityFactor);
            float h = Math.Max(0.0014f, baseCellM / qf);

            float bpW = bp.Width * baseCellM;
            float bpH = bp.Height * baseCellM;

            int filledCells = Math.Max(64, bp.CountNonEmptyCells());
            float solidArea = filledCells * baseCellM * baseCellM;

            bool isFullVehicle = (bpW > 2.8f);
            float baseBudget = isFullVehicle ? 118000f : 36000f;
            float maxCap = isFullVehicle ? 142000f : 48000f;
            float particleBudget = Math.Min(maxCap, baseBudget * Math.Min(1.20f, Math.Max(0.65f, qf)));

            float estParticles = solidArea / (h * h * 0.8660254f);
            if (estParticles > particleBudget)
            {
                h = (float)Math.Sqrt(solidArea / (particleBudget * 0.8660254f));
            }
            else if (estParticles < particleBudget * 0.80f && h > 0.0016f)
            {
                float fineH = (float)Math.Sqrt(solidArea / (particleBudget * 0.88f * 0.8660254f));
                h = Math.Max(0.0016f, Math.Min(h, fineH));
            }

            // Scale h cleanly ONLY for mega-caliber projectiles (e.g. 380 mm Sturmtiger, 800 mm Gustav) so buffer/performance stay crisp
            float projAreaEst = 0f;
            if (shell != null)
            {
                float pCalM = Math.Max(0.02f, shell.CaliberMm * 0.001f);
                float pLenM = Math.Max(0.02f, shell.LengthMm * 0.001f);
                projAreaEst = pCalM * pLenM * (shell.IsSphere ? 0.79f : 0.85f);
                float estProj = projAreaEst / (h * h * 0.8660254f);
                if (estProj > 26000f)
                {
                    float hProj = (float)Math.Sqrt(projAreaEst / (26000f * 0.8660254f));
                    float hCombined = (float)Math.Sqrt((solidArea + projAreaEst) / (135000f * 0.8660254f));
                    h = Math.Max(h, Math.Max(hProj, hCombined));
                }
            }
            int estTotalNeed = (int)Math.Ceiling((solidArea + projAreaEst) / (h * h * 0.8660254f)) + 20000;
            world.EnsureCapacity(Math.Max(240000, estTotalNeed), Math.Max(900000, estTotalNeed * 4));

            float sHalfLen = shell != null ? Math.Max(0.15f, shell.LengthMm * 0.0005f) : 0f;
            float sHalfCal = shell != null ? Math.Max(0.05f, shell.CaliberMm * 0.0005f) : 0f;
            float originX = Math.Min(-1.65f, shell != null ? (shell.PosX - sHalfLen - 0.65f) : -1.65f);
            float originY = -0.22f;
            float minSpanX = Math.Max(4.2f, bpW + 2.4f);
            float rightEdge = Math.Max(originX + minSpanX, Math.Max(bpW + 1.0f, shell != null ? (shell.PosX + sHalfLen + 1.4f) : 2.5f));
            float domainW = rightEdge - originX;
            float domainH = Math.Max(2.2f, Math.Max(bpH + 0.95f, shell != null ? (shell.PosY + sHalfCal + 0.95f) : 2.2f));

            world.Reset(h, originX, originY, domainW, domainH);
            if (isFullVehicle)
            {
                world.TargetStructuralDamping = 350f;
                world.TargetYieldScale = 1.0f;
                world.EnableHullSideSupport = true;
            }
            else
            {
                world.TargetStructuralDamping = 150f;
                world.TargetYieldScale = 1.0f;
                world.EnableHullSideSupport = false;
            }

            float targetOriginX = 0.0f;
            float targetOriginY = 0.0f;
            float rowDy = h * 0.8660254f;

            // Compute exact bottom underside column map so ALL belly floor plates sit solidly anchored to ground
            int minFilledGy = bp.Height;
            int[] minStructGyInCol = new int[bp.Width];
            for (int x = 0; x < bp.Width; x++) minStructGyInCol[x] = bp.Height;

            for (int y = 0; y < bp.Height; y++)
            {
                int row = y * bp.Width;
                for (int x = 0; x < bp.Width; x++)
                {
                    byte b = bp.Cells[row + x];
                    if (b == 0) continue;
                    if (y < minFilledGy) minFilledGy = y;
                    MaterialKind mk = (MaterialKind)b;
                    if (y < minStructGyInCol[x] &&
                        (mk == MaterialKind.RhaSteel || mk == MaterialKind.MildSteel ||
                         mk == MaterialKind.HighHardnessSteel || mk == MaterialKind.CastArmor ||
                         mk == MaterialKind.Aluminum || mk == MaterialKind.Concrete))
                    {
                        minStructGyInCol[x] = y;
                    }
                }
            }
            if (minFilledGy >= bp.Height) minFilledGy = 0;
            world.FloorY = targetOriginY + minFilledGy * baseCellM;
            int floorBandCells = Math.Max(3, (int)Math.Ceiling((h * 2.5f) / baseCellM));
            int maxBellyGy = (int)(bp.Height * 0.24f);
            int minLowerGx = bp.Width, maxLowerGx = 0;
            for (int x = 0; x < bp.Width; x++)
            {
                if (minStructGyInCol[x] <= maxBellyGy)
                {
                    if (x < minLowerGx) minLowerGx = x;
                    if (x > maxLowerGx) maxLowerGx = x;
                }
            }
            int minBellyGx = (isFullVehicle && maxLowerGx > minLowerGx)
                ? (minLowerGx + (int)((maxLowerGx - minLowerGx) * 0.14f))
                : 0;

            int tStart = world.Count;
            int rows = (int)Math.Ceiling(bpH / rowDy);
            int cols = (int)Math.Ceiling(bpW / h);

            int maxAllowedTarget = world.MaxParticles - 12000;
            for (int r = 0; r < rows; r++)
            {
                if (world.Count >= maxAllowedTarget) break;
                float wy = targetOriginY + r * rowDy;
                float xOff = (r % 2 == 1) ? (h * 0.5f) : 0f;
                int gy = (int)Math.Floor((wy - targetOriginY) / baseCellM);
                if (gy < 0 || gy >= bp.Height) continue;

                for (int c = 0; c < cols; c++)
                {
                    if (world.Count >= maxAllowedTarget) break;
                    float wx = targetOriginX + c * h + xOff;
                    int gx = (int)Math.Floor((wx - targetOriginX) / baseCellM);
                    if (gx < 0 || gx >= bp.Width) continue;

                    MaterialKind mk = bp.Get(gx, gy);
                    if (mk == MaterialKind.Empty) continue;

                    bool isFixed = false;
                    if (bp.AnchorBottom && gx >= minBellyGx && gy <= minStructGyInCol[gx] + floorBandCells && gy <= maxBellyGy &&
                        (mk == MaterialKind.RhaSteel || mk == MaterialKind.MildSteel ||
                         mk == MaterialKind.HighHardnessSteel || mk == MaterialKind.CastArmor ||
                         mk == MaterialKind.Aluminum || mk == MaterialKind.Concrete))
                    {
                        isFixed = true;
                    }
                    if (bp.AnchorSides && (gy <= 2 || gy >= bp.Height - 3)) isFixed = true;

                    world.AddParticle(wx, wy, 0f, 0f, mk, BodyTag.Target, isFixed);
                }
            }
            int tEnd = world.Count;
            world.BuildLatticeBonds(tStart, tEnd, true);
            world.RebuildTargetGrounded();
            world.RebuildHullSideSupport();
            // Compute outward target surface normals? No longer needed: contact solver uses local continuum geometry.

            if (shell != null)
            {
                AssembleProjectile(world, shell);
            }
        }

        public static void EnsureShellClearance(PixelGridBlueprint bp, TargetPreset tp, ShellSpec shell)
        {
            if (shell == null) return;
            float baseX = tp != null ? tp.RecommendedShellX : shell.PosX;
            float baseY = tp != null ? tp.RecommendedShellY : shell.PosY;
            // Shift large shells leftward so nose standoff remains identical to standard ~480mm shells
            float extraBack = Math.Max(0f, (shell.LengthMm - 500f) * 0.00052f);
            shell.PosX = baseX - extraBack;
            float minSafeY = Math.Max(baseY, shell.CaliberMm * 0.0005f + 0.08f);
            shell.PosY = minSafeY;
        }

        public static void AssembleProjectile(ParticleWorld world, ShellSpec shell)
        {
            float h = world.H;
            float rad = shell.AngleDeg * (float)(Math.PI / 180.0);
            float cosA = (float)Math.Cos(rad);
            float sinA = (float)Math.Sin(rad);
            world.ProjAimDirX = cosA;
            world.ProjAimDirY = sinA;

            float vx = cosA * shell.VelocityMS;
            float vy = sinA * shell.VelocityMS;

            int pStart = world.Count;

            if (shell.Type == AmmoType.Custom && shell.CustomCells != null && shell.CustomW > 0 && shell.CustomH > 0)
            {
                float cM = shell.CustomCellMm * 0.001f;
                float rawWM = shell.CustomW * cM;
                float rawHM = shell.CustomH * cM;
                float scaleX = (shell.CustomBaseLenMm > 1f && shell.LengthMm > 1f) ? Math.Max(0.25f, Math.Min(4.0f, shell.LengthMm / shell.CustomBaseLenMm)) : 1.0f;
                float scaleY = (shell.CustomBaseCalMm > 1f && shell.CaliberMm > 1f) ? Math.Max(0.25f, Math.Min(4.0f, shell.CaliberMm / shell.CustomBaseCalMm)) : 1.0f;
                float wM = Math.Max(h * 4f, rawWM * scaleX);
                float hM = Math.Max(h * 2.5f, rawHM * scaleY);
                float rowDy = h * 0.866f;
                int cols = Math.Max(2, (int)Math.Ceiling(wM / h));
                int rows = Math.Max(2, (int)Math.Ceiling(hM / rowDy));
                for (int r = 0; r < rows; r++)
                {
                    float ly = -hM * 0.5f + r * rowDy;
                    int gy = Math.Min(shell.CustomH - 1, Math.Max(0, (int)(((ly + hM * 0.5f) / hM) * shell.CustomH)));
                    for (int c = 0; c < cols; c++)
                    {
                        float lx = -wM * 0.5f + c * h + ((r % 2 == 1) ? h * 0.5f : 0f);
                        int gx = Math.Min(shell.CustomW - 1, Math.Max(0, (int)(((lx + wM * 0.5f) / wM) * shell.CustomW)));
                        MaterialKind mk = (MaterialKind)shell.CustomCells[gy * shell.CustomW + gx];
                        if (mk == MaterialKind.Empty) continue;
                        float wx = shell.PosX + lx * cosA - ly * sinA;
                        float wy = shell.PosY + lx * sinA + ly * cosA;
                        world.AddParticle(wx, wy, vx, vy, mk, BodyTag.Projectile, false);
                    }
                }
            }
            else
            {
                float outerCalMm = (shell.Type == AmmoType.APFSDS)
                    ? (shell.IsSegmentedCore ? Math.Max(shell.CoreDiameterMm + 9f, 28f) : shell.CoreDiameterMm)
                    : (shell.Type == AmmoType.APDS
                        ? Math.Max(shell.CoreDiameterMm * 1.40f, shell.CoreDiameterMm + 12f)
                        : shell.GunCaliberMm);
                float calM = Math.Max(h * 1.5f, outerCalMm * 0.001f);
                float lenM = Math.Max(calM * 1.2f, shell.LengthMm * 0.001f);
                float halfCal = calM * 0.5f;
                float halfLen = lenM * 0.5f;
                float rowDy = h * 0.8660254f;

                int nx = Math.Max(3, (int)Math.Ceiling(lenM / h));
                int ny = Math.Max(2, (int)Math.Ceiling(calM / rowDy)) + 2;

                // Explosive cavity proportions scaled to real filler ratio for APHE
                float apheRatio = shell.ExplosiveMassKg / shell.MassKg;
                float apheCavityRFrac = Math.Max(0.26f, Math.Min(0.46f, 0.26f + (float)Math.Sqrt(Math.Max(0f, apheRatio)) * 0.72f));
                float apheCavityU0 = 0.16f;
                float apheCavityU1 = Math.Max(0.36f, Math.Min(0.49f, 0.34f + (float)Math.Sqrt(Math.Max(0f, apheRatio)) * 0.65f));

                for (int iy = -ny; iy <= ny; iy++)
                {
                    float ly = iy * rowDy;
                    float xShift = (Math.Abs(iy) % 2 == 1) ? h * 0.5f : 0f;

                    for (int ix = 0; ix <= nx; ix++)
                    {
                        float lx = -halfLen + ix * h + xShift;
                        float u = (lx + halfLen) / lenM;
                        if (u < 0f || u > 1.0f) continue;

                        MaterialKind mat = MaterialKind.Empty;
                        bool isShapedLiner = false;
                        float absY = Math.Abs(ly);

                        if (shell.IsSphere)
                        {
                            float dx = (u - 0.5f) * 2.0f;
                            float dy = ly / Math.Max(0.002f, halfCal);
                            if (dx * dx + dy * dy <= 1.0f)
                            {
                                bool isJacket = (dx * dx + dy * dy >= 0.80f) && shell.JacketMaterial != MaterialKind.Empty && shell.JacketMaterial != shell.CoreMaterial;
                                mat = isJacket ? shell.JacketMaterial : shell.CoreMaterial;
                            }
                        }
                        else if (shell.Type == AmmoType.APFSDS)
                        {
                            float activeFrac = Math.Max(0.55f, Math.Min(0.98f, shell.ActiveCoreLengthMm / shell.LengthMm));
                            float noseStart = Math.Max(0.78f, activeFrac - 0.08f);
                            float rProfile = halfCal;
                            if (u > noseStart)
                            {
                                float t = (u - noseStart) / (1.0f - noseStart);
                                rProfile = halfCal * (1.0f - t * 0.82f);
                            }
                            if (absY <= rProfile)
                            {
                                if (shell.SacrificialTipFrac > 0.01f && u >= activeFrac - shell.SacrificialTipFrac && u <= activeFrac)
                                {
                                    // M829A3 sacrificial hardened steel forward tip section (~100 mm ahead of DU body)
                                    mat = MaterialKind.HighHardnessSteel;
                                }
                                else if (shell.IsSegmentedCore)
                                {
                                    // 3BM42 Mango: outer mild-steel sheath enclosing two sequential heavy tungsten-alloy cores + windshield tip
                                    float segCoreHalfR = Math.Max(h * 1.15f, shell.CoreDiameterMm * 0.0005f);
                                    bool inSeg = ((u >= 0.14f && u <= 0.49f) || (u >= 0.52f && u <= 0.84f)) && absY <= segCoreHalfR;
                                    if (inSeg) mat = shell.CoreMaterial;
                                    else mat = shell.BodyMaterial;
                                }
                                else if (shell.HasBallisticCap && u > activeFrac)
                                {
                                    mat = MaterialKind.MildSteel; // Aerodynamic steel ballistic nose tip
                                }
                                else if (shell.HasTracer && u < 0.045f && absY <= halfCal * 0.48f)
                                {
                                    mat = MaterialKind.Copper; // Base tracer cup housing
                                }
                                else
                                {
                                    mat = shell.CoreMaterial;
                                }
                            }
                            else if (u < 0.16f && absY <= halfCal * 2.05f)
                            {
                                // Stabilizing tail fin blades
                                mat = shell.BodyMaterial;
                            }
                        }
                        else if (shell.Type == AmmoType.HEAT)
                        {
                            float rMax = halfCal;
                            MaterialKind linerMat = shell.LinerMaterial != MaterialKind.Empty ? shell.LinerMaterial : MaterialKind.Copper;
                            if (shell.IsTandem)
                            {
                                // Tandem warhead: forward precursor shaped charge (u=0.60..0.98) + separator + rear main warhead (u=0.05..0.58)
                                if (u > 0.78f)
                                {
                                    float t = (u - 0.78f) / 0.22f;
                                    float coneR = rMax * 0.62f * (1.0f - t * 0.85f);
                                    if (u > 0.94f && absY <= coneR + h * 0.5f) mat = MaterialKind.ExplosiveCompB;
                                    else if (absY >= coneR - h * 1.0f && absY <= coneR) mat = MaterialKind.Aluminum;
                                }
                                else if (u >= 0.60f && absY <= rMax * 0.62f)
                                {
                                    float preR = rMax * 0.62f;
                                    float preU = (u - 0.69f) / 0.09f;
                                    float preCone = Math.Max(0f, preU) * preR * 0.84f;
                                    if (u >= 0.69f && Math.Abs(absY - preCone) <= h * 1.1f) { mat = linerMat; isShapedLiner = true; }
                                    else if (u >= 0.69f && absY < preCone - h * 1.1f) mat = MaterialKind.Empty;
                                    else if (absY >= preR - h * 1.0f) mat = shell.JacketMaterial;
                                    else mat = MaterialKind.ExplosiveCompB;
                                }
                                else if (u <= 0.59f && absY <= rMax)
                                {
                                    float mainU = (u - 0.34f) / 0.24f;
                                    float mainCone = Math.Max(0f, mainU) * rMax * 0.88f;
                                    if (u >= 0.34f && u <= 0.58f && Math.Abs(absY - mainCone) <= h * 1.25f) { mat = linerMat; isShapedLiner = true; }
                                    else if (u >= 0.34f && absY < mainCone - h * 1.25f) mat = MaterialKind.Empty;
                                    else if (absY >= rMax - h * 1.15f || u < 0.06f) mat = shell.JacketMaterial;
                                    else if (u >= 0.19f && u <= 0.23f && absY <= rMax * 0.45f) mat = MaterialKind.Brass; // Wave shaper lens
                                    else mat = MaterialKind.ExplosiveCompB;
                                }
                            }
                            else if (shell.ActiveCoreLengthMm > 10f && shell.ActiveCoreLengthMm < shell.LengthMm * 0.25f)
                            {
                                // Rocket-propelled RPG with long slim tail boom (e.g. 93mm PG-7VL): warhead concentrated forward (u=0.46..0.82)
                                if (u < 0.46f)
                                {
                                    if (absY <= calM * 0.16f || (u < 0.10f && absY <= calM * 0.46f)) mat = shell.JacketMaterial;
                                }
                                else if (u > 0.82f)
                                {
                                    float t = (u - 0.82f) / 0.18f;
                                    float coneR = rMax * (1.0f - t * 0.85f);
                                    if (u > 0.95f && absY <= coneR + h * 0.5f) mat = MaterialKind.ExplosiveCompB;
                                    else if (absY >= coneR - h * 1.0f && absY <= coneR) mat = MaterialKind.Aluminum;
                                }
                                else if (absY <= rMax)
                                {
                                    float linerU = (u - 0.56f) / 0.25f;
                                    float linerTargetR = Math.Max(0f, linerU) * rMax * 0.88f;
                                    if (u >= 0.56f && u <= 0.81f && Math.Abs(absY - linerTargetR) <= h * 0.78f) { mat = linerMat; isShapedLiner = true; }
                                    else if (u >= 0.56f && absY < linerTargetR - h * 0.78f) mat = MaterialKind.Empty;
                                    else if (absY >= rMax - h * 1.05f || u < 0.48f) mat = shell.JacketMaterial;
                                    else mat = MaterialKind.ExplosiveCompB;
                                }
                            }
                            else
                            {
                                if (u > 0.72f)
                                {
                                    float t = (u - 0.72f) / 0.28f;
                                    float coneR = rMax * (1.0f - t * 0.85f);
                                    if (u > 0.94f && absY <= coneR + h * 0.5f) mat = MaterialKind.ExplosiveCompB; // Nose piezo probe sensor
                                    else if (absY >= coneR - h * 1.1f && absY <= coneR) mat = MaterialKind.Aluminum; // Hollow standoff nose probe/shroud
                                }
                                else if (absY <= rMax)
                                {
                                    float linerU = (u - 0.36f) / 0.34f;
                                    float linerTargetR = Math.Max(0f, linerU) * rMax * 0.88f;

                                    if (u >= 0.36f && u <= 0.70f && Math.Abs(absY - linerTargetR) <= h * 1.3f) { mat = linerMat; isShapedLiner = true; }
                                    else if (u >= 0.36f && absY < linerTargetR - h * 1.3f) mat = MaterialKind.Empty;
                                    else if (absY >= rMax - h * 1.15f || u < 0.07f) mat = shell.JacketMaterial;
                                    else if (u >= 0.20f && u <= 0.24f && absY <= rMax * 0.46f) mat = MaterialKind.Brass; // Inert wave shaper disk inside Comp-B
                                    else mat = MaterialKind.ExplosiveCompB;
                                }
                            }
                        }
                        else if (shell.Type == AmmoType.HESH)
                        {
                            float rProfile = halfCal;
                            if (u > 0.58f)
                            {
                                float t = (u - 0.58f) / 0.42f;
                                rProfile = halfCal * (float)Math.Sqrt(Math.Max(0.08f, 1.0f - t * t));
                            }
                            if (absY <= rProfile)
                            {
                                float thinNoseWall = Math.Max(h * 1.1f, calM * 0.03f);
                                float thickRearSkirt = Math.Max(h * 1.6f, calM * 0.075f);
                                if (u < 0.14f)
                                {
                                    mat = (absY <= halfCal * 0.28f && u < 0.11f) ? MaterialKind.Brass : shell.JacketMaterial; // Steel base + L56 BD fuze plug
                                }
                                else if (u < 0.56f && absY >= rProfile - thickRearSkirt) mat = shell.JacketMaterial;
                                else if (u >= 0.56f && absY >= rProfile - thinNoseWall) mat = shell.JacketMaterial; // Crushable ductile steel dome
                                else mat = MaterialKind.ExplosiveCompB; // Plastic explosive RDX/wax squash charge
                            }
                        }
                        else if (shell.Type == AmmoType.APHE)
                        {
                            // Detailed APCBC-HE cutaway: hollow aerodynamic ballistic cap + soft AP piercing cap + HHA forged body + Explosive D + base fuze plug
                            float rProfile = halfCal;
                            if (u > 0.58f)
                            {
                                float t = (u - 0.58f) / 0.42f;
                                rProfile = halfCal * (float)Math.Sqrt(Math.Max(0.05f, 1.0f - t * t));
                            }
                            if (absY <= rProfile)
                            {
                                float wallShell = Math.Max(h * 1.15f, calM * 0.045f);
                                float cavityHalfR = Math.Min(rProfile - Math.Max(h * 2.0f, halfCal * 0.40f), halfCal * apheCavityRFrac);
                                if (shell.HasBallisticCap && u > 0.80f)
                                {
                                    // Hollow thin stamped steel aerodynamic ballistic cap (windshield)
                                    if (absY >= rProfile - wallShell || u > 0.94f) mat = MaterialKind.MildSteel;
                                    else mat = MaterialKind.Empty;
                                }
                                else if (shell.HasArmorCap && u >= 0.67f && u <= 0.80f)
                                {
                                    // Soft tough AP piercing cap ("Маколл-колпачок") molded onto ogive nose for sloped armor normalization
                                    mat = (u < 0.72f && absY <= rProfile * 0.52f) ? shell.CoreMaterial : MaterialKind.MildSteel;
                                }
                                else if (u >= apheCavityU0 && u <= apheCavityU1 && cavityHalfR > 0f && absY <= cavityHalfR)
                                {
                                    mat = shell.FillerMaterial != MaterialKind.Empty ? shell.FillerMaterial : MaterialKind.ExplosiveD;
                                }
                                else if (u < 0.13f && absY <= halfCal * 0.36f)
                                {
                                    // Base fuze retarder housing & tracer cup
                                    mat = (shell.HasTracer && u < 0.055f && absY <= halfCal * 0.22f) ? MaterialKind.Brass : MaterialKind.MildSteel;
                                }
                                else if (u >= 0.14f && u <= 0.22f && absY >= rProfile - Math.Max(h * 1.1f, calM * 0.04f))
                                {
                                    mat = MaterialKind.Copper; // Copper driving band
                                }
                                else
                                {
                                    mat = shell.CoreMaterial; // Forged hardened Cr-Mo / 45XH steel body
                                }
                            }
                        }
                        else if (shell.Type == AmmoType.HE)
                        {
                            // Detailed HE shell: contact nose fuze housing + copper driving band + fragmenting steel walls + full Comp-B charge
                            float rProfile = halfCal;
                            if (u > 0.64f)
                            {
                                float t = (u - 0.64f) / 0.36f;
                                rProfile = halfCal * (float)Math.Sqrt(Math.Max(0.06f, 1.0f - t * t));
                            }
                            if (absY <= rProfile)
                            {
                                float wallThick = Math.Max(h * 1.75f, calM * 0.105f);
                                if (u > 0.89f)
                                {
                                    // Point detonating nose fuze (metallic striker collar around central impact booster)
                                    mat = (absY <= rProfile * 0.55f) ? MaterialKind.ExplosiveCompB : MaterialKind.Aluminum;
                                }
                                else if (u >= 0.12f && u <= 0.19f && absY >= rProfile - Math.Max(h * 1.2f, calM * 0.045f))
                                {
                                    mat = MaterialKind.Copper; // Driving band
                                }
                                else if (absY >= rProfile - wallThick || u < 0.09f)
                                {
                                    mat = shell.JacketMaterial;
                                }
                                else
                                {
                                    mat = MaterialKind.ExplosiveCompB;
                                }
                            }
                        }
                        else if (shell.Type == AmmoType.APDS || shell.Type == AmmoType.APCR || shell.CoreDiameterMm < shell.GunCaliberMm - 1.5f)
                        {
                            // Sub-caliber APCR / APDS / BS-41 / .50 M2 AP: hard penetrator core inside body/carrier
                            float halfPen = Math.Max(h * 1.05f, shell.CoreDiameterMm * 0.0005f);
                            float coreSpan = Math.Max(0.45f, Math.Min(0.86f, shell.ActiveCoreLengthMm / shell.LengthMm));
                            float coreEndU = Math.Min(0.90f, 0.08f + coreSpan);
                            float rOuter = halfCal;
                            if (u > 0.56f)
                            {
                                float t = (u - 0.56f) / 0.44f;
                                rOuter = halfCal * (float)Math.Sqrt(Math.Max(0.04f, 1.0f - t * t));
                            }
                            float rCore = halfPen;
                            if (u > coreEndU - 0.14f)
                            {
                                float t = (u - (coreEndU - 0.14f)) / 0.16f;
                                rCore = halfPen * Math.Max(0.08f, 1.0f - Math.Max(0f, t) * 0.88f);
                            }

                            bool isSmallArmsJacketed = (shell.BodyMaterial == MaterialKind.Copper);
                            if (u <= coreEndU && u >= 0.08f && absY <= rCore)
                            {
                                mat = shell.CoreMaterial; // Tungsten Carbide / Tungsten / HHA core
                            }
                            else if (absY <= rOuter)
                            {
                                if (isSmallArmsJacketed)
                                {
                                    // BS-41 (14.5mm) & .50 M2 AP: copper tombac jacket + soft lead sleeve/nose cushion
                                    float jThick = Math.Max(h * 1.05f, calM * 0.07f);
                                    if (absY >= rOuter - jThick || u > coreEndU || u < 0.06f) mat = MaterialKind.Copper;
                                    else mat = MaterialKind.Lead;
                                }
                                else
                                {
                                    // APCR / APDS: Aluminum aerodynamic windshield + carrier body + optional soft cap
                                    if (shell.HasBallisticCap && u > 0.74f) mat = MaterialKind.Aluminum;
                                    else if (shell.HasArmorCap && u >= 0.62f && u <= 0.74f && absY <= rCore * 1.25f) mat = MaterialKind.MildSteel;
                                    else mat = shell.BodyMaterial;
                                }
                            }
                        }
                        else
                        {
                            // Full-bore solid AP shot or FMJ bullet
                            float rProfile = halfCal;
                            if (u > 0.60f)
                            {
                                float t = (u - 0.60f) / 0.40f;
                                rProfile = halfCal * (float)Math.Sqrt(Math.Max(0.05f, 1.0f - t * t));
                            }
                            if (absY <= rProfile)
                            {
                                bool isLeadJacket = (absY >= rProfile - Math.Max(h * 1.05f, calM * 0.08f) || u > 0.90f) && shell.CoreMaterial == MaterialKind.Lead;
                                if (isLeadJacket) mat = shell.JacketMaterial;
                                else if (shell.HasTracer && u < 0.08f && absY <= halfCal * 0.45f) mat = MaterialKind.Copper;
                                else if (u >= 0.14f && u <= 0.21f && calM > 0.04f && absY >= rProfile - Math.Max(h * 1.1f, calM * 0.04f)) mat = MaterialKind.Copper;
                                else mat = shell.CoreMaterial;
                            }
                        }

                        if (mat != MaterialKind.Empty)
                        {
                            float wx = shell.PosX + lx * cosA - ly * sinA;
                            float wy = shell.PosY + lx * sinA + ly * cosA;
                            int addedIdx = world.AddParticle(wx, wy, vx, vy, mat, BodyTag.Projectile, false);
                            if (isShapedLiner && addedIdx >= 0) world.IsShapedLiner[addedIdx] = 1;
                        }
                    }
                }
            }

            int pEnd = world.Count;
            world.ProjAmmoType = shell.Type;
            world.ProjFuzeDelayS = shell.GetEffectiveFuzeDelayS();
            world.ProjArmorSensitivityMm = shell.ArmorSensitivityMm;
            world.ProjFuzeDelayDistM = shell.FuzeDelayDistM;
            world.ProjTandemPrecursorDelayS = Math.Max(0.00005f, shell.TandemPrecursorDelayMs * 0.001f);
            world.ProjIsTandem = shell.IsTandem;
            world.ProjFuzeNameRu = shell.FuzeNameRu ?? "";
            world.ProjRealMassKg = shell.MassKg;
            world.ProjRealExplosiveKg = shell.ExplosiveMassKg;
            world.BuildLatticeBonds(pStart, pEnd, true);
            world.RecordProjectileInitialStats(pStart, pEnd, shell.Type);
        }

        // =====================================================================
        // MITERED ARMOR PLATE BUILDER & FULL CUTAWAY VEHICLE ENGINE
        // =====================================================================

        private struct MiterResult
        {
            public List<float[]> PlateXs;
            public List<float[]> PlateYs;
            public List<MaterialKind> PlateMats;
            public float[] InsideXs;
            public float[] InsideYs;
        }

        private static MiterResult BuildMiteredChain(float fromX, float fromY, List<ArmorRunSpec> runs, bool closed, float offX, float offY)
        {
            int r = runs.Count;
            float[] nx = new float[r + 1];
            float[] ny = new float[r + 1];
            nx[0] = fromX * 0.001f + offX;
            ny[0] = fromY * 0.001f + offY;
            for (int i = 0; i < r; i++)
            {
                nx[i + 1] = runs[i].ToX * 0.001f + offX;
                ny[i + 1] = runs[i].ToY * 0.001f + offY;
            }

            float[] ux = new float[r];
            float[] uy = new float[r];
            for (int t = 0; t < r; t++)
            {
                float dx = nx[t + 1] - nx[t];
                float dy = ny[t + 1] - ny[t];
                float s = (float)Math.Sqrt(dx * dx + dy * dy);
                if (s < 1e-6f) s = 1f;
                ux[t] = dx / s;
                uy[t] = dy / s;
            }

            float[] ox = new float[r];
            float[] oy = new float[r];
            float[] sx = new float[r];
            float[] sy = new float[r];
            for (int t = 0; t < r; t++)
            {
                float th = runs[t].ThicknessMm * 0.001f;
                ox[t] = nx[t] - uy[t] * th;
                oy[t] = ny[t] + ux[t] * th;
                sx[t] = nx[t + 1] - uy[t] * th;
                sy[t] = ny[t + 1] + ux[t] * th;
            }

            int limit = closed ? r : (r - 1);
            for (int a = 1; a <= limit; a++)
            {
                int prev = a - 1;
                int next = a % r;
                float cross = ux[prev] * uy[next] - uy[prev] * ux[next];
                if (Math.Abs(cross) < 1e-6f) continue;

                float dx = ox[next] - ox[prev];
                float dy = oy[next] - oy[prev];
                float f = (dx * uy[next] - dy * ux[next]) / cross;
                float px = ox[prev] + f * ux[prev];
                float py = oy[prev] + f * uy[prev];

                float jdx = px - nx[a];
                float jdy = py - ny[a];
                float maxDist = 2.5f * (runs[prev].ThicknessMm + runs[next].ThicknessMm) * 0.001f;
                if (Math.Sqrt(jdx * jdx + jdy * jdy) <= maxDist)
                {
                    sx[prev] = px;
                    sy[prev] = py;
                    ox[next] = px;
                    oy[next] = py;
                }
            }

            MiterResult res = new MiterResult();
            res.PlateXs = new List<float[]>();
            res.PlateYs = new List<float[]>();
            res.PlateMats = new List<MaterialKind>();

            for (int t = 0; t < r; t++)
            {
                ArmorRunSpec run = runs[t];
                if (run.ThicknessMm <= 0.1f) continue;

                if (run.Layers == null || run.Layers.Count == 0)
                {
                    res.PlateXs.Add(new float[] { nx[t], nx[t + 1], sx[t], ox[t] });
                    res.PlateYs.Add(new float[] { ny[t], ny[t + 1], sy[t], oy[t] });
                    res.PlateMats.Add(run.Mat);
                }
                else
                {
                    float acc = 0f;
                    float totalT = run.ThicknessMm;
                    for (int k = 0; k < run.Layers.Count; k++)
                    {
                        ArmorLayerSpec lyr = run.Layers[k];
                        acc += lyr.GapMm;
                        float f0 = acc / totalT;
                        float f1 = (acc + lyr.ThicknessMm) / totalT;
                        res.PlateXs.Add(new float[]
                        {
                            nx[t] + (ox[t] - nx[t]) * f0,
                            nx[t + 1] + (sx[t] - nx[t + 1]) * f0,
                            nx[t + 1] + (sx[t] - nx[t + 1]) * f1,
                            nx[t] + (ox[t] - nx[t]) * f1
                        });
                        res.PlateYs.Add(new float[]
                        {
                            ny[t] + (oy[t] - ny[t]) * f0,
                            ny[t + 1] + (sy[t] - ny[t + 1]) * f0,
                            ny[t + 1] + (sy[t] - ny[t + 1]) * f1,
                            ny[t] + (oy[t] - ny[t]) * f1
                        });
                        res.PlateMats.Add(lyr.Mat);
                        acc += lyr.ThicknessMm;
                    }
                }
            }

            List<float> ix = new List<float>();
            List<float> iy = new List<float>();
            for (int t = 0; t < r; t++)
            {
                if (ix.Count == 0 || Math.Abs(ix[ix.Count - 1] - ox[t]) > 1e-5f || Math.Abs(iy[iy.Count - 1] - oy[t]) > 1e-5f)
                {
                    ix.Add(ox[t]);
                    iy.Add(oy[t]);
                }
                if (Math.Abs(ix[ix.Count - 1] - sx[t]) > 1e-5f || Math.Abs(iy[iy.Count - 1] - sy[t]) > 1e-5f)
                {
                    ix.Add(sx[t]);
                    iy.Add(sy[t]);
                }
            }
            res.InsideXs = ix.ToArray();
            res.InsideYs = iy.ToArray();
            return res;
        }

        // High-detail anatomical human sagittal cutaway modeled on medical/ArmorSandbox proportions (cr/fr/pr/mr/hr)
        private static void StampRealisticCrewDummy(PixelGridBlueprint bp, float hipX, float hipY, CrewPosture posture, bool facingLeft)
        {
            float dir = facingLeft ? -1f : 1f;
            float angleDeg = (posture == CrewPosture.ReclinedDriver) ? -38f : 0f;
            float rad = angleDeg * (float)(Math.PI / 180.0);
            float cosA = (float)Math.Cos(rad);
            float sinA = (float)Math.Sin(rad);

            // Pivot around hip (local origin of torso)
            Func<float, float, float> rX = delegate(float lx, float ly)
            {
                float sx = lx * (facingLeft ? 1f : -1f);
                return hipX + sx * cosA - ly * sinA;
            };
            Func<float, float, float> rY = delegate(float lx, float ly)
            {
                float sx = lx * (facingLeft ? 1f : -1f);
                return hipY + sx * sinA + ly * cosA;
            };

            if (posture == CrewPosture.ReclinedDriver)
            {
                // Legs forward to pedals (already in seated/reclined hip coords)
                float kx = hipX + dir * 0.43f, ky = hipY + 0.055f;
                float ax = hipX + dir * 0.595f, ay = hipY - 0.030f;
                float fx = hipX + dir * 0.680f, fy = hipY - 0.080f;
                bp.FillWorldCapsule(hipX, hipY, kx, ky, 0.072f, MaterialKind.CrewFlesh);
                bp.FillWorldCapsule(kx, ky, ax, ay, 0.052f, MaterialKind.CrewFlesh);
                bp.FillWorldCapsule(ax, ay, fx, fy, 0.028f, MaterialKind.CrewFlesh);
                bp.FillWorldCapsule(hipX, hipY, kx, ky, 0.017f, MaterialKind.CrewBone);
                bp.FillWorldCapsule(kx, ky, ax, ay, 0.013f, MaterialKind.CrewBone);

                // Arms reaching for control levers
                float shX = rX(0.02f, 0.42f), shY = rY(0.02f, 0.42f);
                float elX = shX + dir * 0.13f, elY = shY - 0.05f;
                float hdX = elX + dir * 0.17f, hdY = elY + 0.02f;
                bp.FillWorldCapsule(shX, shY, elX, elY, 0.048f, MaterialKind.CrewFlesh);
                bp.FillWorldCapsule(elX, elY, hdX, hdY, 0.038f, MaterialKind.CrewFlesh);
                bp.FillWorldCapsule(shX, shY, elX, elY, 0.013f, MaterialKind.CrewBone);
                bp.FillWorldCapsule(elX, elY, hdX, hdY, 0.010f, MaterialKind.CrewBone);
            }
            else
            {
                // Upright sitting legs (facing left/right)
                float kx = hipX + dir * 0.42f, ky = hipY + 0.02f;
                float ax = hipX + dir * 0.475f, ay = hipY - 0.42f;
                float fx = hipX + dir * 0.555f, fy = hipY - 0.46f;
                bp.FillWorldCapsule(hipX, hipY, kx, ky, 0.074f, MaterialKind.CrewFlesh);
                bp.FillWorldCapsule(kx, ky, ax, ay, 0.054f, MaterialKind.CrewFlesh);
                bp.FillWorldCapsule(ax, ay, fx, fy, 0.028f, MaterialKind.CrewFlesh);
                bp.FillWorldCapsule(hipX, hipY, kx, ky, 0.017f, MaterialKind.CrewBone);
                bp.FillWorldCapsule(kx, ky, ax, ay, 0.013f, MaterialKind.CrewBone);

                // Arms reaching forward to gun/sight
                float shX = hipX + 0.03f, shY = hipY + 0.42f;
                float elX = shX + dir * 0.09f, elY = shY - 0.22f;
                float hdX = elX + dir * 0.18f, hdY = elY + 0.02f;
                bp.FillWorldCapsule(shX, shY, elX, elY, 0.048f, MaterialKind.CrewFlesh);
                bp.FillWorldCapsule(elX, elY, hdX, hdY, 0.038f, MaterialKind.CrewFlesh);
                bp.FillWorldCapsule(shX, shY, elX, elY, 0.013f, MaterialKind.CrewBone);
                bp.FillWorldCapsule(elX, elY, hdX, hdY, 0.010f, MaterialKind.CrewBone);
            }

            // Torso flesh envelope (rotated by reclined angle cleanly!)
            bp.FillWorldCapsule(rX(-0.01f, -0.02f), rY(-0.01f, -0.02f), rX(0.01f, 0.49f), rY(0.01f, 0.49f), 0.125f, MaterialKind.CrewFlesh);
            // Neck
            bp.FillWorldCapsule(rX(0.01f, 0.48f), rY(0.01f, 0.48f), rX(0.01f, 0.59f), rY(0.01f, 0.59f), 0.056f, MaterialKind.CrewFlesh);

            // Spine (14 segmented vertebrae!) + cervical spine
            for (int v = 0; v < 14; v++)
            {
                float vy = 0.00f + v * 0.036f;
                bp.FillWorldEllipse(0, 0, rX(0.070f, vy), rY(0.070f, vy), 0.015f, 0.013f, MaterialKind.CrewBone);
            }
            bp.FillWorldCapsule(rX(0.042f, 0.48f), rY(0.042f, 0.48f), rX(0.038f, 0.59f), rY(0.038f, 0.59f), 0.014f, MaterialKind.CrewBone);

            // Pelvis + Ribs + Sternum
            bp.FillWorldEllipse(0, 0, rX(0.01f, 0.04f), rY(0.01f, 0.04f), 0.048f, 0.038f, MaterialKind.CrewBone);
            for (int rb = 0; rb < 6; rb++)
            {
                float ry = 0.25f + rb * 0.038f;
                bp.FillWorldSegment(rX(0.06f, ry), rY(0.06f, ry), rX(-0.07f, ry - 0.01f), rY(-0.07f, ry - 0.01f), 0.008f, MaterialKind.CrewBone);
            }
            bp.FillWorldCapsule(rX(-0.090f, 0.28f), rY(-0.090f, 0.28f), rX(-0.072f, 0.47f), rY(-0.072f, 0.47f), 0.009f, MaterialKind.CrewBone);

            // Internal Organs (Lungs, Heart, Liver, Abdomen viscera)
            bp.FillWorldEllipse(0, 0, rX(-0.01f, 0.36f), rY(-0.01f, 0.36f), 0.068f, 0.092f, MaterialKind.CrewOrgan);
            bp.FillWorldEllipse(0, 0, rX(-0.045f, 0.31f), rY(-0.045f, 0.31f), 0.042f, 0.046f, MaterialKind.CrewOrgan);
            bp.FillWorldEllipse(0, 0, rX(-0.02f, 0.16f), rY(-0.02f, 0.16f), 0.064f, 0.088f, MaterialKind.CrewOrgan);

            // Anatomical Head Profile (nose/chin facing `facingLeft`, cranium + brain + mandible + helmet)
            float hx = rX(0.006f, 0.695f);
            float hy = rY(0.006f, 0.695f);
            float headR = 0.112f;
            float[] headPolyX = new float[14];
            float[] headPolyY = new float[14];
            float[,] pts = {
                {-0.10f, 1.0f}, {-0.62f, 0.80f}, {-0.84f, 0.35f}, {-0.76f, 0.08f},
                {-0.96f, -0.22f}, {-0.78f, -0.35f}, {-0.82f, -0.60f}, {-0.45f, -0.90f},
                {0.25f, -0.82f}, {0.65f, -0.50f}, {0.86f, 0.02f}, {0.78f, 0.52f}, {0.42f, 0.88f}, {0.08f, 1.0f}
            };
            for (int i = 0; i < 14; i++)
            {
                float lx = pts[i, 0] * (headR * 0.88f);
                float ly = pts[i, 1] * headR;
                headPolyX[i] = hx + (facingLeft ? lx : -lx);
                headPolyY[i] = hy + ly;
            }
            bp.FillWorldPolygon(headPolyX, headPolyY, MaterialKind.CrewFlesh);

            // Cortical bone skull + brain + jaw
            float bx = hx - dir * 0.008f;
            float by = hy + 0.018f;
            bp.FillWorldEllipse(0, 0, bx, by, 0.072f, 0.084f, MaterialKind.CrewBone);
            bp.FillWorldEllipse(0, 0, bx, by, 0.058f, 0.070f, MaterialKind.CrewOrgan);
            bp.FillWorldSegment(hx + dir * 0.045f, hy - 0.075f, hx - dir * 0.03f, hy - 0.062f, 0.012f, MaterialKind.CrewBone);
            // Tanker padded helmet crown
            bp.FillWorldSegment(hx + dir * 0.070f, hy - 0.01f, hx + dir * 0.02f, hy + 0.105f, 0.026f, MaterialKind.CrewArmor);
            bp.FillWorldSegment(hx + dir * 0.02f, hy + 0.105f, hx - dir * 0.065f, hy + 0.095f, 0.024f, MaterialKind.CrewArmor);
        }

        private static void StampSandboxEngine(PixelGridBlueprint bp, float x0, float y0, float lenM, float hM)
        {
            float cx = x0 + lenM * 0.5f;
            float wall = Math.Min(0.030f, hM * 0.10f);
            float headH = hM * 0.24f;
            float blockH = hM - headH;
            float cy = y0 + hM * 0.5f - headH * 0.5f;

            // Cast-iron engine block + hollow crankcase + 4 cylinders with aluminum pistons + oil pan + aluminum head!
            bp.FillWorldRect(0, 0, cx, cy, lenM, blockH, 0f, MaterialKind.CastIron);
            float boreW = (lenM - wall * 5f) / 4f;
            for (int c = 0; c < 4; c++)
            {
                float bx = x0 + wall + boreW * 0.5f + c * (boreW + wall);
                bp.FillWorldRect(0, 0, bx, cy + blockH * 0.12f, boreW, blockH * 0.52f, 0f, MaterialKind.Empty);
                bp.FillWorldRect(0, 0, bx, cy + blockH * 0.26f, boreW * 0.86f, blockH * 0.16f, 0f, MaterialKind.Aluminum);
            }
            bp.FillWorldRect(0, 0, cx, cy - blockH * 0.30f, lenM - wall * 2f, blockH * 0.24f, 0f, MaterialKind.Empty);
            bp.FillWorldRect(0, 0, cx, cy - blockH * 0.35f, lenM - wall * 2.4f, blockH * 0.11f, 0f, MaterialKind.HydraulicOil);
            bp.FillWorldRect(0, 0, cx, y0 + hM - headH * 0.5f, lenM * 0.94f, headH, 0f, MaterialKind.Aluminum);
        }

        private static void StampFuelBox(PixelGridBlueprint bp, float x0, float y0, float x1, float y1, MaterialKind fuelMat)
        {
            float cx = 0.5f * (x0 + x1);
            float cy = 0.5f * (y0 + y1);
            float w = Math.Abs(x1 - x0);
            float h = Math.Abs(y1 - y0);
            float wall = 0.028f;
            bp.FillWorldRect(0, 0, cx, cy, w, h, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, cx, cy, Math.Max(0.02f, w - wall * 2f), Math.Max(0.02f, h - wall * 2f), 0f, fuelMat);
        }

        private static void StampSandboxAmmoRows(PixelGridBlueprint bp, float cx, float cy, float roundLen, float calM, int rows, bool separateCharge, bool wet)
        {
            float pitchY = calM * 1.25f;
            float totalH = rows * pitchY;
            if (wet)
            {
                bp.FillWorldRect(0, 0, cx, cy, roundLen * 1.12f, totalH + 0.040f, 0f, MaterialKind.Water);
            }
            // Shelf rack frame
            bp.FillWorldRect(0, 0, cx, cy - totalH * 0.5f - 0.008f, roundLen * 1.08f, 0.012f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, cx - roundLen * 0.54f, cy, 0.016f, totalH + 0.02f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, cx + roundLen * 0.54f, cy, 0.016f, totalH + 0.02f, 0f, MaterialKind.MildSteel);

            float caseW = roundLen * (separateCharge ? 0.42f : 0.58f);
            float warheadW = roundLen * 0.42f;
            float gap = separateCharge ? roundLen * 0.08f : 0f;
            float xLeft = cx - roundLen * 0.5f;

            for (int r = 0; r < rows; r++)
            {
                float ry = cy + (r - (rows - 1) * 0.5f) * pitchY;
                // Brass casing + Propellant fill (on left or right; warhead facing threat left)
                bp.FillWorldRect(0, 0, xLeft + warheadW * 0.5f, ry, warheadW, calM * 0.96f, 0f, MaterialKind.MildSteel);
                bp.FillWorldRect(0, 0, xLeft + warheadW * 0.5f, ry, warheadW * 0.72f, calM * 0.66f, 0f, MaterialKind.ExplosiveCompB);
                float cMid = xLeft + warheadW + gap + caseW * 0.5f;
                bp.FillWorldRect(0, 0, cMid, ry, caseW, calM * 0.94f, 0f, MaterialKind.Brass);
                bp.FillWorldRect(0, 0, cMid, ry, caseW * 0.80f, calM * 0.72f, 0f, MaterialKind.Propellant);
            }
        }

        private static void StampSteppedGun(
            PixelGridBlueprint bp,
            float offX,
            float offY,
            float roofMm,
            float axisMm,
            float gunV_Mm,
            float gunMuzzle_Mm,
            float boreMm,
            float turretBreechCenterX,
            List<GunSectionSpec> sections,
            float insideDiamMm,
            MaterialKind insideMat)
        {
            float boreM = boreMm * 0.001f;
            float gy = (roofMm + gunV_Mm) * 0.001f + offY;
            float curX = (axisMm - gunMuzzle_Mm) * 0.001f + offX;
            float muzzleWorldX = curX;
            float minWall = Math.Max(0.014f, boreM * 0.18f);

            for (int i = 0; i < sections.Count; i++)
            {
                GunSectionSpec s = sections[i];
                float lenM = s.LengthMm * 0.001f;
                float diamM = s.DiameterMm * 0.001f;
                float midX = curX + lenM * 0.5f;

                bp.FillWorldRect(0, 0, midX, gy, lenM, diamM, 0f, s.Mat);
                if (s.Chambers != null && s.Chambers.Count > 0)
                {
                    for (int c = 0; c < s.Chambers.Count; c++)
                    {
                        GunChamberSpec ch = s.Chambers[c];
                        bp.FillWorldRect(0, 0, curX + (ch.FromMm + ch.LengthMm * 0.5f) * 0.001f, gy,
                            ch.LengthMm * 0.001f, ch.HeightMm * 0.001f, 0f, MaterialKind.Empty);
                    }
                }
                else if (s.CoreDiamMm <= 0f && diamM - 2f * minWall > boreM)
                {
                    bp.FillWorldRect(0, 0, midX, gy, lenM, diamM - 2f * minWall, 0f, MaterialKind.Empty);
                }

                if (s.CoreDiamMm > 0f)
                {
                    bp.FillWorldRect(0, 0, midX, gy, lenM, s.CoreDiamMm * 0.001f, 0f, s.CoreMat);
                }
                curX += lenM;
            }

            float inEnd = Math.Max(curX, turretBreechCenterX);
            if (inEnd > curX)
            {
                bp.FillWorldRect(0, 0, 0.5f * (curX + inEnd), gy, inEnd - curX, insideDiamMm * 0.001f, 0f, insideMat);
            }

            // Carve continuous hollow gun bore ("alma") from muzzle into breech
            float boreEnd = Math.Max(curX, inEnd);
            bp.FillWorldRect(0, 0, 0.5f * (muzzleWorldX + boreEnd), gy, (boreEnd - muzzleWorldX) * 1.001f, boreM, 0f, MaterialKind.Empty);
        }

        private static float FindTurretRoofY(float htFromX, float htFromY, List<ArmorRunSpec> hullTurretRuns, float shiftX, float shiftY, float queryWorldX, float fallbackY)
        {
            float bestY = -999f;
            float px = htFromX * 0.001f + shiftX;
            float py = htFromY * 0.001f + shiftY;
            for (int i = 0; i < hullTurretRuns.Count; i++)
            {
                float nx = hullTurretRuns[i].ToX * 0.001f + shiftX;
                float ny = hullTurretRuns[i].ToY * 0.001f + shiftY;
                float minX = Math.Min(px, nx);
                float maxX = Math.Max(px, nx);
                if (queryWorldX >= minX - 1e-4f && queryWorldX <= maxX + 1e-4f && Math.Abs(nx - px) > 1e-5f)
                {
                    float t = (queryWorldX - px) / (nx - px);
                    float y = py + t * (ny - py);
                    if (y > bestY) bestY = y;
                }
                px = nx;
                py = ny;
            }
            return bestY > -900f ? bestY : fallbackY;
        }

        private static PixelGridBlueprint AssembleMeasuredTank(
            string nameRu,
            float roofMm,
            float axisMm,
            float ringMm,
            float firewallMm,
            float hullFromX, float hullFromY, List<ArmorRunSpec> hullRuns,
            float turretFromX, float turretFromY, List<ArmorRunSpec> turretRuns,
            List<SolidPolySpec> solids,
            List<AppliqueSpec> appliques,
            float gunV_Mm, float gunMuzzle_Mm, float boreMm, List<GunSectionSpec> gunSections, float insideDiamMm, MaterialKind insideMat,
            float fuelX0, float fuelY0, float fuelX1, float fuelY1, MaterialKind fuelMat,
            float engineLenM, float engineHM, float engineAtMm, bool engineAhead,
            AmmoStowageKind ammoKind, float calAmmoM, float roundLenM, bool sepCharge, bool wetAmmo,
            float bustleX0, float bustleY0, float bustleX1, float bustleY1,
            bool includeCrew)
        {
            float cellMm = 3.2f;
            float cellM = cellMm * 0.001f;

            // Compute exact bounding box across hull, turret, gun muzzle & appliques
            float minMmX = Math.Min(hullFromX, axisMm - gunMuzzle_Mm);
            float maxMmX = hullFromX;
            float minMmY = hullFromY;
            float maxMmY = roofMm;

            for (int i = 0; i < hullRuns.Count; i++)
            {
                if (hullRuns[i].ToX < minMmX) minMmX = hullRuns[i].ToX;
                if (hullRuns[i].ToX > maxMmX) maxMmX = hullRuns[i].ToX;
                if (hullRuns[i].ToY < minMmY) minMmY = hullRuns[i].ToY;
                if (hullRuns[i].ToY > maxMmY) maxMmY = hullRuns[i].ToY;
            }
            for (int i = 0; i < turretRuns.Count; i++)
            {
                float tx = axisMm - turretRuns[i].ToX;
                float ty = roofMm + turretRuns[i].ToY;
                if (tx < minMmX) minMmX = tx;
                if (tx > maxMmX) maxMmX = tx;
                if (ty > maxMmY) maxMmY = ty;
            }
            if (appliques != null)
            {
                for (int i = 0; i < appliques.Count; i++)
                {
                    AppliqueSpec a = appliques[i];
                    float ax0 = a.OnTurret ? (axisMm - a.FromX) : a.FromX;
                    float ax1 = a.OnTurret ? (axisMm - a.ToX) : a.ToX;
                    minMmX = Math.Min(minMmX, Math.Min(ax0, ax1) - 180f);
                    maxMmY = Math.Max(maxMmY, (a.OnTurret ? (roofMm + Math.Max(a.FromY, a.ToY)) : Math.Max(a.FromY, a.ToY)) + 160f);
                }
            }

            float shiftX = -minMmX * 0.001f + 0.14f;
            float shiftY = -minMmY * 0.001f + 0.04f;
            float totalW_M = (maxMmX - minMmX) * 0.001f + 0.34f;
            float totalH_M = (maxMmY - minMmY) * 0.001f + 0.24f;

            int bpW = (int)Math.Ceiling(totalW_M / cellM);
            int bpH = (int)Math.Ceiling(totalH_M / cellM);
            PixelGridBlueprint bp = new PixelGridBlueprint(bpW, bpH, cellMm);
            bp.NameRu = nameRu;
            bp.AnchorBottom = true;

            // Convert turret runs to hull millimeter frame: hx = axis - tx, hy = roof + ty
            List<ArmorRunSpec> hullTurretRuns = new List<ArmorRunSpec>();
            for (int i = 0; i < turretRuns.Count; i++)
            {
                ArmorRunSpec tr = turretRuns[i];
                if (tr.Layers != null && tr.Layers.Count > 0)
                {
                    hullTurretRuns.Add(new ArmorRunSpec(axisMm - tr.ToX, roofMm + tr.ToY, tr.Layers));
                }
                else
                {
                    hullTurretRuns.Add(new ArmorRunSpec(axisMm - tr.ToX, roofMm + tr.ToY, tr.ThicknessMm, tr.Mat));
                }
            }
            float htFromX = axisMm - turretFromX;
            float htFromY = roofMm + turretFromY;

            MiterResult hullMiter = BuildMiteredChain(hullFromX, hullFromY, hullRuns, true, shiftX, shiftY);
            MiterResult turretMiter = BuildMiteredChain(htFromX, htFromY, hullTurretRuns, false, shiftX, shiftY);

            // 1. Carve open interior spaces BEFORE drawing modules
            bp.FillWorldPolygon(hullMiter.InsideXs, hullMiter.InsideYs, MaterialKind.Empty);
            float roofW = roofMm * 0.001f + shiftY;
            float[] tCarveXs = new float[turretMiter.InsideXs.Length + 2];
            float[] tCarveYs = new float[turretMiter.InsideYs.Length + 2];
            Array.Copy(turretMiter.InsideXs, tCarveXs, turretMiter.InsideXs.Length);
            Array.Copy(turretMiter.InsideYs, tCarveYs, turretMiter.InsideYs.Length);
            tCarveXs[tCarveXs.Length - 2] = turretMiter.InsideXs[turretMiter.InsideXs.Length - 1];
            tCarveYs[tCarveYs.Length - 2] = roofW - 0.05f;
            tCarveXs[tCarveXs.Length - 1] = turretMiter.InsideXs[0];
            tCarveYs[tCarveYs.Length - 1] = roofW - 0.05f;
            bp.FillWorldPolygon(tCarveXs, tCarveYs, MaterialKind.Empty);

            // Key internal coordinates in meters
            float bellyY = 0.015f + shiftY;
            float turretCenterX = axisMm * 0.001f + shiftX;
            float turretFloorY = bellyY + 0.060f;
            float firewallX = firewallMm * 0.001f + shiftX;

            // 2. Engine Powerpack + Firewall Bulkhead + Fuel Tank Box (all welded down to floor bellyY!)
            float engX = float.IsNaN(engineAtMm)
                ? (firewallX + (engineAhead ? (-0.04f - engineLenM) : 0.04f))
                : (engineAtMm * 0.001f + shiftX);
            StampSandboxEngine(bp, engX, bellyY - 0.010f, engineLenM, engineHM);
            bp.FillWorldSegment(firewallX, bellyY - 0.015f, firewallX, roofW - 0.005f, 0.024f, MaterialKind.MildSteel);

            if (fuelX1 > fuelX0)
            {
                float fy0w = fuelY0 * 0.001f + shiftY;
                if (fy0w < bellyY + 0.08f) fy0w = bellyY - 0.012f;
                StampFuelBox(bp,
                    fuelX0 * 0.001f + shiftX, fy0w,
                    fuelX1 * 0.001f + shiftX, fuelY1 * 0.001f + shiftY,
                    fuelMat);
            }

            // 3. Reclined Driver Seat & Controls (+ Optional Crew Dummy)
            float noseTipX = 0f * 0.001f + shiftX;
            float driverHipX = engineAhead
                ? (firewallX + 0.56f)
                : (noseTipX + 1.18f);
            if (!engineAhead && ammoKind == AmmoStowageKind.Bustle && fuelX0 > 6000f)
            {
                driverHipX = noseTipX + 1.48f;
            }
            float driverHipY = bellyY + 0.175f;
            bp.FillWorldRect(0, 0, driverHipX + 0.02f, 0.5f * (bellyY - 0.01f + driverHipY - 0.075f), 0.12f, Math.Max(0.05f, driverHipY - 0.06f - bellyY), 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, driverHipX + 0.02f, driverHipY - 0.075f, 0.44f, 0.032f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, driverHipX + 0.22f, driverHipY + 0.12f, 0.028f, 0.44f, 38f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, driverHipX - 0.32f, 0.5f * (bellyY - 0.01f + driverHipY + 0.22f), 0.045f, Math.Max(0.18f, driverHipY + 0.22f - bellyY), 0f, MaterialKind.MildSteel);
            if (includeCrew)
            {
                StampRealisticCrewDummy(bp, driverHipX, driverHipY, CrewPosture.ReclinedDriver, true);
            }

            // 4. Gunner Seat + Turret Basket & Columns (+ Optional Crew Dummy)
            float maxTurretTopY = roofW;
            for (int ti = 0; ti < turretRuns.Count; ti++)
            {
                maxTurretTopY = Math.Max(maxTurretTopY, roofW + turretRuns[ti].ToY * 0.001f);
            }
            bool lowCupola = (maxTurretTopY - roofW) < 0.35f;
            float ringR = Math.Min(0.62f, ringMm * 0.00042f);
            float basketW = Math.Min(1.55f, ringMm * 0.00090f);

            float gunnerHipX = Math.Max(turretCenterX + Math.Min(0.30f, ringR * 0.45f), driverHipX + 0.90f);
            float gunnerHipY = lowCupola
                ? Math.Min(bellyY + 0.34f, maxTurretTopY - 1.24f)
                : Math.Min(roofW + 0.14f, bellyY + 0.56f);
            bp.FillWorldRect(0, 0, gunnerHipX + 0.02f, 0.5f * (bellyY - 0.01f + gunnerHipY - 0.06f), 0.070f, Math.Max(0.10f, gunnerHipY - 0.06f - bellyY + 0.02f), 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, gunnerHipX + 0.02f, gunnerHipY - 0.06f, 0.42f, 0.032f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, gunnerHipX + 0.18f, gunnerHipY + 0.16f, 0.026f, 0.44f, 0f, MaterialKind.MildSteel);
            if (includeCrew)
            {
                StampRealisticCrewDummy(bp, gunnerHipX, gunnerHipY, CrewPosture.SeatedUpright, true);
            }

            // Turret basket rails & columns firmly welded to belly
            bp.FillWorldRect(0, 0, turretCenterX, turretFloorY, basketW, 0.018f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, turretCenterX - ringR, 0.5f * (bellyY - 0.012f + turretFloorY), 0.022f, turretFloorY - bellyY + 0.020f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, turretCenterX + ringR, 0.5f * (bellyY - 0.012f + turretFloorY), 0.022f, turretFloorY - bellyY + 0.020f, 0f, MaterialKind.MildSteel);

            // 5. Lead Batteries + Radio + Hydraulic Oil Tank + Turret-Mounted Glass Periscopes (ZERO floating boxes!)
            float battX = noseTipX + 1.90f;
            bp.FillWorldRect(0, 0, battX, bellyY + 0.09f, 0.34f, 0.21f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, battX, bellyY + 0.095f, 0.31f, 0.17f, 0f, MaterialKind.Lead);

            float radioX = turretCenterX + Math.Min(0.52f, ringR * 0.72f);
            float radioTopY = FindTurretRoofY(htFromX, htFromY, hullTurretRuns, shiftX, shiftY, radioX, maxTurretTopY);
            float radioY = lowCupola ? (roofW - 0.14f) : Math.Min(roofW + 0.42f, radioTopY - 0.14f);
            bp.FillWorldRect(0, 0, radioX, 0.5f * (radioY + Math.Max(radioY + 0.08f, lowCupola ? roofW : radioTopY)), 0.024f, Math.Max(0.06f, (lowCupola ? roofW : radioTopY) - radioY), 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, radioX, radioY, 0.28f, 0.17f, 0f, MaterialKind.MildSteel);

            float oilX = turretCenterX - Math.Min(0.55f, ringR * 0.75f);
            float oilY = lowCupola ? (roofW - 0.16f) : (roofW + 0.18f);
            bp.FillWorldSegment(oilX, turretFloorY, oilX, oilY, 0.022f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, oilX, oilY, 0.18f, 0.16f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, oilX, oilY, 0.15f, 0.13f, 0f, MaterialKind.HydraulicOil);

            float periStep = Math.Min(0.38f, ringR * 0.65f);
            for (int p = -1; p <= 1; p++)
            {
                float px = turretCenterX + p * periStep;
                float topY = FindTurretRoofY(htFromX, htFromY, hullTurretRuns, shiftX, shiftY, px, maxTurretTopY);
                bp.FillWorldRect(0, 0, px, topY - 0.008f, 0.105f, 0.055f, 0f, MaterialKind.RhaSteel);
                bp.FillWorldRect(0, 0, px, topY - 0.012f, 0.080f, 0.036f, 0f, MaterialKind.Glass);
            }

            // 6. Gun Breech, Welded Cradle/Trunnions, Recoil Buffer + Ammunition Stowage
            float gunY = (roofMm + gunV_Mm) * 0.001f + shiftY;
            float breechLen = Math.Max(0.36f, boreMm * 0.0032f);
            float breechX = turretCenterX - 0.16f;
            bp.FillWorldRect(0, 0, breechX, gunY, breechLen, boreMm * 0.0021f, 0f, MaterialKind.HighHardnessSteel);
            bp.FillWorldRect(0, 0, breechX, gunY, breechLen * 0.55f, boreMm * 0.00095f, 0f, MaterialKind.Empty);
            bp.FillWorldRect(0, 0, breechX + breechLen * 0.52f, gunY - boreMm * 0.0004f, breechLen * 0.46f, 0.024f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, turretCenterX - 0.42f, gunY + boreMm * 0.0014f, breechLen * 0.85f, boreMm * 0.00055f, 0f, MaterialKind.MildSteel);
            // Turret roof / ring trunnion hanger holding breech rigidly inside turret
            bp.FillWorldSegment(breechX, gunY + boreMm * 0.001f, breechX - 0.25f, gunY + 0.01f, 0.026f, MaterialKind.MildSteel);
            bp.FillWorldSegment(breechX, gunY, breechX, lowCupola ? (roofW + 0.18f) : turretFloorY, 0.020f, MaterialKind.MildSteel);

            if (ammoKind == AmmoStowageKind.Carousel)
            {
                float ringSpan = Math.Max(1.4f, ringMm * 0.001f);
                int rCount = Math.Max(2, Math.Min(3, (int)Math.Floor(ringSpan / (roundLenM * 1.08f))));
                float carY = bellyY + calAmmoM * 1.15f;
                bp.FillWorldRect(0, 0, turretCenterX, 0.5f * (bellyY - 0.01f + carY), roundLenM * 1.08f * rCount + 0.06f, Math.Max(calAmmoM * 2.2f, carY - bellyY + 0.04f), 0f, MaterialKind.MildSteel);
                for (int c = 0; c < rCount; c++)
                {
                    float rx = turretCenterX + (c - (rCount - 1) * 0.5f) * roundLenM * 1.08f;
                    StampSandboxAmmoRows(bp, rx, carY, roundLenM, calAmmoM, 1, sepCharge, false);
                }
            }
            else if (ammoKind == AmmoStowageKind.Bustle && bustleX1 != bustleX0)
            {
                float bx0 = (axisMm - bustleX0) * 0.001f + shiftX;
                float bx1 = (axisMm - bustleX1) * 0.001f + shiftX;
                float by0 = (roofMm + bustleY0) * 0.001f + shiftY;
                float by1 = (roofMm + bustleY1) * 0.001f + shiftY;
                float minX = Math.Min(bx0, bx1);
                float maxX = Math.Max(bx0, bx1);
                float midY = 0.5f * (by0 + by1);
                StampSandboxAmmoRows(bp, 0.5f * (minX + maxX) + 0.02f, midY, Math.Min(maxX - minX - 0.06f, roundLenM), calAmmoM, 3, sepCharge, false);
                bp.FillWorldSegment(minX - 0.02f, by0 - 0.018f, minX - 0.02f, by1 + 0.018f, 0.034f, MaterialKind.RhaSteel);
            }
            else if (ammoKind == AmmoStowageKind.Sponson)
            {
                StampSandboxAmmoRows(bp, turretCenterX - 0.46f, roofW - 0.24f, roundLenM, calAmmoM, 3, sepCharge, false);
                StampSandboxAmmoRows(bp, turretCenterX + 0.46f, roofW - 0.24f, roundLenM, calAmmoM, 3, sepCharge, false);
                // Sponson mounting struts down to floor
                bp.FillWorldSegment(turretCenterX - 0.46f, bellyY - 0.01f, turretCenterX - 0.46f, roofW - 0.35f, 0.020f, MaterialKind.MildSteel);
                bp.FillWorldSegment(turretCenterX + 0.46f, bellyY - 0.01f, turretCenterX + 0.46f, roofW - 0.35f, 0.020f, MaterialKind.MildSteel);
            }
            else
            {
                StampSandboxAmmoRows(bp, turretCenterX, bellyY + 0.20f, roundLenM, calAmmoM, 3, sepCharge, wetAmmo);
            }

            // 7. Outer Armor Plates (hull + welded turret ring collars + turret + cast solids + bracket-welded ERA/appliques)
            for (int i = 0; i < hullMiter.PlateXs.Count; i++)
            {
                bp.FillWorldPolygon(hullMiter.PlateXs[i], hullMiter.PlateYs[i], hullMiter.PlateMats[i]);
            }

            float rHalf = ringMm * 0.0005f;
            bp.FillWorldRect(0, 0, turretCenterX - rHalf, roofW, 0.068f, 0.088f, 0f, MaterialKind.RhaSteel);
            bp.FillWorldRect(0, 0, turretCenterX + rHalf, roofW, 0.068f, 0.088f, 0f, MaterialKind.RhaSteel);

            for (int i = 0; i < turretMiter.PlateXs.Count; i++)
            {
                bp.FillWorldPolygon(turretMiter.PlateXs[i], turretMiter.PlateYs[i], turretMiter.PlateMats[i]);
            }

            if (solids != null)
            {
                for (int s = 0; s < solids.Count; s++)
                {
                    SolidPolySpec sp = solids[s];
                    float[] wx = new float[sp.Xs.Length];
                    float[] wy = new float[sp.Ys.Length];
                    for (int k = 0; k < wx.Length; k++)
                    {
                        float mx = sp.OnTurret ? (axisMm - sp.Xs[k]) : sp.Xs[k];
                        float my = sp.OnTurret ? (roofMm + sp.Ys[k]) : sp.Ys[k];
                        wx[k] = mx * 0.001f + shiftX;
                        wy[k] = my * 0.001f + shiftY;
                    }
                    bp.FillWorldPolygon(wx, wy, sp.Mat);
                }
            }

            if (appliques != null)
            {
                for (int a = 0; a < appliques.Count; a++)
                {
                    AppliqueSpec ap = appliques[a];
                    float x0 = (ap.OnTurret ? (axisMm - ap.FromX) : ap.FromX) * 0.001f + shiftX;
                    float y0 = (ap.OnTurret ? (roofMm + ap.FromY) : ap.FromY) * 0.001f + shiftY;
                    float x1 = (ap.OnTurret ? (axisMm - ap.ToX) : ap.ToX) * 0.001f + shiftX;
                    float y1 = (ap.OnTurret ? (roofMm + ap.ToY) : ap.ToY) * 0.001f + shiftY;
                    float dx = x1 - x0;
                    float dy = y1 - y0;
                    float len = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (len < 1e-6f) continue;
                    // Outward normal for ERA/appliques
                    float nx = dy / len;
                    float ny = -dx / len;
                    if (ap.OnTurret)
                    {
                        // Turret runs inverted along x (`axis - x`), flip normal cleanly outward
                        nx = -nx;
                        ny = -ny;
                    }

                    float totalT = 0f;
                    for (int k = 0; k < ap.Layers.Count; k++) totalT += ap.Layers[k].ThicknessMm + ap.Layers[k].GapMm;
                    float curOff = (ap.StandoffMm + totalT) * 0.001f;

                    // Weld standoff ERA / applique blocks firmly onto parent armor with steel mounting brackets!
                    if (ap.StandoffMm > 1f)
                    {
                        float innerBracket = -0.015f;
                        bp.FillWorldSegment(x0 + nx * innerBracket, y0 + ny * innerBracket, x0 + nx * curOff, y0 + ny * curOff, 0.015f, MaterialKind.MildSteel);
                        bp.FillWorldSegment(x1 + nx * innerBracket, y1 + ny * innerBracket, x1 + nx * curOff, y1 + ny * curOff, 0.015f, MaterialKind.MildSteel);
                    }

                    for (int k = 0; k < ap.Layers.Count; k++)
                    {
                        ArmorLayerSpec lyr = ap.Layers[k];
                        curOff -= lyr.GapMm * 0.001f;
                        float innerOff = curOff - lyr.ThicknessMm * 0.001f;
                        bp.FillWorldPolygon(
                            new float[] { x0 + nx * innerOff, x1 + nx * innerOff, x1 + nx * curOff, x0 + nx * curOff },
                            new float[] { y0 + ny * innerOff, y1 + ny * innerOff, y1 + ny * curOff, y0 + ny * curOff },
                            lyr.Mat);
                        curOff = innerOff;
                    }
                }
            }

            // 8. Stepped Gun Barrel & Open Hollow Bore
            StampSteppedGun(bp, shiftX, shiftY, roofMm, axisMm, gunV_Mm, gunMuzzle_Mm, boreMm,
                breechX - breechLen * 0.5f, gunSections, insideDiamMm, insideMat);

            return bp;
        }

        // =====================================================================
        // EXACT VEHICLE DEFINITIONS
        // =====================================================================

        private static PixelGridBlueprint BuildT72EraBlueprint(bool includeCrew)
        {
            return BuildT72Blueprint(includeCrew, true);
        }

        private static PixelGridBlueprint BuildT72CompositeBlueprint(bool includeCrew)
        {
            return BuildT72Blueprint(includeCrew, false);
        }

        private static PixelGridBlueprint BuildT72Blueprint(bool includeCrew, bool withEra)
        {
            Func<float, float> tan = delegate(float deg) { return (float)Math.Tan(deg * Math.PI / 180.0); };
            float roof = 978f;
            float nX = 0f, nY = 330f;
            float rX = 330f * tan(61.5f), rY = 0f;
            float iX = 670f * tan(68f), iY = 1000f;
            float aX = 6670f - 405f * tan(30f), aY = 555f;

            List<ArmorLayerSpec> glacisLayers = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(60f, MaterialKind.RhaSteel),
                new ArmorLayerSpec(105f, MaterialKind.Textolite),
                new ArmorLayerSpec(50f, MaterialKind.RhaSteel)
            };

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(893f, -70f, 20f, MaterialKind.MildSteel),
                new ArmorRunSpec(2352f, -70f, 20f, MaterialKind.MildSteel),
                new ArmorRunSpec(2387f, 0f, 20f, MaterialKind.MildSteel),
                new ArmorRunSpec(6090f, 0f, 20f, MaterialKind.MildSteel),
                new ArmorRunSpec(6360f, 270f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(aX, aY, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(6670f, 960f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(6243f, 960f, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(6208f, roof, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(5478f, roof, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(5360f, 1050f, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4645f, 1050f, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4645f, roof, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4336f, roof, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2174f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1747f, roof, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1747f, 1000f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(iX, iY, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(nX, nY, glacisLayers),
                new ArmorRunSpec(rX, rY, 80f, MaterialKind.RhaSteel)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-1262f, 110f, 65f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1362f, 382f, 65f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1362f, 528f, 65f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1216f, 632f, 65f, MaterialKind.CastArmor),
                new ArmorRunSpec(-903f, 632f, 45f, MaterialKind.CastArmor),
                new ArmorRunSpec(-680f, 742f, 45f, MaterialKind.CastArmor),
                new ArmorRunSpec(-300f, 742f, 45f, MaterialKind.CastArmor),
                new ArmorRunSpec(521f, 700f, 45f, MaterialKind.CastArmor),
                new ArmorRunSpec(729f, 628f, 45f, MaterialKind.CastArmor),
                new ArmorRunSpec(1633f, 410f, 90f, MaterialKind.CastArmor),
                new ArmorRunSpec(1424f, 202f, 60f, MaterialKind.CastArmor),
                new ArmorRunSpec(1285f, 0f, 120f, MaterialKind.CastArmor)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec
                {
                    OnTurret = true,
                    Mat = MaterialKind.CastArmor,
                    Xs = new float[] { 1633f, 1424f, 1074f, 1283f },
                    Ys = new float[] { 410f, 202f, 202f, 410f }
                }
            };

            List<ArmorLayerSpec> eraLayers = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(12f, MaterialKind.HighHardnessSteel),
                new ArmorLayerSpec(6f, MaterialKind.EraHeavyExplosive),
                new ArmorLayerSpec(4f, MaterialKind.HighHardnessSteel),
                new ArmorLayerSpec(4f, MaterialKind.HighHardnessSteel, 15f),
                new ArmorLayerSpec(6f, MaterialKind.EraHeavyExplosive),
                new ArmorLayerSpec(5f, MaterialKind.HighHardnessSteel)
            };

            List<AppliqueSpec> appliques = new List<AppliqueSpec>();
            if (withEra)
            {
                float gLen = (float)Math.Sqrt(iX * iX + (iY - 330f) * (iY - 330f));
                for (int e = 0; e < 5; e++)
                {
                    float d1 = 100f + e * 302f + 262f;
                    float d0 = 100f + e * 302f;
                    appliques.Add(new AppliqueSpec
                    {
                        OnTurret = false,
                        FromX = iX * (d1 / gLen), FromY = 330f + (iY - 330f) * (d1 / gLen),
                        ToX = iX * (d0 / gLen), ToY = 330f + (iY - 330f) * (d0 / gLen),
                        StandoffMm = 15f,
                        Layers = eraLayers
                    });
                }
                // Lower belly mine plow/blade
                appliques.Add(new AppliqueSpec
                {
                    OnTurret = false,
                    FromX = 30f * tan(61.5f), FromY = 300f,
                    ToX = 290f * tan(61.5f), ToY = 40f,
                    StandoffMm = 40f,
                    Layers = new List<ArmorLayerSpec> { new ArmorLayerSpec(20f, MaterialKind.RhaSteel) }
                });
                // Turret cheek Kontakt-5 / Relikt ERA wedge
                appliques.Add(new AppliqueSpec
                {
                    OnTurret = true,
                    FromX = 1480f, FromY = 482f,
                    ToX = 1723f, ToY = 384f,
                    StandoffMm = 15f,
                    Layers = eraLayers
                });
            }

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 310f, DiameterMm = 175f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 662f, DiameterMm = 230f, Mat = MaterialKind.Aluminum, CoreDiamMm = 185f, CoreMat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 0f, LengthMm = 662f, HeightMm = 220f } } },
                new GunSectionSpec { LengthMm = 662f, DiameterMm = 235f, Mat = MaterialKind.Aluminum, CoreDiamMm = 190f, CoreMat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 0f, LengthMm = 662f, HeightMm = 225f } } },
                new GunSectionSpec { LengthMm = 870f, DiameterMm = 250f, Mat = MaterialKind.RhaSteel, CoreDiamMm = 200f, CoreMat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 15f, LengthMm = 840f, HeightMm = 234f } } },
                new GunSectionSpec { LengthMm = 866f, DiameterMm = 245f, Mat = MaterialKind.Aluminum, CoreDiamMm = 205f, CoreMat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 0f, LengthMm = 866f, HeightMm = 235f } } },
                new GunSectionSpec { LengthMm = 836f, DiameterMm = 252f, Mat = MaterialKind.Aluminum, CoreDiamMm = 210f, CoreMat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 0f, LengthMm = 836f, HeightMm = 242f } } },
                new GunSectionSpec { LengthMm = 540f, DiameterMm = 230f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                withEra ? "Т-72Б / Т-90 (ДЗ + Композит)" : "Т-72А/Б (Композит без ДЗ)",
                roof, 3255f, 2162f, 4550f,
                rX, rY, hullRuns,
                -1216f, 0f, turretRuns,
                solids, appliques,
                275f, 6115f, 125f, gun, 240f, MaterialKind.RhaSteel,
                4380f, 35f, 4535f, 452f, MaterialKind.Diesel,
                0.95f, 0.85f, 4960f, false,
                AmmoStowageKind.Carousel, 0.125f, 0.70f, true, false,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildLeopard2A6Blueprint(bool includeCrew)
        {
            float roof = 1130f;
            float nX = (float)(560.0 * Math.Tan(50.0 * Math.PI / 180.0)), nY = 0f;

            List<ArmorLayerSpec> hullNoseLayers = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(50f, MaterialKind.RhaSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 40f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 40f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 40f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 40f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(50f, MaterialKind.RhaSteel, 10f)
            };

            List<ArmorLayerSpec> arrowWedge = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(30f, MaterialKind.HighHardnessSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 48f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 48f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 48f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 48f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(35f, MaterialKind.RhaSteel)
            };

            List<ArmorLayerSpec> turretCore = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(50f, MaterialKind.RhaSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 40f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 40f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 40f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 40f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(100f, MaterialKind.RhaSteel, 28f)
            };

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(1900f, 0f, 60f, MaterialKind.RhaSteel),
                new ArmorRunSpec(6950f, 0f, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(7590f, 430f, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(7590f, 1300f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4650f, 1300f, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4650f, roof, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4340f, roof, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2360f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2210f, roof, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(130f, 765f, 60f, MaterialKind.RhaSteel),
                new ArmorRunSpec(0f, 560f, hullNoseLayers),
                new ArmorRunSpec(nX, nY, hullNoseLayers)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-1280f, 0f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-1280f, 200f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-2910f, 200f, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-3010f, 765f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-2370f, 820f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(210f, 820f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1090f, 670f, 120f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1560f, 650f, 120f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1610f, 615f, 120f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1610f, 0f, turretCore),
                new ArmorRunSpec(990f, 0f, 30f, MaterialKind.RhaSteel)
            };

            List<AppliqueSpec> appliques = new List<AppliqueSpec>
            {
                new AppliqueSpec
                {
                    OnTurret = true,
                    FromX = 1610f, FromY = 600f,
                    ToX = 1610f, ToY = 0f,
                    StandoffMm = 0f,
                    Layers = arrowWedge
                }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 125f, DiameterMm = 195f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 1060f, DiameterMm = 185f, Mat = MaterialKind.Aramid, CoreDiamMm = 165f, CoreMat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 1060f, DiameterMm = 200f, Mat = MaterialKind.Aramid, CoreDiamMm = 180f, CoreMat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 1055f, DiameterMm = 220f, Mat = MaterialKind.Aramid, CoreDiamMm = 200f, CoreMat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 800f, DiameterMm = 330f, Mat = MaterialKind.Aramid, CoreDiamMm = 220f, CoreMat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 60f, LengthMm = 680f, HeightMm = 300f } } },
                new GunSectionSpec { LengthMm = 445f, DiameterMm = 300f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "Leopard 2A6 (Клюв + Вышибная БК)",
                roof, 3350f, 1980f, 4650f,
                nX, nY, hullRuns,
                -990f, 0f, turretRuns,
                null, appliques,
                360f, 6600f, 120f, gun, 300f, MaterialKind.RhaSteel,
                6630f, 40f, 6930f, 1000f, MaterialKind.Diesel,
                1.9f, 1.0f, float.NaN, false,
                AmmoStowageKind.Bustle, 0.120f, 0.98f, false, false,
                -1320f, 230f, -2850f, 770f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildM1A2AbramsBlueprint(bool includeCrew)
        {
            float roof = 995f;
            float tX = (float)(790.0 * Math.Tan(42.0 * Math.PI / 180.0)), tY = 0f;

            List<ArmorLayerSpec> lfpLayers = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(30f, MaterialKind.HighHardnessSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 35f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 35f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 35f), new ArmorLayerSpec(8f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(60f, MaterialKind.DepletedUranium, 32f),
                new ArmorLayerSpec(140f, MaterialKind.RhaSteel, 33f)
            };

            List<ArmorLayerSpec> turretCheeks = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(55f, MaterialKind.HighHardnessSteel),
                new ArmorLayerSpec(15f, MaterialKind.NeraFlyerSteel, 25f), new ArmorLayerSpec(10f, MaterialKind.NeraRubber), new ArmorLayerSpec(15f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(45f, MaterialKind.CeramicSiC, 15f),
                new ArmorLayerSpec(12f, MaterialKind.NeraFlyerSteel, 15f), new ArmorLayerSpec(10f, MaterialKind.NeraRubber), new ArmorLayerSpec(12f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(45f, MaterialKind.CeramicSiC, 15f),
                new ArmorLayerSpec(12f, MaterialKind.NeraFlyerSteel, 15f), new ArmorLayerSpec(10f, MaterialKind.NeraRubber), new ArmorLayerSpec(12f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(15f, MaterialKind.RhaSteel, 15f), new ArmorLayerSpec(70f, MaterialKind.DepletedUranium), new ArmorLayerSpec(15f, MaterialKind.RhaSteel),
                new ArmorLayerSpec(15f, MaterialKind.NeraFlyerSteel, 15f), new ArmorLayerSpec(10f, MaterialKind.NeraRubber), new ArmorLayerSpec(15f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(60f, MaterialKind.DepletedUranium, 15f),
                new ArmorLayerSpec(110f, MaterialKind.RhaSteel, 15f),
                new ArmorLayerSpec(25f, MaterialKind.Aramid)
            };

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(4780f, 0f, 31f, MaterialKind.RhaSteel),
                new ArmorRunSpec(7105f, 0f, 12.5f, MaterialKind.RhaSteel),
                new ArmorRunSpec(7565f, 540f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(7565f, 1310f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4780f, 1310f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4780f, roof, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4660f, roof, 32f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2500f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1460f, roof, 50f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1100f, 790f + 205f * 1100f / 1460f, 110f, MaterialKind.RhaSteel),
                new ArmorRunSpec(0f, 790f, 60f, MaterialKind.RhaSteel),
                new ArmorRunSpec(tX, tY, lfpLayers)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-1120f, 355f, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-2510f, 355f, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-2700f, 675f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-2520f, 965f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-1320f, 935f, 18f, MaterialKind.MildSteel),
                new ArmorRunSpec(-720f, 900f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1630f, 765f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2020f, 455f, turretCheeks),
                new ArmorRunSpec(1650f, 22f, turretCheeks),
                new ArmorRunSpec(1100f, 22f, 70f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1100f, 0f, 50f, MaterialKind.RhaSteel)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec
                {
                    OnTurret = true,
                    Mat = MaterialKind.RhaSteel,
                    Xs = new float[] { 1120f, 1120f, 1020f, 1020f },
                    Ys = new float[] { 620f, 22f, 22f, 620f }
                }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 290f, DiameterMm = 220f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 1530f, DiameterMm = 205f, Mat = MaterialKind.Aramid, CoreDiamMm = 185f, CoreMat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 90f, DiameterMm = 280f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 430f, DiameterMm = 320f, Mat = MaterialKind.RhaSteel, CoreDiamMm = 195f, CoreMat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 0f, LengthMm = 430f, HeightMm = 290f } } },
                new GunSectionSpec { LengthMm = 120f, DiameterMm = 280f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 255f, DiameterMm = 225f, Mat = MaterialKind.Aramid, CoreDiamMm = 200f, CoreMat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 85f, DiameterMm = 280f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 220f, DiameterMm = 280f, Mat = MaterialKind.Aramid, CoreDiamMm = 210f, CoreMat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 310f, DiameterMm = 290f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "M1A2 SEP v3 Abrams (DU-Чобхэм)",
                roof, 3580f, 2159f, 4780f,
                tX, tY, hullRuns,
                -1120f, 0f, turretRuns,
                solids, null,
                455f, 5350f, 120f, gun, 290f, MaterialKind.RhaSteel,
                6460f, 40f, 7000f, 900f, MaterialKind.Diesel,
                1.6f, 0.8f, float.NaN, false,
                AmmoStowageKind.Bustle, 0.120f, 0.98f, false, false,
                -1300f, 385f, -2450f, 900f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildChallenger2Blueprint(bool includeCrew)
        {
            float roof = 1150f;
            float tX = 0f, tY = 820f;
            float nX = 560f, nY = 0f;

            List<ArmorLayerSpec> ufp = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(40f, MaterialKind.HighHardnessSteel),
                new ArmorLayerSpec(60f, MaterialKind.CeramicSiC, 15f),
                new ArmorLayerSpec(25f, MaterialKind.Rubber),
                new ArmorLayerSpec(10f, MaterialKind.RhaSteel),
                new ArmorLayerSpec(40f, MaterialKind.RhaSteel, 15f),
                new ArmorLayerSpec(10f, MaterialKind.Aramid)
            };
            List<ArmorLayerSpec> lfp = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(50f, MaterialKind.RhaSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 30f), new ArmorLayerSpec(10f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel, 15f), new ArmorLayerSpec(10f, MaterialKind.NeraRubber), new ArmorLayerSpec(10f, MaterialKind.NeraFlyerSteel),
                new ArmorLayerSpec(40f, MaterialKind.RhaSteel, 25f),
                new ArmorLayerSpec(10f, MaterialKind.Aramid)
            };
            List<ArmorLayerSpec> mantletChobham = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(100f, MaterialKind.CastArmor),
                new ArmorLayerSpec(150f, MaterialKind.CeramicSiC),
                new ArmorLayerSpec(50f, MaterialKind.Rubber),
                new ArmorLayerSpec(150f, MaterialKind.RhaSteel, 50f)
            };

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(2500f, 0f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(7350f, 0f, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(7620f, 470f, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(7850f, roof, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4800f, roof, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4280f, roof, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2120f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1900f, roof, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1500f, roof, 50f, MaterialKind.RhaSteel),
                new ArmorRunSpec(tX, tY, ufp),
                new ArmorRunSpec(nX, nY, lfp)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-1080f, 112f, 60f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-1100f, 229f, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-3029f, 229f, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(-3029f, 840f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1420f, 845f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2100f, 850f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2100f, 533f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2100f, 168f, mantletChobham),
                new ArmorRunSpec(1600f, 168f, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1460f, 112f, 60f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1080f, 112f, 60f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1080f, 0f, 60f, MaterialKind.RhaSteel)
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 303f, DiameterMm = 195f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 1376f, DiameterMm = 185f, Mat = MaterialKind.Aramid, CoreDiamMm = 165f, CoreMat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 647f, DiameterMm = 285f, Mat = MaterialKind.RhaSteel, CoreDiamMm = 200f, CoreMat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 20f, LengthMm = 607f, HeightMm = 265f } } },
                new GunSectionSpec { LengthMm = 920f, DiameterMm = 215f, Mat = MaterialKind.Aramid, CoreDiamMm = 195f, CoreMat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 920f, DiameterMm = 235f, Mat = MaterialKind.Aramid, CoreDiamMm = 210f, CoreMat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 526f, DiameterMm = 270f, Mat = MaterialKind.Rubber, CoreDiamMm = 230f, CoreMat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 0f, LengthMm = 526f, HeightMm = 250f } } }
            };

            return AssembleMeasuredTank(
                "Challenger 2 (Чобхэм + Мокрая БК)",
                roof, 3200f, 2160f, 4800f,
                nX, nY, hullRuns,
                -1080f, 0f, turretRuns,
                null, null,
                403f, 6800f, 120f, gun, 280f, MaterialKind.RhaSteel,
                6330f, 40f, 7200f, 900f, MaterialKind.Diesel,
                1.45f, 0.90f, float.NaN, false,
                AmmoStowageKind.Floor, 0.120f, 0.70f, true, true,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildTiger1Blueprint(bool includeCrew)
        {
            Func<float, float> tan = delegate(float deg) { return (float)Math.Tan(deg * Math.PI / 180.0); };
            float roof = 1330f;
            float nX = -784f, nY = 954f - 784f * tan(10f);
            float rX = nX + (nY - 197f) * tan(25f), rY = 197f;
            float iX = rX + 197f / tan(27f), iY = 0f;
            float aX = 376f * tan(9f), aY = roof;
            float oX = 4884f, oY = 152f;
            float sX = oX + (roof - oY) * tan(9f), sY = roof;
            float cX = oX - oY / tan(40f), cY = 0f;

            float u = 1115f;
            float d = (u - (430f + 325f * tan(9f)) * tan(5f)) / (1f - tan(9f) * tan(5f));
            float f = 815f - (d - 325f) * tan(9f);
            float p = u + 385f * tan(5f);
            float m = 100f / (float)Math.Cos(9.0 * Math.PI / 180.0);
            float h = 80f / (float)Math.Cos(9.0 * Math.PI / 180.0);

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(cX, cY, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(oX, oY, 60f, MaterialKind.RhaSteel),
                new ArmorRunSpec(sX, sY, 80f, MaterialKind.RhaSteel),
                new ArmorRunSpec(3251f, roof, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1371f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(aX, aY, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(0f, 954f, 100f, MaterialKind.RhaSteel),
                new ArmorRunSpec(nX, nY, 60f, MaterialKind.RhaSteel),
                new ArmorRunSpec(rX, rY, 100f, MaterialKind.RhaSteel),
                new ArmorRunSpec(iX, iY, 60f, MaterialKind.RhaSteel)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-1161f, 815f, 80f, MaterialKind.RhaSteel),
                new ArmorRunSpec(325f, 815f, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(d, f, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(p, 0f, 100f, MaterialKind.RhaSteel)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec
                {
                    OnTurret = true,
                    Mat = MaterialKind.CastArmor,
                    Xs = new float[] { 1255f, 1310f, 1335f, 1310f, 1255f, 1145f, 1135f, 1145f },
                    Ys = new float[] { 660f, 525f, 385f, 245f, 110f, 110f, 385f, 660f }
                },
                new SolidPolySpec
                {
                    OnTurret = false,
                    Mat = MaterialKind.RhaSteel,
                    Xs = new float[] { aX, aX + 55f * tan(9f), aX + 55f * tan(9f) + m, aX + m },
                    Ys = new float[] { aY, 1385f, 1385f, roof }
                },
                new SolidPolySpec
                {
                    OnTurret = false,
                    Mat = MaterialKind.RhaSteel,
                    Xs = new float[] { sX - h, sX + 25f * tan(9f) - h, sX + 25f * tan(9f), sX },
                    Ys = new float[] { roof, 1355f, 1355f, sY }
                }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 417f, DiameterMm = 282f, Mat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> {
                        new GunChamberSpec { FromMm = 40f, LengthMm = 150f, HeightMm = 190f },
                        new GunChamberSpec { FromMm = 235f, LengthMm = 140f, HeightMm = 190f }
                    } },
                new GunSectionSpec { LengthMm = 1533f, DiameterMm = 131f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 850f, DiameterMm = 193f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 656f, DiameterMm = 282f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 208f, DiameterMm = 350f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 208f, DiameterMm = 405f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "PzKpfw VI «Tiger I» (ВМВ)",
                roof, 2311f, 1880f, 3500f,
                iX, iY, hullRuns,
                -1161f, 0f, turretRuns,
                solids, null,
                385f, 5207f, 88f, gun, 200f, MaterialKind.RhaSteel,
                4100f, 40f, 4680f, 920f, MaterialKind.Diesel,
                1.1f, 0.95f, float.NaN, false,
                AmmoStowageKind.Sponson, 0.088f, 0.93f, false, false,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildT3485Blueprint(bool includeCrew)
        {
            Func<float, float> tan = delegate(float deg) { return (float)Math.Tan(deg * Math.PI / 180.0); };
            float roof = 1184f;
            float nX = 0f, nY = 330f;
            float rX = 330f * tan(60f), rY = 0f;
            float iX = 854f * tan(60f), iY = roof;
            float aX = 5885f, aY = 491f;

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(1500f, 0f, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(aX - aY * tan(45f), 0f, 13f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(aX, aY, 45f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(aX - (roof - aY) * tan(48f), roof, 45f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(4555f, roof, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(4475f, 1314f, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(3400f, 1314f, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(3215f, roof, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(3155f, roof, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(1555f, roof, 0f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(iX, iY, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(nX, nY, 45f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(rX, rY, 45f, MaterialKind.HighHardnessSteel)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-800f, 100f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1438f, 183f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1466f, 214f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1466f, 307f, 52f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1410f, 648f, 52f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1336f, 865f, 52f, MaterialKind.CastArmor),
                new ArmorRunSpec(512f, 865f, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(822f, 803f, 60f, MaterialKind.CastArmor),
                new ArmorRunSpec(1070f, 747f, 60f, MaterialKind.CastArmor),
                new ArmorRunSpec(1194f, 648f, 75f, MaterialKind.CastArmor),
                new ArmorRunSpec(1256f, 558f, 90f, MaterialKind.CastArmor),
                new ArmorRunSpec(1300f, 540f, 90f, MaterialKind.CastArmor),
                new ArmorRunSpec(1296f, 384f, 90f, MaterialKind.CastArmor),
                new ArmorRunSpec(1224f, 260f, 80f, MaterialKind.CastArmor),
                new ArmorRunSpec(1150f, 167f, 80f, MaterialKind.CastArmor),
                new ArmorRunSpec(942f, 105f, 80f, MaterialKind.CastArmor),
                new ArmorRunSpec(800f, 100f, 80f, MaterialKind.CastArmor),
                new ArmorRunSpec(800f, 0f, 30f, MaterialKind.CastArmor)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec { OnTurret = true, Mat = MaterialKind.CastArmor, Xs = new float[] { 1535f, 1535f, 1495f, 1495f }, Ys = new float[] { 621f, 271f, 271f, 621f } },
                new SolidPolySpec { OnTurret = true, Mat = MaterialKind.CastArmor, Xs = new float[] { 1495f, 1300f, 1300f, 1495f }, Ys = new float[] { 621f, 621f, 581f, 581f } },
                new SolidPolySpec { OnTurret = true, Mat = MaterialKind.CastArmor, Xs = new float[] { 1495f, 1300f, 1300f, 1495f }, Ys = new float[] { 311f, 311f, 271f, 271f } }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 925f, DiameterMm = 132f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 925f, DiameterMm = 142f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 920f, DiameterMm = 152f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "Т-34-85 (ВМВ)",
                roof, 2355f, 1600f, 3140f,
                rX, rY, hullRuns,
                -800f, 0f, turretRuns,
                solids, null,
                436f, 4305f, 85f, gun, 170f, MaterialKind.RhaSteel,
                4520f, 40f, 5000f, 800f, MaterialKind.Diesel,
                1.3f, 0.90f, float.NaN, false,
                AmmoStowageKind.Floor, 0.085f, 0.93f, false, false,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildShermanBlueprint(bool includeCrew)
        {
            float roof = 1528f;
            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(1900f, 0f, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(6160f, 0f, 13f, MaterialKind.RhaSteel),
                new ArmorRunSpec(6225f, 360f, 38f, MaterialKind.RhaSteel),
                new ArmorRunSpec(5950f, 1017f, 38f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4070f, roof, 19f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2318f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1434f, roof, 19f, MaterialKind.RhaSteel),
                new ArmorRunSpec(667f, 813f, 63f, MaterialKind.RhaSteel),
                new ArmorRunSpec(0f, 381f, 51f, MaterialKind.CastArmor),
                new ArmorRunSpec(0f, 300f, 108f, MaterialKind.CastArmor),
                new ArmorRunSpec(430f, 0f, 57f, MaterialKind.CastArmor)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-876f, 100f, 25f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1341f, 100f, 25f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1341f, 700f, 64f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1256f, 740f, 64f, MaterialKind.CastArmor),
                new ArmorRunSpec(694f, 740f, 25f, MaterialKind.CastArmor),
                new ArmorRunSpec(864f, 575f, 64f, MaterialKind.CastArmor),
                new ArmorRunSpec(864f, 75f, 64f, MaterialKind.CastArmor),
                new ArmorRunSpec(900f, 0f, 64f, MaterialKind.CastArmor)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec
                {
                    OnTurret = true,
                    Mat = MaterialKind.CastArmor,
                    Xs = new float[] { 1139f, 1110f, 1050f, 1050f, 1110f, 1139f },
                    Ys = new float[] { 540f, 575f, 575f, 75f, 75f, 110f }
                }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 340f, DiameterMm = 165f, Mat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 40f, LengthMm = 230f, HeightMm = 130f } } },
                new GunSectionSpec { LengthMm = 110f, DiameterMm = 120f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 2300f, DiameterMm = 100f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 605f, DiameterMm = 112f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "M4A3 (76) W Sherman (ВМВ)",
                roof, 3194f, 1753f, 4070f,
                430f, 0f, hullRuns,
                -876f, 0f, turretRuns,
                solids, null,
                323f, 4494f, 76f, gun, 150f, MaterialKind.RhaSteel,
                5550f, 40f, 5950f, 750f, MaterialKind.Diesel,
                1.4f, 1.0f, float.NaN, false,
                AmmoStowageKind.Floor, 0.076f, 0.88f, false, true,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildBmp1Blueprint(bool includeCrew)
        {
            float roof = 1198f;
            Func<float, float> rYAt = delegate(float e) { return 826f + 372f * e / 2515f; };

            List<ArmorLayerSpec> fuelDoor = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(16f, MaterialKind.RhaSteel),
                new ArmorLayerSpec(144f, MaterialKind.Diesel),
                new ArmorLayerSpec(10f, MaterialKind.RhaSteel)
            };
            List<ArmorLayerSpec> ufpNose = new List<ArmorLayerSpec>
            {
                new ArmorLayerSpec(7f, MaterialKind.RhaSteel),
                new ArmorLayerSpec(7f, MaterialKind.RhaSteel)
            };

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(6158f, 0f, 7f, MaterialKind.MildSteel),
                new ArmorRunSpec(6341f, 153f, 16f, MaterialKind.RhaSteel),
                new ArmorRunSpec(6454f, 153f, 10f, MaterialKind.RhaSteel),
                new ArmorRunSpec(6735f, 1078f, fuelDoor),
                new ArmorRunSpec(6500f, 1078f, 10f, MaterialKind.RhaSteel),
                new ArmorRunSpec(6434f, roof, 16f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4610f, roof, 6f, MaterialKind.RhaSteel),
                new ArmorRunSpec(3230f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2515f, rYAt(2515f), 6f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1900f, rYAt(1900f), 7f, MaterialKind.RhaSteel),
                new ArmorRunSpec(500f, rYAt(500f), 15f, MaterialKind.Aluminum),
                new ArmorRunSpec(0f, 826f, ufpNose),
                new ArmorRunSpec(1243f, 0f, 19f, MaterialKind.HighHardnessSteel)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-646f, 311f, 13f, MaterialKind.RhaSteel),
                new ArmorRunSpec(590f, 311f, 6f, MaterialKind.RhaSteel),
                new ArmorRunSpec(820f, 0f, 23f, MaterialKind.RhaSteel)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec { OnTurret = true, Mat = MaterialKind.RhaSteel, Xs = new float[] { 890f, 890f, 860f, 860f }, Ys = new float[] { 272f, 20f, 20f, 272f } }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 45f, DiameterMm = 108f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 855f, DiameterMm = 90f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 60f, DiameterMm = 126f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 200f, DiameterMm = 108f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 335f, DiameterMm = 135f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "БМП-1 (Лёгкая броня + Топливо-двери)",
                roof, 3920f, 1380f, 2500f,
                1243f, 0f, hullRuns,
                -823f, 0f, turretRuns,
                solids, null,
                157f, 2385f, 73f, gun, 120f, MaterialKind.RhaSteel,
                4535f, 40f, 5660f, 970f, MaterialKind.Diesel,
                0.85f, 0.67f, float.NaN, true,
                AmmoStowageKind.Carousel, 0.073f, 0.50f, false, false,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        // =====================================================================
        // HIGH-RESOLUTION ARMOR LAB BLUEPRINTS
        // =====================================================================

        private static PixelGridBlueprint BuildEraOverRhaBlueprint(bool includeCrew)
        {
            float cellMm = 2.0f;
            float cellM = cellMm * 0.001f;
            int w = (int)Math.Ceiling(0.76f / cellM);
            int h = (int)Math.Ceiling(0.68f / cellM);
            PixelGridBlueprint bp = new PixelGridBlueprint(w, h, cellMm);
            bp.NameRu = "Кассета ДЗ (ERA) + RHA";
            bp.AnchorSides = true;

            float cy = 0.34f;
            // Steel test-rig rails top & bottom so ERA cassette and fuel tank sit firmly mounted!
            bp.FillWorldRect(0, 0, 0.38f, 0.04f, 0.56f, 0.032f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, 0.38f, 0.64f, 0.56f, 0.032f, 0f, MaterialKind.MildSteel);
            bp.FillWorldSegment(0.16f, 0.16f, 0.16f, 0.04f, 0.020f, MaterialKind.MildSteel);
            bp.FillWorldSegment(0.16f, 0.52f, 0.16f, 0.64f, 0.020f, MaterialKind.MildSteel);
            bp.FillWorldSegment(0.565f, 0.22f, 0.565f, 0.04f, 0.024f, MaterialKind.MildSteel);

            bp.FillWorldRect(0, 0, 0.16f, cy, 0.012f, 0.36f, 24f, MaterialKind.HighHardnessSteel);
            bp.FillWorldRect(0, 0, 0.184f, cy, 0.034f, 0.34f, 24f, MaterialKind.EraHeavyExplosive);
            bp.FillWorldRect(0, 0, 0.208f, cy, 0.012f, 0.36f, 24f, MaterialKind.HighHardnessSteel);
            bp.FillWorldRect(0, 0, 0.34f, cy, 0.090f, 0.60f, 0f, MaterialKind.RhaSteel);
            StampFuelBox(bp, 0.49f, 0.22f, 0.64f, 0.46f, MaterialKind.Diesel);
            return bp;
        }

        private static PixelGridBlueprint BuildCompositeBlueprint(bool includeCrew)
        {
            float cellMm = 1.8f;
            float cellM = cellMm * 0.001f;
            int w = (int)Math.Ceiling(0.72f / cellM);
            int h = (int)Math.Ceiling(0.64f / cellM);
            PixelGridBlueprint bp = new PixelGridBlueprint(w, h, cellMm);
            bp.NameRu = "Композит HHA + SiC + Арамид + RHA";
            bp.AnchorSides = true;

            float cy = 0.32f;
            bp.FillWorldRect(0, 0, 0.26f, 0.03f, 0.30f, 0.036f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, 0.26f, 0.61f, 0.30f, 0.036f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, 0.18f, cy, 0.028f, 0.56f, 15f, MaterialKind.HighHardnessSteel);
            bp.FillWorldRect(0, 0, 0.23f, cy, 0.048f, 0.56f, 15f, MaterialKind.CeramicSiC);
            bp.FillWorldRect(0, 0, 0.28f, cy, 0.028f, 0.56f, 15f, MaterialKind.Aramid);
            bp.FillWorldRect(0, 0, 0.35f, cy, 0.056f, 0.58f, 15f, MaterialKind.RhaSteel);
            return bp;
        }

        private static PixelGridBlueprint BuildSlopedRhaAmmoBlueprint(bool includeCrew)
        {
            float cellMm = 2.1f;
            float cellM = cellMm * 0.001f;
            int w = (int)Math.Ceiling(0.95f / cellM);
            int h = (int)Math.Ceiling(0.72f / cellM);
            PixelGridBlueprint bp = new PixelGridBlueprint(w, h, cellMm);
            bp.NameRu = "Наклонная плита 90 мм + БК";
            bp.AnchorSides = true;

            bp.FillWorldRect(0, 0, 0.45f, 0.03f, 0.72f, 0.04f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, 0.45f, 0.69f, 0.72f, 0.04f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, 0.58f, 0.16f, 0.04f, 0.25f, 0f, MaterialKind.MildSteel);

            bp.FillWorldRect(0, 0, 0.25f, 0.36f, 0.088f, 0.64f, 60f, MaterialKind.RhaSteel);
            StampSandboxAmmoRows(bp, 0.58f, 0.36f, 0.30f, 0.065f, 3, false, false);
            return bp;
        }

        private static PixelGridBlueprint BuildT55Blueprint(bool includeCrew)
        {
            Func<float, float> tan = delegate(float deg) { return (float)Math.Tan(deg * Math.PI / 180.0); };
            float roof = 1005f;
            float nX = 0f, nY = 370f;
            float rX = 370f * tan(55f), rY = 0f;
            float iX = 635f * tan(60f), iY = roof;
            float aX = 6002f, aY = 840f;
            float rearLowX = 5305f + 180f * tan(70f);
            float rearTopX = aX - (roof - aY) * tan(60f);

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(5305f, 0f, 20f, MaterialKind.MildSteel),
                new ArmorRunSpec(rearLowX, 180f, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(aX, aY, 45f, MaterialKind.RhaSteel),
                new ArmorRunSpec(rearTopX, roof, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(3838f, roof, 15f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2022f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(iX, iY, 42f, MaterialKind.T55ArmorSteel),
                new ArmorRunSpec(nX, nY, 100f, MaterialKind.T55ArmorSteel),
                new ArmorRunSpec(rX, rY, 100f, MaterialKind.T55ArmorSteel)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-1268f, 313f, 65f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1172f, 522f, 65f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1075f, 647f, 50f, MaterialKind.CastArmor),
                new ArmorRunSpec(-978f, 742f, 50f, MaterialKind.CastArmor),
                new ArmorRunSpec(-881f, 783f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(-396f, 747f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(186f, 715f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(768f, 647f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(962f, 616f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(1059f, 533f, 70f, MaterialKind.CastArmor),
                new ArmorRunSpec(1156f, 439f, 110f, MaterialKind.CastArmor),
                new ArmorRunSpec(1253f, 198f, 200f, MaterialKind.CastArmor),
                new ArmorRunSpec(1369f, 0f, 200f, MaterialKind.CastArmor)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec
                {
                    OnTurret = true,
                    Mat = MaterialKind.CastArmor,
                    Xs = new float[] { 1640f, 1640f, 1600f, 1600f },
                    Ys = new float[] { 545f, 95f, 95f, 545f }
                },
                // Welded hull roof-to-glacis & nose-to-LFP structural gussets (2D side-wall stiffness)
                new SolidPolySpec
                {
                    OnTurret = false,
                    Mat = MaterialKind.T55ArmorSteel,
                    Xs = new float[] { 1140f, 1360f, 1360f, 1140f },
                    Ys = new float[] { 925f, 925f, 965f, 965f }
                },
                new SolidPolySpec
                {
                    OnTurret = false,
                    Mat = MaterialKind.T55ArmorSteel,
                    Xs = new float[] { 185f, 330f, 330f, 185f },
                    Ys = new float[] { 325f, 325f, 400f, 400f }
                }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 71f, DiameterMm = 137f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 13f, DiameterMm = 130f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 706f, DiameterMm = 188f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 48f, DiameterMm = 160f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 1410f, DiameterMm = 148f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 625f, DiameterMm = 170f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 625f, DiameterMm = 205f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 590f, DiameterMm = 240f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "Т-55 (СССР, Д-10Т 100 мм)",
                roof, 2930f, 1816f, 3775f,
                rX, rY, hullRuns,
                -1288f, 0f, turretRuns,
                solids, null,
                320f, 5730f, 100f, gun, 240f, MaterialKind.RhaSteel,
                4790f, 40f, 5300f, 800f, MaterialKind.Diesel,
                0.93f, 0.75f, float.NaN, false,
                AmmoStowageKind.Floor, 0.100f, 0.93f, false, false,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildM103Blueprint(bool includeCrew)
        {
            Func<float, float> tan = delegate(float deg) { return (float)Math.Tan(deg * Math.PI / 180.0); };
            float roof = 1250f;
            float nX = 0f, nY = 610f;
            float rX = 610f * tan(50f), rY = 0f;
            float iX = 640f * tan(60f), iY = roof;
            float aX = 6990f, aY = 610f;
            float oX = aX - (roof - aY) * tan(30f);
            float sX = aX - aY * tan(60f);

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(3500f, 0f, 38f, MaterialKind.RhaSteel),
                new ArmorRunSpec(sX, 0f, 32f, MaterialKind.RhaSteel),
                new ArmorRunSpec(aX, aY, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(oX, roof, 38f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4040f, roof, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1880f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(iX, iY, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(nX, nY, 127f, MaterialKind.CastArmor),
                new ArmorRunSpec(rX, rY, 114f, MaterialKind.CastArmor)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-1080f, 60f, 60f, MaterialKind.CastArmor),
                new ArmorRunSpec(-2150f, 260f, 51f, MaterialKind.CastArmor),
                new ArmorRunSpec(-2410f, 480f, 51f, MaterialKind.CastArmor),
                new ArmorRunSpec(-2380f, 980f, 51f, MaterialKind.CastArmor),
                new ArmorRunSpec(-2150f, 1170f, 51f, MaterialKind.CastArmor),
                new ArmorRunSpec(300f, 1190f, 38f, MaterialKind.CastArmor),
                new ArmorRunSpec(700f, 1150f, 38f, MaterialKind.CastArmor),
                new ArmorRunSpec(1480f, 780f, 127f, MaterialKind.CastArmor),
                new ArmorRunSpec(1660f, 650f, 254f, MaterialKind.CastArmor),
                new ArmorRunSpec(1690f, 460f, 254f, MaterialKind.CastArmor),
                new ArmorRunSpec(1640f, 260f, 254f, MaterialKind.CastArmor),
                new ArmorRunSpec(1420f, 90f, 127f, MaterialKind.CastArmor),
                new ArmorRunSpec(1080f, 60f, 100f, MaterialKind.CastArmor),
                new ArmorRunSpec(1080f, 0f, 60f, MaterialKind.CastArmor)
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 80f, DiameterMm = 240f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 560f, DiameterMm = 300f, Mat = MaterialKind.RhaSteel, CoreDiamMm = 215f, CoreMat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> { new GunChamberSpec { FromMm = 40f, LengthMm = 480f, HeightMm = 270f } } },
                new GunSectionSpec { LengthMm = 2400f, DiameterMm = 215f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 1900f, DiameterMm = 240f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 730f, DiameterMm = 280f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "M103 (США, 120 мм M58)",
                roof, 2960f, 2160f, 4400f,
                rX, rY, hullRuns,
                -1080f, 0f, turretRuns,
                null, null,
                460f, 7360f, 120f, gun, 300f, MaterialKind.RhaSteel,
                4450f, 40f, 5200f, 920f, MaterialKind.Diesel,
                1.90f, 1.00f, float.NaN, false,
                AmmoStowageKind.Floor, 0.120f, 1.35f, true, false,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildPantherGBlueprint(bool includeCrew)
        {
            Func<float, float> tan = delegate(float deg) { return (float)Math.Tan(deg * Math.PI / 180.0); };
            float roof = 1340f;
            float nX = 0f, nY = 530f;
            float rX = 530f * tan(55f), rY = 0f;
            float iX = 810f * tan(55f), iY = roof;
            float aX = 6508f, aY = roof;
            float rearBellyX = aX - roof * tan(30f);

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(4050f, 0f, 25f, MaterialKind.RhaSteel),
                new ArmorRunSpec(rearBellyX, 0f, 16f, MaterialKind.RhaSteel),
                new ArmorRunSpec(aX, aY, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(4255f, roof, 16f, MaterialKind.RhaSteel),
                new ArmorRunSpec(2605f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1457f, roof, 16f, MaterialKind.RhaSteel),
                new ArmorRunSpec(iX, iY, 40f, MaterialKind.RhaSteel),
                new ArmorRunSpec(nX, nY, 80f, MaterialKind.RhaSteel),
                new ArmorRunSpec(rX, rY, 50f, MaterialKind.RhaSteel)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-902f, 812f, 45f, MaterialKind.RhaSteel),
                new ArmorRunSpec(530f, 805f, 16f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1162f, 728f, 16f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1300f, 0f, 110f, MaterialKind.RhaSteel)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec
                {
                    OnTurret = true,
                    Mat = MaterialKind.CastArmor,
                    Xs = new float[] { 1167f, 1280f, 1360f, 1400f, 1406f, 1400f, 1395f, 1395f, 1291f, 1223f },
                    Ys = new float[] { 703f, 703f, 640f, 520f, 405f, 300f, 250f, 45f, 45f, 405f }
                }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 400f, DiameterMm = 193f, Mat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> {
                        new GunChamberSpec { FromMm = 40f, LengthMm = 120f, HeightMm = 150f },
                        new GunChamberSpec { FromMm = 200f, LengthMm = 120f, HeightMm = 150f }
                    } },
                new GunSectionSpec { LengthMm = 750f, DiameterMm = 137f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 750f, DiameterMm = 147f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 960f, DiameterMm = 155f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 962f, DiameterMm = 170f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 102f, DiameterMm = 317f, Mat = MaterialKind.CastArmor }
            };

            return AssembleMeasuredTank(
                "PzKpfw V «Panther» Ausf. G (75 мм L/70)",
                roof, 3430f, 1650f, 4343f,
                rX, rY, hullRuns,
                -1313f, 0f, turretRuns,
                solids, null,
                405f, 5330f, 75f, gun, 200f, MaterialKind.RhaSteel,
                5720f, 600f, 6045f, 1150f, MaterialKind.Diesel,
                1.30f, 1.00f, float.NaN, false,
                AmmoStowageKind.Sponson, 0.075f, 0.89f, false, false,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildIs2Blueprint(bool includeCrew)
        {
            Func<float, float> tan = delegate(float deg) { return (float)Math.Tan(deg * Math.PI / 180.0); };
            float roof = 1220f;
            float nX = 0f, nY = 580f;
            float rX = 580f * tan(30f), rY = 0f;
            float iX = 640f * tan(60f), iY = roof;
            float aX = 6770f, aY = 522f;
            float floorEnd = aX - aY * tan(41f);
            float topRear = aX - (roof - aY) * tan(49f);

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(floorEnd, 0f, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(aX, aY, 60f, MaterialKind.RhaSteel),
                new ArmorRunSpec(topRear, roof, 60f, MaterialKind.RhaSteel),
                new ArmorRunSpec(3475f, roof, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1675f, roof, 0f, MaterialKind.RhaSteel),
                new ArmorRunSpec(iX, iY, 30f, MaterialKind.RhaSteel),
                new ArmorRunSpec(nX, nY, 120f, MaterialKind.CastArmor),
                new ArmorRunSpec(rX, rY, 100f, MaterialKind.CastArmor)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-900f, 160f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1088f, 245f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1452f, 289f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1452f, 548f, 90f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1394f, 635f, 90f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1299f, 811f, 90f, MaterialKind.CastArmor),
                new ArmorRunSpec(-1126f, 857f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(29f, 860f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(895f, 823f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(1241f, 840f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(1397f, 794f, 60f, MaterialKind.CastArmor),
                new ArmorRunSpec(1457f, 750f, 80f, MaterialKind.CastArmor),
                new ArmorRunSpec(1521f, 620f, 100f, MaterialKind.CastArmor),
                new ArmorRunSpec(1602f, 577f, 100f, MaterialKind.CastArmor),
                new ArmorRunSpec(1666f, 500f, 100f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1666f, 300f, 100f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1605f, 231f, 100f, MaterialKind.RhaSteel),
                new ArmorRunSpec(1504f, 188f, 100f, MaterialKind.CastArmor),
                new ArmorRunSpec(1290f, 101f, 100f, MaterialKind.CastArmor),
                new ArmorRunSpec(1149f, 58f, 100f, MaterialKind.CastArmor),
                new ArmorRunSpec(900f, 160f, 30f, MaterialKind.CastArmor),
                new ArmorRunSpec(900f, 0f, 30f, MaterialKind.CastArmor)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec
                {
                    OnTurret = true,
                    Mat = MaterialKind.CastArmor,
                    Xs = new float[] { -1452f, -1512f, -1512f, -1452f },
                    Ys = new float[] { 375f, 420f, 545f, 590f }
                }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 430f, DiameterMm = 320f, Mat = MaterialKind.RhaSteel,
                    Chambers = new List<GunChamberSpec> {
                        new GunChamberSpec { FromMm = 40f, LengthMm = 140f, HeightMm = 200f },
                        new GunChamberSpec { FromMm = 225f, LengthMm = 165f, HeightMm = 200f }
                    } },
                new GunSectionSpec { LengthMm = 120f, DiameterMm = 232f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 65f, DiameterMm = 213f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 1100f, DiameterMm = 180f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 1100f, DiameterMm = 205f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 1008f, DiameterMm = 230f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 190f, DiameterMm = 245f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "ИС-2 обр. 1944 (122 мм Д-25Т)",
                roof, 2575f, 1800f, 3550f,
                rX, rY, hullRuns,
                -900f, 0f, turretRuns,
                solids, null,
                400f, 5575f, 122f, gun, 240f, MaterialKind.RhaSteel,
                5130f, 40f, 5700f, 900f, MaterialKind.Diesel,
                1.50f, 0.95f, float.NaN, false,
                AmmoStowageKind.Floor, 0.122f, 1.20f, true, false,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildT3476Blueprint(bool includeCrew)
        {
            Func<float, float> tan = delegate(float deg) { return (float)Math.Tan(deg * Math.PI / 180.0); };
            float roof = 1184f;
            float nX = 0f, nY = 330f;
            float rX = 330f * tan(60f), rY = 0f;
            float iX = 854f * tan(60f), iY = roof;
            float aX = 5885f, aY = 491f;

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(1500f, 0f, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(aX - aY * tan(45f), 0f, 13f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(aX, aY, 45f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(aX - (roof - aY) * tan(48f), roof, 45f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(4555f, roof, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(4475f, 1314f, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(3400f, 1314f, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(3215f, roof, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(3155f, roof, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(1480f, roof, 0f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(iX, iY, 20f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(nX, nY, 45f, MaterialKind.HighHardnessSteel),
                new ArmorRunSpec(rX, rY, 45f, MaterialKind.HighHardnessSteel)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-700f, 95f, 25f, MaterialKind.CastArmor),
                new ArmorRunSpec(-980f, 180f, 45f, MaterialKind.CastArmor),
                new ArmorRunSpec(-860f, 775f, 45f, MaterialKind.CastArmor),
                new ArmorRunSpec(360f, 795f, 20f, MaterialKind.RhaSteel),
                new ArmorRunSpec(840f, 560f, 52f, MaterialKind.CastArmor),
                new ArmorRunSpec(940f, 360f, 52f, MaterialKind.CastArmor),
                new ArmorRunSpec(840f, 120f, 52f, MaterialKind.CastArmor),
                new ArmorRunSpec(700f, 0f, 30f, MaterialKind.CastArmor)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec
                {
                    OnTurret = true,
                    Mat = MaterialKind.CastArmor,
                    Xs = new float[] { 1050f, 1050f, 920f, 920f },
                    Ys = new float[] { 540f, 240f, 240f, 540f }
                }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 900f, DiameterMm = 112f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 880f, DiameterMm = 128f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 680f, DiameterMm = 148f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "Т-34-76 обр. 1942 (76,2 мм Ф-34)",
                roof, 2180f, 1400f, 3140f,
                rX, rY, hullRuns,
                -700f, 0f, turretRuns,
                solids, null,
                390f, 3450f, 76.2f, gun, 160f, MaterialKind.RhaSteel,
                4520f, 40f, 5000f, 800f, MaterialKind.Diesel,
                1.30f, 0.90f, float.NaN, false,
                AmmoStowageKind.Floor, 0.0762f, 0.64f, false, false,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildM113Blueprint(bool includeCrew)
        {
            Func<float, float> tan = delegate(float deg) { return (float)Math.Tan(deg * Math.PI / 180.0); };
            float roof = 1420f;
            float nX = 0f, nY = 511f;
            float rX = 511f * tan(30f), rY = 0f;
            float rampTopX = 4556f + roof * tan(8.5f);

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(4556f, 0f, 28.6f, MaterialKind.Aluminum),
                new ArmorRunSpec(rampTopX, roof, 38f, MaterialKind.Aluminum),
                new ArmorRunSpec(2800f, roof, 38f, MaterialKind.Aluminum),
                new ArmorRunSpec(1940f, roof, 0f, MaterialKind.Aluminum),
                new ArmorRunSpec(955f, roof, 38f, MaterialKind.Aluminum),
                new ArmorRunSpec(nX, nY, 38f, MaterialKind.Aluminum),
                new ArmorRunSpec(rX, rY, 38f, MaterialKind.Aluminum)
            };

            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-430f, 220f, 15f, MaterialKind.RhaSteel),
                new ArmorRunSpec(430f, 220f, 15f, MaterialKind.RhaSteel),
                new ArmorRunSpec(430f, 0f, 15f, MaterialKind.RhaSteel)
            };

            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec
                {
                    OnTurret = true,
                    Mat = MaterialKind.RhaSteel,
                    Xs = new float[] { 455f, 455f, 415f, 415f },
                    Ys = new float[] { 490f, 205f, 205f, 490f }
                }
            };

            List<AppliqueSpec> appliques = new List<AppliqueSpec>
            {
                new AppliqueSpec
                {
                    OnTurret = false,
                    FromX = 540f, FromY = 1025f,
                    ToX = 20f, ToY = 530f,
                    StandoffMm = 15f,
                    Layers = new List<ArmorLayerSpec> { new ArmorLayerSpec(12f, MaterialKind.Aluminum) }
                }
            };

            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = 1040f, DiameterMm = 40f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 100f, DiameterMm = 70f, Mat = MaterialKind.RhaSteel },
                new GunSectionSpec { LengthMm = 460f, DiameterMm = 180f, Mat = MaterialKind.RhaSteel }
            };

            return AssembleMeasuredTank(
                "M113 БТР (Сварной алюминий 5083)",
                roof, 2370f, 860f, 1900f,
                rX, rY, hullRuns,
                -430f, 0f, turretRuns,
                solids, appliques,
                580f, 1700f, 12.7f, gun, 60f, MaterialKind.RhaSteel,
                3800f, 40f, 4450f, 900f, MaterialKind.Diesel,
                0.85f, 1.05f, float.NaN, true,
                AmmoStowageKind.Floor, 0.030f, 0.29f, false, false,
                0f, 0f, 0f, 0f,
                includeCrew);
        }

        private static PixelGridBlueprint BuildParametricTankBlueprint(
            string nameRu,
            float hullLenM, float hullHM, float noseFrac,
            List<ArmorLayerSpec> glacisLayers, float glacisAng,
            float lowerT_mm, MaterialKind lowerMat, float lowerAng,
            float rearT_mm, MaterialKind rearMat, float rearAng,
            float roofT_mm, MaterialKind roofMat,
            float bellyT_mm, MaterialKind bellyMat,
            float tLenM, float tHM, float tOffsetM,
            List<ArmorLayerSpec> tFrontLayers, float tFrontAng,
            float tRearT_mm, MaterialKind tRearMat,
            float tRoofT_mm, MaterialKind tRoofMat,
            float mantletT_mm, MaterialKind mantletMat, float mantletHM,
            float gunCalMm, float gunLenM,
            float engLenM, float engHM,
            AmmoStowageKind ammoKind, float calAmmoM, float roundLenM, bool blowout, bool wetAmmo,
            bool includeCrew)
        {
            Func<float, float> tan = delegate(float deg) { return (float)Math.Tan(deg * Math.PI / 180.0); };
            float roof = hullHM * 1000f;
            float L = hullLenM * 1000f;
            float nY = noseFrac * roof;
            float nX = 0f;
            float rX = nY * tan(lowerAng), rY = 0f;
            float iX = Math.Min((roof - nY) * tan(glacisAng), L * 0.45f), iY = roof;
            float rearBotX = L;
            float rearTopX = Math.Max(iX + 900f, L - roof * tan(rearAng));

            float tLen = tLenM * 1000f;
            float tH = tHM * 1000f;
            float axisMm = Math.Max(iX + tLen * 0.42f, Math.Min(rearTopX - tLen * 0.48f, L * 0.5f + tOffsetM * 1000f));
            float ringMm = Math.Min(1950f, tLen * 0.68f);
            float ringFront = Math.Max(iX + 60f, axisMm - ringMm * 0.5f);
            float ringRear = Math.Min(rearTopX - 180f, axisMm + ringMm * 0.5f);
            float firewallMm = Math.Min(rearTopX - engLenM * 1000f - 140f, L - engLenM * 1000f - 260f);

            List<ArmorRunSpec> hullRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(rearBotX, 0f, bellyT_mm, bellyMat),
                new ArmorRunSpec(rearTopX, roof, rearT_mm, rearMat),
                new ArmorRunSpec(ringRear, roof, roofT_mm, roofMat),
                new ArmorRunSpec(ringFront, roof, 0f, roofMat),
                new ArmorRunSpec(iX, roof, roofT_mm, roofMat),
                new ArmorRunSpec(nX, nY, glacisLayers),
                new ArmorRunSpec(rX, rY, lowerT_mm, lowerMat)
            };

            float halfTLen = tLen * 0.5f;
            float tSlope = Math.Min(tH * tan(tFrontAng), tLen * 0.60f);
            List<ArmorRunSpec> turretRuns = new List<ArmorRunSpec>
            {
                new ArmorRunSpec(-halfTLen, tH, tRearT_mm, tRearMat),
                new ArmorRunSpec(halfTLen - tSlope, tH, tRoofT_mm, tRoofMat),
                new ArmorRunSpec(halfTLen, 0f, tFrontLayers)
            };

            float mantletTop = tH * 0.5f + mantletHM * 500f;
            float mantletBot = Math.Max(30f, tH * 0.5f - mantletHM * 500f);
            float mantFrontX = halfTLen - tSlope * 0.35f + mantletT_mm * 0.5f;
            List<SolidPolySpec> solids = new List<SolidPolySpec>
            {
                new SolidPolySpec
                {
                    OnTurret = true,
                    Mat = mantletMat,
                    Xs = new float[] { mantFrontX, mantFrontX, mantFrontX - mantletT_mm, mantFrontX - mantletT_mm },
                    Ys = new float[] { mantletTop, mantletBot, mantletBot, mantletTop }
                }
            };

            float gunV = tH * 0.5f;
            float muzzle = halfTLen + gunLenM * 1000f;
            float barrelIn = gunLenM * 1000f + tSlope * 0.35f;
            List<GunSectionSpec> gun = new List<GunSectionSpec>
            {
                new GunSectionSpec { LengthMm = Math.Max(400f, barrelIn * 0.60f), DiameterMm = gunCalMm * 1.45f, Mat = MaterialKind.HighHardnessSteel },
                new GunSectionSpec { LengthMm = Math.Max(300f, barrelIn * 0.42f), DiameterMm = gunCalMm * 1.85f, Mat = MaterialKind.HighHardnessSteel }
            };

            float bx0 = blowout ? (-halfTLen + 60f) : 0f;
            float bx1 = blowout ? (-halfTLen * 0.20f) : 0f;
            float by0 = blowout ? 50f : 0f;
            float by1 = blowout ? (tH - 50f) : 0f;

            return AssembleMeasuredTank(
                nameRu,
                roof, axisMm, ringMm, firewallMm,
                rX, rY, hullRuns,
                -halfTLen, 0f, turretRuns,
                solids, null,
                gunV, muzzle, gunCalMm, gun, gunCalMm * 2.1f, MaterialKind.RhaSteel,
                rearTopX - 650f, 40f, rearTopX - 180f, roof - 120f, MaterialKind.Diesel,
                engLenM, engHM, float.NaN, false,
                ammoKind, calAmmoM, roundLenM, false, wetAmmo,
                bx0, by0, bx1, by1,
                includeCrew);
        }

        private static PixelGridBlueprint BuildCaudalBlueprint(bool includeCrew)
        {
            return BuildParametricTankBlueprint(
                "«Каудал» (Экспериментальный ОБТ)",
                8.4f, 1.12f, 0.42f,
                new List<ArmorLayerSpec> {
                    new ArmorLayerSpec(35f, MaterialKind.HighHardnessSteel),
                    new ArmorLayerSpec(120f, MaterialKind.RhaSteel, 100f)
                }, 70f,
                90f, MaterialKind.RhaSteel, 55f,
                35f, MaterialKind.RhaSteel, 15f,
                40f, MaterialKind.RhaSteel, 35f, MaterialKind.RhaSteel,
                2.6f, 0.64f, 0.10f,
                new List<ArmorLayerSpec> {
                    new ArmorLayerSpec(60f, MaterialKind.HighHardnessSteel),
                    new ArmorLayerSpec(240f, MaterialKind.RhaSteel, 120f)
                }, 40f,
                45f, MaterialKind.RhaSteel, 35f, MaterialKind.RhaSteel,
                260f, MaterialKind.CastArmor, 0.42f,
                120f, 5.6f, 1.5f, 0.86f,
                AmmoStowageKind.Bustle, 0.120f, 0.98f, true, false,
                includeCrew);
        }

        private static PixelGridBlueprint BuildFerrolhoBlueprint(bool includeCrew)
        {
            return BuildParametricTankBlueprint(
                "«Затвор» (Экспериментальный ОБТ)",
                7.6f, 1.35f, 0.50f,
                new List<ArmorLayerSpec> { new ArmorLayerSpec(75f, MaterialKind.RhaSteel) }, 70f,
                65f, MaterialKind.RhaSteel, 45f,
                60f, MaterialKind.RhaSteel, 10f,
                30f, MaterialKind.RhaSteel, 25f, MaterialKind.RhaSteel,
                2.9f, 0.95f, 0.95f,
                new List<ArmorLayerSpec> { new ArmorLayerSpec(200f, MaterialKind.CastArmor) }, 25f,
                80f, MaterialKind.CastArmor, 40f, MaterialKind.CastArmor,
                180f, MaterialKind.CastArmor, 0.50f,
                105f, 5.2f, 1.6f, 1.00f,
                AmmoStowageKind.Bustle, 0.105f, 0.94f, true, false,
                includeCrew);
        }

        private static PixelGridBlueprint BuildArieteBlueprint(bool includeCrew)
        {
            return BuildParametricTankBlueprint(
                "«Таран» (Сверхтяжёлый ОБТ)",
                7.2f, 1.30f, 0.46f,
                new List<ArmorLayerSpec> {
                    new ArmorLayerSpec(60f, MaterialKind.HighHardnessSteel),
                    new ArmorLayerSpec(190f, MaterialKind.RhaSteel)
                }, 60f,
                140f, MaterialKind.RhaSteel, 50f,
                70f, MaterialKind.RhaSteel, 20f,
                55f, MaterialKind.RhaSteel, 45f, MaterialKind.RhaSteel,
                3.1f, 1.02f, -0.25f,
                new List<ArmorLayerSpec> { new ArmorLayerSpec(420f, MaterialKind.CastArmor) }, 20f,
                120f, MaterialKind.CastArmor, 60f, MaterialKind.CastArmor,
                340f, MaterialKind.CastArmor, 0.58f,
                130f, 6.0f, 1.7f, 1.00f,
                AmmoStowageKind.Floor, 0.130f, 1.05f, false, false,
                includeCrew);
        }

        private static PixelGridBlueprint BuildVespaBlueprint(bool includeCrew)
        {
            return BuildParametricTankBlueprint(
                "«Оса» (Экспериментальная ББМ)",
                5.8f, 1.22f, 0.50f,
                new List<ArmorLayerSpec> {
                    new ArmorLayerSpec(20f, MaterialKind.HighHardnessSteel),
                    new ArmorLayerSpec(60f, MaterialKind.Aluminum, 90f)
                }, 72f,
                45f, MaterialKind.Aluminum, 45f,
                25f, MaterialKind.Aluminum, 15f,
                20f, MaterialKind.Aluminum, 30f, MaterialKind.Aluminum,
                2.0f, 0.70f, -0.20f,
                new List<ArmorLayerSpec> { new ArmorLayerSpec(70f, MaterialKind.RhaSteel) }, 35f,
                25f, MaterialKind.Aluminum, 18f, MaterialKind.Aluminum,
                110f, MaterialKind.RhaSteel, 0.32f,
                76f, 3.4f, 1.2f, 0.78f,
                AmmoStowageKind.Sponson, 0.076f, 0.70f, false, true,
                includeCrew);
        }

        private static PixelGridBlueprint BuildConcreteBunkerBlueprint(bool includeCrew)
        {
            float cellMm = 2.6f;
            float cellM = cellMm * 0.001f;
            int w = (int)Math.Ceiling(1.30f / cellM);
            int h = (int)Math.Ceiling(0.96f / cellM);
            PixelGridBlueprint bp = new PixelGridBlueprint(w, h, cellMm);
            bp.NameRu = "Бетонный бункер + Пороховой склад";
            bp.AnchorBottom = true;

            // Thick reinforced concrete floor, roof, rear wall & 220mm frontal pillbox wall
            bp.FillWorldRect(0, 0, 0.65f, 0.055f, 1.26f, 0.10f, 0f, MaterialKind.Concrete);
            bp.FillWorldRect(0, 0, 0.65f, 0.90f, 1.26f, 0.11f, 0f, MaterialKind.Concrete);
            bp.FillWorldRect(0, 0, 1.22f, 0.48f, 0.13f, 0.76f, 0f, MaterialKind.Concrete);
            bp.FillWorldRect(0, 0, 0.24f, 0.48f, 0.22f, 0.78f, 0f, MaterialKind.Concrete);

            // Embedded mild steel rebar bars inside concrete wall
            bp.FillWorldRect(0, 0, 0.24f, 0.48f, 0.016f, 0.70f, 0f, MaterialKind.MildSteel);
            for (int r = 1; r <= 4; r++)
            {
                bp.FillWorldRect(0, 0, 0.24f, 0.16f * r, 0.18f, 0.014f, 0f, MaterialKind.MildSteel);
            }

            // Internal powder/ammunition depot behind the concrete wall
            bp.FillWorldRect(0, 0, 0.96f, 0.24f, 0.28f, 0.28f, 0f, MaterialKind.MildSteel);
            bp.FillWorldRect(0, 0, 0.96f, 0.24f, 0.24f, 0.24f, 0f, MaterialKind.Propellant);
            StampSandboxAmmoRows(bp, 0.66f, 0.26f, 0.28f, 0.058f, 3, false, false);
            return bp;
        }

        // =====================================================================
        // JSON BLUEPRINT SAVE / LOAD
        // =====================================================================

        public static void SaveBlueprintJson(string path, PixelGridBlueprint bp)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"name\": \"{0}\",\n", (bp.NameRu ?? "Custom").Replace("\"", "'"));
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"width\": {0},\n", bp.Width);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"height\": {0},\n", bp.Height);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"cellSizeMm\": {0:F2},\n", bp.CellSizeMm);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"anchorBottom\": {0},\n", bp.AnchorBottom ? "true" : "false");
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"anchorSides\": {0},\n", bp.AnchorSides ? "true" : "false");
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"cellsB64\": \"{0}\"\n", Convert.ToBase64String(bp.Cells));
            sb.AppendLine("}");
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        public static PixelGridBlueprint LoadBlueprintJson(string path)
        {
            string txt = File.ReadAllText(path, Encoding.UTF8);
            int w = Math.Max(8, Math.Min(2000, (int)ExtractNum(txt, "width", 120)));
            int h = Math.Max(8, Math.Min(2000, (int)ExtractNum(txt, "height", 80)));
            float c = Math.Max(0.5f, Math.Min(100f, (float)ExtractNum(txt, "cellSizeMm", 5.0)));
            PixelGridBlueprint bp = new PixelGridBlueprint(w, h, c);
            bp.NameRu = ExtractStr(txt, "name", "Загруженный чертёж");
            bp.AnchorBottom = txt.Contains("\"anchorBottom\": true");
            bp.AnchorSides = txt.Contains("\"anchorSides\": true");
            string b64 = ExtractStr(txt, "cellsB64", "");
            if (!string.IsNullOrEmpty(b64))
            {
                byte[] raw = Convert.FromBase64String(b64);
                Array.Copy(raw, bp.Cells, Math.Min(raw.Length, bp.Cells.Length));
            }
            return bp;
        }

        private static string ExtractStr(string txt, string key, string def)
        {
            int k = txt.IndexOf("\"" + key + "\"");
            if (k < 0) return def;
            int col = txt.IndexOf(':', k);
            int q1 = txt.IndexOf('"', col + 1);
            int q2 = txt.IndexOf('"', q1 + 1);
            if (q1 < 0 || q2 < 0) return def;
            return txt.Substring(q1 + 1, q2 - q1 - 1);
        }

        private static double ExtractNum(string txt, string key, double def)
        {
            int k = txt.IndexOf("\"" + key + "\"");
            if (k < 0) return def;
            int col = txt.IndexOf(':', k);
            int s = col + 1;
            while (s < txt.Length && (txt[s] == ' ' || txt[s] == '\t')) s++;
            int e = s;
            while (e < txt.Length && (char.IsDigit(txt[e]) || txt[e] == '.' || txt[e] == '-')) e++;
            double v;
            if (double.TryParse(txt.Substring(s, e - s), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return def;
        }

        // =====================================================================
        // MACRO 1,000,000-PARTICLE OFFLINE RENDER SCENE (ARMOR + SHELL CLOSE-UP)
        // =====================================================================

        public enum MacroArmorKind
        {
            MonolithRha = 0,
            HardenedHha = 1,
            SpacedRhaPlates = 2,
            EraOverRha = 3,
            CeramicComposite = 4,
            ReinforcedConcrete = 5,
            AluminumAndSteel = 6
        }

        public sealed class MacroRenderConfig
        {
            public MacroArmorKind ArmorKind = MacroArmorKind.MonolithRha;
            public int ShellIndex = 0;
            public float ArmorThicknessMm = 90f;
            public float ArmorSlopeDeg = 0f;
            public float VelocityOverrideMS = -1f;
            public float AngleOverrideDeg = 0f;
            public float CaliberOverrideMm = -1f;
            public float LengthOverrideMm = -1f;
            public float FuzeDelayOverrideMs = -1f;
            public int TargetParticles = 1000000;
        }

        public struct MacroCameraFit
        {
            public float CamX;
            public float CamY;
            public float IdealPixelsPerMeter;
            public float FocusSpanW;
            public float FocusSpanH;
            public float ProjNoseX;
            public float ArmorFrontX;
            public float ImpactY;
            public float ArmorMinX;
            public float ArmorMaxX;
            public float BlockBottomY;
            public float BlockTopY;
        }

        private struct MacroLayer
        {
            public float S0;
            public float S1;
            public float CoverUFraction;
            public MaterialKind Mat;
        }

        public static string GetMacroArmorName(MacroArmorKind kind)
        {
            switch (kind)
            {
                case MacroArmorKind.MonolithRha: return "Гомогенная сталь RHA (монолит)";
                case MacroArmorKind.HardenedHha: return "Высокотвёрдая сталь HHA";
                case MacroArmorKind.SpacedRhaPlates: return "Разнесённая сталь (HHA + зазор + RHA)";
                case MacroArmorKind.EraOverRha: return "Блок ДЗ («Контакт» ВВ) + плита RHA";
                case MacroArmorKind.CeramicComposite: return "Композит (HHA + Керамика SiC + Арамид + RHA)";
                case MacroArmorKind.ReinforcedConcrete: return "Железобетон (стена ДОТа + арматура)";
                case MacroArmorKind.AluminumAndSteel: return "Сталь HHA + зазор + Алюминий Al-5083";
                default: return "Бронепреграда RHA";
            }
        }

        public static void AssembleMacroRenderScene(
            ParticleWorld world,
            MacroRenderConfig cfg,
            out MacroCameraFit cam)
        {
            ShellSpec shell = ShellCatalog.GetClone(cfg.ShellIndex);
            if (cfg.VelocityOverrideMS > 0f) shell.VelocityMS = cfg.VelocityOverrideMS;
            if (cfg.CaliberOverrideMm > 1f) shell.CaliberMm = cfg.CaliberOverrideMm;
            if (cfg.LengthOverrideMm > 1f) shell.LengthMm = cfg.LengthOverrideMm;
            if (cfg.FuzeDelayOverrideMs >= 0f) shell.FuzeDelayMs = cfg.FuzeDelayOverrideMs;
            shell.AngleDeg = cfg.AngleOverrideDeg;

            float calMmEff = (shell.Type == AmmoType.APFSDS)
                ? shell.CoreDiameterMm
                : (shell.Type == AmmoType.APDS
                    ? Math.Max(shell.CoreDiameterMm * 1.40f, shell.CoreDiameterMm + 12f)
                    : shell.GunCaliberMm);
            float calM = Math.Max(0.011f, calMmEff * 0.001f);
            float lenM = Math.Max(calM * 2.2f, shell.LengthMm * 0.001f);
            float thickM = Math.Max(0.025f, Math.Min(0.250f, cfg.ArmorThicknessMm * 0.001f));
            float slopeRad = Math.Max(0f, Math.Min(70f, cfg.ArmorSlopeDeg)) * (float)(Math.PI / 180.0);
            float cosS = (float)Math.Cos(slopeRad);
            float sinS = (float)Math.Sin(slopeRad);

            List<MacroLayer> layers = new List<MacroLayer>();
            switch (cfg.ArmorKind)
            {
                case MacroArmorKind.HardenedHha:
                    layers.Add(new MacroLayer { S0 = 0f, S1 = thickM, CoverUFraction = 1.0f, Mat = MaterialKind.HighHardnessSteel });
                    break;

                case MacroArmorKind.SpacedRhaPlates:
                    {
                        float t1 = Math.Max(0.014f, thickM * 0.36f);
                        float gap = Math.Max(0.024f, thickM * 0.42f);
                        float t2 = Math.Max(0.020f, thickM * 0.68f);
                        layers.Add(new MacroLayer { S0 = 0f, S1 = t1, CoverUFraction = 1.0f, Mat = MaterialKind.HighHardnessSteel });
                        layers.Add(new MacroLayer { S0 = t1 + gap, S1 = t1 + gap + t2, CoverUFraction = 1.0f, Mat = MaterialKind.RhaSteel });
                    }
                    break;

                case MacroArmorKind.EraOverRha:
                    {
                        float eraCover = 0.68f;
                        float s = 0f;
                        layers.Add(new MacroLayer { S0 = s, S1 = s + 0.009f, CoverUFraction = eraCover, Mat = MaterialKind.RhaSteel }); s += 0.009f;
                        layers.Add(new MacroLayer { S0 = s, S1 = s + 0.018f, CoverUFraction = eraCover, Mat = MaterialKind.EraExplosive }); s += 0.018f;
                        layers.Add(new MacroLayer { S0 = s, S1 = s + 0.009f, CoverUFraction = eraCover, Mat = MaterialKind.RhaSteel }); s += 0.009f + 0.022f;
                        layers.Add(new MacroLayer { S0 = s, S1 = s + thickM, CoverUFraction = 1.0f, Mat = MaterialKind.RhaSteel });
                    }
                    break;

                case MacroArmorKind.CeramicComposite:
                    {
                        float tFace = Math.Max(0.012f, thickM * 0.22f);
                        float tCer = Math.Max(0.022f, thickM * 0.44f);
                        float tAra = Math.Max(0.009f, thickM * 0.14f);
                        float tBack = Math.Max(0.016f, thickM * 0.28f);
                        float s = 0f;
                        layers.Add(new MacroLayer { S0 = s, S1 = s + tFace, CoverUFraction = 1.0f, Mat = MaterialKind.HighHardnessSteel }); s += tFace;
                        layers.Add(new MacroLayer { S0 = s, S1 = s + tCer, CoverUFraction = 1.0f, Mat = MaterialKind.CeramicSiC }); s += tCer;
                        layers.Add(new MacroLayer { S0 = s, S1 = s + tAra, CoverUFraction = 1.0f, Mat = MaterialKind.Aramid }); s += tAra;
                        layers.Add(new MacroLayer { S0 = s, S1 = s + tBack, CoverUFraction = 1.0f, Mat = MaterialKind.RhaSteel });
                    }
                    break;

                case MacroArmorKind.ReinforcedConcrete:
                    {
                        float tConc = Math.Max(0.045f, thickM * 1.45f);
                        layers.Add(new MacroLayer { S0 = 0f, S1 = tConc, CoverUFraction = 1.0f, Mat = MaterialKind.Concrete });
                    }
                    break;

                case MacroArmorKind.AluminumAndSteel:
                    {
                        float tFront = Math.Max(0.010f, thickM * 0.22f);
                        float gap = 0.016f;
                        float tAl = Math.Max(0.028f, thickM * 0.85f);
                        layers.Add(new MacroLayer { S0 = 0f, S1 = tFront, CoverUFraction = 1.0f, Mat = MaterialKind.HighHardnessSteel });
                        layers.Add(new MacroLayer { S0 = tFront + gap, S1 = tFront + gap + tAl, CoverUFraction = 1.0f, Mat = MaterialKind.Aluminum });
                    }
                    break;

                default:
                    layers.Add(new MacroLayer { S0 = 0f, S1 = thickM, CoverUFraction = 1.0f, Mat = MaterialKind.RhaSteel });
                    break;
            }

            float maxS = 0f;
            float sumLayerAreaPerUnitLen = 0f;
            for (int li = 0; li < layers.Count; li++)
            {
                if (layers[li].S1 > maxS) maxS = layers[li].S1;
                sumLayerAreaPerUnitLen += (layers[li].S1 - layers[li].S0) * layers[li].CoverUFraction;
            }

            float jawH = Math.Max(0.022f, Math.Min(0.060f, calM * 0.35f + 0.018f));
            float minSpanFromArmor = Math.Max(0.32f, Math.Max(calM * 2.5f + 0.14f, thickM * 2.3f));

            float shapeFactor = shell.Type == AmmoType.APFSDS ? 0.58f
                : (shell.Type == AmmoType.HEAT ? 0.42f
                : (shell.IsSphere ? 0.785f : 0.82f));
            if (shell.Type == AmmoType.Custom && shell.CustomCells != null) shapeFactor = 0.70f;
            float projArea = calM * lenM * shapeFactor;

            int targetP = Math.Max(20000, cfg.TargetParticles);
            float hFloor = 0.00022f;
            float minTotalArea = targetP * 0.8660254f * hFloor * hFloor;
            float jawSpanEst = maxS / Math.Max(0.35f, cosS) + 0.04f;
            float minBlockHForFloor = Math.Max(minSpanFromArmor, ((minTotalArea - projArea - 2f * jawH * jawSpanEst) * Math.Max(0.35f, cosS)) / Math.Max(0.02f, sumLayerAreaPerUnitLen));
            float blockH = Math.Max(minSpanFromArmor, minBlockHForFloor);
            if (blockH > 1.85f) blockH = Math.Max(minSpanFromArmor, 1.85f);

            float plateHalfU = (blockH * 0.5f) / Math.Max(0.35f, cosS);
            float solidArea = sumLayerAreaPerUnitLen * (plateHalfU * 2.0f) + 2.0f * jawH * (maxS / Math.Max(0.35f, cosS) + 0.045f);
            float h = (float)Math.Sqrt((solidArea + projArea) / (targetP * 0.8660254f));
            h = Math.Max(hFloor, h);

            int maxPNeeded = Math.Max(280000, (int)(targetP * 1.18f) + 40000);
            int maxBNeeded = maxPNeeded * 3 + 300000;
            world.EnsureCapacity(maxPNeeded, maxBNeeded);

            // Place impact midpoint nicely above bottom clamp jaw
            float midY = jawH + blockH * 0.5f;
            float frontMidX = 0f;

            // Plate tangent vector u (bottom-left -> top-right) and outward/inward thickness normal n
            float tVecX = sinS;
            float tVecY = cosS;
            float nVecX = cosS;
            float nVecY = -sinS;

            // Compute exact world bounding box of all armor layers + clamp jaws
            float minArmorX = float.MaxValue, maxArmorX = float.MinValue;
            float minArmorY = 0f, maxArmorY = jawH * 2f + blockH;

            for (int su = -1; su <= 1; su += 2)
            {
                float uVal = su * plateHalfU;
                for (int sn = 0; sn <= 1; sn++)
                {
                    float sVal = (sn == 0) ? 0f : maxS;
                    float px = frontMidX + uVal * tVecX + sVal * nVecX;
                    if (px < minArmorX) minArmorX = px;
                    if (px > maxArmorX) maxArmorX = px;
                }
            }
            float botU = -plateHalfU;
            float topU = plateHalfU;
            float botJawX0 = frontMidX + botU * tVecX - 0.022f;
            float botJawX1 = frontMidX + botU * tVecX + (maxS / Math.Max(0.35f, cosS)) + 0.022f;
            float topJawX0 = frontMidX + topU * tVecX - 0.022f;
            float topJawX1 = frontMidX + topU * tVecX + (maxS / Math.Max(0.35f, cosS)) + 0.022f;
            minArmorX = Math.Min(minArmorX, Math.Min(botJawX0, topJawX0));
            maxArmorX = Math.Max(maxArmorX, Math.Max(botJawX1, topJawX1));

            // Position shell nose right before armor surface (tight standoff so zero frames wasted in empty air)
            float radA = shell.AngleDeg * (float)(Math.PI / 180.0);
            float cosA = (float)Math.Cos(radA);
            float sinA = (float)Math.Sin(radA);
            float standoff = Math.Min(0.018f, Math.Max(0.005f, calM * 0.14f));
            float tipReachCoeff = (shell.Type == AmmoType.APFSDS || shell.IsSphere) ? 0.35f : 0.72f;
            float slopeClear = (calM * 0.5f + h * 3f) * (sinS / Math.Max(0.35f, cosS)) * tipReachCoeff;
            float noseX = frontMidX - standoff - Math.Min(0.045f, slopeClear);
            float noseY = midY;

            shell.PosX = noseX - lenM * 0.5f * cosA;
            shell.PosY = noseY - lenM * 0.5f * sinA;

            float projBoundX = Math.Abs(lenM * 0.5f * cosA) + Math.Abs(calM * 0.5f * sinA) + 0.02f;
            float projBoundY = Math.Abs(lenM * 0.5f * sinA) + Math.Abs(calM * 0.5f * cosA) + 0.02f;
            float projMinX = shell.PosX - projBoundX;
            float projMaxX = shell.PosX + projBoundX;

            float originX = Math.Min(projMinX, minArmorX) - Math.Max(0.07f, Math.Min(0.25f, lenM * 0.16f));
            float rightEdge = Math.Max(projMaxX, maxArmorX) + Math.Max(0.22f, Math.Min(0.55f, thickM * 1.4f + lenM * 0.45f));
            float originY = -0.05f;
            float topEdge = Math.Max(maxArmorY + 0.08f, shell.PosY + projBoundY + 0.08f);

            world.Reset(h, originX, originY, rightEdge - originX, topEdge - originY);
            world.TargetStructuralDamping = 220f;
            world.TargetYieldScale = 1.0f;
            world.FloorY = originY + 0.012f;

            // Sample analytical hex lattice directly over [minArmorX .. maxArmorX] x [0 .. maxArmorY]
            float rowDy = h * 0.8660254f;
            int rows = (int)Math.Ceiling((maxArmorY - minArmorY) / rowDy) + 1;
            int cols = (int)Math.Ceiling((maxArmorX - minArmorX) / h) + 2;
            int maxAllowedTarget = world.MaxParticles - Math.Max(15000, (int)(projArea / (h * h * 0.866f)) + 8000);

            bool hasRebar = (cfg.ArmorKind == MacroArmorKind.ReinforcedConcrete);
            float rebarSpacingS = Math.Max(0.028f, maxS * 0.42f);
            float rebarSpacingU = 0.055f;
            float rebarRad = Math.Max(h * 1.6f, 0.0045f);

            int tStart = world.Count;
            for (int r = 0; r < rows; r++)
            {
                if (world.Count >= maxAllowedTarget) break;
                float wy = minArmorY + r * rowDy;
                if (wy < 0f || wy > maxArmorY) continue;
                float xOff = (r % 2 == 1) ? (h * 0.5f) : 0f;

                bool inBotJawBand = (wy <= jawH);
                bool inTopJawBand = (wy >= maxArmorY - jawH);
                float dyMid = wy - midY;

                for (int c = 0; c < cols; c++)
                {
                    if (world.Count >= maxAllowedTarget) break;
                    float wx = minArmorX + c * h + xOff;

                    MaterialKind mk = MaterialKind.Empty;
                    bool isFixed = false;

                    if (inBotJawBand)
                    {
                        if (wx >= botJawX0 && wx <= botJawX1)
                        {
                            mk = MaterialKind.MildSteel;
                            isFixed = (wy <= jawH * 0.55f);
                        }
                    }
                    else if (inTopJawBand)
                    {
                        if (wx >= topJawX0 && wx <= topJawX1)
                        {
                            mk = MaterialKind.MildSteel;
                            isFixed = (wy >= maxArmorY - jawH * 0.55f);
                        }
                    }
                    else
                    {
                        float dxMid = wx - frontMidX;
                        float u = dxMid * tVecX + dyMid * tVecY;
                        float s = dxMid * nVecX + dyMid * nVecY;
                        float maxAbsU = plateHalfU + 0.004f;
                        if (Math.Abs(u) <= maxAbsU)
                        {
                            for (int li = 0; li < layers.Count; li++)
                            {
                                MacroLayer lay = layers[li];
                                if (s >= lay.S0 && s <= lay.S1 && Math.Abs(u) <= plateHalfU * lay.CoverUFraction)
                                {
                                    mk = lay.Mat;
                                    if (hasRebar && mk == MaterialKind.Concrete)
                                    {
                                        float distRebarS = Math.Abs((s - maxS * 0.5f));
                                        float modU = Math.Abs(((u + plateHalfU) % rebarSpacingU) - rebarSpacingU * 0.5f);
                                        if ((distRebarS <= rebarRad || Math.Abs(s - maxS * 0.25f) <= rebarRad * 0.8f || Math.Abs(s - maxS * 0.75f) <= rebarRad * 0.8f) &&
                                            modU <= rebarRad)
                                        {
                                            mk = MaterialKind.MildSteel;
                                        }
                                        else if (Math.Abs(s - maxS * 0.5f) <= rebarRad * 0.65f)
                                        {
                                            mk = MaterialKind.MildSteel;
                                        }
                                    }
                                    break;
                                }
                            }
                        }
                    }

                    if (mk != MaterialKind.Empty)
                    {
                        world.AddParticle(wx, wy, 0f, 0f, mk, BodyTag.Target, isFixed);
                    }
                }
            }
            int tEnd = world.Count;
            world.BuildLatticeBonds(tStart, tEnd, true);
            // Compute outward target surface normals? No longer needed: contact solver uses local continuum geometry.
            world.TargetFrontX = frontMidX;

            AssembleProjectile(world, shell);

            float focusMinX = Math.Max(originX + 0.01f, Math.Min(projMinX, minArmorX) - 0.03f);
            float focusMaxX = Math.Min(rightEdge - 0.01f, Math.Max(projMaxX, maxArmorX) + Math.Max(0.14f, Math.Min(0.32f, thickM * 1.15f + calM * 0.8f)));
            float focusMinY = -0.02f;
            float focusMaxY = maxArmorY + 0.02f;

            cam = new MacroCameraFit();
            cam.CamX = (focusMinX + focusMaxX) * 0.5f;
            cam.CamY = (focusMinY + focusMaxY) * 0.5f;
            cam.FocusSpanW = Math.Max(0.25f, focusMaxX - focusMinX);
            cam.FocusSpanH = Math.Max(0.25f, focusMaxY - focusMinY);
            cam.IdealPixelsPerMeter = 1280f / Math.Max(cam.FocusSpanW, cam.FocusSpanH * (1280f / 720f));
            cam.ProjNoseX = noseX;
            cam.ArmorFrontX = frontMidX;
            cam.ImpactY = midY;
            cam.ArmorMinX = minArmorX;
            cam.ArmorMaxX = maxArmorX;
            cam.BlockBottomY = minArmorY;
            cam.BlockTopY = maxArmorY;
        }
    }
}
