using System;
using System.Collections.Generic;
using System.Drawing;

namespace Armorsan.Physics
{
    public enum MaterialPhase
    {
        Solid = 0,
        Liquid = 1,
        Granular = 2
    }

    public enum MaterialCategory
    {
        Empty = 0,
        ArmorMetal = 1,
        StructuralMetal = 2,
        BrittleCeramicOrConcrete = 3,
        PolymerOrComposite = 4,
        ExplosiveOrPropellant = 5,
        Fluid = 6,
        BioTissue = 7
    }

    public enum MaterialKind
    {
        Empty = 0,
        RhaSteel = 1,
        HighHardnessSteel = 2,
        CastArmor = 3,
        MildSteel = 4,
        Aluminum = 5,
        Titanium = 6,
        Copper = 7,
        Lead = 8,
        Tungsten = 9,
        DepletedUranium = 10,
        CeramicSiC = 11,
        Aramid = 12,
        Rubber = 13,
        EraExplosive = 14,
        ExplosiveCompB = 15,
        ExplosiveD = 16,
        Propellant = 17,
        Diesel = 18,
        HydraulicOil = 19,
        CrewArmor = 20,
        CrewFlesh = 21,
        CrewBone = 22,
        CrewOrgan = 23,
        Brass = 24,
        CastIron = 25,
        Glass = 26,
        Water = 27,
        Concrete = 28,
        TungstenCarbide = 29,
        Textolite = 30,
        NeraRubber = 31,
        NeraFlyerSteel = 32,
        EraLightExplosive = 33,
        EraHeavyExplosive = 34,
        T55ArmorSteel = 35
    }

    public sealed class MaterialSpec
    {
        public MaterialKind Kind;
        public MaterialCategory Category;
        public string Id;
        public string NameRu;
        public string ShortTag;
        public string CategoryRu;
        public MaterialPhase Phase;

        // Core continuum & mechanical properties
        public float Density;                 // kg/m^3
        public float YoungsModulusGPa;        // E (GPa) -> determines sound speed & elastic stiffness
        public float BrinellHardness;         // BHN (for metals / armor metals)
        public float StiffnessRel;            // Normalized elastic stiffness factor (E / 205 GPa)
        public float YieldStrengthMPa;        // Johnson-Cook A: plastic yield onset (MPa)
        public float YieldStressMPa;          // Alias synced with YieldStrengthMPa for solver
        public float TensileStressMPa;        // Ultimate tensile / fracture stress (MPa)
        public float CompStressMPa;           // Compressive crush strength (MPa)
        public float FractureStrainTension;   // Max plastic strain before tensile fracture
        public float FractureStrainShear;     // Max shear strain before adiabatic/shear fracture
        public float Ductility;               // Synced with FractureStrainTension
        public float Brittleness;             // 0..1: shatter / spall tendency
        public float Friction;
        public float Damping;

        // Thermodynamics & Johnson-Cook parameters
        public float SpecificHeatJPerKgK;     // c_p (J/(kg*K))
        public float SpecificHeat;            // Synced with SpecificHeatJPerKgK
        public float ThermalConductivity;     // W/(m*K)
        public float MeltingTempK;            // T_melt (K)
        public float MeltingPointK;           // Synced with MeltingTempK
        public float LatentHeatFusionJPerKg;  // L_fusion (J/kg) for enthalpy-based melting

        // Literature Shock EOS (Us = C0 + S*up) & Johnson-Cook Constitutive Flow
        public float HugoniotC0 = 3500f;
        public float HugoniotS = 1.40f;
        public float HardeningCoeffMPa;       // Johnson-Cook B (MPa)
        public float HardeningExp = 0.24f;    // Johnson-Cook n
        public float StrainRateCoeff = 0.012f;// Johnson-Cook C
        public float ThermalSofteningExp = 1.00f; // Johnson-Cook m
        public float JcHardBOverA = 0.45f;    // Synced B/A
        public float JcHardN = 0.24f;         // Synced n
        public float JcRateC = 0.012f;        // Synced C
        public float JcThermM = 1.00f;        // Synced m

        public bool IsFlammable;
        public float IgnitionTempK;
        public float BurnEnergyJPerKg;

        public bool IsExplosive;
        public bool IsEraExplosive;
        public bool IsHeavyEra;
        public float DetonationEnergyJPerKg;
        public float ShockTriggerMS;          // Impact speed needed to detonate
        public float TempTriggerK;            // Heat trigger

        public bool IsModuleCrew;
        public bool IsModuleAmmo;
        public bool IsModuleFuel;
        public bool IsModuleEngine;

        public Color BaseColor;
        public string DescriptionRu;

        internal void SyncDerivedFields()
        {
            if (YoungsModulusGPa > 0f && StiffnessRel <= 0f)
                StiffnessRel = YoungsModulusGPa / 205f;
            if (YieldStrengthMPa > 0f)
                YieldStressMPa = YieldStrengthMPa;
            else if (YieldStressMPa > 0f)
                YieldStrengthMPa = YieldStressMPa;

            if (SpecificHeatJPerKgK > 0f)
                SpecificHeat = SpecificHeatJPerKgK;
            else if (SpecificHeat > 0f)
                SpecificHeatJPerKgK = SpecificHeat;

            if (MeltingTempK > 0f)
                MeltingPointK = MeltingTempK;
            else if (MeltingPointK > 0f)
                MeltingTempK = MeltingPointK;

            if (FractureStrainTension > 0f)
                Ductility = FractureStrainTension;
            else if (Ductility > 0f)
                FractureStrainTension = Ductility;

            if (HardeningExp > 0f) JcHardN = HardeningExp;
            if (StrainRateCoeff > 0f) JcRateC = StrainRateCoeff;
            if (ThermalSofteningExp > 0f) JcThermM = ThermalSofteningExp;
            if (HardeningCoeffMPa > 0f && YieldStrengthMPa > 0f)
                JcHardBOverA = HardeningCoeffMPa / YieldStrengthMPa;
        }
    }

    public static class MaterialCatalog
    {
        private static readonly MaterialSpec[] _byId = new MaterialSpec[64];
        private static readonly List<MaterialSpec> _editable = new List<MaterialSpec>();
        private static readonly List<MaterialSpec> _all = new List<MaterialSpec>();

