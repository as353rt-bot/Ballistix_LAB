using System;
using System.Collections.Generic;

namespace Armorsan.Physics
{
    public enum AppLang
    {
        Ru = 0,
        En = 1
    }

    public static class Loc
    {
        public static AppLang Lang = AppLang.Ru;

        public static bool IsEn
        {
            get { return Lang == AppLang.En; }
        }

        public static string T(string ru, string en)
        {
            return Lang == AppLang.En ? en : ru;
        }

        private static readonly Dictionary<string, string> TargetNamesEn = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> TargetCatsEn = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> TargetSummariesEn = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> TargetDescsEn = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> ShellNamesEn = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> ShellFuzesEn = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> MatNamesEn = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> MatDescsEn = new Dictionary<string, string>();

        static Loc()
        {
            // Targets
            AddTarget("t72b_era", "T-72B / T-90 (ERA + Composite)", "Modern MBT",
                "68 deg UFP w/ textolite • Dual-plate ERA • Autoloader carousel • V-84",
                "T-72B cutaway: sloped UFP with textolite core, 5 Kontakt-5/Relikt ERA blocks, cast turret with composite filler, 125mm barrel, and autoloader carousel.");
            AddTarget("t72b_composite", "T-72A/B (Composite, no ERA)", "Modern MBT",
                "68 deg UFP 60 RHA + 105 textolite + 50 RHA • Cast turret • 125 mm",
                "T-72 with multilayer composite glacis without ERA — ideal for comparing HEAT jet performance with and without reactive armor.");
            AddTarget("leopard2a6", "Leopard 2A6 (NERA Wedge)", "Modern MBT",
                "Arrowhead NERA wedge • Blowout ammo door • 120 mm L/55",
                "Detailed Leopard 2A6 cutaway: spaced NERA arrays on hull and turret wedge, long L/55 barrel, blowout bustle ammo rack, and hull ammo storage.");
            AddTarget("m1a2_abrams", "M1A2 SEP v3 (DU-Chobham)", "Modern MBT",
                "DU + NERA turret & LFP arrays • Rear blowout rack • 120 mm M256",
                "Detailed M1A2 Abrams cutaway: steep 82 deg UFP, depleted-uranium & ceramic package in LFP and turret cheeks, isolated blowout rack, and AGT1500 turbine.");
            AddTarget("challenger2", "Challenger 2 (Chobham)", "Modern MBT",
                "Al2O3 ceramic + rubber + aramid • Wet ammo bins • 120 mm",
                "British Challenger 2 MBT: heavy ceramic-aramid armor package in nose and mantlet with wet-jacketed two-piece ammo beneath the turret ring.");
            AddTarget("t55", "T-55 (Cold War)", "Cold War MBT",
                "100 mm UFP 60 deg • Cast dome turret 200 mm • 100 mm D-10T",
                "T-55 cutaway: sloped 100 mm RHA glacis, classic hemispherical cast turret, D-10T gun, nose/rear fuel racks, and floor ammunition.");
            AddTarget("m103", "M103 (Heavy Tank, 1957)", "Cold War MBT",
                "Cast pike nose 127 mm (60 deg) • Cast turret 127-254 mm • 120 mm M58",
                "US heavy tank: long 120 mm gun with two-piece ammo, massive cast sloped glacis, heavy gun shield, and rear gasoline engine.");
            AddTarget("tiger1", "PzKpfw VI 'Tiger I' (WW2)", "WW2 Heavy Tank",
                "100 mm vertical RHA front • Cast 200 mm mantlet • 88 mm KwK 36",
                "Tiger I heavy tank: 100 mm vertical glacis, 88 mm gun with muzzle brake, sponson ammunition racks, crew stations, and rear V12 engine.");
            AddTarget("panther_g", "PzKpfw V 'Panther' Ausf. G (WW2)", "WW2 Medium Tank",
                "80 mm UFP at 55 deg • Turret 110 mm + Cast mantlet 100 mm • 75 mm L/70",
                "Panther Ausf. G cutaway: sloped 80 mm glacis at 55 deg, long 75 mm KwK 42 with muzzle brake, rounded mantlet, and sponson ammo.");
            AddTarget("is2", "IS-2 Mod. 1944 (WW2 Heavy Tank)", "WW2 Heavy Tank",
                "120 mm cast UFP (60 deg) • 100 mm mantlet • 122 mm D-25T",
                "IS-2 breakthrough heavy tank: 120 mm sloped cast front hull, rounded turret, and powerful 122 mm D-25T gun with separated propellant charges.");
            AddTarget("t34_85", "T-34-85 (WW2)", "WW2 Medium Tank",
                "45 mm HHA at 60 deg • Cast 90 mm turret • 85 mm ZiS-S-53 • V-2 Diesel",
                "T-34-85 cutaway: well-sloped 45 mm HHA glacis, 90 mm cast turret with mantlet, floor ammo rack, and rear V-2 diesel engine.");
            AddTarget("t34_76", "T-34-76 Mod. 1942 (WW2)", "WW2 Medium Tank",
                "45 mm HHA at 60 deg • Hex 52 mm turret • 76.2 mm F-34",
                "Classic T-34 with 76.2 mm F-34 gun and cast 52 mm hexagonal turret over a sloped 45 mm hull and V-2 diesel.");
            AddTarget("sherman_m4a3", "M4A3 (76) W Sherman (WW2)", "WW2 Medium Tank",
                "63 mm RHA front (47 deg) • Cast transmission housing • Wet ammo",
                "US Sherman 76W: cast differential nose housing, turret with muzzle-brake barrel, wet-protected floor ammo rack, and rear engine.");
            AddTarget("bmp1_ifv", "BMP-1 (Light Armor + Fuel Doors)", "IFV / Light Armor",
                "19 mm HHA nose • Front engine bay • Autoloader • Rear fuel doors",
                "Soviet IFV cutaway: sharp nose with front-mounted engine ahead of driver, low 73 mm turret with autoloader, and diesel-filled rear doors.");
            AddTarget("m113_apc", "M113 APC (Aluminum 5083)", "APC / Light Armor",
                "38 mm Al-5083 (45 deg) • Trim vane • Front engine • 12.7 mm",
                "Light armored personnel carrier built of welded 5083 aluminum: clearly shows ductile tearing, holes, and aluminum heating vs steel.");
            AddTarget("x_caudal", "'Caudal' (Experimental MBT)", "Experimental MBT",
                "Spaced UFP 35 HHA + 100 mm air + 120 RHA (70 deg) • Blowout rack",
                "Experimental concept: low-profile hull, air-gapped spaced steel glacis to strip APFSDS tips without ceramics, and 120 mm gun.");
            AddTarget("x_ferrolho", "'Ferrolho' (Experimental MBT)", "Experimental MBT",
                "Long hollow nose 75 mm (70 deg) • Rear-offset 200 mm turret • 105 mm",
                "Experimental layout: crew relocated aft behind an empty front section so sheer nose length acts as standoff armor.");
            AddTarget("x_ariete", "'Ariete' (Superheavy MBT)", "Experimental MBT",
                "250 mm UFP (60 HHA + 190 RHA 60 deg) • 420 mm turret + 340 mm mantlet • 130 mm",
                "Superheavy benchmark target: monolithic steel protection of extreme thickness and a 130 mm main gun.");
            AddTarget("x_vespa", "'Vespa' (Experimental AFV)", "Light AFV / Experiment",
                "20 mm HHA screen + 90 mm air + 60 mm Al-5083 (72 deg) • Wet ammo • 76 mm",
                "Light aluminum vehicle featuring a steep 72 deg hardened steel stand-off nose plate and wet ammo stowage.");
            AddTarget("concrete_bunker", "Test Rig: Concrete Bunker + Powder Magazine", "Ballistic Test Rig",
                "220 mm reinforced concrete • Interior room • Gunpowder depot",
                "Fortified rebar-reinforced concrete bunker wall with gunpowder storage behind — ideal target for 380 mm Sturmtiger & 800 mm Gustav.");
            AddTarget("era_over_rha", "Test Rig: ERA Cassette + 90 mm RHA", "Ballistic Test Rig",
                "Ultra-high res ~2.0 mm • ERA + RHA steel backing + fuel tank",
                "Close-up test rig: steel explosive reactive cassette mounted ahead of a 90 mm RHA backing plate and fuel tank.");
            AddTarget("composite_sandwich", "Test Rig: Composite HHA + SiC + Aramid + RHA", "Ballistic Test Rig",
                "4-layer high-res armor array (~1.7 mm/particle)",
                "Multilayer composite array: high-hardness steel strike face, brittle SiC ceramic tiles, tough aramid backing, and RHA hull plate.");
            AddTarget("sloped_rha_ammo", "Test Rig: Sloped 90 mm Plate (60 deg) + Ammo", "Ballistic Test Rig",
                "Ricochet & normalization test • Unitary ammo rack",
                "Ballistic test rig for evaluating ricochet, AP/APFSDS normalization, and secondary ammunition cook-off behind armor.");

            // Shells
            ShellNamesEn["apfsds_120_dm53"] = "120 mm DM53 (APFSDS, Tungsten)";
            ShellNamesEn["apfsds_125_du"] = "125 mm 3BM59 'Svinets-1' (APFSDS, DU)";
            ShellNamesEn["aphe_88_pzgr39"] = "88 mm PzGr 39/43 (KwK 43, APCBC-HE)";
            ShellNamesEn["ap_75_solid"] = "75 mm M72 AP-T (Sherman M3, Solid AP)";
            ShellNamesEn["heat_125_bk18"] = "125 mm 3BK18M (HEAT-FS Shaped Charge)";
            ShellNamesEn["he_152_of540"] = "152 mm OF-540 (HE-Frag High Explosive)";
            ShellNamesEn["apds_30_autocannon"] = "30 mm 3UBR8 'Kerner' (APDS, Autocannon)";
            ShellNamesEn["pistol_9mm"] = "9x19 mm Parabellum FMJ (Lead + Copper)";
            ShellNamesEn["aphe_76_br350b"] = "76.2 mm BR-350B (T-34-76, APHEBC)";
            ShellNamesEn["he_380_sturmtiger"] = "380 mm R.Sprgr. 4581 (Sturmtiger, Rocket HE)";
            ShellNamesEn["aphe_800_gustav"] = "800 mm G.Pz.Gr. (Schwerer Gustav, Concrete-Piercing APHE)";
            ShellNamesEn["he_800_gustav_sprgr"] = "800 mm Sprgr. L/4.5 (Schwerer Gustav, Heavy HE)";
            ShellNamesEn["apfsds_120_m829a3"] = "120 mm M829A3 (APFSDS 'Super Sabot', Steel+DU)";
            ShellNamesEn["apfsds_120_dm63"] = "120 mm DM63 (APFSDS L/55, Tungsten SCDB)";
            ShellNamesEn["apfsds_125_3bm42"] = "125 mm 3BM42 'Mango' (APFSDS, Tungsten)";
            ShellNamesEn["apfsds_125_vacuum"] = "125 mm 3BM69/70 'Vacuum' (APFSDS 1980 m/s)";
            ShellNamesEn["apfsds_130_rh"] = "130 mm Rheinmetall Future (APFSDS L/52, Tungsten)";
            ShellNamesEn["apfsds_140_nato"] = "140 mm XM964 / ASCALON (NATO APFSDS, DU)";
            ShellNamesEn["apfsds_105_m833"] = "105 mm M833 (APFSDS M68 / L7, DU)";
            ShellNamesEn["apfsds_30_mk258"] = "30 mm Mk258 Mod 1 (30x173 APFSDS, Tungsten)";
            ShellNamesEn["apds_105_l28a1"] = "105 mm L28A1 APDS-T (L7 Gun, Tungsten Carbide)";
            ShellNamesEn["apds_17pdr_firefly"] = "76.2 mm 17-pdr Mk.1T APDS (Tungsten Carbide)";
            ShellNamesEn["apcr_88_pzgr40"] = "88 mm PzGr 40/43 APCR (Tungsten Carbide)";
            ShellNamesEn["apcr_75_pzgr40"] = "75 mm PzGr 40/42 APCR (Panther, WC)";
            ShellNamesEn["apds_25_m791"] = "25 mm M791 APDS-T (M242 Bradley, Tungsten)";
            ShellNamesEn["aphe_85_br365"] = "85 mm BR-365 (T-34-85, APHEBC)";
            ShellNamesEn["aphe_122_br471"] = "122 mm BR-471B (IS-2 D-25T, APHEBC)";
            ShellNamesEn["aphe_100_br412d"] = "100 mm BR-412D (T-55 D-10T, APCBC-HE)";
            ShellNamesEn["aphe_88_tiger1"] = "88 mm PzGr 39 (Tiger I L/56, APCBC-HE)";
            ShellNamesEn["aphe_75_panther"] = "75 mm PzGr 39/42 (Panther L/70, APCBC-HE)";
            ShellNamesEn["aphe_76_m62"] = "76.2 mm M62 APCBC-T (M4A3 Sherman, APHE)";
            ShellNamesEn["hesh_120_l31"] = "120 mm L31A7 HESH (Challenger 2, Squash-Head)";
            ShellNamesEn["heat_120_m830"] = "120 mm M830 HEAT-MP-T (Abrams, Shaped Charge)";
            ShellNamesEn["heat_105_m456"] = "105 mm M456A2 HEAT-T (L7 / M68, Shaped Charge)";
            ShellNamesEn["heat_rpg7_pg7vl"] = "93 mm RPG-7 PG-7VL (HEAT Rocket)";
            ShellNamesEn["heat_rpg29_vampir"] = "105 mm RPG-29 PG-29V 'Vampir' (Tandem HEAT)";
            ShellNamesEn["heat_javelin_tandem"] = "127 mm FGM-148 Javelin (Tandem ATGM)";
            ShellNamesEn["heat_panzerfaust60"] = "149 mm Panzerfaust 60 (Overcaliber HEAT)";
            ShellNamesEn["he_105_artillery"] = "105 mm M1 HE (Field Howitzer High Explosive)";
            ShellNamesEn["ap_20_autocannon"] = "20 mm DM43 (20x139 mm APCR, Tungsten Carbide)";
            ShellNamesEn["ap_145_bs41"] = "14.5 mm BS-41 (PTRD / KPVT, Tungsten Carbide)";
            ShellNamesEn["ap_50_bmg"] = "12.7 mm .50 BMG M2 AP (Steel + Lead + Copper)";
            ShellNamesEn["exotic_cannonball"] = "115 mm Cast Iron Cannonball (12-pdr Smoothbore)";
            ShellNamesEn["exotic_railgun"] = "30 mm Railgun Slug (Hypersonic 2500 m/s)";
            ShellNamesEn["exotic_meteorite"] = "40 mm Stony Meteorite (3500 m/s)";
            ShellNamesEn["apfsds_125_3bm60"] = "125 mm 3BM60 'Svinets-2' (APFSDS, Tungsten)";

            // Materials
            MatNamesEn["empty"] = "Empty (Eraser)";
            MatNamesEn["rha"] = "Rolled Homogeneous Armor (RHA, ~300 HB)";
            MatNamesEn["t55_rha"] = "T-55 Rolled Armor Steel (~345 HB)";
            MatNamesEn["hha"] = "High-Hardness Armor Steel (HHA, ~480 HB)";
            MatNamesEn["cast"] = "Cast Armor Steel (Turret, ~260 HB)";
            MatNamesEn["mild"] = "Mild Structural Steel";
            MatNamesEn["al"] = "Aluminum 5083 (Armor Grade)";
            MatNamesEn["ti"] = "Titanium Ti-6Al-4V";
            MatNamesEn["cu"] = "Copper (HEAT Liner / Radiator)";
            MatNamesEn["brass"] = "Brass (Cartridge Cases)";
            MatNamesEn["lead"] = "Lead";
            MatNamesEn["w"] = "Tungsten Alloy WHA (APFSDS Core)";
            MatNamesEn["du"] = "Depleted Uranium U-0.75Ti (DU)";
            MatNamesEn["wc"] = "Tungsten Carbide WC (APCR Core)";
            MatNamesEn["sic"] = "Silicon Carbide Ceramic (SiC)";
            MatNamesEn["cast_iron"] = "Gray Cast Iron (Engine Block)";
            MatNamesEn["glass"] = "Armored Glass / Periscope Prism";
            MatNamesEn["concrete"] = "Reinforced Concrete (Bunker)";
            MatNamesEn["aramid"] = "Aramid / Spall Liner (Kevlar)";
            MatNamesEn["textolite"] = "Fiberglass Textolite STB (T-72 UFP)";
            MatNamesEn["rubber"] = "Rubber Skirt / Fabric Screen";
            MatNamesEn["nera_rub"] = "NERA Elastomer (Bulging Layer)";
            MatNamesEn["nera_stl"] = "NERA Flyer Steel Plate (~420 HB)";
            MatNamesEn["era"] = "ERA Explosive Filler (Reactive Armor)";
            MatNamesEn["era_light"] = "Light ERA (Kontakt-1, PVV-5A)";
            MatNamesEn["era_heavy"] = "Heavy ERA (Kontakt-5 / Relikt)";
            MatNamesEn["comp_b"] = "RDX / Comp-B High Explosive (HEAT / HE)";
            MatNamesEn["exp_d"] = "APHE Cavity Explosive Charge";
            MatNamesEn["prop"] = "Smokeless Propellant (Ammo Charges)";
            MatNamesEn["diesel"] = "Diesel Fuel";
            MatNamesEn["oil"] = "Engine / Hydraulic Oil";
            MatNamesEn["water"] = "Water / Wet Ammo Jacket";
            MatNamesEn["crew_gear"] = "Crew Helmet / Flak Vest";
            MatNamesEn["crew_flesh"] = "Muscle / Soft Tissue (Dummy)";
            MatNamesEn["crew_bone"] = "Bone (Crew Skeleton)";
            MatNamesEn["crew_organ"] = "Vital Organs";

            MatDescsEn["empty"] = "Erases cells on the blueprint.";
            MatDescsEn["rha"] = "Standard rolled tank armor steel.";
            MatDescsEn["t55_rha"] = "Mid/high-hardness Soviet rolled armor steel.";
            MatDescsEn["hha"] = "Hardened high-hardness steel plate (face armor / AP cap).";
            MatDescsEn["cast"] = "Cast armor steel used in rounded tank turrets.";
            MatDescsEn["mild"] = "Unarmored structural steel (screens, bins, structural mounts).";
            MatDescsEn["al"] = "Lightweight welded aluminum armor (M113, light IFVs).";
            MatDescsEn["ti"] = "High-strength lightweight titanium alloy.";
            MatDescsEn["cu"] = "Ductile copper for shaped-charge liners and radiators.";
            MatDescsEn["brass"] = "Soft brass casing metal.";
            MatDescsEn["lead"] = "Dense malleable metal (bullet cores).";
            MatDescsEn["w"] = "Heavy sintered tungsten alloy for kinetic APFSDS penetrators.";
            MatDescsEn["du"] = "High-density self-sharpening pyrophoric DU penetrator.";
            MatDescsEn["wc"] = "Ultra-hard brittle tungsten carbide core (shatters on steep slopes).";
            MatDescsEn["sic"] = "Hard brittle ceramic armor tile that fractures incoming rods.";
            MatDescsEn["cast_iron"] = "Brittle dense iron engine blocks.";
            MatDescsEn["glass"] = "Transparent brittle optical glass blocks.";
            MatDescsEn["concrete"] = "Heavy fortified bunker concrete.";
            MatDescsEn["aramid"] = "Fibrous spall liner catching secondary fragments.";
            MatDescsEn["textolite"] = "Composite glass-resin filler inside Soviet glacis armor.";
            MatDescsEn["rubber"] = "Flexible elastomer side-skirt screen.";
            MatDescsEn["nera_rub"] = "Deforming elastomer inside NERA bulging armor sandwiches.";
            MatDescsEn["nera_stl"] = "Thin high-hardness flyer plate in NERA modules.";
            MatDescsEn["era"] = "Detonates on impact to disrupt shaped-charge jets & rods.";
            MatDescsEn["era_light"] = "Sensitive light explosive reactive armor tile.";
            MatDescsEn["era_heavy"] = "Insensitive heavy explosive reactive armor (Kontakt-5/Relikt).";
            MatDescsEn["comp_b"] = "High-velocity military explosive (HE / HEAT).";
            MatDescsEn["exp_d"] = "Insensitive bursting charge inside APHE shells.";
            MatDescsEn["prop"] = "Combustible propellant charges stored inside the tank.";
            MatDescsEn["diesel"] = "Flammable liquid diesel fuel.";
            MatDescsEn["oil"] = "Lubricating engine/hydraulic fluid.";
            MatDescsEn["water"] = "Non-flammable coolant / wet stowage suppressant.";
            MatDescsEn["crew_gear"] = "Protective crew helmet / vest.";
            MatDescsEn["crew_flesh"] = "Ballistic test dummy tissue.";
            MatDescsEn["crew_bone"] = "Ballistic test dummy bone structure.";
            MatDescsEn["crew_organ"] = "Critical internal zone (crew hit sensor).";
        }

