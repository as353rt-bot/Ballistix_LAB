using System;
using System.Collections.Generic;

namespace Armorsan.Physics
{
    public enum AmmoType
    {
        AP = 0,
        APHE = 1,
        APFSDS = 2,
        HEAT = 3,
        HE = 4,
        Custom = 5,
        HESH = 6,
        APDS = 7,
        APCR = 8
    }

    public sealed class ShellSpec
    {
        public string Id;
        public string NameRu;
        public AmmoType Type;

        // Canonical physical dimensions & materials (zero caliber substitution)
        public float GunCaliberMm;            // Gun bore caliber (mm), e.g. 120, 125, 88, 30
        public float CoreDiameterMm;          // Active penetrator / core diameter (mm), e.g. 25 for DM53, 36 for PzGr 40
        public float CaliberMm;               // Outer projectile / carrier diameter (mm), synced with GunCaliberMm if unset
        public float PenetratorDiaMm;         // Synced with CoreDiameterMm
        public float LengthMm;                // Total projectile length (mm)
        public float ActiveCoreLengthMm;      // Active penetrator working length without windshield/fins (mm)

        // Ballistics & mass
        public float MuzzleVelocityMs;        // Muzzle / impact velocity (m/s)
        public float VelocityMS;              // Synced with MuzzleVelocityMs
        public float BallisticDragCoeff;      // Aerodynamic drag / velocity drop coefficient
        public float MassKg;                  // Flight mass (kg)

        public MaterialKind CoreMaterial;     // Active penetrator / liner material
        public MaterialKind BodyMaterial;     // Outer body / carrier / sabot-sheath material
        public MaterialKind JacketMaterial;   // Synced with BodyMaterial

        // Explosive & Fuze parameters
        public bool HasExplosiveCore;
        public MaterialKind FillerMaterial;
        public float ExplosiveMassKg;
        public float TntEquivalentKg;         // TNT equivalent (kg)
        public MaterialKind LinerMaterial = MaterialKind.Copper;
        public float NormalizationHint;

        // Fuze / Retarder: -1f = fallback formula, 0f = instantaneous (0.00 ms), >0f = exact delay in ms
        public float FuzeDelayMs = -1f;
        public float FuseSensitivityMm = 0f;  // Minimum effective steel resistance (mm RHA) needed to arm inertial fuze
        public float ArmorSensitivityMm = 0f; // Synced with FuseSensitivityMm
        public float FuseDelayM = 0f;         // Characteristic behind-armor travel (m) for inertial fuze
        public float FuzeDelayDistM = 0f;     // Synced with FuseDelayM
        public string FuzeNameRu = "";
        public string FuzeHowItWorksRu = "";
        public string CompositionRu = "";
        public string PenetrationRhaRu = "";

        // Structural cutaway construction flags
        public bool HasBallisticCap;          // Hollow aerodynamic windshield
        public bool HasArmorCap;              // Soft tough AP piercing cap ("макаровский колпачок")
        public bool HasTracer;                // Base tracer housing
        public float SacrificialTipFrac;      // e.g. M829A3 ~100 mm hardened steel tip ahead of DU rod
        public bool IsSegmentedCore;          // e.g. 3BM42 twin tungsten rods in steel sheath

        // Tandem warhead parameters
        public bool IsTandem;
        public float TandemPrecursorDelayMs = 0.35f;
        public float PrecursorExplosiveMassKg = 0f;
        public float PrecursorCaliberFrac = 0.62f;

        public bool IsSphere;
        public string DescriptionRu;

        // Editable scene placement & custom pixel art (optional)
        public float PosX = -0.95f;
        public float PosY = 0.0f;
        public float AngleDeg = 0.0f;

        public int CustomW;
        public int CustomH;
        public float CustomCellMm = 2.0f;
        public float CustomBaseCalMm;
        public float CustomBaseLenMm;
        public byte[] CustomCells;

        internal void SyncDerivedFields()
        {
            if (GunCaliberMm > 0f && CaliberMm <= 0f) CaliberMm = GunCaliberMm;
            else if (CaliberMm > 0f && GunCaliberMm <= 0f) GunCaliberMm = CaliberMm;

            if (CoreDiameterMm > 0f) PenetratorDiaMm = CoreDiameterMm;
            else if (PenetratorDiaMm > 0f) CoreDiameterMm = PenetratorDiaMm;
            else CoreDiameterMm = PenetratorDiaMm = GunCaliberMm;

            if (ActiveCoreLengthMm <= 0f) ActiveCoreLengthMm = LengthMm;

            if (MuzzleVelocityMs > 0f) VelocityMS = MuzzleVelocityMs;
            else if (VelocityMS > 0f) MuzzleVelocityMs = VelocityMS;

            if (BodyMaterial != MaterialKind.Empty) JacketMaterial = BodyMaterial;
            else if (JacketMaterial != MaterialKind.Empty) BodyMaterial = JacketMaterial;

            if (FuseSensitivityMm > 0f) ArmorSensitivityMm = FuseSensitivityMm;
            else if (ArmorSensitivityMm > 0f) FuseSensitivityMm = ArmorSensitivityMm;

            if (FuseDelayM > 0f) FuzeDelayDistM = FuseDelayM;
            else if (FuzeDelayDistM > 0f) FuseDelayM = FuzeDelayDistM;
        }

        public bool HasFuze()
        {
            return HasExplosiveCore || Type == AmmoType.APHE || Type == AmmoType.HE || Type == AmmoType.HESH || Type == AmmoType.HEAT;
        }

        public float GetEffectiveFuzeDelayS()
        {
            if (!HasFuze()) return 0f;
            if (FuzeDelayMs >= 0f) return FuzeDelayMs * 0.001f;
            if (Type == AmmoType.APHE)
                return Math.Max(0.00018f, (LengthMm * 0.001f * 0.68f) / Math.Max(220f, VelocityMS));
            if (Type == AmmoType.HESH)
                return 0.00028f;
            if (Type == AmmoType.HEAT)
                return 0.00002f;
            if (Type == AmmoType.HE)
                return Math.Max(0.00005f, (LengthMm * 0.001f * 0.30f) / Math.Max(200f, VelocityMS));
            return 0f;
        }

        public ShellSpec Clone()
        {
            ShellSpec c = (ShellSpec)MemberwiseClone();
            if (CustomCells != null)
            {
                c.CustomCells = (byte[])CustomCells.Clone();
            }
            return c;
        }
    }

    public static class ShellCatalog
    {
        private static readonly List<ShellSpec> _presets = new List<ShellSpec>();