        static MaterialCatalog()
        {
            Register(new MaterialSpec
            {
                Kind = MaterialKind.Empty, Category = MaterialCategory.Empty, Id = "empty", NameRu = "Пусто (Ластик)", ShortTag = "---", CategoryRu = "Инструменты",
                Phase = MaterialPhase.Solid, Density = 1f, BaseColor = Color.FromArgb(11, 14, 19),
                DescriptionRu = "Стирает ячейки на чертеже."
            }, false);

            // --- ARMOR & STRUCTURAL METALS ---
            Register(new MaterialSpec
            {
                Kind = MaterialKind.RhaSteel, Category = MaterialCategory.ArmorMetal, Id = "rha", NameRu = "Катаная сталь (RHA, ~300 HB)", ShortTag = "RHA", CategoryRu = "Броня и металлы",
                Phase = MaterialPhase.Solid, Density = 7850f, YoungsModulusGPa = 205f, BrinellHardness = 300f, StiffnessRel = 1.00f,
                YieldStrengthMPa = 950f, HardeningCoeffMPa = 510f, HardeningExp = 0.26f, StrainRateCoeff = 0.014f, ThermalSofteningExp = 1.03f,
                TensileStressMPa = 1120f, CompStressMPa = 2900f, FractureStrainTension = 0.14f, FractureStrainShear = 0.36f, Brittleness = 0.24f,
                Friction = 0.34f, Damping = 0.05f, SpecificHeatJPerKgK = 470f, ThermalConductivity = 42f, MeltingTempK = 1800f, LatentHeatFusionJPerKg = 270000f,
                HugoniotC0 = 4580f, HugoniotS = 1.49f,
                BaseColor = Color.FromArgb(104, 114, 130),
                DescriptionRu = "Эталонная катаная броня MIL-A-12560 (E=205 ГПа, ~300 HB, σт=950 МПа, ρ=7850 кг/м³)."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.T55ArmorSteel, Category = MaterialCategory.ArmorMetal, Id = "t55_rha", NameRu = "Катаная броня Т-55 (~345 HB)", ShortTag = "T55", CategoryRu = "Броня и металлы",
                Phase = MaterialPhase.Solid, Density = 7850f, YoungsModulusGPa = 225f, BrinellHardness = 345f, StiffnessRel = 1.098f,
                YieldStrengthMPa = 1130f, HardeningCoeffMPa = 610f, HardeningExp = 0.25f, StrainRateCoeff = 0.014f, ThermalSofteningExp = 1.02f,
                TensileStressMPa = 1320f, CompStressMPa = 3400f, FractureStrainTension = 0.13f, FractureStrainShear = 0.34f, Brittleness = 0.28f,
                Friction = 0.35f, Damping = 0.05f, SpecificHeatJPerKgK = 470f, ThermalConductivity = 42f, MeltingTempK = 1800f, LatentHeatFusionJPerKg = 270000f,
                HugoniotC0 = 4620f, HugoniotS = 1.49f,
                BaseColor = Color.FromArgb(100, 112, 126),
                DescriptionRu = "Советская катаная бронесталь повышенной твёрдости для корпуса Т-55 (E=225 ГПа, ~345 HB, σт=1130 МПа)."
            }, false);

            Register(new MaterialSpec
            {
                Kind = MaterialKind.HighHardnessSteel, Category = MaterialCategory.ArmorMetal, Id = "hha", NameRu = "Высокотвёрдая сталь (HHA, ~480 HB)", ShortTag = "HHA", CategoryRu = "Броня и металлы",
                Phase = MaterialPhase.Solid, Density = 7850f, YoungsModulusGPa = 210f, BrinellHardness = 480f, StiffnessRel = 1.024f,
                YieldStrengthMPa = 1480f, HardeningCoeffMPa = 580f, HardeningExp = 0.22f, StrainRateCoeff = 0.012f, ThermalSofteningExp = 0.96f,
                TensileStressMPa = 1660f, CompStressMPa = 3950f, FractureStrainTension = 0.06f, FractureStrainShear = 0.14f, Brittleness = 0.65f,
                Friction = 0.28f, Damping = 0.04f, SpecificHeatJPerKgK = 470f, ThermalConductivity = 35f, MeltingTempK = 1800f, LatentHeatFusionJPerKg = 270000f,
                HugoniotC0 = 4580f, HugoniotS = 1.49f,
                BaseColor = Color.FromArgb(74, 88, 116),
                DescriptionRu = "Закалённая высокотвёрдая сталь (E=210 ГПа, ~480 HB, σт=1480 МПа, ρ=7850 кг/м³). При перегрузке даёт откол."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.CastArmor, Category = MaterialCategory.ArmorMetal, Id = "cast", NameRu = "Литая броня (Башня, ~260 HB)", ShortTag = "CAST", CategoryRu = "Броня и металлы",
                Phase = MaterialPhase.Solid, Density = 7830f, YoungsModulusGPa = 198f, BrinellHardness = 260f, StiffnessRel = 0.966f,
                YieldStrengthMPa = 650f, HardeningCoeffMPa = 720f, HardeningExp = 0.24f, StrainRateCoeff = 0.014f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 920f, CompStressMPa = 2000f, FractureStrainTension = 0.22f, FractureStrainShear = 0.45f, Brittleness = 0.18f,
                Friction = 0.38f, Damping = 0.05f, SpecificHeatJPerKgK = 470f, ThermalConductivity = 40f, MeltingTempK = 1800f, LatentHeatFusionJPerKg = 270000f,
                HugoniotC0 = 4520f, HugoniotS = 1.49f,
                BaseColor = Color.FromArgb(112, 126, 118),
                DescriptionRu = "Литая башенная и корпусная сталь (E=198 ГПа, ~260 HB, σт=780 МПа, ρ=7830 кг/м³). Пластичная, но склонна к локальным трещинам при перегрузке."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.MildSteel, Category = MaterialCategory.StructuralMetal, Id = "mild", NameRu = "Конструкционная сталь", ShortTag = "ST", CategoryRu = "Броня и металлы",
                Phase = MaterialPhase.Solid, Density = 7850f, YoungsModulusGPa = 200f, BrinellHardness = 125f, StiffnessRel = 0.976f,
                YieldStrengthMPa = 280f, HardeningCoeffMPa = 320f, HardeningExp = 0.36f, StrainRateCoeff = 0.022f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 430f, CompStressMPa = 1200f, FractureStrainTension = 0.25f, FractureStrainShear = 0.50f, Brittleness = 0.16f,
                Friction = 0.38f, Damping = 0.06f, SpecificHeatJPerKgK = 470f, ThermalConductivity = 50f, MeltingTempK = 1811f, LatentHeatFusionJPerKg = 270000f,
                HugoniotC0 = 4560f, HugoniotS = 1.49f,
                IsModuleEngine = true,
                BaseColor = Color.FromArgb(132, 144, 154),
                DescriptionRu = "Конструкционная сталь каркаса, переборок и баков (E=200 ГПа, ~125 HB, ρ=7850 кг/м³)."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Aluminum, Category = MaterialCategory.ArmorMetal, Id = "al", NameRu = "Алюминий 5083 (Броня)", ShortTag = "AL", CategoryRu = "Броня и металлы",
                Phase = MaterialPhase.Solid, Density = 2660f, YoungsModulusGPa = 70.3f, BrinellHardness = 80f, StiffnessRel = 0.343f,
                YieldStrengthMPa = 235f, HardeningCoeffMPa = 195f, HardeningExp = 0.34f, StrainRateCoeff = 0.015f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 315f, CompStressMPa = 880f, FractureStrainTension = 0.16f, FractureStrainShear = 0.28f, Brittleness = 0.20f,
                Friction = 0.32f, Damping = 0.06f, SpecificHeatJPerKgK = 900f, ThermalConductivity = 120f, MeltingTempK = 933f, LatentHeatFusionJPerKg = 397000f,
                HugoniotC0 = 5350f, HugoniotS = 1.34f,
                BaseColor = Color.FromArgb(182, 192, 208),
                DescriptionRu = "Лёгкая алюминиевая броня 5083 БТР/БМП и блока двигателя (E=70.3 ГПа, ~80 HB, ρ=2660 кг/м³)."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Titanium, Category = MaterialCategory.ArmorMetal, Id = "ti", NameRu = "Титан Ti-6Al-4V", ShortTag = "TI", CategoryRu = "Броня и металлы",
                Phase = MaterialPhase.Solid, Density = 4430f, YoungsModulusGPa = 113.8f, BrinellHardness = 334f, StiffnessRel = 0.555f,
                YieldStrengthMPa = 880f, HardeningCoeffMPa = 1098f, HardeningExp = 0.28f, StrainRateCoeff = 0.018f, ThermalSofteningExp = 0.92f,
                TensileStressMPa = 950f, CompStressMPa = 2800f, FractureStrainTension = 0.12f, FractureStrainShear = 0.24f, Brittleness = 0.26f,
                Friction = 0.34f, Damping = 0.05f, SpecificHeatJPerKgK = 526f, ThermalConductivity = 12f, MeltingTempK = 1933f, LatentHeatFusionJPerKg = 295000f,
                HugoniotC0 = 5130f, HugoniotS = 1.03f,
                BaseColor = Color.FromArgb(156, 152, 146),
                DescriptionRu = "Лёгкий и жаропрочный титановый сплав (E=113.8 ГПа, ~334 HB, ρ=4430 кг/м³)."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Copper, Category = MaterialCategory.StructuralMetal, Id = "cu", NameRu = "Медь (Воронка HEAT / Радиатор)", ShortTag = "CU", CategoryRu = "Броня и металлы",
                Phase = MaterialPhase.Solid, Density = 8960f, YoungsModulusGPa = 117f, BrinellHardness = 45f, StiffnessRel = 0.571f,
                YieldStrengthMPa = 90f, HardeningCoeffMPa = 292f, HardeningExp = 0.31f, StrainRateCoeff = 0.025f, ThermalSofteningExp = 1.09f,
                TensileStressMPa = 240f, CompStressMPa = 650f, FractureStrainTension = 0.65f, FractureStrainShear = 0.85f, Brittleness = 0.04f,
                Friction = 0.30f, Damping = 0.08f, SpecificHeatJPerKgK = 385f, ThermalConductivity = 400f, MeltingTempK = 1358f, LatentHeatFusionJPerKg = 209000f,
                HugoniotC0 = 3940f, HugoniotS = 1.49f,
                BaseColor = Color.FromArgb(204, 128, 62),
                DescriptionRu = "Пластичный плотный металл (E=117 ГПа, ~45 HB). Формирует кумулятивную струю и трубы радиатора."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Brass, Category = MaterialCategory.StructuralMetal, Id = "brass", NameRu = "Латунь (Гильзы БК)", ShortTag = "BR", CategoryRu = "Броня и металлы",
                Phase = MaterialPhase.Solid, Density = 8500f, YoungsModulusGPa = 105f, BrinellHardness = 90f, StiffnessRel = 0.512f,
                YieldStrengthMPa = 200f, HardeningCoeffMPa = 360f, HardeningExp = 0.34f, StrainRateCoeff = 0.018f, ThermalSofteningExp = 1.05f,
                TensileStressMPa = 380f, CompStressMPa = 950f, FractureStrainTension = 0.35f, FractureStrainShear = 0.55f, Brittleness = 0.10f,
                Friction = 0.28f, Damping = 0.06f, SpecificHeatJPerKgK = 380f, ThermalConductivity = 110f, MeltingTempK = 1200f, LatentHeatFusionJPerKg = 168000f,
                HugoniotC0 = 3730f, HugoniotS = 1.43f,
                BaseColor = Color.FromArgb(196, 178, 66),
                DescriptionRu = "Гильзовая латунь для боеукладки и донных взрывателей (E=105 ГПа, ~90 HB)."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Lead, Category = MaterialCategory.StructuralMetal, Id = "lead", NameRu = "Свинец", ShortTag = "PB", CategoryRu = "Броня и металлы",
                Phase = MaterialPhase.Solid, Density = 11340f, YoungsModulusGPa = 16f, BrinellHardness = 5f, StiffnessRel = 0.078f,
                YieldStrengthMPa = 18f, HardeningCoeffMPa = 18f, HardeningExp = 0.40f, StrainRateCoeff = 0.030f, ThermalSofteningExp = 0.90f,
                TensileStressMPa = 30f, CompStressMPa = 110f, FractureStrainTension = 0.75f, FractureStrainShear = 0.95f, Brittleness = 0.02f,
                Friction = 0.35f, Damping = 0.16f, SpecificHeatJPerKgK = 128f, ThermalConductivity = 35f, MeltingTempK = 600f, LatentHeatFusionJPerKg = 23000f,
                HugoniotC0 = 2050f, HugoniotS = 1.46f,
                BaseColor = Color.FromArgb(128, 114, 142),
                DescriptionRu = "Мягкий тяжёлый металл (E=16 ГПа, ~5 HB): сильно плющится при ударе."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Tungsten, Category = MaterialCategory.ArmorMetal, Id = "w", NameRu = "Вольфрам ВНЖ (Сердечник ОБПС)", ShortTag = "W", CategoryRu = "Сердечники",
                Phase = MaterialPhase.Solid, Density = 17600f, YoungsModulusGPa = 345f, BrinellHardness = 380f, StiffnessRel = 1.683f,
                YieldStrengthMPa = 1220f, HardeningCoeffMPa = 340f, HardeningExp = 0.16f, StrainRateCoeff = 0.016f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 1380f, CompStressMPa = 3900f, FractureStrainTension = 0.14f, FractureStrainShear = 0.32f, Brittleness = 0.22f,
                Friction = 0.20f, Damping = 0.02f, SpecificHeatJPerKgK = 134f, ThermalConductivity = 100f, MeltingTempK = 1750f, LatentHeatFusionJPerKg = 192000f,
                HugoniotC0 = 4030f, HugoniotS = 1.24f,
                BaseColor = Color.FromArgb(88, 92, 102),
                DescriptionRu = "Спечённый тяжёлый вольфрамовый сплав W-Ni-Fe (E=345 ГПа, ~380 HB, ρ=17600 кг/м³) для подкалиберных ломов."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.DepletedUranium, Category = MaterialCategory.ArmorMetal, Id = "du", NameRu = "Обеднённый уран U-0.75Ti (DU)", ShortTag = "DU", CategoryRu = "Сердечники",
                Phase = MaterialPhase.Solid, Density = 18600f, YoungsModulusGPa = 175f, BrinellHardness = 360f, StiffnessRel = 0.854f,
                YieldStrengthMPa = 1180f, HardeningCoeffMPa = 430f, HardeningExp = 0.20f, StrainRateCoeff = 0.018f, ThermalSofteningExp = 0.78f,
                TensileStressMPa = 1420f, CompStressMPa = 3800f, FractureStrainTension = 0.16f, FractureStrainShear = 0.22f, Brittleness = 0.20f,
                Friction = 0.18f, Damping = 0.03f, SpecificHeatJPerKgK = 116f, ThermalConductivity = 27f, MeltingTempK = 1405f, LatentHeatFusionJPerKg = 38000f,
                HugoniotC0 = 2490f, HugoniotS = 1.50f,
                IsFlammable = true, IgnitionTempK = 950f, BurnEnergyJPerKg = 4500000f,
                BaseColor = Color.FromArgb(72, 90, 62),
                DescriptionRu = "Сверхплотный самозатачивающийся урановый сердечник (E=175 ГПа, ~360 HB, ρ=18600 кг/м³), пирофорен за бронёй."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.TungstenCarbide, Category = MaterialCategory.ArmorMetal, Id = "wc", NameRu = "Карбид вольфрама WC (БС / APCR)", ShortTag = "WC", CategoryRu = "Сердечники",
                Phase = MaterialPhase.Solid, Density = 15200f, YoungsModulusGPa = 600f, BrinellHardness = 1500f, StiffnessRel = 2.00f,
                YieldStrengthMPa = 2250f, HardeningCoeffMPa = 320f, HardeningExp = 0.12f, StrainRateCoeff = 0.010f, ThermalSofteningExp = 1.05f,
                TensileStressMPa = 1450f, CompStressMPa = 5200f, FractureStrainTension = 0.022f, FractureStrainShear = 0.045f, Brittleness = 0.78f,
                Friction = 0.24f, Damping = 0.02f, SpecificHeatJPerKgK = 180f, ThermalConductivity = 85f, MeltingTempK = 3140f, LatentHeatFusionJPerKg = 180000f,
                HugoniotC0 = 4920f, HugoniotS = 1.18f,
                BaseColor = Color.FromArgb(118, 122, 134),
                DescriptionRu = "Сверхтвёрдый металлокерамический сердечник («победит», E=600 ГПа, ρ=15200 кг/м³) для APCR/APDS и БС-41. Не мнётся, но колется при рикошете."
            });

            // --- BRITTLE CERAMICS, CONCRETE, GLASS, CAST IRON ---
            Register(new MaterialSpec
            {
                Kind = MaterialKind.CeramicSiC, Category = MaterialCategory.BrittleCeramicOrConcrete, Id = "sic", NameRu = "Керамика (Карбид кремния SiC)", ShortTag = "SiC", CategoryRu = "Композиты",
                Phase = MaterialPhase.Solid, Density = 3150f, YoungsModulusGPa = 410f, BrinellHardness = 0f, StiffnessRel = 2.00f,
                YieldStrengthMPa = 2400f, HardeningCoeffMPa = 120f, HardeningExp = 0.10f, StrainRateCoeff = 0.005f, ThermalSofteningExp = 1.20f,
                TensileStressMPa = 480f, CompStressMPa = 3900f, FractureStrainTension = 0.012f, FractureStrainShear = 0.025f, Brittleness = 0.96f,
                Friction = 0.45f, Damping = 0.02f, SpecificHeatJPerKgK = 750f, ThermalConductivity = 90f, MeltingTempK = 3000f,
                HugoniotC0 = 8000f, HugoniotS = 1.15f,
                BaseColor = Color.FromArgb(62, 68, 78),
                DescriptionRu = "Сверхтвёрдая хрупкая бронекерамика (E=410 ГПа, ρ=3150 кг/м³). Разрушает сердечник, но крошится."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.CastIron, Category = MaterialCategory.BrittleCeramicOrConcrete, Id = "cast_iron", NameRu = "Серый чугун (Блок двигателя)", ShortTag = "IRON", CategoryRu = "Металлы",
                Phase = MaterialPhase.Solid, Density = 7200f, YoungsModulusGPa = 110f, BrinellHardness = 200f, StiffnessRel = 0.537f,
                YieldStrengthMPa = 240f, HardeningCoeffMPa = 140f, HardeningExp = 0.18f, StrainRateCoeff = 0.012f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 290f, CompStressMPa = 720f, FractureStrainTension = 0.03f, FractureStrainShear = 0.06f, Brittleness = 0.85f,
                Friction = 0.35f, Damping = 0.08f, SpecificHeatJPerKgK = 500f, ThermalConductivity = 50f, MeltingTempK = 1480f, LatentHeatFusionJPerKg = 138000f,
                HugoniotC0 = 3650f, HugoniotS = 1.40f,
                IsModuleEngine = true,
                BaseColor = Color.FromArgb(68, 74, 84),
                DescriptionRu = "Хрупкий серый чугун блока цилиндров ДВС (E=110 ГПа, ~200 HB, ρ=7200 кг/м³)."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Glass, Category = MaterialCategory.BrittleCeramicOrConcrete, Id = "glass", NameRu = "Бронестекло / Призма перископа", ShortTag = "GLS", CategoryRu = "Композиты",
                Phase = MaterialPhase.Solid, Density = 2500f, YoungsModulusGPa = 70f, BrinellHardness = 0f, StiffnessRel = 0.341f,
                YieldStrengthMPa = 150f, HardeningCoeffMPa = 20f, HardeningExp = 0.10f, StrainRateCoeff = 0.005f, ThermalSofteningExp = 1.10f,
                TensileStressMPa = 160f, CompStressMPa = 800f, FractureStrainTension = 0.01f, FractureStrainShear = 0.02f, Brittleness = 0.96f,
                Friction = 0.25f, Damping = 0.05f, SpecificHeatJPerKgK = 840f, ThermalConductivity = 1.1f, MeltingTempK = 1600f,
                HugoniotC0 = 4500f, HugoniotS = 1.30f,
                BaseColor = Color.FromArgb(118, 206, 232),
                DescriptionRu = "Оптическая призма триплексов наблюдения (E=70 ГПа, ρ=2500 кг/м³)."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Concrete, Category = MaterialCategory.BrittleCeramicOrConcrete, Id = "concrete", NameRu = "Железобетон (Бункер)", ShortTag = "CONC", CategoryRu = "Преграды",
                Phase = MaterialPhase.Solid, Density = 2400f, YoungsModulusGPa = 30f, BrinellHardness = 0f, StiffnessRel = 0.146f,
                YieldStrengthMPa = 16f, HardeningCoeffMPa = 8f, HardeningExp = 0.10f, StrainRateCoeff = 0.010f, ThermalSofteningExp = 1.20f,
                TensileStressMPa = 18f, CompStressMPa = 55f, FractureStrainTension = 0.015f, FractureStrainShear = 0.030f, Brittleness = 0.90f,
                Friction = 0.60f, Damping = 0.14f, SpecificHeatJPerKgK = 880f, ThermalConductivity = 1.5f, MeltingTempK = 1750f,
                HugoniotC0 = 2000f, HugoniotS = 1.40f,
                BaseColor = Color.FromArgb(168, 164, 154),
                DescriptionRu = "Армированный бетон фортификационных сооружений (E=30 ГПа, ρ=2400 кг/м³): прочный на сжатие, но колется при отколе."
            });

            // --- POLYMERS & COMPOSITES (INCLUDING TEXTOLITE & NERA) ---
            Register(new MaterialSpec
            {
                Kind = MaterialKind.Aramid, Category = MaterialCategory.PolymerOrComposite, Id = "aramid", NameRu = "Арамид / Подбой (Кевлар)", ShortTag = "ARAM", CategoryRu = "Композиты",
                Phase = MaterialPhase.Solid, Density = 1440f, YoungsModulusGPa = 22f, BrinellHardness = 0f, StiffnessRel = 0.107f,
                YieldStrengthMPa = 520f, HardeningCoeffMPa = 180f, HardeningExp = 0.25f, StrainRateCoeff = 0.020f, ThermalSofteningExp = 0.90f,
                TensileStressMPa = 880f, CompStressMPa = 320f, FractureStrainTension = 0.18f, FractureStrainShear = 0.30f, Brittleness = 0.10f,
                Friction = 0.45f, Damping = 0.14f, SpecificHeatJPerKgK = 1420f, ThermalConductivity = 0.04f, MeltingTempK = 780f,
                HugoniotC0 = 2200f, HugoniotS = 1.40f,
                BaseColor = Color.FromArgb(202, 168, 66),
                DescriptionRu = "Противоосколочный арамидный подбой (E=22 ГПа, ρ=1440 кг/м³)."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Textolite, Category = MaterialCategory.PolymerOrComposite, Id = "textolite", NameRu = "Стеклотекстолит СТБ (ВЛД Т-72)", ShortTag = "STB", CategoryRu = "Композиты",
                Phase = MaterialPhase.Solid, Density = 1850f, YoungsModulusGPa = 24f, BrinellHardness = 0f, StiffnessRel = 0.117f,
                YieldStrengthMPa = 340f, HardeningCoeffMPa = 120f, HardeningExp = 0.22f, StrainRateCoeff = 0.018f, ThermalSofteningExp = 0.95f,
                TensileStressMPa = 480f, CompStressMPa = 420f, FractureStrainTension = 0.08f, FractureStrainShear = 0.16f, Brittleness = 0.35f,
                Friction = 0.42f, Damping = 0.12f, SpecificHeatJPerKgK = 1150f, ThermalConductivity = 0.30f, MeltingTempK = 720f,
                HugoniotC0 = 2650f, HugoniotS = 1.45f,
                BaseColor = Color.FromArgb(182, 138, 68),
                DescriptionRu = "Стеклопластик / стеклотекстолит СТБ (E=24 ГПа, ρ=1850 кг/м³) — штатный наполнитель комбинированной ВЛД Т-64А/Т-72А/Т-72Б."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Rubber, Category = MaterialCategory.PolymerOrComposite, Id = "rubber", NameRu = "Резинотканевый экран", ShortTag = "RUB", CategoryRu = "Композиты",
                Phase = MaterialPhase.Solid, Density = 1150f, YoungsModulusGPa = 0.12f, BrinellHardness = 0f, StiffnessRel = 0.05f,
                YieldStrengthMPa = 18f, HardeningCoeffMPa = 12f, HardeningExp = 0.50f, StrainRateCoeff = 0.030f, ThermalSofteningExp = 0.85f,
                TensileStressMPa = 45f, CompStressMPa = 120f, FractureStrainTension = 1.40f, FractureStrainShear = 1.60f, Brittleness = 0.02f,
                Friction = 0.65f, Damping = 0.28f, SpecificHeatJPerKgK = 1600f, ThermalConductivity = 0.20f, MeltingTempK = 550f,
                HugoniotC0 = 1500f, HugoniotS = 1.50f,
                BaseColor = Color.FromArgb(44, 48, 56),
                DescriptionRu = "Гибкий бортовой экран (ρ=1150 кг/м³). Преждевременно взводит HEAT и гасит мелкие осколки."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.NeraRubber, Category = MaterialCategory.PolymerOrComposite, Id = "nera_rub", NameRu = "Эластомер NERA (Вспучивающийся слой)", ShortTag = "NERA", CategoryRu = "Композиты",
                Phase = MaterialPhase.Solid, Density = 1220f, YoungsModulusGPa = 0.25f, BrinellHardness = 0f, StiffnessRel = 0.06f,
                YieldStrengthMPa = 26f, HardeningCoeffMPa = 18f, HardeningExp = 0.45f, StrainRateCoeff = 0.035f, ThermalSofteningExp = 0.85f,
                TensileStressMPa = 55f, CompStressMPa = 160f, FractureStrainTension = 1.25f, FractureStrainShear = 1.45f, Brittleness = 0.03f,
                Friction = 0.55f, Damping = 0.24f, SpecificHeatJPerKgK = 1550f, ThermalConductivity = 0.22f, MeltingTempK = 580f,
                HugoniotC0 = 1650f, HugoniotS = 1.55f,
                BaseColor = Color.FromArgb(62, 68, 76),
                DescriptionRu = "Упругий полимер-эластомер в пакетах NERA (Leopard 2A6 / Abrams / Challenger 2): при прохождении ударной волны вспучивает стальные листы."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.NeraFlyerSteel, Category = MaterialCategory.ArmorMetal, Id = "nera_stl", NameRu = "Отражающий лист NERA (~420 HB)", ShortTag = "NFLY", CategoryRu = "Композиты",
                Phase = MaterialPhase.Solid, Density = 7850f, YoungsModulusGPa = 205f, BrinellHardness = 420f, StiffnessRel = 1.00f,
                YieldStrengthMPa = 1260f, HardeningCoeffMPa = 520f, HardeningExp = 0.22f, StrainRateCoeff = 0.014f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 1440f, CompStressMPa = 3400f, FractureStrainTension = 0.09f, FractureStrainShear = 0.20f, Brittleness = 0.45f,
                Friction = 0.30f, Damping = 0.04f, SpecificHeatJPerKgK = 470f, ThermalConductivity = 38f, MeltingTempK = 1800f, LatentHeatFusionJPerKg = 270000f,
                HugoniotC0 = 4580f, HugoniotS = 1.49f,
                BaseColor = Color.FromArgb(88, 102, 126),
                DescriptionRu = "Тонкая высокопрочная пластина пакета NERA (E=205 ГПа, ~420 HB): смещается при вспучивании эластомера, дестабилизируя кумулятивную струю и БОПС."
            });

            // --- ENERGETICS ---
            Register(new MaterialSpec
            {
                Kind = MaterialKind.EraExplosive, Category = MaterialCategory.ExplosiveOrPropellant, Id = "era", NameRu = "ВВ динамической защиты (ДЗ)", ShortTag = "ERA", CategoryRu = "Взрывчатка и ДЗ",
                Phase = MaterialPhase.Solid, Density = 1650f, YoungsModulusGPa = 8.5f, BrinellHardness = 0f, StiffnessRel = 0.14f,
                YieldStrengthMPa = 35f, HardeningCoeffMPa = 10f, HardeningExp = 0.20f, StrainRateCoeff = 0.015f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 45f, CompStressMPa = 140f, FractureStrainTension = 0.08f, FractureStrainShear = 0.12f, Brittleness = 0.40f,
                Friction = 0.40f, Damping = 0.12f, SpecificHeatJPerKgK = 1200f, ThermalConductivity = 0.25f, MeltingTempK = 500f,
                HugoniotC0 = 2400f, HugoniotS = 1.60f,
                IsExplosive = true, IsEraExplosive = true, DetonationEnergyJPerKg = 4400000f, ShockTriggerMS = 380f, TempTriggerK = 560f,
                BaseColor = Color.FromArgb(135, 162, 74),
                DescriptionRu = "Базовое ВВ внутри кассеты ДЗ. Срабатывает от удара струи/снаряда и отбрасывает стальные пластины."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.EraLightExplosive, Category = MaterialCategory.ExplosiveOrPropellant, Id = "era_light", NameRu = "ДЗ лёгкая (Контакт-1, ПВВ-5А)", ShortTag = "ERA1", CategoryRu = "Взрывчатка и ДЗ",
                Phase = MaterialPhase.Solid, Density = 1620f, YoungsModulusGPa = 7.5f, BrinellHardness = 0f, StiffnessRel = 0.12f,
                YieldStrengthMPa = 30f, HardeningCoeffMPa = 8f, HardeningExp = 0.20f, StrainRateCoeff = 0.015f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 40f, CompStressMPa = 120f, FractureStrainTension = 0.08f, FractureStrainShear = 0.12f, Brittleness = 0.40f,
                Friction = 0.40f, Damping = 0.12f, SpecificHeatJPerKgK = 1200f, ThermalConductivity = 0.25f, MeltingTempK = 500f,
                HugoniotC0 = 2350f, HugoniotS = 1.60f,
                IsExplosive = true, IsEraExplosive = true, IsHeavyEra = false, DetonationEnergyJPerKg = 4100000f, ShockTriggerMS = 850f, TempTriggerK = 560f,
                BaseColor = Color.FromArgb(148, 178, 82),
                DescriptionRu = "Лёгкая противокумулятивная ДЗ («Контакт-1»): эффективно срывает кумулятивную струю, но практически не мешает БОПС."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.EraHeavyExplosive, Category = MaterialCategory.ExplosiveOrPropellant, Id = "era_heavy", NameRu = "ДЗ тяжёлая (Контакт-5 / Реликт)", ShortTag = "ERA5", CategoryRu = "Взрывчатка и ДЗ",
                Phase = MaterialPhase.Solid, Density = 1720f, YoungsModulusGPa = 10.5f, BrinellHardness = 0f, StiffnessRel = 0.16f,
                YieldStrengthMPa = 42f, HardeningCoeffMPa = 12f, HardeningExp = 0.20f, StrainRateCoeff = 0.015f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 55f, CompStressMPa = 160f, FractureStrainTension = 0.07f, FractureStrainShear = 0.11f, Brittleness = 0.38f,
                Friction = 0.40f, Damping = 0.12f, SpecificHeatJPerKgK = 1180f, ThermalConductivity = 0.26f, MeltingTempK = 510f,
                HugoniotC0 = 2600f, HugoniotS = 1.65f,
                IsExplosive = true, IsEraExplosive = true, IsHeavyEra = true, DetonationEnergyJPerKg = 5100000f, ShockTriggerMS = 350f, TempTriggerK = 550f,
                BaseColor = Color.FromArgb(108, 148, 66),
                DescriptionRu = "Тяжёлая универсальная ДЗ («Контакт-5» / «Реликт»): метает толстую бронепластину, срезая БОПС и гася кумулятивные струи."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.ExplosiveCompB, Category = MaterialCategory.ExplosiveOrPropellant, Id = "comp_b", NameRu = "Гексоген / Comp-B (HEAT / HE)", ShortTag = "HE", CategoryRu = "Взрывчатка и ДЗ",
                Phase = MaterialPhase.Solid, Density = 1715f, YoungsModulusGPa = 11.0f, BrinellHardness = 0f, StiffnessRel = 0.22f,
                YieldStrengthMPa = 45f, HardeningCoeffMPa = 15f, HardeningExp = 0.20f, StrainRateCoeff = 0.015f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 65f, CompStressMPa = 180f, FractureStrainTension = 0.06f, FractureStrainShear = 0.10f, Brittleness = 0.35f,
                Friction = 0.40f, Damping = 0.12f, SpecificHeatJPerKgK = 1150f, ThermalConductivity = 0.25f, MeltingTempK = 480f,
                HugoniotC0 = 2700f, HugoniotS = 1.70f,
                IsExplosive = true, DetonationEnergyJPerKg = 5200000f, ShockTriggerMS = 110f, TempTriggerK = 473f,
                BaseColor = Color.FromArgb(215, 118, 48),
                DescriptionRu = "Мощное бризантное ВВ для кумулятивных воронок, фугасов и боевых частей БК."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.ExplosiveD, Category = MaterialCategory.ExplosiveOrPropellant, Id = "exp_d", NameRu = "Заряд каморного снаряда (APHE)", ShortTag = "APHE", CategoryRu = "Взрывчатка и ДЗ",
                Phase = MaterialPhase.Solid, Density = 1620f, YoungsModulusGPa = 10.0f, BrinellHardness = 0f, StiffnessRel = 0.24f,
                YieldStrengthMPa = 55f, HardeningCoeffMPa = 15f, HardeningExp = 0.20f, StrainRateCoeff = 0.015f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 75f, CompStressMPa = 200f, FractureStrainTension = 0.06f, FractureStrainShear = 0.10f, Brittleness = 0.30f,
                Friction = 0.40f, Damping = 0.12f, SpecificHeatJPerKgK = 1150f, ThermalConductivity = 0.25f, MeltingTempK = 520f,
                HugoniotC0 = 2500f, HugoniotS = 1.60f,
                IsExplosive = true, DetonationEnergyJPerKg = 4100000f, ShockTriggerMS = 9999f, TempTriggerK = 573f,
                BaseColor = Color.FromArgb(230, 155, 52),
                DescriptionRu = "Стойкий к удару заряд (пикрат аммония), детонирует от донного взрывателя после пробития."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Propellant, Category = MaterialCategory.ExplosiveOrPropellant, Id = "prop", NameRu = "Метательный порох (Заряды БК)", ShortTag = "POWD", CategoryRu = "Взрывчатка и ДЗ",
                Phase = MaterialPhase.Solid, Density = 1550f, YoungsModulusGPa = 6.0f, BrinellHardness = 0f, StiffnessRel = 0.14f,
                YieldStrengthMPa = 24f, HardeningCoeffMPa = 8f, HardeningExp = 0.20f, StrainRateCoeff = 0.015f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 35f, CompStressMPa = 100f, FractureStrainTension = 0.08f, FractureStrainShear = 0.12f, Brittleness = 0.42f,
                Friction = 0.40f, Damping = 0.14f, SpecificHeatJPerKgK = 1300f, ThermalConductivity = 0.20f, MeltingTempK = 460f,
                HugoniotC0 = 2100f, HugoniotS = 1.50f,
                IsExplosive = true, DetonationEnergyJPerKg = 3400000f, ShockTriggerMS = 120f, TempTriggerK = 450f,
                IsModuleAmmo = true,
                BaseColor = Color.FromArgb(196, 150, 56),
                DescriptionRu = "Пироксилиновый порох в гильзах боеукладки. Детонирует от горячих осколков или струи."
            });

            // --- LIQUIDS ---
            Register(new MaterialSpec
            {
                Kind = MaterialKind.Diesel, Category = MaterialCategory.Fluid, Id = "diesel", NameRu = "Дизельное топливо", ShortTag = "FUEL", CategoryRu = "Жидкости",
                Phase = MaterialPhase.Liquid, Density = 840f, YoungsModulusGPa = 1.4f, BrinellHardness = 0f, StiffnessRel = 0.04f,
                YieldStrengthMPa = 0f, TensileStressMPa = 0f, CompStressMPa = 100f, FractureStrainTension = 0f, FractureStrainShear = 0f, Brittleness = 0f,
                Friction = 0.02f, Damping = 0.22f, SpecificHeatJPerKgK = 2100f, ThermalConductivity = 0.15f, MeltingTempK = 260f,
                HugoniotC0 = 1320f, HugoniotS = 1.50f,
                IsFlammable = true, IgnitionTempK = 520f, BurnEnergyJPerKg = 3500000f,
                IsModuleFuel = true,
                BaseColor = Color.FromArgb(182, 134, 44),
                DescriptionRu = "Жидкое топливо: плещется, вытекает из пробоин и воспламеняется от раскалённых осколков."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.HydraulicOil, Category = MaterialCategory.Fluid, Id = "oil", NameRu = "Моторное / гидравлическое масло", ShortTag = "OIL", CategoryRu = "Жидкости",
                Phase = MaterialPhase.Liquid, Density = 880f, YoungsModulusGPa = 1.5f, BrinellHardness = 0f, StiffnessRel = 0.04f,
                YieldStrengthMPa = 0f, TensileStressMPa = 0f, CompStressMPa = 100f, FractureStrainTension = 0f, FractureStrainShear = 0f, Brittleness = 0f,
                Friction = 0.02f, Damping = 0.28f, SpecificHeatJPerKgK = 1900f, ThermalConductivity = 0.15f, MeltingTempK = 250f,
                HugoniotC0 = 1380f, HugoniotS = 1.50f,
                IsFlammable = true, IgnitionTempK = 580f, BurnEnergyJPerKg = 2800000f,
                IsModuleEngine = true,
                BaseColor = Color.FromArgb(118, 86, 40),
                DescriptionRu = "Масло в картере двигателя и приводах."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.Water, Category = MaterialCategory.Fluid, Id = "water", NameRu = "Вода / Мокрая рубашка БК", ShortTag = "H2O", CategoryRu = "Жидкости",
                Phase = MaterialPhase.Liquid, Density = 1000f, YoungsModulusGPa = 2.2f, BrinellHardness = 0f, StiffnessRel = 0.06f,
                YieldStrengthMPa = 0f, TensileStressMPa = 0f, CompStressMPa = 120f, FractureStrainTension = 0f, FractureStrainShear = 0f, Brittleness = 0f,
                Friction = 0.01f, Damping = 0.20f, SpecificHeatJPerKgK = 4184f, ThermalConductivity = 0.60f, MeltingTempK = 273f,
                HugoniotC0 = 1480f, HugoniotS = 1.75f,
                BaseColor = Color.FromArgb(60, 146, 224),
                DescriptionRu = "Охлаждающая жидкость и рубашка «мокрой» боеукладки."
            });

            // --- CREW ANATOMY (CUTAWAY) ---
            Register(new MaterialSpec
            {
                Kind = MaterialKind.CrewArmor, Category = MaterialCategory.BioTissue, Id = "crew_gear", NameRu = "Шлемофон / Бронежилет экипажа", ShortTag = "VEST", CategoryRu = "Экипаж",
                Phase = MaterialPhase.Solid, Density = 1450f, YoungsModulusGPa = 18f, BrinellHardness = 0f, StiffnessRel = 0.24f,
                YieldStrengthMPa = 310f, HardeningCoeffMPa = 90f, HardeningExp = 0.25f, StrainRateCoeff = 0.015f, ThermalSofteningExp = 0.90f,
                TensileStressMPa = 520f, CompStressMPa = 220f, FractureStrainTension = 0.30f, FractureStrainShear = 0.40f, Brittleness = 0.10f,
                Friction = 0.40f, Damping = 0.18f, SpecificHeatJPerKgK = 1400f, ThermalConductivity = 0.10f, MeltingTempK = 700f,
                IsModuleCrew = true,
                BaseColor = Color.FromArgb(66, 98, 72),
                DescriptionRu = "Защитная экипировка танкиста."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.CrewFlesh, Category = MaterialCategory.BioTissue, Id = "crew_flesh", NameRu = "Мышцы / Ткани (Манекен)", ShortTag = "FLESH", CategoryRu = "Экипаж",
                Phase = MaterialPhase.Solid, Density = 1060f, YoungsModulusGPa = 0.05f, BrinellHardness = 0f, StiffnessRel = 0.03f,
                YieldStrengthMPa = 6f, HardeningCoeffMPa = 2f, HardeningExp = 0.30f, StrainRateCoeff = 0.020f, ThermalSofteningExp = 0.80f,
                TensileStressMPa = 12f, CompStressMPa = 18f, FractureStrainTension = 0.65f, FractureStrainShear = 0.75f, Brittleness = 0.05f,
                Friction = 0.50f, Damping = 0.35f, SpecificHeatJPerKgK = 3500f, ThermalConductivity = 0.40f, MeltingTempK = 550f,
                IsModuleCrew = true,
                BaseColor = Color.FromArgb(192, 118, 108),
                DescriptionRu = "Мягкие ткани манекена экипажа."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.CrewBone, Category = MaterialCategory.BioTissue, Id = "crew_bone", NameRu = "Кость (Скелет манекена)", ShortTag = "BONE", CategoryRu = "Экипаж",
                Phase = MaterialPhase.Solid, Density = 1850f, YoungsModulusGPa = 16f, BrinellHardness = 0f, StiffnessRel = 0.22f,
                YieldStrengthMPa = 85f, HardeningCoeffMPa = 20f, HardeningExp = 0.15f, StrainRateCoeff = 0.010f, ThermalSofteningExp = 1.00f,
                TensileStressMPa = 110f, CompStressMPa = 160f, FractureStrainTension = 0.04f, FractureStrainShear = 0.07f, Brittleness = 0.80f,
                Friction = 0.40f, Damping = 0.12f, SpecificHeatJPerKgK = 1300f, ThermalConductivity = 0.30f, MeltingTempK = 750f,
                IsModuleCrew = true,
                BaseColor = Color.FromArgb(228, 222, 206),
                DescriptionRu = "Костная структура: хрупко раскалывается при попадании."
            });

            Register(new MaterialSpec
            {
                Kind = MaterialKind.CrewOrgan, Category = MaterialCategory.BioTissue, Id = "crew_organ", NameRu = "Жизненно важные органы", ShortTag = "ORG", CategoryRu = "Экипаж",
                Phase = MaterialPhase.Solid, Density = 1040f, YoungsModulusGPa = 0.03f, BrinellHardness = 0f, StiffnessRel = 0.025f,
                YieldStrengthMPa = 3f, HardeningCoeffMPa = 1f, HardeningExp = 0.30f, StrainRateCoeff = 0.020f, ThermalSofteningExp = 0.80f,
                TensileStressMPa = 6f, CompStressMPa = 10f, FractureStrainTension = 0.50f, FractureStrainShear = 0.60f, Brittleness = 0.10f,
                Friction = 0.50f, Damping = 0.40f, SpecificHeatJPerKgK = 3600f, ThermalConductivity = 0.50f, MeltingTempK = 500f,
                IsModuleCrew = true,
                BaseColor = Color.FromArgb(172, 54, 62),
                DescriptionRu = "Критические зоны экипажа в разрезе."
            });
        }

        private static void Register(MaterialSpec spec, bool addToEditor = true)
        {
            spec.SyncDerivedFields();
            _byId[(int)spec.Kind] = spec;
            _all.Add(spec);
            if (addToEditor) _editable.Add(spec);
        }

        public static MaterialSpec Get(MaterialKind kind)
        {
            MaterialSpec s = _byId[(int)kind];
            return s != null ? s : _byId[0];
        }

        public static MaterialSpec Get(byte matId)
        {
            if (matId >= _byId.Length) return _byId[0];
            MaterialSpec s = _byId[matId];
            return s != null ? s : _byId[0];
        }

        public static IList<MaterialSpec> Editable
        {
            get { return _editable; }
        }

        public static IList<MaterialSpec> All
        {
            get { return _all; }
        }
    }
}