        private static void AddTarget(string id, string nameEn, string catEn, string sumEn, string descEn)
        {
            TargetNamesEn[id] = nameEn;
            TargetCatsEn[id] = catEn;
            TargetSummariesEn[id] = sumEn;
            TargetDescsEn[id] = descEn;
        }

        public static string TargetName(TargetPreset tp)
        {
            if (tp == null) return "";
            if (!IsEn) return tp.NameRu;
            string v;
            return TargetNamesEn.TryGetValue(tp.Id ?? "", out v) ? v : tp.NameRu;
        }

        public static string TargetCategory(TargetPreset tp)
        {
            if (tp == null) return "";
            if (!IsEn) return tp.CategoryRu;
            string v;
            return TargetCatsEn.TryGetValue(tp.Id ?? "", out v) ? v : tp.CategoryRu;
        }

        public static string TargetSummary(TargetPreset tp)
        {
            if (tp == null) return "";
            if (!IsEn) return tp.ArmorSummaryRu;
            string v;
            return TargetSummariesEn.TryGetValue(tp.Id ?? "", out v) ? v : tp.ArmorSummaryRu;
        }

        public static string TargetDesc(TargetPreset tp)
        {
            if (tp == null) return "";
            if (!IsEn) return tp.DescriptionRu;
            string v;
            return TargetDescsEn.TryGetValue(tp.Id ?? "", out v) ? v : tp.DescriptionRu;
        }