        static ShellCatalog()
        {
            // 1. 120 mm DM53
            Add(new ShellSpec
            {
                Id = "apfsds_120_dm53",
                NameRu = "120 мм DM53 (ОБПС «Лом», Вольфрам)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 120f,
                CoreDiameterMm = 25f,
                CaliberMm = 120f,
                LengthMm = 745f,
                ActiveCoreLengthMm = 685f,
                MuzzleVelocityMs = 1750f,
                BallisticDragCoeff = 0.055f,
                MassKg = 5.00f,
                CoreMaterial = MaterialKind.Tungsten,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (кинетический)",
                FuzeHowItWorksRu = "Чистая кинетическая энергия и гидродинамическое давление (~18 ГПа): стержень раздвигает броню в стороны со скоростью звука в металле.",
                CompositionRu = "Стальной баллистический обтекатель (~60 мм) • Монолитный стержень 685 мм (Ø 25 мм) из сплава WSM-IV (ρ=17600 кг/м³) • Алюминиевое оперение + трассер.",
                PenetrationRhaRu = "~700–750 мм RHA (0°) • ~680 мм привед. RHA (60° на 2000 м)",
                DescriptionRu = "Штатный немецкий ОБПС для Rh-120 L/55 (Leopard 2A6): длинный вольфрамовый лом 685 мм (L/D≈27.4)."
            });

            // 2. 125 mm 3BM59
            Add(new ShellSpec
            {
                Id = "apfsds_125_du",
                NameRu = "125 мм 3БМ59 «Свинец-1» (ОБПС, Обедн. уран)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 125f,
                CoreDiameterMm = 22f,
                CaliberMm = 125f,
                LengthMm = 680f,
                ActiveCoreLengthMm = 640f,
                MuzzleVelocityMs = 1650f,
                BallisticDragCoeff = 0.060f,
                MassKg = 4.80f,
                CoreMaterial = MaterialKind.DepletedUranium,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (кинетический + пирофорность)",
                FuzeHowItWorksRu = "Обеднённый уран обладает низким порогом адиабатического сдвига: кромка стержня самозатачивается и воспламеняется за броней.",
                CompositionRu = "Стальной демпферный наконечник • Стержень 640 мм (Ø 22 мм) из сплава U-0.75Ti (ρ=18600 кг/м³) • Стабилизатор и трассер.",
                PenetrationRhaRu = "~740–830 мм RHA (0°) • ~410–460 мм (60° на 2000 м)",
                DescriptionRu = "Российский урановый ОБПС 125-мм пушки 2А46М-5: самозатачивается при пробитии и даёт пирофорную вспышку осколков."
            });

            // 3. 88 mm PzGr 39/43
            Add(new ShellSpec
            {
                Id = "aphe_88_pzgr39",
                NameRu = "88 мм PzGr 39/43 (KwK 43, Каморный APCBC)",
                Type = AmmoType.APHE,
                GunCaliberMm = 88f,
                CoreDiameterMm = 88f,
                CaliberMm = 88f,
                LengthMm = 390f,
                ActiveCoreLengthMm = 310f,
                MuzzleVelocityMs = 1000f,
                BallisticDragCoeff = 0.28f,
                MassKg = 10.16f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveD,
                ExplosiveMassKg = 0.059f,
                TntEquivalentKg = 0.065f,
                HasBallisticCap = true,
                HasArmorCap = true,
                HasTracer = true,
                FuzeDelayMs = 0.55f,
                FuseSensitivityMm = 15f,
                FuseDelayM = 0.90f,
                FuzeNameRu = "Bd.Z. 5127 (донный инерционный)",
                FuzeHowItWorksRu = "Баллистический обтекатель и мягкий макаровский колпачок нормализуют снаряд. Донный взрыватель взводится при >15 мм RHA и подрывает 59 г флегм. гексогена за бронёй.",
                CompositionRu = "Баллистический колпачок + мягкий бронебойный колпачок + корпус из хромомолибденовой стали + 59 г ВВ + донный Bd.Z. 5127.",
                PenetrationRhaRu = "~232 мм RHA (0° на 100 м) • ~185 мм (30° на 500 м)",
                DescriptionRu = "Каморный снаряд Королевского Тигра (8,8 cm KwK 43 L/71)."
            });

            // 4. 75 mm M72 AP-T
            Add(new ShellSpec
            {
                Id = "ap_75_solid",
                NameRu = "75 мм M72 AP-T (M4 Sherman M3, Сплошной AP)",
                Type = AmmoType.AP,
                GunCaliberMm = 75f,
                CoreDiameterMm = 75f,
                CaliberMm = 75f,
                LengthMm = 285f,
                ActiveCoreLengthMm = 285f,
                MuzzleVelocityMs = 619f,
                BallisticDragCoeff = 0.34f,
                MassKg = 6.32f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (сплошная болванка)",
                FuzeHowItWorksRu = "Монолитная закалённая стальная болванка без ВВ и без бронебойного колпачка.",
                CompositionRu = "Цельностальная термообработанная болванка + донный трассер.",
                PenetrationRhaRu = "~91 мм RHA (0° на 100 м) • ~73 мм (30° на 500 м)",
                DescriptionRu = "Сплошная бронебойная болванка 75-мм пушки M3 танка Sherman."
            });

            // 5. 125 mm 3BK18M HEAT-FS
            Add(new ShellSpec
            {
                Id = "heat_125_bk18",
                NameRu = "125 мм 3БК18М (Кумулятивный HEAT-FS)",
                Type = AmmoType.HEAT,
                GunCaliberMm = 125f,
                CoreDiameterMm = 115f,
                CaliberMm = 125f,
                LengthMm = 680f,
                ActiveCoreLengthMm = 320f,
                MuzzleVelocityMs = 905f,
                BallisticDragCoeff = 0.38f,
                MassKg = 19.0f,
                CoreMaterial = MaterialKind.Copper,
                BodyMaterial = MaterialKind.MildSteel,
                LinerMaterial = MaterialKind.Copper,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 1.64f,
                TntEquivalentKg = 2.45f,
                HasTracer = true,
                FuzeDelayMs = 0.02f,
                FuseSensitivityMm = 1f,
                FuseDelayM = 0.02f,
                FuzeNameRu = "В-15 (пьезоэлектрический мгновенный)",
                FuzeHowItWorksRu = "Пьезокристалл в носу генерирует импульс, взрывая 1.64 кг окфола и схлопывая медную воронку в струю (~8300 м/с).",
                CompositionRu = "Баллистическая игла-датчик + медная облицовка Ø 115 мм + 1.64 кг окфола + линза.",
                PenetrationRhaRu = "~550 мм RHA (не зависит от дистанции)",
                DescriptionRu = "Кумулятивный невращающийся снаряд 125-мм пушки Д-81ТМ."
            });

            // 6. 152 mm OF-540 HE-Frag
            Add(new ShellSpec
            {
                Id = "he_152_of540",
                NameRu = "152 мм ОФ-540 (Фугасный HE-Frag)",
                Type = AmmoType.HE,
                GunCaliberMm = 152.4f,
                CoreDiameterMm = 152.4f,
                CaliberMm = 152.4f,
                LengthMm = 706f,
                ActiveCoreLengthMm = 540f,
                MuzzleVelocityMs = 655f,
                BallisticDragCoeff = 0.36f,
                MassKg = 43.56f,
                CoreMaterial = MaterialKind.MildSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 6.25f,
                TntEquivalentKg = 6.50f,
                FuzeDelayMs = 0.06f,
                FuseSensitivityMm = 0f,
                FuseDelayM = 0.04f,
                FuzeNameRu = "РГМ-2 (головной ударный)",
                FuzeHowItWorksRu = "Детонирует при контакте с преградой, создавая фугасную ударную волну (6.25 кг ТНТ/тротила) и поле осколков корпуса.",
                CompositionRu = "Толстостенный стальной корпус 43.56 кг + 6.25 кг тротила + головной взрыватель РГМ-2.",
                PenetrationRhaRu = "~50–75 мм RHA фугасным проломом и отколом",
                DescriptionRu = "Тяжёлый осколочно-фугасный снаряд 152-мм гаубицы-пушки МЛ-20С (ИСУ-152)."
            });

            // 7. 30 mm 3UBR8 APDS
            Add(new ShellSpec
            {
                Id = "apds_30_autocannon",
                NameRu = "30 мм 3УБР8 «Кернер» (APDS, Автопушка)",
                Type = AmmoType.APDS,
                GunCaliberMm = 30f,
                CoreDiameterMm = 16f,
                CaliberMm = 30f,
                LengthMm = 125f,
                ActiveCoreLengthMm = 92f,
                MuzzleVelocityMs = 1120f,
                BallisticDragCoeff = 0.18f,
                MassKg = 0.222f,
                CoreMaterial = MaterialKind.TungstenCarbide,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                FuzeNameRu = "Без взрывателя (подкалиберный APDS)",
                FuzeHowItWorksRu = "Подкалиберный сердечник из твёрдого сплава пробивает лёгкую броню за счёт высокой скорости.",
                CompositionRu = "Алюминиево-стальной обтекатель + сердечник Ø 16 мм из карбида вольфрама.",
                PenetrationRhaRu = "~48 мм RHA (0° на 500 м) • ~25 мм (60° на 1000 м)",
                DescriptionRu = "Подкалиберный снаряд 30-мм автопушки 2А42 / 2А72."
            });

            // 8. 9x19 mm Parabellum FMJ
            Add(new ShellSpec
            {
                Id = "pistol_9mm",
                NameRu = "9×19 мм Parabellum FMJ (Свинец + Медь)",
                Type = AmmoType.AP,
                GunCaliberMm = 9.0f,
                CoreDiameterMm = 9.0f,
                CaliberMm = 9.0f,
                LengthMm = 16f,
                ActiveCoreLengthMm = 15f,
                MuzzleVelocityMs = 360f,
                BallisticDragCoeff = 0.24f,
                MassKg = 0.008f,
                CoreMaterial = MaterialKind.Lead,
                BodyMaterial = MaterialKind.Copper,
                FuzeNameRu = "Без взрывателя (оболочечная пуля)",
                FuzeHowItWorksRu = "Мягкий свинцовый сердечник в томпаковой оболочке расплющивается о бронесталь.",
                CompositionRu = "Свинцовый сердечник (8 г) + медная оболочка FMJ.",
                PenetrationRhaRu = "~2 мм конструкционной стали (отскакивает/плющится о танковую броню)",
                DescriptionRu = "Пистолетная пуля 9×19 мм для калибровочной проверки масштаба."
            });

            // 9. 76.2 mm BR-350B APHEBC
            Add(new ShellSpec
            {
                Id = "aphe_76_br350b",
                NameRu = "76,2 мм БР-350Б (Т-34-76, Каморный APHEBC)",
                Type = AmmoType.APHE,
                GunCaliberMm = 76.2f,
                CoreDiameterMm = 76.2f,
                CaliberMm = 76.2f,
                LengthMm = 278f,
                ActiveCoreLengthMm = 230f,
                MuzzleVelocityMs = 655f,
                BallisticDragCoeff = 0.31f,
                MassKg = 6.30f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveD,
                ExplosiveMassKg = 0.119f,
                TntEquivalentKg = 0.120f,
                HasBallisticCap = true,
                HasArmorCap = true,
                HasTracer = true,
                FuzeDelayMs = 1.35f,
                FuseSensitivityMm = 14f,
                FuseDelayM = 0.90f,
                FuzeNameRu = "МД-5 / МД-8 (донный инерционный)",
                FuzeHowItWorksRu = "При ударе о броню >14 мм RHA срабатывает инерционный взрыватель МД-8 с задержкой до подрыва 119 г ВВ внутри отсека.",
                CompositionRu = "Тупоголовый стальной корпус (локализация) + баллистический обтекатель + 119 г тротила/A-IX-2 + донный МД-8.",
                PenetrationRhaRu = "~74–82 мм RHA (0° на 100 м)",
                DescriptionRu = "Основной каморный снаряд танка Т-34-76 (пушка Ф-34)."
            });

            // 10. 380 mm Sturmtiger
            Add(new ShellSpec
            {
                Id = "he_380_sturmtiger",
                NameRu = "380 мм R.Sprgr. 4581 («Штурмтигр», Реактивный HE)",
                Type = AmmoType.HE,
                GunCaliberMm = 380f,
                CoreDiameterMm = 380f,
                CaliberMm = 380f,
                LengthMm = 1490f,
                ActiveCoreLengthMm = 1250f,
                MuzzleVelocityMs = 250f,
                BallisticDragCoeff = 0.42f,
                MassKg = 351f,
                CoreMaterial = MaterialKind.MildSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 125f,
                TntEquivalentKg = 165f,
                FuzeDelayMs = 1.15f,
                FuseSensitivityMm = 2f,
                FuseDelayM = 0.25f,
                FuzeNameRu = "Az.38 (ударно-замедленный)",
                FuzeHowItWorksRu = "При ударе подрывает 125 кг заряда, срывая бронеплиты и разрушая бетон.",
                CompositionRu = "Реактивная мина 351 кг • 125 кг мощного ВВ • Толстая носовая стенка корпуса.",
                PenetrationRhaRu = "Проламывает до 2500 мм бетона / срывает сварные швы танков",
                DescriptionRu = "Сверхтяжёлая реактивная фугасная мина Штурмтигра."
            });

            // 11. 800 mm Gustav APHE
            Add(new ShellSpec
            {
                Id = "aphe_800_gustav",
                NameRu = "800 мм G.Pz.Gr. («Шверер Густав», Бетонобойный APHE)",
                Type = AmmoType.APHE,
                GunCaliberMm = 800f,
                CoreDiameterMm = 800f,
                CaliberMm = 800f,
                LengthMm = 3600f,
                ActiveCoreLengthMm = 3100f,
                MuzzleVelocityMs = 720f,
                BallisticDragCoeff = 0.24f,
                MassKg = 7100f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveD,
                ExplosiveMassKg = 250f,
                TntEquivalentKg = 260f,
                HasBallisticCap = true,
                HasArmorCap = true,
                FuzeDelayMs = 2.85f,
                FuseSensitivityMm = 40f,
                FuseDelayM = 2.00f,
                FuzeNameRu = "Bd.Z. Дора (замедленный донный)",
                FuzeHowItWorksRu = "7.1-тонная бронебойно-бетонобойная болванка пробивает многометровый бетон/броню перед подрывом 250 кг заряда.",
                CompositionRu = "Корпус 7100 кг из кованой хромоникелевой стали + колпак + 250 кг заряда ВВ.",
                PenetrationRhaRu = "~1000 мм броневой стали или ~7000 мм железобетона",
                DescriptionRu = "Крупнейший артиллерийский снаряд в истории (800-мм ж/д пушка «Дора»)."
            });

            // 12. 800 mm Gustav HE
            Add(new ShellSpec
            {
                Id = "he_800_gustav_sprgr",
                NameRu = "800 мм Sprgr. L/4.5 («Шверер Густав», Фугасный HE)",
                Type = AmmoType.HE,
                GunCaliberMm = 800f,
                CoreDiameterMm = 800f,
                CaliberMm = 800f,
                LengthMm = 3500f,
                ActiveCoreLengthMm = 3200f,
                MuzzleVelocityMs = 820f,
                BallisticDragCoeff = 0.26f,
                MassKg = 4800f,
                CoreMaterial = MaterialKind.MildSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 700f,
                TntEquivalentKg = 750f,
                FuzeDelayMs = 1.65f,
                FuseSensitivityMm = 2f,
                FuseDelayM = 1.20f,
                FuzeNameRu = "Головной/донный ударный",
                FuzeHowItWorksRu = "Подрывает 700 кг ВВ при ударе о преграду.",
                CompositionRu = "Стальной корпус 4.8 т + 700 кг бризантного ВВ.",
                PenetrationRhaRu = "Образует кратер до 10 м в земле и сносит любые перекрытия",
                DescriptionRu = "Фугасный снаряд 800-мм сверхтяжёлого орудия «Дора»."
            });

            // 13. 120 mm M829A3
            Add(new ShellSpec
            {
                Id = "apfsds_120_m829a3",
                NameRu = "120 мм M829A3 (ОБПС «Super Sabot», Ст.+Уран)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 120f,
                CoreDiameterMm = 25f,
                CaliberMm = 120f,
                LengthMm = 770f,
                ActiveCoreLengthMm = 730f,
                MuzzleVelocityMs = 1555f,
                BallisticDragCoeff = 0.052f,
                MassKg = 7.00f,
                CoreMaterial = MaterialKind.DepletedUranium,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                SacrificialTipFrac = 0.13f,
                FuzeNameRu = "Без взрывателя (кинетический + жертвенный нос)",
                FuzeHowItWorksRu = "Передний 100-мм стальной жертвенный наконечник принимает срез пластин ДЗ, пропуская основной 630-мм урановый стержень.",
                CompositionRu = "Стальной жертвенный стержень 100 мм + основной 630-мм стержень Ø 25 мм из U-0.75Ti + 6-пёрый стабилизатор.",
                PenetrationRhaRu = "~700–760 мм RHA (0°) • уверенно преодолевает Контакт-5",
                DescriptionRu = "Американский анти-ДЗ ОБПС пушки M256 танка M1A2 Abrams."
            });

            // 14. 120 mm DM63
            Add(new ShellSpec
            {
                Id = "apfsds_120_dm63",
                NameRu = "120 мм DM63 (ОБПС L/55, Вольфрам SCDB)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 120f,
                CoreDiameterMm = 25f,
                CaliberMm = 120f,
                LengthMm = 745f,
                ActiveCoreLengthMm = 685f,
                MuzzleVelocityMs = 1720f,
                BallisticDragCoeff = 0.055f,
                MassKg = 5.00f,
                CoreMaterial = MaterialKind.Tungsten,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (кинетический)",
                FuzeHowItWorksRu = "Высокоплотный вольфрамовый стержень L/D≈27.4 со стабилизацией температуры пороха SCDB.",
                CompositionRu = "Стальной обтекатель • Стержень 685 мм (Ø 25 мм) WSM-IV • Алюминиевое оперение.",
                PenetrationRhaRu = "~690–740 мм RHA (0°)",
                DescriptionRu = "Модернизированный немецкий ОБПС DM63 (Leopard 2A6/2A7)."
            });

            // 15. 125 mm 3BM42 Mango
            Add(new ShellSpec
            {
                Id = "apfsds_125_3bm42",
                NameRu = "125 мм 3БМ42 «Манго» (ОБПС, Вольфрам)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 125f,
                CoreDiameterMm = 19f,
                CaliberMm = 125f,
                LengthMm = 574f,
                ActiveCoreLengthMm = 430f,
                MuzzleVelocityMs = 1700f,
                BallisticDragCoeff = 0.075f,
                MassKg = 4.85f,
                CoreMaterial = MaterialKind.Tungsten,
                BodyMaterial = MaterialKind.MildSteel,
                HasBallisticCap = true,
                HasTracer = true,
                IsSegmentedCore = true,
                FuzeNameRu = "Без взрывателя (двухсекционный сердечник)",
                FuzeHowItWorksRu = "Два последовательных вольфрамовых сердечника Ø 19 мм внутри стальной рубашки Ø 28 мм устойчивее к изгибу в NERA.",
                CompositionRu = "Стальная рубашка Ø 28 мм + два ВНЖ-сердечника (Ø 19 мм) + баллистический колпак + оперение.",
                PenetrationRhaRu = "~480–520 мм RHA (0°) • ~240–260 мм (60°)",
                DescriptionRu = "Массовый советский ОБПС 1986 года для пушек 2А46М (Т-72Б / Т-80У / Т-90)."
            });

            // 16. 125 mm 3BM69/70 Vacuum
            Add(new ShellSpec
            {
                Id = "apfsds_125_vacuum",
                NameRu = "125 мм 3БМ69/70 «Вакуум» (ОБПС 1980 м/с)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 125f,
                CoreDiameterMm = 24f,
                CaliberMm = 125f,
                LengthMm = 900f,
                ActiveCoreLengthMm = 840f,
                MuzzleVelocityMs = 1980f,
                BallisticDragCoeff = 0.050f,
                MassKg = 6.20f,
                CoreMaterial = MaterialKind.Tungsten,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (гиперзвуковой кинетический)",
                FuzeHowItWorksRu = "Сверхдлинный стержень (840 мм, L/D=35) на скорости 1980 м/с.",
                CompositionRu = "Обтекатель • Монолитный вольфрамовый стержень 840 мм (Ø 24 мм) • Оперение.",
                PenetrationRhaRu = "~900–960 мм RHA (0°)",
                DescriptionRu = "Перспективный 125-мм удлинённый ОБПС повышенного могущества для 2А82."
            });

            // 17. 130 mm Rheinmetall
            Add(new ShellSpec
            {
                Id = "apfsds_130_rh",
                NameRu = "130 мм Rheinmetall Future (ОБПС L/52, Вольфрам)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 130f,
                CoreDiameterMm = 30f,
                CaliberMm = 130f,
                LengthMm = 950f,
                ActiveCoreLengthMm = 880f,
                MuzzleVelocityMs = 1750f,
                BallisticDragCoeff = 0.048f,
                MassKg = 8.40f,
                CoreMaterial = MaterialKind.Tungsten,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (кинетический)",
                FuzeHowItWorksRu = "Масса 8.4 кг и диаметр 30 мм обеспечивают запас энергии ~12.8 МДж.",
                CompositionRu = "Стержень 880 мм (Ø 30 мм) WSM-V + стальной наконечник + оперение.",
                PenetrationRhaRu = "~950–1020 мм RHA (0°)",
                DescriptionRu = "Перспективный ОБПС 130-мм пушки Rheinmetall (Panther KF51)."
            });

            // 18. 140 mm ASCALON
            Add(new ShellSpec
            {
                Id = "apfsds_140_nato",
                NameRu = "140 мм XM964 / ASCALON (ОБПС НАТО, Уран)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 140f,
                CoreDiameterMm = 35f,
                CaliberMm = 140f,
                LengthMm = 920f,
                ActiveCoreLengthMm = 850f,
                MuzzleVelocityMs = 1750f,
                BallisticDragCoeff = 0.045f,
                MassKg = 10.50f,
                CoreMaterial = MaterialKind.DepletedUranium,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (кинетический + пирофорность)",
                FuzeHowItWorksRu = "Сверхтяжёлый урановый стержень Ø 35 мм с кинетической энергией ~16 МДж.",
                CompositionRu = "Монолитный стержень 850 мм (Ø 35 мм) из U-0.75Ti + оперение.",
                PenetrationRhaRu = "~1050–1150 мм RHA (0°)",
                DescriptionRu = "Сверхмощный перспективный ОБПС калибра 140 мм."
            });

            // 19. 105 mm M833
            Add(new ShellSpec
            {
                Id = "apfsds_105_m833",
                NameRu = "105 мм M833 (ОБПС M68 / L7, Обедн. уран)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 105f,
                CoreDiameterMm = 22f,
                CaliberMm = 105f,
                LengthMm = 450f,
                ActiveCoreLengthMm = 410f,
                MuzzleVelocityMs = 1494f,
                BallisticDragCoeff = 0.068f,
                MassKg = 3.70f,
                CoreMaterial = MaterialKind.DepletedUranium,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (кинетический)",
                FuzeHowItWorksRu = "Компактный урановый лом для нарезной 105-мм пушки M68/L7.",
                CompositionRu = "Урановый стержень 410 мм (Ø 22 мм) + обтекатель + оперение.",
                PenetrationRhaRu = "~420–450 мм RHA (0°)",
                DescriptionRu = "Американский 105-мм урановый ОБПС времён холодной войны."
            });

            // 20. 30 mm Mk258 Mod 1
            Add(new ShellSpec
            {
                Id = "apfsds_30_mk258",
                NameRu = "30 мм Mk258 Mod 1 (30×173 ОБПС, Вольфрам)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 30f,
                CoreDiameterMm = 11f,
                CaliberMm = 30f,
                LengthMm = 175f,
                ActiveCoreLengthMm = 155f,
                MuzzleVelocityMs = 1430f,
                BallisticDragCoeff = 0.095f,
                MassKg = 0.23f,
                CoreMaterial = MaterialKind.Tungsten,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (кинетический автопушки)",
                FuzeHowItWorksRu = "Миниатюрный БОПС 30-мм автопушки Bushmaster II пробивает лоб БМП/БТР.",
                CompositionRu = "Вольфрамовый стержень 155 мм (Ø 11 мм) + оперение.",
                PenetrationRhaRu = "~110–125 мм RHA (0° на 100 м)",
                DescriptionRu = "Современный оперенный подкалиберный снаряд 30-мм автопушки."
            });

            // 21. 105 mm L28A1 APDS
            Add(new ShellSpec
            {
                Id = "apds_105_l28a1",
                NameRu = "105 мм L28A1 APDS-T (Пушка L7, Карбид вольфр.)",
                Type = AmmoType.APDS,
                GunCaliberMm = 105f,
                CoreDiameterMm = 40f,
                CaliberMm = 105f,
                LengthMm = 265f,
                ActiveCoreLengthMm = 185f,
                MuzzleVelocityMs = 1478f,
                BallisticDragCoeff = 0.14f,
                MassKg = 4.03f,
                CoreMaterial = MaterialKind.TungstenCarbide,
                BodyMaterial = MaterialKind.MildSteel,
                HasBallisticCap = true,
                HasArmorCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (APDS, отделяющийся поддон)",
                FuzeHowItWorksRu = "Высокоскоростной сердечник из карбида вольфрама (Ø 40 мм) в стальном корпусе (Ø 56 мм).",
                CompositionRu = "Твердосплавный сердечник WC Ø 40 мм + стальной корпус + обтекатель.",
                PenetrationRhaRu = "~290–320 мм RHA (0° на 1000 м)",
                DescriptionRu = "Классический вращающийся подкалиберный снаряд 105-мм пушки L7."
            });

            // 22. 76.2 mm 17-pdr APDS
            Add(new ShellSpec
            {
                Id = "apds_17pdr_firefly",
                NameRu = "76,2 мм 17-pdr Mk.1T APDS (Карбид вольфрама)",
                Type = AmmoType.APDS,
                GunCaliberMm = 76.2f,
                CoreDiameterMm = 38f,
                CaliberMm = 76.2f,
                LengthMm = 195f,
                ActiveCoreLengthMm = 145f,
                MuzzleVelocityMs = 1204f,
                BallisticDragCoeff = 0.16f,
                MassKg = 3.46f,
                CoreMaterial = MaterialKind.TungstenCarbide,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (APDS)",
                FuzeHowItWorksRu = "Ранний британский подкалиберный снаряд с твердосплавным сердечником.",
                CompositionRu = "Сердечник WC Ø 38 мм + алюминиевый обтекатель.",
                PenetrationRhaRu = "~230–255 мм RHA (0° на 100 м)",
                DescriptionRu = "Знаменитый подкалиберный снаряд 17-фунтовой пушки Sherman Firefly."
            });

            // 23. 88 mm PzGr 40/43 APCR
            Add(new ShellSpec
            {
                Id = "apcr_88_pzgr40",
                NameRu = "88 мм PzGr 40/43 APCR (Карбид вольфрама)",
                Type = AmmoType.APCR,
                GunCaliberMm = 88f,
                CoreDiameterMm = 36f,
                CaliberMm = 88f,
                LengthMm = 270f,
                ActiveCoreLengthMm = 185f,
                MuzzleVelocityMs = 1130f,
                BallisticDragCoeff = 0.24f,
                MassKg = 7.30f,
                CoreMaterial = MaterialKind.TungstenCarbide,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (APCR катушечный)",
                FuzeHowItWorksRu = "Поддон не отделяется в полёте: при ударе лёгкий корпус сминается, а сверхтвёрдый сердечник WC Ø 36 мм концентрирует энергию.",
                CompositionRu = "Лёгкий корпус-катушка + сердечник из карбида вольфрама Ø 36 мм + баллистический колпак.",
                PenetrationRhaRu = "~275–300 мм RHA (0° на 100 м)",
                DescriptionRu = "Редкий подкалиберный катушечный снаряд Королевского Тигра."
            });

            // 24. 75 mm PzGr 40/42 APCR
            Add(new ShellSpec
            {
                Id = "apcr_75_pzgr40",
                NameRu = "75 мм PzGr 40/42 APCR (Panther, Карбид вольфр.)",
                Type = AmmoType.APCR,
                GunCaliberMm = 75f,
                CoreDiameterMm = 30f,
                CaliberMm = 75f,
                LengthMm = 215f,
                ActiveCoreLengthMm = 150f,
                MuzzleVelocityMs = 1120f,
                BallisticDragCoeff = 0.25f,
                MassKg = 4.75f,
                CoreMaterial = MaterialKind.TungstenCarbide,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (APCR катушечный)",
                FuzeHowItWorksRu = "Высокоскоростной твердосплавный сердечник WC Ø 30 мм внутри катушечного корпуса; чувствителен к углам >55°.",
                CompositionRu = "Алюминиево-стальной корпус-катушка + сердечник WC Ø 30 мм.",
                PenetrationRhaRu = "~225–240 мм RHA (0° на 100 м)",
                DescriptionRu = "Подкалиберный катушечный снаряд для пушки 7,5 cm KwK 42 танка Panther."
            });

            // 25. 25 mm M791 APDS-T
            Add(new ShellSpec
            {
                Id = "apds_25_m791",
                NameRu = "25 мм M791 APDS-T (M242 Bradley, Вольфрам)",
                Type = AmmoType.APDS,
                GunCaliberMm = 25f,
                CoreDiameterMm = 13f,
                CaliberMm = 25f,
                LengthMm = 98f,
                ActiveCoreLengthMm = 76f,
                MuzzleVelocityMs = 1345f,
                BallisticDragCoeff = 0.17f,
                MassKg = 0.134f,
                CoreMaterial = MaterialKind.Tungsten,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (APDS автопушки)",
                FuzeHowItWorksRu = "Вращающийся вольфрамовый сердечник Ø 13 мм на скорости 1345 м/с.",
                CompositionRu = "Вольфрамовый сердечник Ø 13 мм + алюминиевый обтекатель.",
                PenetrationRhaRu = "~55–65 мм RHA (0° на 100 м)",
                DescriptionRu = "Бронебойно-подкалиберный снаряд 25-мм пушки Bushmaster."
            });

            // 26. 85 mm BR-365 APHEBC
            Add(new ShellSpec
            {
                Id = "aphe_85_br365",
                NameRu = "85 мм БР-365 (Т-34-85, Каморный APHEBC)",
                Type = AmmoType.APHE,
                GunCaliberMm = 85f,
                CoreDiameterMm = 85f,
                CaliberMm = 85f,
                LengthMm = 350f,
                ActiveCoreLengthMm = 285f,
                MuzzleVelocityMs = 792f,
                BallisticDragCoeff = 0.29f,
                MassKg = 9.20f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveD,
                ExplosiveMassKg = 0.164f,
                TntEquivalentKg = 0.165f,
                HasBallisticCap = true,
                HasArmorCap = true,
                HasTracer = true,
                FuzeDelayMs = 1.15f,
                FuseSensitivityMm = 14f,
                FuseDelayM = 0.90f,
                FuzeNameRu = "МД-8 (донный инерционный)",
                FuzeHowItWorksRu = "Тупоголовая форма с баллистическим наконечником (локализация) + 164 г ВВ + взрыватель МД-8 (задержка 0.9 м).",
                CompositionRu = "Кованый стальной корпус 9.2 кг + баллистический колпак + 164 г тротила/A-IX-2 + донный МД-8.",
                PenetrationRhaRu = "~115–125 мм RHA (0° на 100 м) • ~100 мм (30°)",
                DescriptionRu = "Штатный каморный снаряд танка Т-34-85 (пушка Д-5Т / ЗиС-С-53)."
            });

            // 27. 122 mm BR-471B APHEBC
            Add(new ShellSpec
            {
                Id = "aphe_122_br471",
                NameRu = "122 мм БР-471Б (ИС-2 Д-25Т, Каморный APHEBC)",
                Type = AmmoType.APHE,
                GunCaliberMm = 122f,
                CoreDiameterMm = 122f,
                CaliberMm = 122f,
                LengthMm = 480f,
                ActiveCoreLengthMm = 390f,
                MuzzleVelocityMs = 781f,
                BallisticDragCoeff = 0.27f,
                MassKg = 25.00f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveD,
                ExplosiveMassKg = 0.245f,
                TntEquivalentKg = 0.250f,
                HasBallisticCap = true,
                HasArmorCap = true,
                HasTracer = true,
                FuzeDelayMs = 1.54f,
                FuseSensitivityMm = 19f,
                FuseDelayM = 1.20f,
                FuzeNameRu = "МД-8 (донный инерционный)",
                FuzeHowItWorksRu = "25-килограммовый тупоголовый снаряд с высокой кинетической энергией (7.6 МДж) и 245 г ВВ.",
                CompositionRu = "Стальной корпус 25 кг + баллистический обтекатель + 245 г ВВ + донный МД-8.",
                PenetrationRhaRu = "~160–175 мм RHA (0° на 100 м) • ~135 мм (30°)",
                DescriptionRu = "Мощный каморный снаряд тяжёлого танка ИС-2 (122-мм пушка Д-25Т)."
            });

            // 28. 100 mm BR-412D APCBC
            Add(new ShellSpec
            {
                Id = "aphe_100_br412d",
                NameRu = "100 мм БР-412Д (Т-55 Д-10Т, Каморный APCBC)",
                Type = AmmoType.APHE,
                GunCaliberMm = 100f,
                CoreDiameterMm = 100f,
                CaliberMm = 100f,
                LengthMm = 415f,
                ActiveCoreLengthMm = 335f,
                MuzzleVelocityMs = 887f,
                BallisticDragCoeff = 0.26f,
                MassKg = 15.88f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveD,
                ExplosiveMassKg = 0.063f,
                TntEquivalentKg = 0.075f,
                HasBallisticCap = true,
                HasArmorCap = true,
                HasTracer = true,
                FuzeDelayMs = 1.35f,
                FuseSensitivityMm = 19f,
                FuseDelayM = 1.20f,
                FuzeNameRu = "ДБР-2 / МД-8 (донный инерционный)",
                FuzeHowItWorksRu = "Остроголовый снаряд с бронебойным макаровским наконечником и баллистическим колпачком.",
                CompositionRu = "Стальной корпус 15.88 кг + бронебойный и баллистический наконечники + 63 г ВВ + донный взрыватель.",
                PenetrationRhaRu = "~235–245 мм RHA (0° на 100 м) • ~185 мм (30°)",
                DescriptionRu = "Послевоенный каморный снаряд 100-мм пушки Д-10Т танка Т-54/Т-55."
            });

            // 29. 88 mm PzGr 39 (Tiger I)
            Add(new ShellSpec
            {
                Id = "aphe_88_tiger1",
                NameRu = "88 мм PzGr 39 (Tiger I L/56, Каморный APCBC)",
                Type = AmmoType.APHE,
                GunCaliberMm = 88f,
                CoreDiameterMm = 88f,
                CaliberMm = 88f,
                LengthMm = 370f,
                ActiveCoreLengthMm = 295f,
                MuzzleVelocityMs = 773f,
                BallisticDragCoeff = 0.28f,
                MassKg = 10.20f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveD,
                ExplosiveMassKg = 0.059f,
                TntEquivalentKg = 0.065f,
                HasBallisticCap = true,
                HasArmorCap = true,
                HasTracer = true,
                FuzeDelayMs = 1.15f,
                FuseSensitivityMm = 15f,
                FuseDelayM = 0.90f,
                FuzeNameRu = "Bd.Z. 5127 (донный инерционный)",
                FuzeHowItWorksRu = "Классический немецкий каморный снаряд с мягким наконечником и баллистическим колпаком.",
                CompositionRu = "Стальной корпус 10.2 кг + колпачки APCBC + 59 г ВВ + донный Bd.Z. 5127.",
                PenetrationRhaRu = "~162 мм RHA (0° на 100 м) • ~130 мм (30°)",
                DescriptionRu = "Штатный каморный снаряд танка Tiger I (8,8 cm KwK 36 L/56)."
            });

            // 30. 75 mm PzGr 39/42 (Panther)
            Add(new ShellSpec
            {
                Id = "aphe_75_panther",
                NameRu = "75 мм PzGr 39/42 (Panther L/70, Каморный APCBC)",
                Type = AmmoType.APHE,
                GunCaliberMm = 75f,
                CoreDiameterMm = 75f,
                CaliberMm = 75f,
                LengthMm = 305f,
                ActiveCoreLengthMm = 245f,
                MuzzleVelocityMs = 935f,
                BallisticDragCoeff = 0.27f,
                MassKg = 6.80f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveD,
                ExplosiveMassKg = 0.018f,
                TntEquivalentKg = 0.022f,
                HasBallisticCap = true,
                HasArmorCap = true,
                HasTracer = true,
                FuzeDelayMs = 0.95f,
                FuseSensitivityMm = 14f,
                FuseDelayM = 0.90f,
                FuzeNameRu = "Bd.Z. 5103 (донный инерционный)",
                FuzeHowItWorksRu = "Высокоскоростной 75-мм APCBC снаряд с малым разрывным зарядом 18 г.",
                CompositionRu = "Стальной корпус 6.8 кг + колпачки APCBC + 18 г ВВ + донный Bd.Z. 5103.",
                PenetrationRhaRu = "~185–195 мм RHA (0° на 100 м) • ~148 мм (30°)",
                DescriptionRu = "Основной бронебойный снаряд танка Panther (7,5 cm KwK 42 L/70)."
            });

            // 31. 76.2 mm M62 APCBC-T
            Add(new ShellSpec
            {
                Id = "aphe_76_m62",
                NameRu = "76,2 мм M62 APCBC-T (M4A3 Sherman, Каморный)",
                Type = AmmoType.APHE,
                GunCaliberMm = 76.2f,
                CoreDiameterMm = 76.2f,
                CaliberMm = 76.2f,
                LengthMm = 310f,
                ActiveCoreLengthMm = 250f,
                MuzzleVelocityMs = 792f,
                BallisticDragCoeff = 0.29f,
                MassKg = 7.00f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveD,
                ExplosiveMassKg = 0.065f,
                TntEquivalentKg = 0.064f,
                HasBallisticCap = true,
                HasArmorCap = true,
                HasTracer = true,
                FuzeDelayMs = 1.30f,
                FuseSensitivityMm = 14f,
                FuseDelayM = 1.00f,
                FuzeNameRu = "M66A1 (донный инерционный)",
                FuzeHowItWorksRu = "Американский каморный APCBC с зарядом пикрата аммония (Explosive D).",
                CompositionRu = "Стальной корпус 7.0 кг + макаровский и баллистический колпачки + 65 г Explosive D.",
                PenetrationRhaRu = "~140–150 мм RHA (0° на 100 м)",
                DescriptionRu = "Штатный каморный снаряд танка M4A3 (76) W Sherman."
            });

            // 32. 120 mm L31A7 HESH
            Add(new ShellSpec
            {
                Id = "hesh_120_l31",
                NameRu = "120 мм L31A7 HESH (Challenger 2, Бронебойно-фуг.)",
                Type = AmmoType.HESH,
                GunCaliberMm = 120f,
                CoreDiameterMm = 120f,
                CaliberMm = 120f,
                LengthMm = 438f,
                ActiveCoreLengthMm = 360f,
                MuzzleVelocityMs = 670f,
                BallisticDragCoeff = 0.35f,
                MassKg = 17.10f,
                CoreMaterial = MaterialKind.ExplosiveCompB,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 4.10f,
                TntEquivalentKg = 5.45f,
                HasTracer = true,
                FuzeDelayMs = 0.28f,
                FuseSensitivityMm = 2f,
                FuseDelayM = 0.02f,
                FuzeNameRu = "L56 BD (донный взрыватель с задержкой ~0.28 мс)",
                FuzeHowItWorksRu = "Тонкий нос расплющивает 4.1 кг пластического ВВ (PE4) по броне, а донный взрыватель вызывает тыльный откол без пробития.",
                CompositionRu = "Тонкостенный сминаемый корпус + 4.1 кг пластита PE4 + донный L56.",
                PenetrationRhaRu = "Вызывает массивный тыльный откол за бронёй до ~150 мм RHA",
                DescriptionRu = "Британский бронебойно-фугасный снаряд HESH для нарезной пушки L30A1."
            });

            // 33. 120 mm M830 HEAT-MP-T
            Add(new ShellSpec
            {
                Id = "heat_120_m830",
                NameRu = "120 мм M830 HEAT-MP-T (Abrams, Кумулятивный)",
                Type = AmmoType.HEAT,
                GunCaliberMm = 120f,
                CoreDiameterMm = 114f,
                CaliberMm = 120f,
                LengthMm = 850f,
                ActiveCoreLengthMm = 340f,
                MuzzleVelocityMs = 1140f,
                BallisticDragCoeff = 0.36f,
                MassKg = 13.50f,
                CoreMaterial = MaterialKind.Copper,
                BodyMaterial = MaterialKind.MildSteel,
                LinerMaterial = MaterialKind.Copper,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 1.40f,
                TntEquivalentKg = 1.86f,
                HasTracer = true,
                FuzeDelayMs = 0.03f,
                FuseSensitivityMm = 1f,
                FuseDelayM = 0.02f,
                FuzeNameRu = "M764 (пьезоэлектрический)",
                FuzeHowItWorksRu = "Детонирует 1.4 кг Comp-B, формируя медную кумулятивную струю.",
                CompositionRu = "Носовой пьезодатчик + медная воронка Ø 114 мм + 1.4 кг Comp-B.",
                PenetrationRhaRu = "~480–520 мм RHA",
                DescriptionRu = "Многоцелевой кумулятивно-осколочный снаряд для M1A2 Abrams."
            });

            // 34. 105 mm M456A2 HEAT-T
            Add(new ShellSpec
            {
                Id = "heat_105_m456",
                NameRu = "105 мм M456A2 HEAT-T (L7 / M68, Кумулятивный)",
                Type = AmmoType.HEAT,
                GunCaliberMm = 105f,
                CoreDiameterMm = 98f,
                CaliberMm = 105f,
                LengthMm = 662f,
                ActiveCoreLengthMm = 300f,
                MuzzleVelocityMs = 1173f,
                BallisticDragCoeff = 0.37f,
                MassKg = 10.50f,
                CoreMaterial = MaterialKind.Copper,
                BodyMaterial = MaterialKind.MildSteel,
                LinerMaterial = MaterialKind.Copper,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 1.10f,
                TntEquivalentKg = 1.46f,
                HasTracer = true,
                FuzeDelayMs = 0.04f,
                FuseSensitivityMm = 1f,
                FuseDelayM = 0.02f,
                FuzeNameRu = "PIBD M509A1 (пьезоэлектрический)",
                FuzeHowItWorksRu = "Подрывает 1.1 кг Comp-B на фокусном расстоянии носовой иглы.",
                CompositionRu = "Медная кумулятивная воронка Ø 98 мм + 1.1 кг Comp-B.",
                PenetrationRhaRu = "~400 мм RHA",
                DescriptionRu = "Стандартный 105-мм кумулятивный снаряд пушки L7 / M68."
            });

            // 35. 93 mm PG-7VL
            Add(new ShellSpec
            {
                Id = "heat_rpg7_pg7vl",
                NameRu = "93 мм РПГ-7 ПГ-7ВЛ «Луч» (Кумулятивная)",
                Type = AmmoType.HEAT,
                GunCaliberMm = 93f,
                CoreDiameterMm = 90f,
                CaliberMm = 93f,
                LengthMm = 940f,
                ActiveCoreLengthMm = 135f,
                MuzzleVelocityMs = 294f,
                BallisticDragCoeff = 0.45f,
                MassKg = 2.60f,
                CoreMaterial = MaterialKind.Copper,
                BodyMaterial = MaterialKind.MildSteel,
                LinerMaterial = MaterialKind.Copper,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 0.73f,
                TntEquivalentKg = 1.09f,
                FuzeDelayMs = 0.05f,
                FuseSensitivityMm = 1f,
                FuseDelayM = 0.02f,
                FuzeNameRu = "ВП-7М (пьезоэлектрический)",
                FuzeHowItWorksRu = "Пьезодатчик в носовом обтекателе инициирует 730 г окфола.",
                CompositionRu = "Носовой обтекатель + медная воронка Ø 90 мм + 730 г окфола.",
                PenetrationRhaRu = "~500 мм RHA",
                DescriptionRu = "Модернизированная кумулятивная граната РПГ-7 калибра 93 мм."
            });

            // 36. 105 mm PG-29V Tandem
            Add(new ShellSpec
            {
                Id = "heat_rpg29_vampir",
                NameRu = "105 мм РПГ-29 ПГ-29В «Вампир» (Тандемный HEAT)",
                Type = AmmoType.HEAT,
                GunCaliberMm = 105f,
                CoreDiameterMm = 100f,
                CaliberMm = 105f,
                LengthMm = 1100f,
                ActiveCoreLengthMm = 450f,
                MuzzleVelocityMs = 280f,
                BallisticDragCoeff = 0.46f,
                MassKg = 6.20f,
                IsTandem = true,
                TandemPrecursorDelayMs = 0.35f,
                PrecursorExplosiveMassKg = 0.25f,
                PrecursorCaliberFrac = 0.62f,
                CoreMaterial = MaterialKind.Copper,
                BodyMaterial = MaterialKind.MildSteel,
                LinerMaterial = MaterialKind.Copper,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 1.80f,
                TntEquivalentKg = 2.70f,
                FuzeDelayMs = 0.03f,
                FuseSensitivityMm = 1f,
                FuseDelayM = 0.02f,
                FuzeNameRu = "Тандемный пьезоэлектрический (прекурсор + основной)",
                FuzeHowItWorksRu = "Предзаряд (Ø 64 мм, 250 г ВВ) инициирует ДЗ, а через 0.35 мс основной заряд (Ø 100 мм) бьёт по основной броне.",
                CompositionRu = "Предзаряд Ø 64 мм (0.25 кг) + экран-разделитель + основной заряд Ø 100 мм (1.80 кг).",
                PenetrationRhaRu = "~650–750 мм RHA за ДЗ",
                DescriptionRu = "Тяжёлая тандемная реактивная граната РПГ-29 «Вампир»."
            });

            // 37. 127 mm FGM-148 Javelin Tandem
            Add(new ShellSpec
            {
                Id = "heat_javelin_tandem",
                NameRu = "127 мм FGM-148 Javelin (Тандемный ПТУР)",
                Type = AmmoType.HEAT,
                GunCaliberMm = 127f,
                CoreDiameterMm = 122f,
                CaliberMm = 127f,
                LengthMm = 1100f,
                ActiveCoreLengthMm = 480f,
                MuzzleVelocityMs = 185f,
                BallisticDragCoeff = 0.44f,
                MassKg = 11.80f,
                IsTandem = true,
                TandemPrecursorDelayMs = 0.42f,
                PrecursorExplosiveMassKg = 0.40f,
                PrecursorCaliberFrac = 0.60f,
                CoreMaterial = MaterialKind.Copper,
                BodyMaterial = MaterialKind.Aluminum,
                LinerMaterial = MaterialKind.Copper,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 4.20f,
                TntEquivalentKg = 5.80f,
                FuzeDelayMs = 0.07f,
                FuseSensitivityMm = 1f,
                FuseDelayM = 0.02f,
                FuzeNameRu = "Тандемный электронный ESAF",
                FuzeHowItWorksRu = "Прекурсор (0.40 кг ВВ) снимает ДЗ, основной заряд (4.20 кг) с молибденово-медной облицовкой прожигает >750 мм RHA.",
                CompositionRu = "Предзаряд (0.40 кг) + преграда-экран + основная БЧ Ø 122 мм (4.20 кг).",
                PenetrationRhaRu = "~750–800 мм RHA за ДЗ",
                DescriptionRu = "Противотанковая управляемая ракета Javelin с тандемной БЧ."
            });

            // 38. 149 mm Panzerfaust 60
            Add(new ShellSpec
            {
                Id = "heat_panzerfaust60",
                NameRu = "149 мм Panzerfaust 60 (Надкалиберный HEAT)",
                Type = AmmoType.HEAT,
                GunCaliberMm = 149f,
                CoreDiameterMm = 115f,
                CaliberMm = 149f,
                LengthMm = 500f,
                ActiveCoreLengthMm = 260f,
                MuzzleVelocityMs = 145f,
                BallisticDragCoeff = 0.55f,
                MassKg = 3.00f,
                CoreMaterial = MaterialKind.MildSteel,
                BodyMaterial = MaterialKind.MildSteel,
                LinerMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 1.60f,
                TntEquivalentKg = 2.05f,
                FuzeDelayMs = 0.08f,
                FuseSensitivityMm = 1f,
                FuseDelayM = 0.02f,
                FuzeNameRu = "Ударный донный (мгновенный)",
                FuzeHowItWorksRu = "Надкалиберная БЧ со стальной воронкой и 1.6 кг смеси тротил/гексоген 50/50.",
                CompositionRu = "Стальная воронка Ø 115 мм + 1.6 кг ВВ.",
                PenetrationRhaRu = "~200 мм RHA",
                DescriptionRu = "Массовый немецкий ручной противотанковый гранатомёт конца ВМВ."
            });

            // 39. 105 mm M1 HE
            Add(new ShellSpec
            {
                Id = "he_105_artillery",
                NameRu = "105 мм M1 HE (Полевой гаубичный фугас)",
                Type = AmmoType.HE,
                GunCaliberMm = 105f,
                CoreDiameterMm = 105f,
                CaliberMm = 105f,
                LengthMm = 495f,
                ActiveCoreLengthMm = 400f,
                MuzzleVelocityMs = 472f,
                BallisticDragCoeff = 0.34f,
                MassKg = 14.97f,
                CoreMaterial = MaterialKind.MildSteel,
                BodyMaterial = MaterialKind.MildSteel,
                HasExplosiveCore = true,
                FillerMaterial = MaterialKind.ExplosiveCompB,
                ExplosiveMassKg = 2.18f,
                TntEquivalentKg = 2.60f,
                FuzeDelayMs = 0.14f,
                FuseSensitivityMm = 0f,
                FuseDelayM = 0.04f,
                FuzeNameRu = "M48 PD (головной ударный)",
                FuzeHowItWorksRu = "Детонирует при контакте, создавая ударную волну и осколки.",
                CompositionRu = "Стальной корпус 15 кг + 2.18 кг Comp-B / TNT.",
                PenetrationRhaRu = "~25–35 мм RHA фугасным воздействием",
                DescriptionRu = "Стандартный осколочно-фугасный снаряд 105-мм гаубицы M2A1 / M4 (105)."
            });

            // 40. 20 mm DM43 APCR
            Add(new ShellSpec
            {
                Id = "ap_20_autocannon",
                NameRu = "20 мм DM43 (20×139 мм APCR, Карбид вольфрама)",
                Type = AmmoType.APCR,
                GunCaliberMm = 20f,
                CoreDiameterMm = 12f,
                CaliberMm = 20f,
                LengthMm = 95f,
                ActiveCoreLengthMm = 68f,
                MuzzleVelocityMs = 1100f,
                BallisticDragCoeff = 0.22f,
                MassKg = 0.111f,
                CoreMaterial = MaterialKind.TungstenCarbide,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (подкалиберный APCR)",
                FuzeHowItWorksRu = "Твёрдый карбидный сердечник Ø 12 мм в лёгком корпусе.",
                CompositionRu = "Сердечник WC Ø 12 мм + лёгкий корпус + обтекатель.",
                PenetrationRhaRu = "~32–38 мм RHA (0° на 100 м)",
                DescriptionRu = "Бронебойно-подкалиберный снаряд 20-мм автопушки Rh 202."
            });

            // 41. 14.5 mm BS-41
            Add(new ShellSpec
            {
                Id = "ap_145_bs41",
                NameRu = "14,5 мм БС-41 (ПТРД / КПВТ, Карбид вольфрама)",
                Type = AmmoType.AP,
                GunCaliberMm = 14.9f,
                CoreDiameterMm = 10.9f,
                CaliberMm = 14.9f,
                LengthMm = 64f,
                ActiveCoreLengthMm = 51f,
                MuzzleVelocityMs = 1006f,
                BallisticDragCoeff = 0.48f,
                MassKg = 0.0644f,
                CoreMaterial = MaterialKind.TungstenCarbide,
                BodyMaterial = MaterialKind.Copper,
                HasTracer = false,
                FuzeNameRu = "Без взрывателя (пуля БС-41)",
                FuzeHowItWorksRu = "Металлокерамический сердечник WC Ø 10.9 мм в томпаковой рубашке.",
                CompositionRu = "Сердечник из карбида вольфрама (38 г) + зажигательный состав + томпаковая оболочка.",
                PenetrationRhaRu = "~32–36 мм RHA (0° на 100 м)",
                DescriptionRu = "Знаменитый противотанковый патрон 14,5×114 мм БС-41."
            });

            // 42. 12.7 mm .50 BMG M2 AP
            Add(new ShellSpec
            {
                Id = "ap_50_bmg",
                NameRu = "12,7 мм .50 BMG M2 AP (Сталь + Свинец + Медь)",
                Type = AmmoType.AP,
                GunCaliberMm = 12.95f,
                CoreDiameterMm = 9.5f,
                CaliberMm = 12.95f,
                LengthMm = 58.7f,
                ActiveCoreLengthMm = 47f,
                MuzzleVelocityMs = 887f,
                BallisticDragCoeff = 0.62f,
                MassKg = 0.0458f,
                CoreMaterial = MaterialKind.HighHardnessSteel,
                BodyMaterial = MaterialKind.Copper,
                FuzeNameRu = "Без взрывателя (пуля M2 AP)",
                FuzeHowItWorksRu = "Закалённый стальной сердечник (Ø 9.5 мм) внутри медной оболочки.",
                CompositionRu = "Стальной сердечник (HHA) + свинцовая рубашка + томпаковая оболочка.",
                PenetrationRhaRu = "~22–25 мм RHA (0° на 100 м)",
                DescriptionRu = "Тяжёлая бронебойная пуля крупнокалиберного пулемёта M2 Browning."
            });

            // 43. 115 mm Cast Iron Cannonball (Exotic)
            Add(new ShellSpec
            {
                Id = "exotic_cannonball",
                NameRu = "115 мм Чугунное ядро (12-фунтовая пушка)",
                Type = AmmoType.AP,
                GunCaliberMm = 115f,
                CoreDiameterMm = 115f,
                CaliberMm = 115f,
                LengthMm = 115f,
                ActiveCoreLengthMm = 115f,
                MuzzleVelocityMs = 439f,
                BallisticDragCoeff = 0.47f,
                MassKg = 5.40f,
                IsSphere = true,
                CoreMaterial = MaterialKind.CastIron,
                BodyMaterial = MaterialKind.CastIron,
                FuzeNameRu = "Без взрывателя (сферическое ядро)",
                FuzeHowItWorksRu = "Сфера из хрупкого серого чугуна; колется о твёрдую бронесталь.",
                CompositionRu = "Литой серый чугун Ø 115 мм, 5.4 кг.",
                PenetrationRhaRu = "Ломает дерево/кирпич, раскалывается о катаную броню",
                DescriptionRu = "Историческое пушечное ядро для проверки хрупкого разрушения сферы."
            });

            // 44. 30 mm Railgun Slug (Exotic)
            Add(new ShellSpec
            {
                Id = "exotic_railgun",
                NameRu = "30 мм Болванка Рельсотрона (Гиперзвук 2500 м/с)",
                Type = AmmoType.AP,
                GunCaliberMm = 30f,
                CoreDiameterMm = 30f,
                CaliberMm = 30f,
                LengthMm = 90f,
                ActiveCoreLengthMm = 90f,
                MuzzleVelocityMs = 2500f,
                BallisticDragCoeff = 0.25f,
                MassKg = 1.05f,
                CoreMaterial = MaterialKind.Tungsten,
                BodyMaterial = MaterialKind.Tungsten,
                HasBallisticCap = true,
                FuzeNameRu = "Без взрывателя (гиперзвук)",
                FuzeHowItWorksRu = "Чистая кинетическая энергия (3.28 МДж) на скорости 7.3 Маха.",
                CompositionRu = "Монолитный вольфрам (1.05 кг).",
                PenetrationRhaRu = "Гидродинамическое кратерообразование и сквозной пробой",
                DescriptionRu = "Экспериментальный гиперзвуковой ударник рельсотрона."
            });

            // 45. 40 mm Stone Meteorite (Exotic)
            Add(new ShellSpec
            {
                Id = "exotic_meteorite",
                NameRu = "40 мм Каменный метеорит (3500 м/с)",
                Type = AmmoType.AP,
                GunCaliberMm = 40f,
                CoreDiameterMm = 40f,
                CaliberMm = 40f,
                LengthMm = 40f,
                ActiveCoreLengthMm = 40f,
                MuzzleVelocityMs = 3500f,
                BallisticDragCoeff = 0.47f,
                MassKg = 0.08f,
                IsSphere = true,
                CoreMaterial = MaterialKind.Concrete,
                BodyMaterial = MaterialKind.Concrete,
                FuzeNameRu = "Без взрывателя (космический ударник)",
                FuzeHowItWorksRu = "Гиперзвуковой удар испаряет и разрушает хрупкое каменное тело на поверхности брони.",
                CompositionRu = "Силикатная порода Ø 40 мм (80 г).",
                PenetrationRhaRu = "Поверхностная эрозия и тепловой удар",
                DescriptionRu = "Тестовый гиперзвуковой сферический ударник из хрупкого материала."
            });

            // 46. 125 mm 3BM60 Svinets-2
            Add(new ShellSpec
            {
                Id = "apfsds_125_3bm60",
                NameRu = "125 мм 3БМ60 «Свинец-2» (ОБПС, Вольфрам)",
                Type = AmmoType.APFSDS,
                GunCaliberMm = 125f,
                CoreDiameterMm = 23f,
                CaliberMm = 125f,
                LengthMm = 680f,
                ActiveCoreLengthMm = 640f,
                MuzzleVelocityMs = 1650f,
                BallisticDragCoeff = 0.060f,
                MassKg = 4.60f,
                CoreMaterial = MaterialKind.Tungsten,
                BodyMaterial = MaterialKind.Aluminum,
                HasBallisticCap = true,
                HasTracer = true,
                FuzeNameRu = "Без взрывателя (кинетический)",
                FuzeHowItWorksRu = "Вольфрамовый моноблочный лом L/D≈27.8 высокой удельной энергии.",
                CompositionRu = "Стальной баллистический обтекатель • Стержень 640 мм (Ø 23 мм) из вольфрамового сплава • Оперение + трассер.",
                PenetrationRhaRu = "~650–700 мм RHA (0°) • ~350 мм (60° на 2000 м)",
                DescriptionRu = "Российский вольфрамовый ОБПС для пушки 2А46М-5 (Т-72Б3 / Т-80БВМ / Т-90М)."
            });
        }

        private static void Add(ShellSpec spec)
        {
            spec.SyncDerivedFields();
            _presets.Add(spec);
        }

        public static IList<ShellSpec> All
        {
            get { return _presets; }
        }

        public static ShellSpec GetClone(int index)
        {
            if (index < 0 || index >= _presets.Count) index = 0;
            return _presets[index].Clone();
        }

        public static ShellSpec FindCloneById(string id)
        {
            for (int i = 0; i < _presets.Count; i++)
            {
                if (string.Equals(_presets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    return _presets[i].Clone();
            }
            return _presets[0].Clone();
        }
    }
}