        public static string ShellName(ShellSpec s)
        {
            if (s == null) return "";
            if (!IsEn) return s.NameRu;
            string v;
            return ShellNamesEn.TryGetValue(s.Id ?? "", out v) ? v : s.NameRu;
        }

        public static string ShellComp(ShellSpec s)
        {
            if (s == null) return "";
            if (!IsEn) return !string.IsNullOrEmpty(s.CompositionRu) ? s.CompositionRu : (s.DescriptionRu ?? "");
            switch (s.Type)
            {
                case AmmoType.APFSDS: return MaterialName(MaterialCatalog.Get(s.CoreMaterial)) + " sub-caliber rod";
                case AmmoType.AP: return MaterialName(MaterialCatalog.Get(s.CoreMaterial)) + " solid shot";
                case AmmoType.APHE: return MaterialName(MaterialCatalog.Get(s.CoreMaterial)) + " shell + HE bursting cavity";
                case AmmoType.HEAT: return "Copper shaped-charge liner + " + MaterialName(MaterialCatalog.Get(s.FillerMaterial));
                case AmmoType.HE: return "Steel casing + high-explosive " + MaterialName(MaterialCatalog.Get(s.FillerMaterial));
                case AmmoType.HESH: return "Deformable plastic HE charge (spall generator)";
                default: return MaterialName(MaterialCatalog.Get(s.CoreMaterial));
            }
        }

        public static string MaterialName(MaterialSpec ms)
        {
            if (ms == null) return "";
            if (!IsEn) return ms.NameRu;
            string v;
            return MatNamesEn.TryGetValue(ms.Id ?? "", out v) ? v : ms.NameRu;
        }

        public static string MaterialDesc(MaterialSpec ms)
        {
            if (ms == null) return "";
            if (!IsEn) return ms.DescriptionRu;
            string v;
            return MatDescsEn.TryGetValue(ms.Id ?? "", out v) ? v : ms.DescriptionRu;
        }

        public static string MacroArmorName(SceneAssembler.MacroArmorKind kind)
        {
            if (!IsEn) return SceneAssembler.GetMacroArmorName(kind);
            switch (kind)
            {
                case SceneAssembler.MacroArmorKind.MonolithRha: return "Homogeneous RHA Steel (Monolith)";
                case SceneAssembler.MacroArmorKind.HardenedHha: return "High-Hardness Steel (HHA)";
                case SceneAssembler.MacroArmorKind.SpacedRhaPlates: return "Spaced Steel (HHA + Air Gap + RHA)";
                case SceneAssembler.MacroArmorKind.EraOverRha: return "ERA Cassette (Kontakt) + RHA Plate";
                case SceneAssembler.MacroArmorKind.CeramicComposite: return "Composite (HHA + SiC Ceramic + Aramid + RHA)";
                case SceneAssembler.MacroArmorKind.ReinforcedConcrete: return "Reinforced Concrete (Bunker Wall + Rebar)";
                case SceneAssembler.MacroArmorKind.AluminumAndSteel: return "Steel HHA + Air Gap + Aluminum Al-5083";
                default: return "RHA Armor Plate";
            }
        }

        public static string TranslateVerdict(string verdictRu)
        {
            if (!IsEn || string.IsNullOrEmpty(verdictRu)) return verdictRu ?? "";
            switch (verdictRu)
            {
                case "ПОДРЫВ БОЕУКЛАДКИ!": return "AMMO RACK DETONATION!";
                case "ПОЖАР ТОПЛИВА": return "FUEL FIRE";
                case "ПОРАЖЕНИЕ ЭКИПАЖА": return "CREW HIT";
                case "СРАБОТАЛА ДЗ (ERA)": return "ERA TRIGGERED";
                case "РАЗРУШЕНИЕ БРОНИ": return "ARMOR BREACHED";
                case "УДАР / ДЕФОРМАЦИЯ": return "IMPACT / DEFORMATION";
                case "ГОТОВО К ПУСКУ": return "READY TO FIRE";
                default: return verdictRu;
            }
        }

        public static string TranslateFuzeStatus(string fuzeRu)
        {
            if (!IsEn || string.IsNullOrEmpty(fuzeRu)) return fuzeRu ?? "-";
            if (fuzeRu == "Нет ВВ (кинетический)") return "No HE (kinetic)";
            if (fuzeRu.StartsWith("СРАБОТАЛ")) return fuzeRu.Replace("СРАБОТАЛ", "DETONATED").Replace("Донный", "Base").Replace("Ударн.", "Impact");
            if (fuzeRu.StartsWith("ГОРИТ ЗАМЕДЛИТЕЛЬ:")) return fuzeRu.Replace("ГОРИТ ЗАМЕДЛИТЕЛЬ:", "FUZE DELAY BURNING:").Replace("мс", "ms").Replace("с)", "s)");
            if (fuzeRu.StartsWith("ЗАМЕДЛИТЕЛЬ:")) return fuzeRu.Replace("ЗАМЕДЛИТЕЛЬ:", "FUZE DELAY:").Replace("мс", "ms").Replace("с)", "s)");
            if (fuzeRu.StartsWith("Ждёт >")) return fuzeRu.Replace("Ждёт >", "Waiting >").Replace("мм RHA", "mm RHA").Replace("мс=", "ms=").Replace("с)", "s)");
            if (fuzeRu.StartsWith("Взведён")) return fuzeRu.Replace("Взведён", "Armed").Replace("Контактн.", "Contact").Replace("мс=", "ms=").Replace("с)", "s)");
            return fuzeRu;
        }
    }
}
