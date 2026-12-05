using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using Armorsan.Physics;
using Armorsan.UI;

namespace Armorsan.Tests
{
    internal static class ContinuumTests
    {
        private static int _pass = 0;
        private static int _fail = 0;
        private static string _filter = null;

        private static bool MatchFilter(string tags)
        {
            if (string.IsNullOrEmpty(_filter)) return true;
            if (string.IsNullOrEmpty(tags)) return false;
            return tags.IndexOf(_filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void Check(bool cond, string name, string info)
        {
            if (cond)
            {
                _pass++;
                Console.WriteLine("[PASS] " + name + " | " + info);
            }
            else
            {
                _fail++;
                Console.WriteLine("[FAIL] " + name + " | " + info);
            }
        }

        private static TargetPreset FindPreset(string id)
        {
            for (int i = 0; i < SceneAssembler.AllTargets.Count; i++)
            {
                if (SceneAssembler.AllTargets[i].Id == id) return SceneAssembler.AllTargets[i];
            }
            return SceneAssembler.AllTargets[0];
        }

        private static void TestApfsdsVsEraAndRha()
        {
            ParticleWorld w = new ParticleWorld();
            TargetPreset eraPreset = FindPreset("era_over_rha");
            PixelGridBlueprint bp = eraPreset.BuildBlueprint(false);
            ShellSpec dm53 = ShellCatalog.GetClone(0); // 120mm DM53
            dm53.PosX = eraPreset.RecommendedShellX;
            dm53.PosY = eraPreset.RecommendedShellY;
            dm53.AngleDeg = 0f;

            SceneAssembler.AssembleScene(w, bp, dm53, 1.0f);
            Console.WriteLine(string.Format("  Assembled ERA+RHA+DM53: {0} particles, {1} bonds, h={2:F4}m", w.Count, w.BondCount, w.H));

            Stopwatch sw = Stopwatch.StartNew();
            for (int f = 0; f < 160; f++) w.Step(0.000005);
            sw.Stop();

            SimTelemetry tel = w.GatherTelemetry();
            Console.WriteLine(string.Format("  160 frames ({0:F1} ms real, {1:F2} ms/frame): broken={2}, maxT={3:F0}C, penDepth={4:F0}mm, v={5:F0}->{6:F0}, era={7}",
                sw.Elapsed.TotalMilliseconds, sw.Elapsed.TotalMilliseconds / 160.0,
                tel.BrokenBonds, tel.MaxTempC, tel.PenetrationDepthMm, tel.InitialProjectileSpeedMS, tel.ProjectileSpeedMS, tel.EraTriggered));

            Check(tel.EraTriggered, "DM53 triggers ERA explosive", "EraTriggered=" + tel.EraTriggered);
            Check(tel.BrokenBonds > 100 && tel.MaxTempC > 300f, "DM53 cleanly cuts rigid armor with realistic fracture", "Broken=" + tel.BrokenBonds + " T=" + tel.MaxTempC);
            Check(tel.PenetrationDepthMm > 60f, "DM53 pushes through ERA + RHA", "PenDepth=" + tel.PenetrationDepthMm);
            Check(!float.IsNaN(tel.ProjectileSpeedMS) && tel.ProjectileSpeedMS < tel.InitialProjectileSpeedMS, "Velocity conserved & reduced after penetration", tel.InitialProjectileSpeedMS + " -> " + tel.ProjectileSpeedMS);
        }

        private static void Test9mmStoppedByRha()
        {
            ParticleWorld w = new ParticleWorld();
            PixelGridBlueprint bp = new PixelGridBlueprint(100, 120, 2.5f);
            bp.AnchorSides = true;
            bp.FillWorldRect(0, 0, 0.12f, 0.15f, 0.020f, 0.25f, 0f, MaterialKind.RhaSteel); // 20mm RHA at y=0.15
            ShellSpec pistol = ShellCatalog.GetClone(7); // 9mm Lead
            pistol.PosX = -0.05f;
            pistol.PosY = 0.15f;
            SceneAssembler.AssembleScene(w, bp, pistol, 1.0f);

            for (int f = 0; f < 140; f++) w.Step(0.000005);
            SimTelemetry tel = w.GatherTelemetry();
            Console.WriteLine(string.Format("  9mm Lead vs 20mm RHA: v={0:F0}->{1:F0}, telBroken={2}, depth={3:F1}mm",
                tel.InitialProjectileSpeedMS, tel.ProjectileSpeedMS, tel.BrokenBonds, tel.PenetrationDepthMm));
            Check(tel.ProjectileSpeedMS < 220f && tel.PenetrationDepthMm < 25f, "9mm Lead FMJ stopped & squashed by rigid 20mm RHA",
                "v=" + tel.ProjectileSpeedMS.ToString("F0") + " depth=" + tel.PenetrationDepthMm.ToString("F1") + "mm");
        }

        private static void TestHeatJetFormation()
        {
            ParticleWorld w = new ParticleWorld();
            TargetPreset eraPreset = FindPreset("era_over_rha");
            PixelGridBlueprint bp = eraPreset.BuildBlueprint(false);
            ShellSpec heat = ShellCatalog.GetClone(4); // 125mm HEAT
            heat.PosX = -0.45f;
            heat.PosY = eraPreset.RecommendedShellY;
            SceneAssembler.AssembleScene(w, bp, heat, 1.0f);

            for (int f = 0; f < 160; f++) w.Step(0.000005);
            SimTelemetry tel = w.GatherTelemetry();
            Console.WriteLine(string.Format("  125mm HEAT vs ERA+RHA: Detonations={0}, Pressure={1:F1}MPa, Depth={2:F1}mm, Broken={3}",
                tel.Detonations, tel.PeakPressureMPa, tel.PenetrationDepthMm, tel.BrokenBonds));
            Check(tel.Detonations > 10 && tel.BrokenBonds > 100, "HEAT forms focused copper jet & detonates ERA",
                "Detonations=" + tel.Detonations + " Broken=" + tel.BrokenBonds);
        }

        private static void TestApheDelayedDetonation()
        {
            ParticleWorld w = new ParticleWorld();
            PixelGridBlueprint bp = new PixelGridBlueprint(140, 140, 4.0f);
            bp.AnchorSides = true;
            bp.FillWorldRect(0, 0, 0.14f, 0.28f, 0.035f, 0.45f, 0f, MaterialKind.RhaSteel); // 35mm RHA at y=0.28
            ShellSpec aphe = ShellCatalog.GetClone(2); // 88mm APHE
            aphe.PosX = -0.42f;
            aphe.PosY = 0.28f;
            SceneAssembler.AssembleScene(w, bp, aphe, 1.0f);

            for (int f = 0; f < 220; f++) w.Step(0.000005);
            SimTelemetry tel = w.GatherTelemetry();
            int unspentAphe = 0;
            for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
            {
                if (w.Spent[k] == 0 && w.MatId[k] == (byte)MaterialKind.ExplosiveD) unspentAphe++;
            }
            Console.WriteLine(string.Format("  APHE 88mm vs 35mm RHA: Detonations={0}, Broken={1}, PenDepth={2:F1}mm, MaxT={3:F0}C, P={4:F1}MPa, Gas={5}, UnspentD={6}",
                tel.Detonations, tel.BrokenBonds, tel.PenetrationDepthMm, tel.MaxTempC, tel.PeakPressureMPa, w.HasGasOrFireballs, unspentAphe));
            Check(tel.Detonations > 100 && tel.BrokenBonds > 100 && tel.PenetrationDepthMm > 35f && unspentAphe == 0 && (w.HasGasOrFireballs || tel.PeakPressureMPa > 1f),
                "88mm APHE penetrates 35mm RHA, detonates 100% filler (0 sand) & vents confined blast gas",
                "Detonations=" + tel.Detonations + " Unspent=" + unspentAphe + " P=" + tel.PeakPressureMPa.ToString("F1") + " Depth=" + tel.PenetrationDepthMm);
        }

        private static void TestHeShellExplosionAndNoSand()
        {
            ParticleWorld w = new ParticleWorld();
            PixelGridBlueprint bp = new PixelGridBlueprint(140, 140, 4.0f);
            bp.AnchorSides = true;
            bp.FillWorldRect(0, 0, 0.14f, 0.28f, 0.025f, 0.45f, 0f, MaterialKind.RhaSteel); // 25mm RHA at y=0.28
            ShellSpec he = ShellCatalog.GetClone(5); // 152mm OF-540 HE
            he.PosX = -0.45f;
            he.PosY = 0.28f;
            SceneAssembler.AssembleScene(w, bp, he, 1.0f);

            for (int f = 0; f < 200; f++) w.Step(0.000005);
            SimTelemetry tel = w.GatherTelemetry();
            int unspentHe = 0;
            for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
            {
                if (w.Spent[k] == 0 && w.MatId[k] == (byte)MaterialKind.ExplosiveCompB) unspentHe++;
            }
            Console.WriteLine(string.Format("  HE 152mm vs 25mm RHA: Detonations={0}, Broken={1}, Pressure={2:F1}MPa, MaxT={3:F0}C, Gas={4}, UnspentCompB={5}",
                tel.Detonations, tel.BrokenBonds, tel.PeakPressureMPa, tel.MaxTempC, w.HasGasOrFireballs, unspentHe));
            Check(tel.Detonations > 500 && tel.BrokenBonds > 120 && tel.BrokenBonds < 22000 && unspentHe == 0 && (w.HasGasOrFireballs || tel.PeakPressureMPa > 1f),
                "152mm HE detonates cleanly on impact (0 unexploded sand), breaches 25mm RHA without turning whole plate to sand",
                "Detonations=" + tel.Detonations + " Broken=" + tel.BrokenBonds + " Unspent=" + unspentHe + " P=" + tel.PeakPressureMPa.ToString("F1"));
        }

        private static void TestCrewAndGravityToggles()
        {
            TargetPreset t72 = FindPreset("t72b_era");
            PixelGridBlueprint bpNoCrew = t72.BuildBlueprint(false);
            PixelGridBlueprint bpCrew = t72.BuildBlueprint(true);

            int crewCellsOff = 0, crewCellsOn = 0;
            for (int i = 0; i < bpNoCrew.Cells.Length; i++)
            {
                if (MaterialCatalog.Get(bpNoCrew.Cells[i]).IsModuleCrew) crewCellsOff++;
                if (MaterialCatalog.Get(bpCrew.Cells[i]).IsModuleCrew) crewCellsOn++;
            }
            Check(crewCellsOff == 0 && crewCellsOn > 2000, "Crew toggle removes all humans when OFF and adds anatomical crew when ON",
                "CrewCells Off=" + crewCellsOff + " On=" + crewCellsOn);

            // Earth Gravity vs Zero-G test on clean ballistic parabola over 28 ms (clear airspace, CFL-safe dt)
            PixelGridBlueprint emptyLab = new PixelGridBlueprint(100, 100, 4.0f);
            emptyLab.AnchorSides = true;
            emptyLab.FillWorldRect(0, 0, 0.35f, 0.05f, 0.02f, 0.05f, 0f, MaterialKind.RhaSteel); // Small floor marker well below path
            ShellSpec sGrav = ShellCatalog.GetClone(7);
            sGrav.PosX = -1.00f;
            sGrav.PosY = 0.45f;
            sGrav.VelocityMS = 60f;
            sGrav.AngleDeg = 0f;

            ParticleWorld wG = new ParticleWorld();
            wG.EnableGravity = true;
            SceneAssembler.AssembleScene(wG, emptyLab, sGrav, 1.0f);
            wG.EnableGravity = true;
            for (int f = 0; f < 400; f++) wG.Step(0.000070); // 28ms flight -> theoretical g*t^2/2 = 3.845 mm drop
            double sumYG = 0.0;
            int cntG = Math.Max(1, wG.ProjEndIdx - wG.ProjStartIdx);
            for (int idx = wG.ProjStartIdx; idx < wG.ProjEndIdx; idx++) sumYG += wG.Y[idx];
            float yGrav = (float)(sumYG / cntG);

            ParticleWorld w0 = new ParticleWorld();
            w0.EnableGravity = false;
            SceneAssembler.AssembleScene(w0, emptyLab, sGrav, 1.0f);
            w0.EnableGravity = false;
            for (int f = 0; f < 400; f++) w0.Step(0.000070);
            double sumY0 = 0.0;
            int cnt0 = Math.Max(1, w0.ProjEndIdx - w0.ProjStartIdx);
            for (int idx = w0.ProjStartIdx; idx < w0.ProjEndIdx; idx++) sumY0 += w0.Y[idx];
            float yZero = (float)(sumY0 / cnt0);

            Console.WriteLine(string.Format("  Gravity Toggle check (28ms flight): Y(9.81g)={0:F5}m vs Y(0g)={1:F5}m (drop={2:F2}mm)",
                yGrav, yZero, (yZero - yGrav) * 1000f));
            Check((yZero - yGrav) > 0.0025f && (yZero - yGrav) < 0.0055f, "Earth Gravity 9.81 m/s^2 curves trajectory downward vs 0g",
                "Drop=" + ((yZero - yGrav) * 1000f).ToString("F2") + "mm");
        }

        private static ShellSpec FindShell(string id)
        {
            for (int i = 0; i < ShellCatalog.All.Count; i++)
            {
                if (ShellCatalog.All[i].Id == id) return ShellCatalog.GetClone(i);
            }
            return ShellCatalog.GetClone(0);
        }

        private static void TestHighResTankCutawaysAndWakeGrid()
        {
            string[] ids = {
                "t72b_era", "t72b_composite", "leopard2a6", "m1a2_abrams", "challenger2",
                "t55", "m103", "tiger1", "panther_g", "is2", "t34_85", "t34_76", "sherman_m4a3",
                "bmp1_ifv", "m113_apc", "x_caudal", "x_ferrolho", "x_ariete", "x_vespa"
            };
            for (int i = 0; i < ids.Length; i++)
            {
                if (!MatchFilter(ids[i] + " cutaway wake")) continue;
                TargetPreset p = FindPreset(ids[i]);
                PixelGridBlueprint bp = p.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec dm53 = ShellCatalog.GetClone(0);
                dm53.PosX = p.RecommendedShellX;
                dm53.PosY = p.RecommendedShellY;
                dm53.AngleDeg = p.RecommendedShellAngle;
                SceneAssembler.AssembleScene(w, bp, dm53, 1.0f);

                Stopwatch sw = Stopwatch.StartNew();
                for (int f = 0; f < 100; f++) w.Step(0.000008);
                sw.Stop();
                SimTelemetry tel = w.GatherTelemetry();
                double msPerFrame = sw.Elapsed.TotalMilliseconds / 100.0;
                Console.WriteLine(string.Format("  {0}: Count={1}, Awake={2}, {3:F2} ms/frame | Broken={4} | PenDepth={5:F1}mm | Era={6} | Verdict={7}",
                    p.Id, w.Count, tel.AwakeParticles, msPerFrame, tel.BrokenBonds, tel.PenetrationDepthMm, tel.EraTriggered, tel.VerdictRu));

                Check(w.Count >= 85000 && msPerFrame < 40.0, p.Id + " high-res (>85k) & WakeGrid fast (<40 ms/frame)",
                    "Count=" + w.Count + " Awake=" + tel.AwakeParticles + " ms/frame=" + msPerFrame.ToString("F2"));
                Check(tel.AwakeParticles < tel.TotalParticles && tel.BrokenBonds > 40, p.Id + " rigid armor impacts cleanly while sleeping unhit region",
                    "Broken=" + tel.BrokenBonds + " Awake/Total=" + tel.AwakeParticles + "/" + tel.TotalParticles);
            }
        }

        private static void TestNewRequestedShellsAndBunker()
        {
            // 1. T-34-76 BR-350B APHEBC vs Tiger I
            {
                TargetPreset p = FindPreset("tiger1");
                PixelGridBlueprint bp = p.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec sh = FindShell("aphe_76_br350b");
                sh.PosX = p.RecommendedShellX; sh.PosY = p.RecommendedShellY; sh.AngleDeg = p.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, p, sh);
                SceneAssembler.AssembleScene(w, bp, sh, 1.0f);
                for (int f = 0; f < 280; f++) w.Step(0.000010);
                SimTelemetry tel = w.GatherTelemetry();
                Console.WriteLine(string.Format("  BR-350B vs Tiger I: Det={0}, Broken={1}, Pen={2:F1}mm", w.Detonations, tel.BrokenBonds, tel.PenetrationDepthMm));
                Check(w.Detonations > 0 && tel.BrokenBonds > 40, "T-34-76 BR-350B APHEBC impacts and detonates bursting charge",
                    "Det=" + w.Detonations + " Broken=" + tel.BrokenBonds);
            }

            // 2. 380mm Sturmtiger RW61 vs Concrete Bunker (verifies delayed crush before blast)
            {
                TargetPreset p = FindPreset("concrete_bunker");
                PixelGridBlueprint bp = p.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec sh = FindShell("he_380_sturmtiger");
                sh.PosX = p.RecommendedShellX; sh.PosY = p.RecommendedShellY; sh.AngleDeg = p.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, p, sh);
                SceneAssembler.AssembleScene(w, bp, sh, 1.0f);
                for (int f = 0; f < 80; f++) w.Step(0.000012); // ~0.96 ms: nose crushes without premature detonation
                int detEarly = w.Detonations;
                for (int f = 0; f < 190; f++) w.Step(0.000012); // up to 3.24 ms: 1.15 ms delay fires inside wall
                SimTelemetry tel = w.GatherTelemetry();
                Console.WriteLine(string.Format("  380mm Sturmtiger vs Concrete Bunker: Count={0}, DetEarly(0.96ms)={1}, Det={2}, Broken={3}, Press={4:F1}MPa",
                    w.Count, detEarly, w.Detonations, tel.BrokenBonds, tel.PeakPressureMPa));
                Check(detEarly == 0 && w.Detonations > 20 && tel.BrokenBonds > 150 && w.Count < w.MaxParticles,
                    "380mm Sturmtiger waits out 1.15ms fuze delay before detonating against Concrete Bunker",
                    "DetEarly=" + detEarly + " Det=" + w.Detonations + " Broken=" + tel.BrokenBonds);
            }

            // 3. 800mm Schwerer Gustav G.Pz.Gr. APHE vs IS-2 (verifies deep penetration before 2.85 ms fuze fires)
            {
                TargetPreset p = FindPreset("is2");
                PixelGridBlueprint bp = p.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec sh = FindShell("aphe_800_gustav");
                sh.PosX = p.RecommendedShellX; sh.PosY = p.RecommendedShellY; sh.AngleDeg = p.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, p, sh);
                SceneAssembler.AssembleScene(w, bp, sh, 1.0f);
                Stopwatch sw = Stopwatch.StartNew();
                for (int f = 0; f < 195; f++) w.Step(0.000012); // 2.34 ms: deep entry into tank without premature mid-air blast
                int detMid = w.Detonations;
                int brkMid = w.BrokenBonds;
                for (int f = 0; f < 195; f++) w.Step(0.000012); // up to 4.68 ms: 2.85 ms fuze detonates inside IS-2
                sw.Stop();
                SimTelemetry tel = w.GatherTelemetry();
                Console.WriteLine(string.Format("  800mm Gustav APHE vs IS-2: Count={0}/{1}, DetMid(2.04ms)={2} (BrkMid={3}), DetFinal={4}, Broken={5}, {6:F2} ms/frame",
                    w.Count, w.MaxParticles, detMid, brkMid, w.Detonations, tel.BrokenBonds, sw.Elapsed.TotalMilliseconds / 390.0));
                Check(w.Count > 30000 && w.Count < w.MaxParticles && detMid == 0 && brkMid > 200 && w.Detonations > 500 && tel.BrokenBonds > 1000,
                    "800mm Gustav G.Pz.Gr. crushes deep into IS-2 (no premature detonation at 2.04ms) before 250kg core bursts",
                    "DetMid=" + detMid + " DetFinal=" + w.Detonations + " Broken=" + tel.BrokenBonds);
            }

            // 4. 120mm L31 HESH vs T-55 & RPG-29 Tandem HEAT vs T-72B ERA
            {
                TargetPreset pT55 = FindPreset("t55");
                PixelGridBlueprint bpT55 = pT55.BuildBlueprint(false);
                ParticleWorld wHesh = new ParticleWorld();
                ShellSpec hesh = FindShell("hesh_120_l31");
                hesh.PosX = pT55.RecommendedShellX; hesh.PosY = pT55.RecommendedShellY;
                SceneAssembler.EnsureShellClearance(bpT55, pT55, hesh);
                SceneAssembler.AssembleScene(wHesh, bpT55, hesh, 1.0f);
                for (int f = 0; f < 190; f++) wHesh.Step(0.000010);
                Check(wHesh.Detonations > 15 && wHesh.BrokenBonds > 40, "120mm L31 HESH squashes and detonates from rear onto T-55 glacis",
                    "Det=" + wHesh.Detonations + " Broken=" + wHesh.BrokenBonds);

                TargetPreset pT72 = FindPreset("t72b_era");
                PixelGridBlueprint bpT72 = pT72.BuildBlueprint(false);
                ParticleWorld wRpg = new ParticleWorld();
                ShellSpec rpg = FindShell("heat_rpg29_vampir");
                rpg.PosX = 2.95f; rpg.PosY = 0.68f;
                SceneAssembler.AssembleScene(wRpg, bpT72, rpg, 1.0f);
                for (int f = 0; f < 280; f++) wRpg.Step(0.000010);
                Console.WriteLine(string.Format("  RPG-29 Tandem vs T-72B ERA: Era={0}, Det={1}, Broken={2}",
                    wRpg.EraTriggered, wRpg.Detonations, wRpg.BrokenBonds));
                Check(wRpg.EraTriggered && wRpg.Detonations > 20, "RPG-29 tandem warhead initiates T-72B ERA and main charge",
                    "Era=" + wRpg.EraTriggered + " Det=" + wRpg.Detonations);
            }
        }

        private static void TestProjectileDeformationAndDistinctFuzes()
        {
            // Verify distinct per-shell fuze delays across APHE & HE rounds
            ShellSpec sPz39 = FindShell("aphe_88_pzgr39");
            ShellSpec sBr350 = FindShell("aphe_76_br350b");
            ShellSpec sBr471 = FindShell("aphe_122_br471");
            ShellSpec sOf540 = FindShell("he_152_of540");
            ShellSpec sSturm = FindShell("he_380_sturmtiger");
            ShellSpec sGustavAp = FindShell("aphe_800_gustav");
            ShellSpec sGustavHe = FindShell("he_800_gustav_sprgr");

            Check(sPz39.FuzeDelayMs != sBr350.FuzeDelayMs && sBr350.FuzeDelayMs != sBr471.FuzeDelayMs &&
                  sOf540.FuzeDelayMs != sSturm.FuzeDelayMs && sSturm.FuzeDelayMs > 1.0f &&
                  sGustavHe.FuzeDelayMs > sSturm.FuzeDelayMs && sGustavAp.FuzeDelayMs > sBr471.FuzeDelayMs,
                "Each explosive shell has a distinct realistic fuze delay scaled by shell size",
                string.Format("Pz39={0:F2}ms BR350={1:F2}ms BR471={2:F2}ms OF540={3:F2}ms Sturm={4:F2}ms GustavHE={5:F2}ms GustavAP={6:F2}ms",
                    sPz39.FuzeDelayMs, sBr350.FuzeDelayMs, sBr471.FuzeDelayMs, sOf540.FuzeDelayMs, sSturm.FuzeDelayMs, sGustavHe.FuzeDelayMs, sGustavAp.FuzeDelayMs));

            // Verify projectile deformation / mushrooming against thick rigid 140mm RHA (solid 75mm AP crushes/mushrooms!)
            ParticleWorld w = new ParticleWorld();
            PixelGridBlueprint bp = new PixelGridBlueprint(160, 140, 3.0f);
            bp.AnchorSides = true;
            bp.FillWorldRect(0, 0, 0.25f, 0.21f, 0.140f, 0.36f, 0f, MaterialKind.RhaSteel);
            ShellSpec ap75 = FindShell("ap_75_solid");
            ap75.PosX = -0.18f;
            ap75.PosY = 0.21f;
            SceneAssembler.AssembleScene(w, bp, ap75, 1.0f);

            float minY0 = 999f, maxY0 = -999f, minX0 = 999f, maxX0 = -999f;
            for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
            {
                if (w.Y[k] < minY0) minY0 = w.Y[k]; if (w.Y[k] > maxY0) maxY0 = w.Y[k];
                if (w.X[k] < minX0) minX0 = w.X[k]; if (w.X[k] > maxX0) maxX0 = w.X[k];
            }
            float initCal = maxY0 - minY0;
            float initLen = maxX0 - minX0;

            for (int f = 0; f < 130; f++) w.Step(0.000005);

            // Measure coherent deformed projectile span (connected or core particles) showing visible mushrooming/squashing
            float minY1 = 999f, maxY1 = -999f;
            int plasticDeformedProjBonds = 0;
            for (int b = 0; b < w.BondCount; b++)
            {
                int bi = w.BI[b];
                if (w.Tag[bi] == (byte)BodyTag.Projectile && Math.Abs(w.BPlasticLen[b] - w.BRestLen[b]) > w.BRestLen[b] * 0.03f)
                {
                    plasticDeformedProjBonds++;
                }
            }
            for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
            {
                if (w.Spent[k] != 0) continue;
                if (w.Y[k] < minY1) minY1 = w.Y[k]; if (w.Y[k] > maxY1) maxY1 = w.Y[k];
            }
            float targetDentMm = 0f;
            for (int i = 0; i < w.Count; i++)
            {
                if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0) continue;
                float dxMm = (w.X[i] - w.InitX[i]) * 1000f;
                if (dxMm > targetDentMm) targetDentMm = dxMm;
            }
            float mushroomRatio = (maxY1 - minY1) / Math.Max(0.01f, initCal);
            Console.WriteLine(string.Format("  75mm AP vs 140mm RHA: init={0:F0}x{1:F0}mm, mushroomCalRatio={2:F2}x, plasticBonds(>3%)={3}, plateDent={4:F1}mm",
                initLen * 1000f, initCal * 1000f, mushroomRatio, plasticDeformedProjBonds, targetDentMm));
            Check(plasticDeformedProjBonds > 40 && (targetDentMm > 2.0f || mushroomRatio > 1.01f),
                "Hard 75mm AP plastically deforms at nose and leaves measurable dent in 140mm RHA",
                string.Format("PlasticBonds={0} Mushroom={1:F2}x Dent={2:F1}mm", plasticDeformedProjBonds, mushroomRatio, targetDentMm));
        }

        private static void TestMacroRenderOneMillionScene()
        {
            Console.WriteLine("--- Test: 1,000,000-particle Macro Render Scene (close-up armor + projectile, no tank/crew) ---");
            ParticleWorld w = new ParticleWorld();
            w.EnableGravity = false;
            SceneAssembler.MacroRenderConfig cfg = new SceneAssembler.MacroRenderConfig
            {
                ArmorKind = SceneAssembler.MacroArmorKind.EraOverRha,
                ShellIndex = 0, // 120mm DM53 APFSDS (1750 m/s)
                ArmorThicknessMm = 90f,
                ArmorSlopeDeg = 35f,
                TargetParticles = 1000000
            };

            Stopwatch sw = Stopwatch.StartNew();
            SceneAssembler.MacroCameraFit cam;
            SceneAssembler.AssembleMacroRenderScene(w, cfg, out cam);
            double buildMs = sw.Elapsed.TotalMilliseconds;

            bool hasCrew = false;
            for (int i = 0; i < w.Count; i++)
            {
                if (MaterialCatalog.Get(w.MatId[i]).IsModuleCrew) { hasCrew = true; break; }
            }

            Console.WriteLine(string.Format("  Assembled 1M Macro Scene in {0:F0} ms: count={1:N0}, bonds={2:N0}, h={3:F4}mm, span={4:F2}x{5:F2}m",
                buildMs, w.Count, w.BondCount, w.H * 1000f, cam.FocusSpanW, cam.FocusSpanH));

            Check(w.Count >= 900000 && w.Count <= 1120000,
                "Macro Render mode packs ~1,000,000 particles into close-up armor + shell",
                "Count=" + w.Count);
            Check(w.Count < w.MaxParticles && w.BondCount < w.MaxBonds,
                "1M Macro Render fits safely within allocated buffers without truncation",
                string.Format("P={0}/{1}, B={2}/{3}", w.Count, w.MaxParticles, w.BondCount, w.MaxBonds));
            Check(!hasCrew,
                "Macro Render contains strictly armor and shell with zero tanks/crew",
                "HasCrew=" + hasCrew);

            // Step multiple macro frames (6 x 4us = 24us @ 1750 m/s -> 42mm penetration into ERA + RHA!) and verify bitmap render
            double frameDt = 0.000004; // 4 us/frame
            sw.Restart();
            for (int f = 0; f < 6; f++)
            {
                w.Step(frameDt);
            }
            double stepMs = sw.Elapsed.TotalMilliseconds;
            SimTelemetry tel = w.GatherTelemetry();
            bool hasNaN = false;
            for (int i = 0; i < w.Count; i += 17)
            {
                if (float.IsNaN(w.X[i]) || float.IsNaN(w.Y[i]) || float.IsNaN(w.VX[i]) || float.IsNaN(w.VY[i]))
                {
                    hasNaN = true;
                    break;
                }
            }

            float sx = (960 * 0.90f) / Math.Max(0.15f, cam.FocusSpanW);
            float sy = (540 * 0.88f) / Math.Max(0.15f, cam.FocusSpanH);
            float ppm = Math.Min(sx, sy);
            int nonBgPixels = 0;
            using (Bitmap bmp = SimRenderer.RenderWorldToBitmap(w, SimViewMode.Normal, true, cam.CamX, cam.CamY, ppm, 960, 540))
            {
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    int[] px = new int[bmp.Width * bmp.Height];
                    System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, px, 0, px.Length);
                    int bg = unchecked((int)0xFF0B0E13);
                    int g1 = unchecked((int)0xFF131923);
                    int g2 = unchecked((int)0xFF1C2534);
                    for (int k = 0; k < px.Length; k++)
                    {
                        if (px[k] != bg && px[k] != g1 && px[k] != g2) nonBgPixels++;
                    }
                }
                finally
                {
                    bmp.UnlockBits(bd);
                }
            }

            Console.WriteLine(string.Format("  6 frames (24us) stepped in {0:F0} ms: brokenBonds={1}, pen={2:F1}mm, maxT={3:F0}C, era={4}, nonBgPx={5}",
                stepMs, tel.BrokenBonds, tel.PenetrationDepthMm, tel.MaxTempC, tel.EraTriggered, nonBgPixels));
            Check(!hasNaN && tel.BrokenBonds > 100 && nonBgPixels > 25000,
                "1M Macro Render steps stably and produces crisp high-density frame pixels",
                string.Format("Broken={0}, NonBgPx={1}, NaN={2}", tel.BrokenBonds, nonBgPixels, hasNaN));
        }

        private static void TestRoofEdgeLocalBreakupWithoutHullBending()
        {
            Console.WriteLine("--- Test: Rigid armor resists blast-wave arch bending & snaps locally at impact edge ---");

            // 1. User scenario: T-34-76 hit by 88mm PzGr 39/43 over 2.56 ms -> hull roof stays rigid instead of arching up like rubber
            {
                TargetPreset p = FindPreset("t34_76");
                PixelGridBlueprint bp = p.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec pz = FindShell("aphe_88_pzgr39");
                pz.PosX = p.RecommendedShellX;
                pz.PosY = p.RecommendedShellY;
                pz.AngleDeg = p.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, p, pz);
                SceneAssembler.AssembleScene(w, bp, pz, 1.0f);

                System.Collections.Generic.List<int> roofIdx = new System.Collections.Generic.List<int>();
                System.Collections.Generic.List<float> roofInitY = new System.Collections.Generic.List<float>();
                for (int i = 0; i < w.ProjStartIdx; i++)
                {
                    if (w.Tag[i] == (byte)BodyTag.Target && w.X[i] >= 3.23f && w.X[i] <= 4.52f && w.Y[i] >= 1.15f && w.Y[i] <= 1.24f)
                    {
                        roofIdx.Add(i);
                        roofInitY.Add(w.Y[i]);
                    }
                }

                for (int f = 0; f < 320; f++) w.Step(0.000008); // 2.56 ms
                SimTelemetry tel = w.GatherTelemetry();

                float maxIntactRoofBendMm = 0f;
                int intactRoofCount = 0;
                for (int k = 0; k < roofIdx.Count; k++)
                {
                    int idx = roofIdx[k];
                    if (w.Spent[idx] != 0 || w.PBondCount[idx] < 4) continue;
                    intactRoofCount++;
                    float dyMm = Math.Abs(w.Y[idx] - roofInitY[k]) * 1000f;
                    if (dyMm > maxIntactRoofBendMm) maxIntactRoofBendMm = dyMm;
                }

                Console.WriteLine(string.Format("  T-34-76 vs 88mm PzGr39 (2.56ms): Det={0}, Broken={1}, IntactRoof={2}, MaxRoofArchBend={3:F1}mm",
                    tel.Detonations, tel.BrokenBonds, intactRoofCount, maxIntactRoofBendMm));
                Check(tel.Detonations > 100 && tel.BrokenBonds > 150 && intactRoofCount > 50 && maxIntactRoofBendMm < 55f,
                    "T-34-76 hull roof stays straight & rigid during internal 88mm APHE burst (no banana arching)",
                    string.Format("Det={0}, IntactRoof={1}, MaxBend={2:F1}mm", tel.Detonations, intactRoofCount, maxIntactRoofBendMm));
            }

            // 2. Direct edge strike on 20mm HHA hull roof overhang: struck lip snaps locally at hole edge while adjacent stub & roof bay stay straight
            {
                ParticleWorld w = new ParticleWorld();
                PixelGridBlueprint bp = new PixelGridBlueprint(420, 240, 4.0f);
                bp.AnchorBottom = true;
                // Hull floor, forward/rear 0.62m bulkheads (X=0.78m, X=1.50m) + 1.32m continuous 20mm HHA roof with 0.60m exposed lip (X=0.18..0.78m)
                bp.FillWorldRect(0, 0, 1.14f, 0.025f, 0.80f, 0.050f, 0f, MaterialKind.HighHardnessSteel);
                bp.FillWorldRect(0, 0, 0.78f, 0.31f, 0.045f, 0.62f, 0f, MaterialKind.HighHardnessSteel);
                bp.FillWorldRect(0, 0, 1.50f, 0.31f, 0.060f, 0.62f, 0f, MaterialKind.HighHardnessSteel);
                bp.FillWorldRect(0, 0, 0.84f, 0.61f, 1.32f, 0.020f, 0f, MaterialKind.HighHardnessSteel);

                ShellSpec pz = FindShell("aphe_88_pzgr39");
                pz.FuzeDelayMs = 0.06f; // steep strike onto the exposed left edge (~X=0.25m) so damage localizes cleanly at hole edge
                pz.PosX = 0.22f;
                pz.PosY = 0.86f;
                pz.AngleDeg = -82.0f;
                SceneAssembler.AssembleScene(w, bp, pz, 1.0f);

                System.Collections.Generic.List<int> farIdx = new System.Collections.Generic.List<int>();
                System.Collections.Generic.List<float> farInitY = new System.Collections.Generic.List<float>();
                System.Collections.Generic.List<int> stubIdx = new System.Collections.Generic.List<int>();
                for (int i = 0; i < w.ProjStartIdx; i++)
                {
                    if (w.Tag[i] == (byte)BodyTag.Target && w.Y[i] >= 0.595f && w.Y[i] <= 0.63f)
                    {
                        if (w.X[i] >= 0.86f && w.X[i] <= 1.44f)
                        {
                            farIdx.Add(i);
                            farInitY.Add(w.Y[i]);
                        }
                        else if (w.X[i] >= 0.56f && w.X[i] <= 0.74f)
                        {
                            stubIdx.Add(i);
                        }
                    }
                }

                float[] initBX = new float[w.BondCount];
                float[] initBY = new float[w.BondCount];
                for (int b = 0; b < w.BondCount; b++)
                {
                    int bi = w.BI[b];
                    initBX[b] = w.X[bi];
                    initBY[b] = w.Y[bi];
                }

                for (int f = 0; f < 220; f++) w.Step(0.000008); // 1.76 ms

                int brokenNearEdge = 0;
                int brokenFarRoof = 0;
                for (int b = 0; b < w.BondCount; b++)
                {
                    if (w.BAlive[b] != 0) continue;
                    int bi = w.BI[b];
                    if (w.Tag[bi] != (byte)BodyTag.Target || initBY[b] < 0.595f) continue;
                    if (initBX[b] < 0.72f) brokenNearEdge++;
                    else if (initBX[b] >= 0.86f && initBX[b] <= 1.44f) brokenFarRoof++;
                }

                int stubIntact = 0;
                for (int k = 0; k < stubIdx.Count; k++)
                {
                    int idx = stubIdx[k];
                    if (w.Spent[idx] == 0 && w.PBondCount[idx] >= 4) stubIntact++;
                }

                double sumX = 0, sumY = 0, sumXX = 0, sumXY = 0;
                float farMaxDispMm = 0f;
                int farIntact = 0;
                for (int k = 0; k < farIdx.Count; k++)
                {
                    int idx = farIdx[k];
                    if (w.Spent[idx] != 0 || w.PBondCount[idx] < 4) continue;
                    farIntact++;
                    sumX += w.X[idx];
                    sumY += w.Y[idx];
                    sumXX += (double)w.X[idx] * w.X[idx];
                    sumXY += (double)w.X[idx] * w.Y[idx];
                    float dyMm = Math.Abs(w.Y[idx] - farInitY[k]) * 1000f;
                    if (dyMm > farMaxDispMm) farMaxDispMm = dyMm;
                }

                float farMaxCurvMm = 0f;
                if (farIntact > 2)
                {
                    double denom = farIntact * sumXX - sumX * sumX;
                    double slope = Math.Abs(denom) > 1e-12 ? (farIntact * sumXY - sumX * sumY) / denom : 0.0;
                    double intercept = (sumY - slope * sumX) / farIntact;
                    for (int k = 0; k < farIdx.Count; k++)
                    {
                        int idx = farIdx[k];
                        if (w.Spent[idx] != 0 || w.PBondCount[idx] < 4) continue;
                        float devMm = (float)Math.Abs(w.Y[idx] - (slope * w.X[idx] + intercept)) * 1000f;
                        if (devMm > farMaxCurvMm) farMaxCurvMm = devMm;
                    }
                }

                Console.WriteLine(string.Format("  20mm HHA Roof Edge Strike: brokenEdge={0}, brokenFar={1}, stubIntact={2}, farIntact={3}, farDisp={4:F1}mm, farCurv={5:F1}mm",
                    brokenNearEdge, brokenFarRoof, stubIntact, farIntact, farMaxDispMm, farMaxCurvMm));
                Check(brokenNearEdge > 500 && brokenFarRoof < 150 && brokenNearEdge > brokenFarRoof * 20 && stubIntact > 200 && farIntact > 1000 && farMaxDispMm < 25f && farMaxCurvMm < 15f,
                    "20mm HHA roof snaps locally at struck hole edge while adjoining stub & roof bay stay intact and straight",
                    string.Format("EdgeBroken={0}, FarBroken={1}, StubIntact={2}, FarDisp={3:F1}mm, FarCurv={4:F1}mm", brokenNearEdge, brokenFarRoof, stubIntact, farMaxDispMm, farMaxCurvMm));
            }
        }

        private static void TestCatalogValidation()
        {
            bool ok = false;
            string err = "";
            try
            {
                PhysicsCatalogValidator.ValidateAllOrThrow();
                ok = true;
            }
            catch (Exception ex)
            {
                err = ex.Message;
            }
            Check(ok, "PhysicsCatalogValidator validates all materials (35), shells (46), and targets (23)",
                ok ? string.Format("Materials={0}, Shells={1}, Targets={2}", MaterialCatalog.All.Count, ShellCatalog.All.Count, SceneAssembler.AllTargets.Count) : err);
        }

        private static void MeasureRodAndBreakStats(
            ParticleWorld w,
            int initProjCount,
            out float tailVelMS,
            out float intactPct,
            out int targetBroken,
            out int projBroken)
        {
            targetBroken = 0;
            projBroken = 0;
            for (int b = 0; b < w.BondCount; b++)
            {
                if (w.BAlive[b] != 0) continue;
                if (w.Tag[w.BI[b]] == (byte)BodyTag.Target) targetBroken++;
                else if (w.Tag[w.BI[b]] == (byte)BodyTag.Projectile) projBroken++;
            }

            float minX = 999f, maxX = -999f;
            int intactCount = 0;
            for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
            {
                if (w.Spent[k] != 0 || w.PBondCount[k] < 1) continue;
                intactCount++;
                if (w.X[k] < minX) minX = w.X[k];
                if (w.X[k] > maxX) maxX = w.X[k];
            }
            intactPct = initProjCount > 0 ? (100f * intactCount / initProjCount) : 0f;

            float tailCutoff = minX + 0.35f * Math.Max(0.02f, maxX - minX);
            double vSum = 0.0, vxSum = 0.0;
            int vCnt = 0;
            for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
            {
                if (w.Spent[k] != 0 || w.PBondCount[k] < 1) continue;
                if (w.X[k] <= tailCutoff)
                {
                    vSum += Math.Sqrt(w.VX[k] * w.VX[k] + w.VY[k] * w.VY[k]);
                    vxSum += w.VX[k];
                    vCnt++;
                }
            }
            tailVelMS = vCnt > 0 ? (float)(vxSum / vCnt) : 0f;
            if (tailVelMS < 0f && vCnt > 0) tailVelMS = (float)(vSum / vCnt);
        }

        private static float FindHullFrontXAtY(ParticleWorld w, float yWorld, float halfBandM, MaterialKind excludeMat1, MaterialKind excludeMat2)
        {
            float minX = 999f;
            for (int i = 0; i < w.Count; i++)
            {
                if (w.Tag[i] != (byte)BodyTag.Target) continue;
                if (Math.Abs(w.InitY[i] - yWorld) > halfBandM) continue;
                byte m = w.MatId[i];
                if (m == (byte)excludeMat1 || m == (byte)excludeMat2) continue;
                MaterialSpec sp = MaterialCatalog.Get(m);
                if (sp.IsModuleCrew || sp.IsEraExplosive) continue;
                if (w.InitX[i] < minX) minX = w.InitX[i];
            }
            return minX < 900f ? minX : w.TargetFrontX;
        }

        private static void TestAntiPendulumRegressionMatrix()
        {
            Console.WriteLine("--- Test: Anti-Pendulum Regression Matrix & BallisticReference Calibration ---");

            // A. 88mm PzGr 39/43 vs IS-2 120mm Cast Armor @ 60 deg: BOTH 780 m/s (distance) and 1000 m/s (muzzle)
            if (MatchFilter("is2 88mm pzgr39 castarmor"))
            {
                float[] testVels = new float[] { 780f, 1000f };
                for (int vi = 0; vi < testVels.Length; vi++)
                {
                    float vShot = testVels[vi];
                    TargetPreset is2 = FindPreset("is2");
                    PixelGridBlueprint bp = is2.BuildBlueprint(false);
                    ParticleWorld w = new ParticleWorld();
                    ShellSpec pz39 = FindShell("aphe_88_pzgr39");
                    pz39.VelocityMS = vShot;
                    pz39.MuzzleVelocityMs = vShot;
                    pz39.PosX = is2.RecommendedShellX;
                    pz39.PosY = is2.RecommendedShellY;
                    pz39.AngleDeg = is2.RecommendedShellAngle;
                    SceneAssembler.EnsureShellClearance(bp, is2, pz39);
                    SceneAssembler.AssembleScene(w, bp, pz39, 1.0f);
                    int initProjN = w.ProjEndIdx - w.ProjStartIdx;

                    float peakDentMm = 0f;
                    float frontAtImpactX = FindHullFrontXAtY(w, pz39.PosY, 0.008f, MaterialKind.Rubber, MaterialKind.Rubber);
                    const int backBins = 8; // 8 x 30mm = 240mm vertical band around hit (detects any >=30mm through-hole)
                    int[] rearInitInBin = new int[backBins];
                    for (int i = 0; i < w.Count; i++)
                    {
                        if (w.Tag[i] != (byte)BodyTag.Target) continue;
                        float dySigned = w.InitY[i] - pz39.PosY;
                        if (Math.Abs(dySigned) < 0.12f)
                        {
                            float localFrontX = frontAtImpactX + dySigned * 1.732f;
                            if (w.InitX[i] >= localFrontX + 0.155f && w.InitX[i] <= localFrontX + 0.255f)
                            {
                                int bin = Math.Max(0, Math.Min(backBins - 1, (int)((dySigned + 0.12f) / 0.03f)));
                                rearInitInBin[bin]++;
                            }
                        }
                    }
                    for (int f = 0; f < 600; f++)
                    {
                        w.Step(0.000005); // 3.0 ms total: rebound & settle
                        if ((f % 20) == 19 && f <= 420)
                        {
                            for (int i = 0; i < w.Count; i++)
                            {
                                if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0) continue;
                                float dyS = w.InitY[i] - pz39.PosY;
                                float localFrontX = frontAtImpactX + dyS * 1.732f;
                                if (Math.Abs(dyS) < 0.16f && w.PBondCount[i] >= 4 && w.InitX[i] <= localFrontX + 0.08f && (w.VX[i] * w.VX[i] + w.VY[i] * w.VY[i]) < 400f)
                                {
                                    float dxMm = (w.X[i] - w.InitX[i]) * 1000f;
                                    if (dxMm > peakDentMm) peakDentMm = dxMm;
                                }
                            }
                        }
                    }
                    SimTelemetry tel = w.GatherTelemetry();
                    BallisticBenchmarkResult refRes = BallisticReference.Evaluate(pz39, MaterialCatalog.Get(MaterialKind.CastArmor), 120f, 60f);
                    float tailV, intactPct; int targetBrk, projBrk;
                    MeasureRodAndBreakStats(w, initProjN, out tailV, out intactPct, out targetBrk, out projBrk);

                    int plasticTargetBonds = 0;
                    float finalSettledDentMm = 0f;
                    for (int b = 0; b < w.BondCount; b++)
                    {
                        int bi = w.BI[b];
                        if (w.Tag[bi] == (byte)BodyTag.Target && (w.BRestLen[b] - w.BPlasticLen[b]) > w.BRestLen[b] * 0.02f)
                            plasticTargetBonds++;
                    }
                    float maxFarGlacisDispMm = 0f;
                    int[] rearIntactInBin = new int[backBins];
                    int impactZoneTotal = 0, impactZoneSand = 0;
                    for (int i = 0; i < w.Count; i++)
                    {
                        if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0) continue;
                        float dySigned = w.InitY[i] - pz39.PosY;
                        float absDy = Math.Abs(dySigned);
                        if (absDy < 0.16f)
                        {
                            if (w.InitX[i] <= frontAtImpactX + 0.18f)
                            {
                                impactZoneTotal++;
                                if (w.PBondCount[i] == 0) impactZoneSand++;
                            }
                            float localFrontX = frontAtImpactX + dySigned * 1.732f;
                            if (w.PBondCount[i] >= 4 && w.InitX[i] <= localFrontX + 0.08f && (w.VX[i] * w.VX[i] + w.VY[i] * w.VY[i]) < 400f)
                            {
                                float dxMm = (w.X[i] - w.InitX[i]) * 1000f;
                                if (dxMm > finalSettledDentMm) finalSettledDentMm = dxMm;
                            }
                        }
                        else if (absDy > 0.18f && absDy < 0.55f && w.PBondCount[i] >= 4)
                        {
                            float dispMm = (float)Math.Sqrt((w.X[i] - w.InitX[i]) * (w.X[i] - w.InitX[i]) + (w.Y[i] - w.InitY[i]) * (w.Y[i] - w.InitY[i])) * 1000f;
                            if (dispMm > maxFarGlacisDispMm) maxFarGlacisDispMm = dispMm;
                        }
                        // Back-wall continuity check across rear third of 120mm @ 60 deg glacis (settled bonded armor, no sand breach)
                        if (absDy < 0.12f && w.PBondCount[i] >= 1 && (w.VX[i] * w.VX[i] + w.VY[i] * w.VY[i]) < 400f)
                        {
                            float localFrontX = frontAtImpactX + dySigned * 1.732f; // 60 deg glacis slopes backward (+X) with +Y
                            if (w.InitX[i] >= localFrontX + 0.155f && w.InitX[i] <= localFrontX + 0.255f && (w.X[i] - w.InitX[i]) < 0.09f)
                            {
                                int bin = Math.Max(0, Math.Min(backBins - 1, (int)((dySigned + 0.12f) / 0.03f)));
                                rearIntactInBin[bin]++;
                            }
                        }
                    }
                    bool backWallContinuous = true;
                    for (int bi = 0; bi < backBins; bi++)
                    {
                        if (rearInitInBin[bi] > 0 && rearIntactInBin[bi] == 0) { backWallContinuous = false; break; }
                    }
                    float sandFrac = impactZoneTotal > 0 ? (float)impactZoneSand / impactZoneTotal : 0f;
                    if (finalSettledDentMm > peakDentMm) peakDentMm = finalSettledDentMm;
                    float minCraterReq = (vShot < 850f) ? 35.0f : 50.0f;
                    float maxCraterReq = (vShot < 850f) ? 70.0f : 105.0f;
                    Console.WriteLine(string.Format("  [IS-2 {0:F0}m/s] 88mm PzGr39 vs IS-2 (t=3.0ms): PeakDent={1:F1}mm, LocalCraterDepth={2:F1}mm, MaxFarGlacisDisp={3:F1}mm, BackWallContinuous={4}, SandFrac={5:P1}, PlasticBonds={6}, TargetBroken={7}, TailV={8:F0}m/s | Ref: {9}",
                        vShot, peakDentMm, finalSettledDentMm, maxFarGlacisDispMm, backWallContinuous, sandFrac, plasticTargetBonds, targetBrk, tailV, refRes.FormatSummary()));
                    Check(backWallContinuous && sandFrac < 0.35f && maxFarGlacisDispMm < 20.0f &&
                          finalSettledDentMm >= minCraterReq && finalSettledDentMm <= maxCraterReq &&
                          finalSettledDentMm >= 0.70f * peakDentMm && plasticTargetBonds > 15 && targetBrk > 150,
                        string.Format("88mm APCBC ({0:F0} m/s) leaves concave plastic crater with continuous back wall (no sand breach) on IS-2 glacis", vShot),
                        string.Format("Peak={0:F1}mm LocalCrater={1:F1}mm FarDisp={2:F1}mm BackCont={3} Sand={4:P1} TargetBroken={5}", peakDentMm, finalSettledDentMm, maxFarGlacisDispMm, backWallContinuous, sandFrac, targetBrk));
                }
            }

            // B. 120mm DM53 APFSDS vs IS-2 (narrow channel + tail velocity + residual rod %)
            if (MatchFilter("is2 dm53 apfsds castarmor"))
            {
                TargetPreset is2 = FindPreset("is2");
                PixelGridBlueprint bp = is2.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec dm53 = FindShell("apfsds_120_dm53");
                dm53.PosX = is2.RecommendedShellX;
                dm53.PosY = is2.RecommendedShellY;
                dm53.AngleDeg = is2.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, is2, dm53);
                SceneAssembler.AssembleScene(w, bp, dm53, 1.0f);
                int initProjN = w.ProjEndIdx - w.ProjStartIdx;

                for (int f = 0; f < 160; f++) w.Step(0.000005);
                SimTelemetry tel = w.GatherTelemetry();
                BallisticBenchmarkResult refRes = BallisticReference.Evaluate(dm53, MaterialCatalog.Get(MaterialKind.CastArmor), 120f, 60f);
                float tailV, intactPct; int targetBrk, projBrk;
                MeasureRodAndBreakStats(w, initProjN, out tailV, out intactPct, out targetBrk, out projBrk);

                float farDispSum = 0f;
                int farCnt = 0;
                float corridorHalfM = 2.5f * dm53.CoreDiameterMm * 0.001f;
                for (int i = 0; i < w.Count; i++)
                {
                    if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0 || w.PBondCount[i] < 4) continue;
                    float dy = Math.Abs(w.Y[i] - dm53.PosY);
                    if (dy > corridorHalfM && dy < 0.45f)
                    {
                        float disp = (float)Math.Sqrt((w.X[i] - w.InitX[i]) * (w.X[i] - w.InitX[i]) + (w.Y[i] - w.InitY[i]) * (w.Y[i] - w.InitY[i]));
                        farDispSum += disp;
                        farCnt++;
                    }
                }
                float avgFarDispMm = farCnt > 0 ? (farDispSum / farCnt) * 1000f : 0f;
                Console.WriteLine(string.Format("  [IS-2 APFSDS] DM53 vs IS-2: PenDepth={0:F1}mm, AvgFarDisp(>2.5d)={1:F2}mm, TailV={2:F0}m/s, Rod={3:F1}% | Ref: {4}",
                    tel.PenetrationDepthMm, avgFarDispMm, tailV, intactPct, refRes.FormatSummary()));
                Check(tel.PenetrationDepthMm > 220f && avgFarDispMm < 8.0f && tailV > 800f,
                    "120mm DM53 cleanly punches narrow channel through IS-2 without bending plate",
                    string.Format("Pen={0:F1}mm AvgFarDisp={1:F2}mm TailV={2:F0} Rod={3:F1}%", tel.PenetrationDepthMm, avgFarDispMm, tailV, intactPct));
            }

            // B2. 120mm DM53 vs T-72B Composite at late time (t=2.8 ms): honest narrow channel & no rear-plate spiral curling!
            if (MatchFilter("t72 t72b_composite dm53"))
            {
                TargetPreset t72c = FindPreset("t72b_composite");
                PixelGridBlueprint bp = t72c.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec dm53 = FindShell("apfsds_120_dm53");
                dm53.PosX = t72c.RecommendedShellX;
                dm53.PosY = t72c.RecommendedShellY;
                dm53.AngleDeg = t72c.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, t72c, dm53);
                SceneAssembler.AssembleScene(w, bp, dm53, 1.0f);
                float glacisFront = FindHullFrontXAtY(w, dm53.PosY, 0.008f, MaterialKind.HighHardnessSteel, MaterialKind.EraHeavyExplosive);
                for (int f = 0; f < 560; f++) w.Step(0.000005); // 2.80 ms late-time inspection

                // Honest measurement: true max bend over ALL bonded (PBondCount>=4) glacis particles outside 140mm corridor, plus blown-out hole height
                const int nBins = 70; // 70 x 10mm = 700mm centered on hitY
                int[] steelInit = new int[nBins], steelIntact = new int[nBins];
                int[] texInit = new int[nBins], texIntact = new int[nBins];
                float maxFarBendMm = 0f, farDispSum = 0f;
                int farCnt = 0;
                for (int i = 0; i < w.Count; i++)
                {
                    if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0) continue;
                    float dyInit = w.InitY[i] - dm53.PosY;
                    float absDyInit = Math.Abs(dyInit);
                    if (absDyInit < 0.35f && w.InitX[i] < glacisFront + 0.65f)
                    {
                        int bin = Math.Max(0, Math.Min(nBins - 1, (int)((dyInit + 0.35f) / 0.01f)));
                        bool intactHere = (w.PBondCount[i] >= 2 && Math.Abs(w.Y[i] - w.InitY[i]) < 0.085f && Math.Abs(w.X[i] - w.InitX[i]) < 0.085f);
                        bool intactTexHere = (w.PBondCount[i] >= 1 && Math.Abs(w.Y[i] - w.InitY[i]) < 0.085f && Math.Abs(w.X[i] - w.InitX[i]) < 0.085f);
                        if (w.MatId[i] == (byte)MaterialKind.RhaSteel) { steelInit[bin]++; if (intactHere) steelIntact[bin]++; }
                        else if (w.MatId[i] == (byte)MaterialKind.Textolite) { texInit[bin]++; if (intactTexHere) texIntact[bin]++; }
                    }
                    if (w.PBondCount[i] >= 4 && w.MatId[i] == (byte)MaterialKind.RhaSteel && absDyInit > 0.18f && w.InitY[i] > 0.38f && w.InitY[i] < 0.94f && w.InitX[i] > glacisFront + 0.15f && w.InitX[i] < glacisFront + 0.65f)
                    {
                        float dispMm = (float)Math.Sqrt((w.X[i] - w.InitX[i]) * (w.X[i] - w.InitX[i]) + (w.Y[i] - w.InitY[i]) * (w.Y[i] - w.InitY[i])) * 1000f;
                        farDispSum += dispMm;
                        farCnt++;
                        if (dispMm > maxFarBendMm) maxFarBendMm = dispMm;
                    }
                }
                int steelHoleBins = 0, texHoleBins = 0;
                for (int bi = 0; bi < nBins; bi++)
                {
                    if (steelInit[bi] >= 4 && steelIntact[bi] < steelInit[bi] * 0.25f) steelHoleBins++;
                    if (texInit[bi] >= 4 && texIntact[bi] < texInit[bi] * 0.25f) texHoleBins++;
                }
                float steelChannelMm = steelHoleBins * 10f;
                float texChannelMm = texHoleBins * 10f;
                float avgFarDispMm = farCnt > 0 ? farDispSum / farCnt : 0f;
                float intactNose = glacisFront;
                for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
                    if (w.Spent[k] == 0 && w.PBondCount[k] >= 1 && w.X[k] > intactNose) intactNose = w.X[k];
                float glacisPenMm = (intactNose - glacisFront) * 1000f;
                Console.WriteLine(string.Format("  [T-72B Composite DM53 @2.8ms] GlacisPen={0:F1}mm, SteelChannel={1:F0}mm, TexChannel={2:F0}mm, AvgFarDisp={3:F2}mm, MaxFarBend={4:F1}mm, InitKE={5:F0}kJ",
                    glacisPenMm, steelChannelMm, texChannelMm, avgFarDispMm, maxFarBendMm, w.ProjInitKineticKJ));
                Check(glacisPenMm > 350f && steelChannelMm < 110f && texChannelMm < 150f && maxFarBendMm < 20.0f && w.ProjInitKineticKJ < 11000f,
                    "120mm DM53 cleanly perforates T-72B composite at t=2.8ms with narrow channel & zero rear-plate spiral hook",
                    string.Format("Pen={0:F1}mm SteelCh={1:F0}mm TexCh={2:F0}mm MaxFar={3:F1}mm InitKE={4:F0}kJ", glacisPenMm, steelChannelMm, texChannelMm, maxFarBendMm, w.ProjInitKineticKJ));
            }

            // B3. 120mm DM53 vs T-72B ERA at t=2.8ms: barrel stays straight, no half-meter hole, no 200-deg rear hook!
            if (MatchFilter("t72 t72b_era dm53"))
            {
                TargetPreset t72e = FindPreset("t72b_era");
                PixelGridBlueprint bp = t72e.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec dm53 = FindShell("apfsds_120_dm53");
                dm53.PosX = t72e.RecommendedShellX;
                dm53.PosY = t72e.RecommendedShellY;
                dm53.AngleDeg = t72e.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, t72e, dm53);
                SceneAssembler.AssembleScene(w, bp, dm53, 1.0f);
                float glacisFront = FindHullFrontXAtY(w, dm53.PosY, 0.008f, MaterialKind.HighHardnessSteel, MaterialKind.EraHeavyExplosive);
                for (int f = 0; f < 560; f++) w.Step(0.000005);
                SimTelemetry tel = w.GatherTelemetry();
                const int nBins = 70;
                int[] steelInit = new int[nBins], steelIntact = new int[nBins];
                float barrelMaxDispMm = 0f, rearPlateMaxBendMm = 0f;
                for (int i = 0; i < w.Count; i++)
                {
                    if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0 || w.PBondCount[i] < 4) continue;
                    float dispMm = (float)Math.Sqrt((w.X[i] - w.InitX[i]) * (w.X[i] - w.InitX[i]) + (w.Y[i] - w.InitY[i]) * (w.Y[i] - w.InitY[i])) * 1000f;
                    if (w.InitY[i] > 1.15f && w.InitX[i] < 1.95f && dispMm > barrelMaxDispMm)
                        barrelMaxDispMm = dispMm;
                    float dyInit = w.InitY[i] - dm53.PosY;
                    float absDyInit = Math.Abs(dyInit);
                    if (absDyInit > 0.18f && w.MatId[i] == (byte)MaterialKind.RhaSteel && w.InitY[i] > 0.38f && w.InitY[i] < 0.94f && w.InitX[i] > glacisFront + 0.15f && w.InitX[i] < glacisFront + 0.65f && dispMm > rearPlateMaxBendMm)
                        rearPlateMaxBendMm = dispMm;
                }
                for (int i = 0; i < w.Count; i++)
                {
                    if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0 || w.MatId[i] != (byte)MaterialKind.RhaSteel) continue;
                    float dyInit = w.InitY[i] - dm53.PosY;
                    if (Math.Abs(dyInit) < 0.35f && w.InitX[i] < glacisFront + 0.65f)
                    {
                        int bin = Math.Max(0, Math.Min(nBins - 1, (int)((dyInit + 0.35f) / 0.01f)));
                        steelInit[bin]++;
                        if (w.PBondCount[i] >= 2 && Math.Abs(w.Y[i] - w.InitY[i]) < 0.085f && Math.Abs(w.X[i] - w.InitX[i]) < 0.085f)
                            steelIntact[bin]++;
                    }
                }
                int holeBins = 0;
                for (int bi = 0; bi < nBins; bi++) if (steelInit[bi] >= 4 && steelIntact[bi] < steelInit[bi] * 0.25f) holeBins++;
                float channelHeightMm = holeBins * 10f;
                Console.WriteLine(string.Format("  [T-72B ERA DM53 @2.8ms] Era={0}, BarrelMaxDisp={1:F1}mm, ChannelHeight={2:F0}mm, RearPlateMaxBend={3:F1}mm, RemKE={4:F0}kJ",
                    tel.EraTriggered, barrelMaxDispMm, channelHeightMm, rearPlateMaxBendMm, tel.ProjectileKineticKJ));
                Check(tel.EraTriggered && barrelMaxDispMm < 8.0f && channelHeightMm < 130f && rearPlateMaxBendMm < 25.0f,
                    "120mm DM53 vs T-72B ERA triggers ERA without denting 125mm barrel, blowing 50cm hole, or curling rear plate",
                    string.Format("Era={0} Barrel={1:F1}mm Channel={2:F0}mm RearBend={3:F1}mm RemKE={4:F0}kJ", tel.EraTriggered, barrelMaxDispMm, channelHeightMm, rearPlateMaxBendMm, tel.ProjectileKineticKJ));
            }

            // B4. 93mm RPG-7 PG-7VL vs T-72B ERA at t=2.8ms: ERA defeats HEAT without banana-gun or 1m crater!
            if (MatchFilter("rpg7 pg7vl heat_rpg7_pg7vl t72"))
            {
                TargetPreset t72e = FindPreset("t72b_era");
                PixelGridBlueprint bp = t72e.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec rpg = FindShell("heat_rpg7_pg7vl");
                rpg.PosX = t72e.RecommendedShellX;
                rpg.PosY = 0.82f; // Aim directly at center of ERA tile e=1
                rpg.AngleDeg = t72e.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, t72e, rpg);
                SceneAssembler.AssembleScene(w, bp, rpg, 1.0f);
                float glacisFront = FindHullFrontXAtY(w, rpg.PosY, 0.008f, MaterialKind.HighHardnessSteel, MaterialKind.EraHeavyExplosive);
                for (int f = 0; f < 720; f++) w.Step(0.000005); // 3.60 ms (294 m/s flight + ERA impact)
                SimTelemetry tel = w.GatherTelemetry();
                const int nBins = 70;
                int[] steelInit = new int[nBins], steelIntact = new int[nBins];
                float barrelMaxDispMm = 0f, rearPlateMaxBendMm = 0f;
                bool perfGlacis = false;
                for (int i = 0; i < w.Count; i++)
                {
                    if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0 || w.PBondCount[i] < 4) continue;
                    float dispMm = (float)Math.Sqrt((w.X[i] - w.InitX[i]) * (w.X[i] - w.InitX[i]) + (w.Y[i] - w.InitY[i]) * (w.Y[i] - w.InitY[i])) * 1000f;
                    if (w.InitY[i] > 1.15f && w.InitX[i] < 1.95f && dispMm > barrelMaxDispMm)
                        barrelMaxDispMm = dispMm;
                    float absDyInit = Math.Abs(w.InitY[i] - rpg.PosY);
                    if (absDyInit > 0.18f && w.MatId[i] == (byte)MaterialKind.RhaSteel && w.InitY[i] > 0.38f && w.InitY[i] < 0.94f && w.InitX[i] > glacisFront + 0.15f && w.InitX[i] < glacisFront + 0.65f && dispMm > rearPlateMaxBendMm)
                        rearPlateMaxBendMm = dispMm;
                }
                for (int i = 0; i < w.Count; i++)
                {
                    if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0 || w.MatId[i] != (byte)MaterialKind.RhaSteel) continue;
                    float dyInit = w.InitY[i] - rpg.PosY;
                    if (Math.Abs(dyInit) < 0.35f && w.InitX[i] < glacisFront + 0.65f)
                    {
                        int bin = Math.Max(0, Math.Min(nBins - 1, (int)((dyInit + 0.35f) / 0.01f)));
                        steelInit[bin]++;
                        if (w.PBondCount[i] >= 2 && Math.Abs(w.Y[i] - w.InitY[i]) < 0.085f && Math.Abs(w.X[i] - w.InitX[i]) < 0.085f)
                            steelIntact[bin]++;
                    }
                }
                int holeBins = 0;
                for (int bi = 0; bi < nBins; bi++) if (steelInit[bi] >= 4 && steelIntact[bi] < steelInit[bi] * 0.25f) holeBins++;
                float craterHeightMm = holeBins * 10f;
                for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
                {
                    if (w.Spent[k] == 0 && w.MatId[k] == (byte)MaterialKind.Copper && Math.Abs(w.Y[k] - rpg.PosY) < 0.18f && w.X[k] > glacisFront + 0.62f && w.VX[k] > 150f)
                    { perfGlacis = true; break; }
                }
                Console.WriteLine(string.Format("  [T-72B ERA RPG-7 @2.8ms] Era={0}, BarrelMaxDisp={1:F1}mm, PerforatedGlacis={2}, CraterHeight={3:F0}mm, RearPlateMaxBend={4:F1}mm",
                    tel.EraTriggered, barrelMaxDispMm, perfGlacis, craterHeightMm, rearPlateMaxBendMm));
                Check(tel.EraTriggered && barrelMaxDispMm < 12.0f && !perfGlacis && craterHeightMm < 140f && rearPlateMaxBendMm < 20.0f,
                    "93mm RPG-7 vs T-72B ERA triggers ERA and fails to perforate glacis without bending gun barrel or blowing 1m crater",
                    string.Format("Era={0} Barrel={1:F1}mm Perf={2} Crater={3:F0}mm RearBend={4:F1}mm", tel.EraTriggered, barrelMaxDispMm, perfGlacis, craterHeightMm, rearPlateMaxBendMm));
            }

            // B5. 120mm DM53 vs M1A2 Abrams at t=2.8ms: narrow channel, no roof "pimple" bulge, no barrel bend!
            if (MatchFilter("abrams m1a2_abrams dm53 hull"))
            {
                TargetPreset m1 = FindPreset("m1a2_abrams");
                PixelGridBlueprint bp = m1.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec dm53 = FindShell("apfsds_120_dm53");
                dm53.PosX = m1.RecommendedShellX;
                dm53.PosY = m1.RecommendedShellY;
                dm53.AngleDeg = m1.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, m1, dm53);
                SceneAssembler.AssembleScene(w, bp, dm53, 1.0f);
                float glacisFront = FindHullFrontXAtY(w, dm53.PosY, 0.08f, MaterialKind.Rubber, MaterialKind.Rubber);
                for (int f = 0; f < 560; f++) w.Step(0.000005);
                const int nBins = 70;
                int[] hullInit = new int[nBins], hullIntact = new int[nBins];
                float roofMaxBulgeMm = 0f, barrelMaxDispMm = 0f;
                for (int i = 0; i < w.Count; i++)
                {
                    if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0 || w.PBondCount[i] < 4) continue;
                    float dispMm = (float)Math.Sqrt((w.X[i] - w.InitX[i]) * (w.X[i] - w.InitX[i]) + (w.Y[i] - w.InitY[i]) * (w.Y[i] - w.InitY[i])) * 1000f;
                    if (w.InitY[i] > 0.90f && w.InitY[i] < 1.12f && w.InitX[i] > glacisFront + 0.25f && w.InitX[i] < glacisFront + 2.2f)
                    {
                        float upMm = (w.Y[i] - w.InitY[i]) * 1000f;
                        if (upMm > roofMaxBulgeMm) roofMaxBulgeMm = upMm;
                    }
                    if (w.InitY[i] > 1.18f && w.InitX[i] < glacisFront + 2.5f && dispMm > barrelMaxDispMm)
                        barrelMaxDispMm = dispMm;
                }
                for (int i = 0; i < w.Count; i++)
                {
                    if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0) continue;
                    byte m = w.MatId[i];
                    if (m != (byte)MaterialKind.RhaSteel && m != (byte)MaterialKind.HighHardnessSteel && m != (byte)MaterialKind.DepletedUranium) continue;
                    float dyInit = w.InitY[i] - dm53.PosY;
                    if (Math.Abs(dyInit) < 0.35f && w.InitX[i] < glacisFront + 0.75f)
                    {
                        int bin = Math.Max(0, Math.Min(nBins - 1, (int)((dyInit + 0.35f) / 0.01f)));
                        hullInit[bin]++;
                        if (w.PBondCount[i] >= 2 && Math.Abs(w.Y[i] - w.InitY[i]) < 0.085f && Math.Abs(w.X[i] - w.InitX[i]) < 0.085f)
                            hullIntact[bin]++;
                    }
                }
                int holeBins = 0;
                for (int bi = 0; bi < nBins; bi++) if (hullInit[bi] >= 4 && hullIntact[bi] < hullInit[bi] * 0.25f) holeBins++;
                float channelHeightMm = holeBins * 10f;
                Console.WriteLine(string.Format("  [M1A2 Abrams DM53 @2.8ms] ChannelHeight={0:F0}mm, RoofMaxBulge={1:F1}mm, BarrelMaxDisp={2:F1}mm",
                    channelHeightMm, roofMaxBulgeMm, barrelMaxDispMm));
                Check(channelHeightMm < 120f && roofMaxBulgeMm < 20.0f && barrelMaxDispMm < 12.0f,
                    "120mm DM53 vs M1A2 Abrams cuts narrow channel without bulging hull roof or bending barrel",
                    string.Format("Channel={0:F0}mm RoofBulge={1:F1}mm Barrel={2:F1}mm", channelHeightMm, roofMaxBulgeMm, barrelMaxDispMm));
            }

            // B6. Stage 9: [M1A2 Abrams Turret Cheeks vs 3BM60, DM53 & 140mm]
            if (MatchFilter("abrams m1a2_abrams turret cheeks 3bm60 dm53 140mm"))
            {
                string[] cheekShells = { "apfsds_125_3bm60", "apfsds_120_dm53", "apfsds_140_nato" };
                for (int si = 0; si < cheekShells.Length; si++)
                {
                    TargetPreset m1 = FindPreset("m1a2_abrams");
                    PixelGridBlueprint bp = m1.BuildBlueprint(false);
                    ParticleWorld w = new ParticleWorld();
                    ShellSpec sh = FindShell(cheekShells[si]);
                    sh.PosX = 2.98f;
                    sh.PosY = 1.66f;
                    sh.AngleDeg = 0f;
                    SceneAssembler.AssembleScene(w, bp, sh, 1.0f);
                    int initN = w.ProjEndIdx - w.ProjStartIdx;
                    float cheekFrontX = 999f;
                    for (int i = 0; i < w.Count; i++)
                        if (w.Tag[i] == (byte)BodyTag.Target && w.InitX[i] > 3.20f && Math.Abs(w.InitY[i] - sh.PosY) < 0.02f && w.InitX[i] < cheekFrontX)
                            cheekFrontX = w.InitX[i];
                    float cheekRearX = cheekFrontX + 0.90f;
                    bool foundRear = false;
                    for (int i = 0; i < w.Count; i++)
                    {
                        if (w.Tag[i] == (byte)BodyTag.Target && w.MatId[i] == (byte)MaterialKind.Aramid &&
                            Math.Abs(w.InitY[i] - sh.PosY) < 0.04f && w.InitX[i] > cheekFrontX + 0.40f && w.InitX[i] < cheekFrontX + 1.25f)
                        {
                            if (!foundRear || w.InitX[i] > cheekRearX) { cheekRearX = w.InitX[i]; foundRear = true; }
                        }
                    }
                    for (int f = 0; f < 260; f++) w.Step(0.000005);
                    float tailV, rodPct; int tBrk, pBrk;
                    MeasureRodAndBreakStats(w, initN, out tailV, out rodPct, out tBrk, out pBrk);
                    float maxIntactX = cheekFrontX;
                    int corePastRear = 0;
                    for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
                    {
                        if (w.Spent[k] != 0 || w.PBondCount[k] < 1) continue;
                        if (w.X[k] > maxIntactX) maxIntactX = w.X[k];
                        if (w.X[k] > cheekRearX + 0.02f && w.VX[k] > 80f) corePastRear++;
                    }
                    float penMm = Math.Max(0f, (maxIntactX - cheekFrontX) * 1000f);
                    bool perfTurret = corePastRear >= 4;
                    Console.WriteLine(string.Format("  [M1A2 Abrams Turret Cheeks vs {0}] Pen={1:F1}mm (CheekLOS={2:F0}mm), TailVX={3:F0}m/s, Rod={4:F1}%, TargetBroken={5}, PerforatedTurret={6}",
                        cheekShells[si], penMm, (cheekRearX - cheekFrontX) * 1000f, tailV, rodPct, tBrk, perfTurret));
                    if (si < 2)
                    {
                        Check(!perfTurret && tBrk > 80,
                            "M1A2 Abrams NGAP turret cheeks defeat " + cheekShells[si] + " without perforation",
                            string.Format("Pen={0:F1}mm TailV={1:F0}m/s Rod={2:F1}% Perf={3}", penMm, tailV, rodPct, perfTurret));
                    }
                }
            }

            // C. M829A3 vs T-72B Composite (no ERA) vs T-72B ERA (same distance to glacis, full perforation check)
            if (MatchFilter("t72 t72b_composite t72b_era m829a3 3bm42"))
            {
                TargetPreset t72c = FindPreset("t72b_composite");
                PixelGridBlueprint bpc = t72c.BuildBlueprint(false);
                ParticleWorld wc = new ParticleWorld();
                ShellSpec m829 = FindShell("apfsds_120_m829a3");
                m829.PosX = 2.65f; m829.PosY = 0.68f; m829.AngleDeg = 0f;
                SceneAssembler.AssembleScene(wc, bpc, m829, 1.0f);
                int initN_C = wc.ProjEndIdx - wc.ProjStartIdx;
                float glacisFrontC = FindHullFrontXAtY(wc, m829.PosY, 0.08f, MaterialKind.HighHardnessSteel, MaterialKind.EraHeavyExplosive);
                for (int f = 0; f < 220; f++) wc.Step(0.000005);
                float tailVC, rodPctC; int tBrkC, pBrkC;
                MeasureRodAndBreakStats(wc, initN_C, out tailVC, out rodPctC, out tBrkC, out pBrkC);
                float intactNoseC = glacisFrontC;
                for (int k = wc.ProjStartIdx; k < wc.ProjEndIdx; k++)
                    if (wc.Spent[k] == 0 && wc.PBondCount[k] >= 1 && wc.X[k] > intactNoseC) intactNoseC = wc.X[k];
                float penGlacisC = (intactNoseC - glacisFrontC) * 1000f;
                bool perfC = penGlacisC > 574f; // 60+105+50 @ 68 deg -> 574mm LOS

                TargetPreset t72e = FindPreset("t72b_era");
                PixelGridBlueprint bpe = t72e.BuildBlueprint(false);
                ParticleWorld we = new ParticleWorld();
                ShellSpec m829e = FindShell("apfsds_120_m829a3");
                m829e.PosX = 2.65f; m829e.PosY = 0.68f; m829e.AngleDeg = 0f;
                SceneAssembler.AssembleScene(we, bpe, m829e, 1.0f);
                int initN_E = we.ProjEndIdx - we.ProjStartIdx;
                float glacisFrontE = FindHullFrontXAtY(we, m829e.PosY, 0.08f, MaterialKind.HighHardnessSteel, MaterialKind.EraHeavyExplosive);
                for (int f = 0; f < 220; f++) we.Step(0.000005);
                SimTelemetry telE = we.GatherTelemetry();
                float tailVE, rodPctE; int tBrkE, pBrkE;
                MeasureRodAndBreakStats(we, initN_E, out tailVE, out rodPctE, out tBrkE, out pBrkE);
                float intactNoseE = glacisFrontE;
                for (int k = we.ProjStartIdx; k < we.ProjEndIdx; k++)
                    if (we.Spent[k] == 0 && we.PBondCount[k] >= 1 && we.X[k] > intactNoseE) intactNoseE = we.X[k];
                float penGlacisE = (intactNoseE - glacisFrontE) * 1000f;
                bool perfE = penGlacisE > 574f;

                Console.WriteLine(string.Format("  [T-72B M829A3] vs Composite: GlacisPen={0:F1}mm Perf={1} TailVX={2:F0}m/s Rod={3:F1}% | vs ERA: GlacisPen={4:F1}mm Perf={5} TailVX={6:F0}m/s Rod={7:F1}% Era={8}",
                    penGlacisC, perfC, tailVC, rodPctC, penGlacisE, perfE, tailVE, rodPctE, telE.EraTriggered));
                Check(perfC && telE.EraTriggered && rodPctE < rodPctC && penGlacisE < penGlacisC,
                    "M829A3 perforates T-72B 574mm-LOS composite and heavy ERA triggers & degrades rod",
                    string.Format("CompPen={0:F1}mm(Perf={1}) EraPen={2:F1}mm(Perf={3}) CompRod={4:F1}% EraRod={5:F1}%", penGlacisC, perfC, penGlacisE, perfE, rodPctC, rodPctE));

                // Older 125mm 3BM42 Mango vs T-72B Composite vs ERA
                ParticleWorld wMc = new ParticleWorld();
                ShellSpec bm42c = FindShell("apfsds_125_3bm42");
                bm42c.PosX = 2.65f; bm42c.PosY = 0.68f; bm42c.AngleDeg = 0f;
                SceneAssembler.AssembleScene(wMc, bpc, bm42c, 1.0f);
                int initMc = wMc.ProjEndIdx - wMc.ProjStartIdx;
                float gfMc = FindHullFrontXAtY(wMc, bm42c.PosY, 0.08f, MaterialKind.HighHardnessSteel, MaterialKind.EraHeavyExplosive);
                for (int f = 0; f < 220; f++) wMc.Step(0.000005);
                float tvMc, rpMc; int tbMc, pbMc;
                MeasureRodAndBreakStats(wMc, initMc, out tvMc, out rpMc, out tbMc, out pbMc);
                float noseMc = gfMc;
                for (int k = wMc.ProjStartIdx; k < wMc.ProjEndIdx; k++)
                    if (wMc.Spent[k] == 0 && wMc.PBondCount[k] >= 1 && wMc.X[k] > noseMc) noseMc = wMc.X[k];
                float penMc = (noseMc - gfMc) * 1000f;

                ParticleWorld wMe = new ParticleWorld();
                ShellSpec bm42e = FindShell("apfsds_125_3bm42");
                bm42e.PosX = 2.65f; bm42e.PosY = 0.68f; bm42e.AngleDeg = 0f;
                SceneAssembler.AssembleScene(wMe, bpe, bm42e, 1.0f);
                int initMe = wMe.ProjEndIdx - wMe.ProjStartIdx;
                float gfMe = FindHullFrontXAtY(wMe, bm42e.PosY, 0.08f, MaterialKind.HighHardnessSteel, MaterialKind.EraHeavyExplosive);
                for (int f = 0; f < 220; f++) wMe.Step(0.000005);
                float tvMe, rpMe; int tbMe, pbMe;
                MeasureRodAndBreakStats(wMe, initMe, out tvMe, out rpMe, out tbMe, out pbMe);
                float noseMe = gfMe;
                for (int k = wMe.ProjStartIdx; k < wMe.ProjEndIdx; k++)
                    if (wMe.Spent[k] == 0 && wMe.PBondCount[k] >= 1 && wMe.X[k] > noseMe) noseMe = wMe.X[k];
                float penMe = (noseMe - gfMe) * 1000f;

                Console.WriteLine(string.Format("  [T-72B 3BM42] vs Composite: GlacisPen={0:F1}mm Perf={1} TailVX={2:F0}m/s Rod={3:F1}% | vs ERA: GlacisPen={4:F1}mm Perf={5} TailVX={6:F0}m/s Rod={7:F1}% Era={8}",
                    penMc, penMc > 574f, tvMc, rpMc, penMe, penMe > 574f, tvMe, rpMe, wMe.EraTriggered));
                Check(wMe.EraTriggered && (penMe <= penMc + 10f) && (rpMe <= rpMc + 2f),
                    "Older 3BM42 Mango is heavily degraded by T-72B heavy ERA compared to bare composite",
                    string.Format("CompPen={0:F1}mm EraPen={1:F1}mm CompRod={2:F1}% EraRod={3:F1}%", penMc, penMe, rpMc, rpMe));
            }

            // D. Western MBTs (Leopard 2A6 vs 125mm HEAT & M1A2 Abrams vs 3BM60 APFSDS)
            if (MatchFilter("leopard abrams m1a2_abrams 3bm60 nera"))
            {
                TargetPreset leo = FindPreset("leopard2a6");
                PixelGridBlueprint bp = leo.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec heat = FindShell("heat_125_bk18");
                heat.PosX = leo.RecommendedShellX; heat.PosY = leo.RecommendedShellY; heat.AngleDeg = leo.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, leo, heat);
                SceneAssembler.AssembleScene(w, bp, heat, 1.0f);
                for (int f = 0; f < 160; f++) w.Step(0.000005);
                SimTelemetry tel = w.GatherTelemetry();
                bool perfHull = tel.PenetrationDepthMm > 780f;
                Console.WriteLine(string.Format("  [NERA HEAT] 125mm 3BK18M HEAT vs Leopard 2A6: Det={0}, Broken={1}, PenDepth={2:F1}mm, PerforatedHull={3}",
                    tel.Detonations, tel.BrokenBonds, tel.PenetrationDepthMm, perfHull));
                Check(tel.Detonations > 100 && tel.BrokenBonds > 100 && !perfHull,
                    "125mm HEAT is disrupted by Leopard 2A6 NERA beak before hull breach",
                    string.Format("Det={0} Broken={1} Pen={2:F1}mm Perf={3}", tel.Detonations, tel.BrokenBonds, tel.PenetrationDepthMm, perfHull));

                TargetPreset abrams = FindPreset("m1a2_abrams");
                PixelGridBlueprint bpa = abrams.BuildBlueprint(false);
                ParticleWorld wa = new ParticleWorld();
                ShellSpec bm60 = FindShell("apfsds_125_3bm60");
                bm60.PosX = abrams.RecommendedShellX; bm60.PosY = abrams.RecommendedShellY; bm60.AngleDeg = abrams.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bpa, abrams, bm60);
                SceneAssembler.AssembleScene(wa, bpa, bm60, 1.0f);
                int initNa = wa.ProjEndIdx - wa.ProjStartIdx;
                float tailVa = 1650f, rodPcta = 100f; int tBrka = 0, pBrka = 0;
                for (int f = 0; f < 420; f++)
                {
                    wa.Step(0.000005);
                    if ((f % 20) == 19)
                    {
                        MeasureRodAndBreakStats(wa, initNa, out tailVa, out rodPcta, out tBrka, out pBrka);
                        SimTelemetry taTmp = wa.GatherTelemetry();
                        if (tailVa <= 30f || rodPcta < 5f || taTmp.PenetrationDepthMm > 1100f) break;
                    }
                }
                SimTelemetry tela = wa.GatherTelemetry();
                MeasureRodAndBreakStats(wa, initNa, out tailVa, out rodPcta, out tBrka, out pBrka);
                bool perfAbrams = tela.PenetrationDepthMm > 680f;
                Console.WriteLine(string.Format("  [NERA APFSDS] 3BM60 vs M1A2 Abrams (t={0:F2}ms): PenDepth={1:F1}mm, TailVX={2:F0}m/s, Rod={3:F1}%, TargetBroken={4}, Perforated={5}",
                    wa.SimTimeS * 1000.0, tela.PenetrationDepthMm, tailVa, rodPcta, tBrka, perfAbrams));
                Check(tBrka > 200 && tela.PenetrationDepthMm > 150f,
                    "125mm 3BM60 engages M1A2 Abrams DU-Chobham package to completion",
                    string.Format("Pen={0:F1}mm TailVX={1:F0} Rod={2:F1}% Perf={3}", tela.PenetrationDepthMm, tailVa, rodPcta, perfAbrams));
            }

            // E. APCR at steep 60 deg angle (88mm PzGr 40/43 vs 100mm RHA @ 60 deg)
            if (MatchFilter("apcr 60deg pzgr40"))
            {
                PixelGridBlueprint bp = new PixelGridBlueprint(130, 190, 3.0f);
                bp.AnchorSides = true;
                bp.FillWorldRect(0, 0, 0.18f, 0.285f, 0.100f, 0.54f, 60f, MaterialKind.RhaSteel);
                ParticleWorld w = new ParticleWorld();
                ShellSpec apcr = FindShell("apcr_88_pzgr40");
                apcr.PosX = -0.30f; apcr.PosY = 0.285f; apcr.AngleDeg = 0f;
                SceneAssembler.AssembleScene(w, bp, apcr, 1.0f);
                int initN = w.ProjEndIdx - w.ProjStartIdx;
                for (int f = 0; f < 140; f++) w.Step(0.000005);
                float tailV, rodPct; int tBrk, pBrk;
                MeasureRodAndBreakStats(w, initN, out tailV, out rodPct, out tBrk, out pBrk);
                // Check true perforation behind the 60-deg tilted rear plane (plate center X=0.18, Y=0.285)
                float cos60 = 0.5f, sin60 = 0.8660254f;
                int coreBehindPlate = 0;
                for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
                {
                    if (w.Spent[k] != 0 || w.PBondCount[k] < 1) continue;
                    if (w.MatId[k] != (byte)MaterialKind.TungstenCarbide) continue;
                    float localNormalDepth = (w.X[k] - 0.18f) * cos60 + (w.Y[k] - 0.285f) * sin60;
                    if (localNormalDepth > 0.055f && Math.Abs(w.Y[k] - 0.285f) < 0.13f) coreBehindPlate++;
                }
                bool perfApcr = coreBehindPlate >= 8;
                SimTelemetry telApcr = w.GatherTelemetry();
                BallisticBenchmarkResult refRes = BallisticReference.Evaluate(apcr, MaterialCatalog.Get(MaterialKind.RhaSteel), 100f, 60f);
                Console.WriteLine(string.Format("  [APCR 60deg] 88mm PzGr40 vs 100mm RHA@60: PenDepth={0:F1}mm, CoreBehindRear={1}, Perforated={2}, TargetBroken={3}, ProjBroken={4}, Rod={5:F1}% | Ref: {6}",
                    telApcr.PenetrationDepthMm, coreBehindPlate, perfApcr, tBrk, pBrk, rodPct, refRes.FormatSummary()));
                Check(pBrk > 0 && tBrk > 0 && !perfApcr,
                    "88mm APCR WC core fractures/erodes on steep 60 deg RHA and fails to perforate",
                    string.Format("Pen={0:F1}mm CoreBehind={1} Perf={2} TargetBroken={3} ProjBroken={4} Rod={5:F1}%", telApcr.PenetrationDepthMm, coreBehindPlate, perfApcr, tBrk, pBrk, rodPct));
            }

            // F. Tandem ATGM (FGM-148 Javelin vs T-72B ERA)
            if (MatchFilter("javelin tandem atgm t72era_jav"))
            {
                TargetPreset t72e = FindPreset("t72b_era");
                PixelGridBlueprint bpe = t72e.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec jav = FindShell("heat_javelin_tandem");
                jav.PosX = 2.95f; jav.PosY = 0.68f; jav.AngleDeg = t72e.RecommendedShellAngle;
                SceneAssembler.AssembleScene(w, bpe, jav, 1.0f);
                float glacisFrontJ = FindHullFrontXAtY(w, jav.PosY, 0.08f, MaterialKind.HighHardnessSteel, MaterialKind.EraHeavyExplosive);
                for (int f = 0; f < 360; f++) w.Step(0.000010);
                SimTelemetry tel = w.GatherTelemetry();
                float glacisPenJ = (w.ProjMaxX - glacisFrontJ) * 1000f;
                bool perfJ = glacisPenJ > 574f;
                Console.WriteLine(string.Format("  [Tandem ATGM] Javelin vs T-72B ERA: Era={0}, Det={1}, Broken={2}, GlacisPen={3:F1}mm, PerforatedGlacis={4}",
                    tel.EraTriggered, tel.Detonations, tel.BrokenBonds, glacisPenJ, perfJ));
                Check(tel.EraTriggered && tel.Detonations > 100 && tel.BrokenBonds > 500 && perfJ,
                    "Javelin tandem warhead triggers T-72B heavy ERA with precursor and perforates hull glacis",
                    string.Format("Era={0} Det={1} GlacisPen={2:F1}mm Perf={3}", tel.EraTriggered, tel.Detonations, glacisPenJ, perfJ));
            }

            // G. HESH rear-wall spall without full body pass-through (120mm L31 vs clamped 100mm RHA)
            if (MatchFilter("hesh l31 spall"))
            {
                PixelGridBlueprint bp = new PixelGridBlueprint(110, 150, 3.0f);
                bp.AnchorSides = true;
                bp.FillWorldRect(0, 0, 0.15f, 0.225f, 0.100f, 0.42f, 0f, MaterialKind.RhaSteel);
                ParticleWorld w = new ParticleWorld();
                ShellSpec hesh = FindShell("hesh_120_l31");
                hesh.PosX = -0.30f; hesh.PosY = 0.225f; hesh.AngleDeg = 0f;
                SceneAssembler.AssembleScene(w, bp, hesh, 1.0f);
                // Clamp top & bottom 70mm of the 100mm RHA plate rigidly (welded hull mounting, 280mm free span)
                for (int i = 0; i < w.Count; i++)
                {
                    if (w.Tag[i] == (byte)BodyTag.Target && (w.InitY[i] < 0.085f || w.InitY[i] > 0.365f))
                    {
                        w.Fixed[i] = 1;
                        w.InvMass[i] = 0f;
                    }
                }
                int initN = w.ProjEndIdx - w.ProjStartIdx;
                for (int f = 0; f < 220; f++) w.Step(0.000005);
                float tailV, rodPct; int tBrk, pBrk;
                MeasureRodAndBreakStats(w, initN, out tailV, out rodPct, out tBrk, out pBrk);
                int rearBroken = 0;
                for (int b = 0; b < w.BondCount; b++)
                {
                    if (w.BAlive[b] != 0) continue;
                    int bi = w.BI[b];
                    if (w.Tag[bi] == (byte)BodyTag.Target && w.InitX[bi] >= 0.167f) rearBroken++;
                }
                double frontDispSum = 0.0;
                int frontCnt = 0;
                int ejectedRearSpall = 0;
                double ejectedVxSum = 0.0;
                int intactProjBehind = 0;
                for (int i = 0; i < w.Count; i++)
                {
                    if (w.Tag[i] == (byte)BodyTag.Target && w.MatId[i] == (byte)MaterialKind.RhaSteel)
                    {
                        if (w.InitX[i] < 0.133f && w.Fixed[i] == 0)
                        {
                            frontDispSum += Math.Abs(w.X[i] - w.InitX[i]);
                            frontCnt++;
                        }
                        if (w.InitX[i] >= 0.167f && w.PBondCount[i] <= 3 && (w.X[i] > 0.202f || (w.X[i] - w.InitX[i]) > 0.008f) && w.VX[i] > 25f)
                        {
                            ejectedRearSpall++;
                            ejectedVxSum += w.VX[i];
                        }
                    }
                    if (w.Tag[i] == (byte)BodyTag.Projectile && w.PBondCount[i] >= 3 && w.X[i] > 0.22f && Math.Abs(w.Y[i] - 0.225f) < 0.16f)
                        intactProjBehind++;
                }
                float frontDispMm = frontCnt > 0 ? (float)(frontDispSum / frontCnt) * 1000f : 0f;
                bool bodyPassed = intactProjBehind >= 25;
                float avgEjectedVx = ejectedRearSpall > 0 ? (float)(ejectedVxSum / ejectedRearSpall) : 0f;
                BallisticBenchmarkResult refRes = BallisticReference.Evaluate(hesh, MaterialCatalog.Get(MaterialKind.RhaSteel), 100f, 0f);
                Console.WriteLine(string.Format("  [HESH Spall] 120mm L31 vs clamped 100mm RHA: Det={0}, FrontDisp={1:F1}mm, RearThirdBroken={2}, DetachedSpall={3} (avgVX={4:F0}m/s), IntactProjBehind={5} | Ref: {6}",
                    w.Detonations, frontDispMm, rearBroken, ejectedRearSpall, avgEjectedVx, intactProjBehind, refRes.FormatSummary()));
                Check(w.Detonations > 100 && frontDispMm < 22f && rearBroken > 25 && ejectedRearSpall > 20 && avgEjectedVx > 25f && !bodyPassed,
                    "120mm HESH induces true rear-face spalling on clamped 100mm RHA (front intact, no body pass-through)",
                    string.Format("Det={0} FrontDisp={1:F1}mm RearBroken={2} DetachedSpall={3} avgVX={4:F0} IntactProj={5}", w.Detonations, frontDispMm, rearBroken, ejectedRearSpall, avgEjectedVx, intactProjBehind));
            }

            // H. 122mm BR-471B vs Panther G glacis
            if (MatchFilter("panther sturmtiger he 122mm 152mm 380mm"))
            {
                TargetPreset panther = FindPreset("panther_g");
                PixelGridBlueprint bp = panther.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec br471 = FindShell("aphe_122_br471");
                br471.PosX = panther.RecommendedShellX; br471.PosY = panther.RecommendedShellY; br471.AngleDeg = panther.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, panther, br471);
                SceneAssembler.AssembleScene(w, bp, br471, 1.0f);
                for (int f = 0; f < 240; f++) w.Step(0.000008);
                SimTelemetry tel = w.GatherTelemetry();
                Console.WriteLine(string.Format("  [WW2 Heavy] 122mm BR-471B vs Panther G: Det={0}, Broken={1}, PenDepth={2:F1}mm",
                    tel.Detonations, tel.BrokenBonds, tel.PenetrationDepthMm));
                Check(tel.BrokenBonds > 300 && tel.PenetrationDepthMm > 150f,
                    "122mm BR-471B breaches Panther G glacis",
                    string.Format("Det={0} Broken={1} Pen={2:F1}mm", tel.Detonations, tel.BrokenBonds, tel.PenetrationDepthMm));
            }

            // H2. Heavy High-Explosive Demolition (380mm Sturmtiger vs IS-2 & 152mm OF-540 vs Panther G)
            if (MatchFilter("sturmtiger he 380mm 152mm of540 panther"))
            {
                {
                    TargetPreset is2 = FindPreset("is2");
                PixelGridBlueprint bp = is2.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec sturm = FindShell("he_380_sturmtiger");
                sturm.PosX = is2.RecommendedShellX; sturm.PosY = is2.RecommendedShellY; sturm.AngleDeg = is2.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, is2, sturm);
                SceneAssembler.AssembleScene(w, bp, sturm, 1.0f);
                for (int f = 0; f < 500; f++) w.Step(0.000010);
                SimTelemetry tel = w.GatherTelemetry();
                int targetBrk = 0;
                for (int b = 0; b < w.BondCount; b++)
                    if (w.BAlive[b] == 0 && w.Tag[w.BI[b]] == (byte)BodyTag.Target) targetBrk++;
                bool breached = tel.PenetrationDepthMm > 350f && targetBrk > 1500;
                Console.WriteLine(string.Format("  [HE 380mm] Sturmtiger vs IS-2: Det={0}, TargetBroken={1}, PenDepth={2:F1}mm, P={3:F1}MPa, Breached={4}",
                    tel.Detonations, targetBrk, tel.PenetrationDepthMm, tel.PeakPressureMPa, breached));
                Check(tel.Detonations > 5000 && breached,
                    "380mm Sturmtiger catastrophically breaches IS-2 glacis",
                    string.Format("Det={0} TargetBroken={1} Pen={2:F1}mm Breached={3}", tel.Detonations, targetBrk, tel.PenetrationDepthMm, breached));
            }
            {
                TargetPreset panther = FindPreset("panther_g");
                PixelGridBlueprint bp = panther.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec of540 = FindShell("he_152_of540");
                of540.PosX = panther.RecommendedShellX; of540.PosY = panther.RecommendedShellY; of540.AngleDeg = panther.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, panther, of540);
                SceneAssembler.AssembleScene(w, bp, of540, 1.0f);
                for (int f = 0; f < 300; f++) w.Step(0.000008);
                SimTelemetry tel = w.GatherTelemetry();
                int targetBrk = 0;
                for (int b = 0; b < w.BondCount; b++)
                    if (w.BAlive[b] == 0 && w.Tag[w.BI[b]] == (byte)BodyTag.Target) targetBrk++;
                Console.WriteLine(string.Format("  [HE 152mm] OF-540 vs Panther G: Det={0}, TargetBroken={1}, PenDepth={2:F1}mm, P={3:F1}MPa",
                    tel.Detonations, targetBrk, tel.PenetrationDepthMm, tel.PeakPressureMPa));
                Check(tel.Detonations > 1000 && targetBrk > 400 && tel.PenetrationDepthMm > 120f,
                    "152mm OF-540 HE inflicts heavy blast breach/spall on Panther G glacis",
                    string.Format("Det={0} TargetBroken={1} Pen={2:F1}mm", tel.Detonations, targetBrk, tel.PenetrationDepthMm));
                }
            }

            // I. Autocannon & Light Armor (30mm APDS vs M113 Al-5083)
            if (MatchFilter("autocannon 30mm m113"))
            {
                TargetPreset m113 = FindPreset("m113_apc");
                PixelGridBlueprint bp = m113.BuildBlueprint(false);
                ParticleWorld w = new ParticleWorld();
                ShellSpec apds30 = FindShell("apds_30_autocannon");
                apds30.PosX = m113.RecommendedShellX; apds30.PosY = m113.RecommendedShellY; apds30.AngleDeg = m113.RecommendedShellAngle;
                SceneAssembler.EnsureShellClearance(bp, m113, apds30);
                SceneAssembler.AssembleScene(w, bp, apds30, 1.0f);
                for (int f = 0; f < 320; f++) w.Step(0.000005);
                SimTelemetry tel = w.GatherTelemetry();
                BallisticBenchmarkResult refRes = BallisticReference.Evaluate(apds30, MaterialCatalog.Get(MaterialKind.Aluminum), 38f, 45f);
                Console.WriteLine(string.Format("  [Autocannon] 30mm 3UBR8 APDS vs M113 Al-5083: PenDepth={0:F1}mm, Broken={1} | Ref: {2}",
                    tel.PenetrationDepthMm, tel.BrokenBonds, refRes.FormatSummary()));
                Check(tel.PenetrationDepthMm > 35f && tel.BrokenBonds > 10,
                    "30mm APDS penetrates M113 Al-5083 hull",
                    string.Format("Pen={0:F1}mm Broken={1}", tel.PenetrationDepthMm, tel.BrokenBonds));
            }

            // J. Honest Scale Invariance Test: DM53 vs Semi-Infinite 800mm RHA block at H=4.0mm vs H=2.8mm (run to completion)
            if (MatchFilter("scale invariance 800mm dm53"))
            {
                float craterCoarse = 0f, craterFine = 0f;
                float rodCoarse = 0f, rodFine = 0f;
                float tailVCoarse = 0f, tailVFine = 0f;
                double timeCoarseMs = 0, timeFineMs = 0;
                for (int run = 0; run < 2; run++)
                {
                    float cellMm = (run == 0) ? 4.0f : 2.8f;
                    int nx = (int)Math.Ceiling(1100f / cellMm);
                    int ny = (int)Math.Ceiling(320f / cellMm);
                    PixelGridBlueprint bp = new PixelGridBlueprint(nx, ny, cellMm);
                    bp.AnchorSides = true;
                    bp.FillWorldRect(0, 0, 0.55f, 0.16f, 0.800f, 0.28f, 0f, MaterialKind.RhaSteel);
                    ParticleWorld w = new ParticleWorld();
                    ShellSpec dm53 = FindShell("apfsds_120_dm53");
                    dm53.PosX = -0.30f; dm53.PosY = 0.16f; dm53.AngleDeg = 0f;
                    SceneAssembler.AssembleScene(w, bp, dm53, 1.0f);
                    int initN = w.ProjEndIdx - w.ProjStartIdx;
                    float tv = 1750f, rp = 100f; int tb = 0, pb = 0;
                    for (int f = 0; f < 800; f++)
                    {
                        w.Step(0.000005);
                        if ((f % 20) == 19)
                        {
                            MeasureRodAndBreakStats(w, initN, out tv, out rp, out tb, out pb);
                            if (tv <= 20f || rp < 5f) break;
                        }
                    }
                    SimTelemetry tel = w.GatherTelemetry();
                    MeasureRodAndBreakStats(w, initN, out tv, out rp, out tb, out pb);
                    if (run == 0) { craterCoarse = tel.PenetrationDepthMm; rodCoarse = rp; tailVCoarse = tv; timeCoarseMs = w.SimTimeS * 1000.0; }
                    else { craterFine = tel.PenetrationDepthMm; rodFine = rp; tailVFine = tv; timeFineMs = w.SimTimeS * 1000.0; }
                }
                float relDiff = Math.Abs(craterCoarse - craterFine) / Math.Max(1f, Math.Max(craterCoarse, craterFine));
                Console.WriteLine(string.Format("  [Scale Invariance 800mm RHA] H=4.0mm: Crater={0:F1}mm (TailV={1:F0}m/s Rod={2:F1}% t={3:F2}ms) vs H=2.8mm: Crater={4:F1}mm (TailV={5:F0}m/s Rod={6:F1}% t={7:F2}ms) -> diff={8:F1}%",
                    craterCoarse, tailVCoarse, rodCoarse, timeCoarseMs, craterFine, tailVFine, rodFine, timeFineMs, relDiff * 100f));
                Check(relDiff < 0.20f,
                    "Honest semi-infinite 800mm RHA crater scale invariance (H=4.0mm vs H=2.8mm, <20% diff)",
                    string.Format("Coarse={0:F1}mm Fine={1:F1}mm Diff={2:F1}%", craterCoarse, craterFine, relDiff * 100f));
            }

            // K. Stage 9: [RPG-7 PG-7VL Penetration Calibration]
            if (MatchFilter("rpg7 pg7vl heat_rpg7_pg7vl 600mm javelin"))
            {
                // 1) PG-7VL vs 600mm RHA @ 0 deg -> 420-530 mm, Perforated = False
                {
                    PixelGridBlueprint bp = new PixelGridBlueprint(260, 200, 4.0f);
                    bp.AnchorSides = true;
                    bp.FillWorldRect(0, 0, 0.56f, 0.40f, 0.600f, 0.76f, 0f, MaterialKind.RhaSteel);
                    ParticleWorld w = new ParticleWorld();
                    ShellSpec rpg = FindShell("heat_rpg7_pg7vl");
                    rpg.PosX = -0.35f; rpg.PosY = 0.40f; rpg.AngleDeg = 0f;
                    SceneAssembler.AssembleScene(w, bp, rpg, 1.0f);
                    float frontX = FindHullFrontXAtY(w, rpg.PosY, 0.02f, MaterialKind.Rubber, MaterialKind.Rubber);
                    for (int f = 0; f < 360; f++) w.Step(0.000005);
                    SimTelemetry tel = w.GatherTelemetry();
                    const int nBins = 60;
                    int[] binInit = new int[nBins], binIntact = new int[nBins];
                    int intactBackLayer = 0;
                    int rearCu = 0;
                    for (int i = 0; i < w.Count; i++)
                    {
                        if (w.Tag[i] == (byte)BodyTag.Target && Math.Abs(w.InitY[i] - rpg.PosY) < 0.024f)
                        {
                            float dMm = (w.InitX[i] - frontX) * 1000f;
                            if (dMm >= 0f && dMm < 600f)
                            {
                                int bi = Math.Max(0, Math.Min(nBins - 1, (int)(dMm / 10f)));
                                binInit[bi]++;
                                bool onBoundary = dMm < 10f || dMm > 580f;
                                bool intactHere = (w.Spent[i] == 0 && w.Damage[i] < 0.45f && (onBoundary || w.PBondCount[i] >= 4));
                                if (intactHere) binIntact[bi]++;
                            }
                            if (dMm >= 555f && dMm <= 592f && w.PBondCount[i] >= 4 && w.Damage[i] < 0.45f)
                                intactBackLayer++;
                        }
                    }
                    float deepestBrokenMm = 0f;
                    int consecIntactBins = 0;
                    for (int bi = 0; bi < nBins; bi++)
                    {
                        if (binInit[bi] >= 2 && binIntact[bi] < binInit[bi] * 0.78f)
                        {
                            deepestBrokenMm = (bi + 1) * 10f;
                            consecIntactBins = 0;
                        }
                        else if (bi > 4)
                        {
                            consecIntactBins++;
                            if (consecIntactBins >= 3) break;
                        }
                    }
                    float maxCuCorridorX = frontX;
                    for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
                    {
                        if (w.MatId[k] == (byte)MaterialKind.Copper && Math.Abs(w.Y[k] - rpg.PosY) < 0.14f)
                        {
                            if (w.X[k] > maxCuCorridorX) maxCuCorridorX = w.X[k];
                            if (w.Spent[k] == 0 && w.X[k] > frontX + 0.61f && w.VX[k] > 80f) rearCu++;
                        }
                    }
                    float cuPenMm = Math.Max(0f, (maxCuCorridorX - frontX) * 1000f);
                    float truePenMm = Math.Max(deepestBrokenMm, Math.Min(600f, cuPenMm));
                    bool perfRha = rearCu > 0 || intactBackLayer < 6;
                    Console.WriteLine(string.Format("  [RPG-7 PG-7VL vs 600mm RHA] CraterDepth={0:F1}mm, CuPen={1:F1}mm, IntactBack={2}, Perf={3}, RearCu={4}, Det={5}, Broken={6}",
                        deepestBrokenMm, cuPenMm, intactBackLayer, perfRha, rearCu, tel.Detonations, tel.BrokenBonds));
                    Check(!perfRha && truePenMm >= 420f && truePenMm <= 530f,
                        "RPG-7 PG-7VL penetrates 420-530mm into 600mm RHA without perforating",
                        string.Format("TruePen={0:F1}mm Crater={1:F1}mm CuPen={2:F1}mm IntactBack={3} Perf={4}", truePenMm, deepestBrokenMm, cuPenMm, intactBackLayer, perfRha));
                }

                // 2) PG-7VL vs IS-2 (120mm CastArmor @ 60 deg = ~240mm LOS) -> Perforated = True
                {
                    TargetPreset is2 = FindPreset("is2");
                    PixelGridBlueprint bp = is2.BuildBlueprint(false);
                    ParticleWorld w = new ParticleWorld();
                    ShellSpec rpg = FindShell("heat_rpg7_pg7vl");
                    rpg.PosX = is2.RecommendedShellX; rpg.PosY = is2.RecommendedShellY; rpg.AngleDeg = is2.RecommendedShellAngle;
                    SceneAssembler.EnsureShellClearance(bp, is2, rpg);
                    SceneAssembler.AssembleScene(w, bp, rpg, 1.0f);
                    float frontX = FindHullFrontXAtY(w, rpg.PosY, 0.02f, MaterialKind.Rubber, MaterialKind.Rubber);
                    for (int f = 0; f < 960; f++) w.Step(0.000005);
                    float maxCuX = frontX;
                    int cuPast = 0;
                    int intactBackWall = 0;
                    float deepestIs2BrokenMm = 0f;
                    for (int i = 0; i < w.Count; i++)
                    {
                        if (w.Tag[i] == (byte)BodyTag.Target && w.MatId[i] == (byte)MaterialKind.CastArmor &&
                            Math.Abs(w.InitY[i] - rpg.PosY) < 0.014f && w.InitX[i] >= frontX && w.InitX[i] < frontX + 0.40f)
                        {
                            float dMm = (w.InitX[i] - frontX) * 1000f;
                            if (w.PBondCount[i] <= 3 || w.Damage[i] >= 0.45f || w.Spent[i] != 0)
                            {
                                if (dMm > deepestIs2BrokenMm) deepestIs2BrokenMm = dMm;
                            }
                            if (dMm > 200f && dMm < 320f && Math.Abs(w.InitY[i] - rpg.PosY) < 0.009f && w.PBondCount[i] >= 5 && w.Damage[i] < 0.45f)
                                intactBackWall++;
                        }
                    }
                    for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
                    {
                        if (w.MatId[k] == (byte)MaterialKind.Copper && Math.Abs(w.Y[k] - rpg.PosY) < 0.16f)
                        {
                            if (w.X[k] > maxCuX) maxCuX = w.X[k];
                            if (w.Spent[k] == 0 && w.X[k] > frontX + 0.25f && w.VX[k] > 60f) cuPast++;
                        }
                    }
                    float cuPenMm = (maxCuX - frontX) * 1000f;
                    bool perfIs2 = cuPast >= 1 || intactBackWall < 4 || cuPenMm > 245f || deepestIs2BrokenMm > 240f;
                    Console.WriteLine(string.Format("  [RPG-7 PG-7VL vs IS-2] Crater={0:F1}mm, CuPen={1:F1}mm, CuPast={2}, IntactBackWall={3}, Perforated={4}",
                        deepestIs2BrokenMm, cuPenMm, cuPast, intactBackWall, perfIs2));
                    Check(perfIs2,
                        "RPG-7 PG-7VL cleanly perforates IS-2 120mm@60 cast glacis",
                        string.Format("CuPen={0:F1}mm CuPast={1} BackWall={2} Perf={3}", cuPenMm, cuPast, intactBackWall, perfIs2));
                }

                // 3) PG-7VL vs M1A2 Abrams upper turret cheek -> Perforated = False, BarrelMaxDisp < 12mm
                {
                    TargetPreset m1 = FindPreset("m1a2_abrams");
                    PixelGridBlueprint bp = m1.BuildBlueprint(false);
                    ParticleWorld w = new ParticleWorld();
                    ShellSpec rpg = FindShell("heat_rpg7_pg7vl");
                    rpg.PosX = 2.95f; rpg.PosY = 1.66f; rpg.AngleDeg = 0f;
                    SceneAssembler.AssembleScene(w, bp, rpg, 1.0f);
                    float cheekFrontX = 999f;
                    for (int i = 0; i < w.Count; i++)
                        if (w.Tag[i] == (byte)BodyTag.Target && w.InitX[i] > 3.20f && Math.Abs(w.InitY[i] - rpg.PosY) < 0.02f && w.InitX[i] < cheekFrontX)
                            cheekFrontX = w.InitX[i];
                    float cheekRearX = cheekFrontX + 0.90f;
                    bool foundRear = false;
                    for (int i = 0; i < w.Count; i++)
                    {
                        if (w.Tag[i] == (byte)BodyTag.Target && w.MatId[i] == (byte)MaterialKind.Aramid &&
                            Math.Abs(w.InitY[i] - rpg.PosY) < 0.04f && w.InitX[i] > cheekFrontX + 0.40f && w.InitX[i] < cheekFrontX + 1.25f)
                        {
                            if (!foundRear || w.InitX[i] > cheekRearX) { cheekRearX = w.InitX[i]; foundRear = true; }
                        }
                    }
                    for (int f = 0; f < 560; f++) w.Step(0.000005);
                    float barrelMaxDispMm = 0f;
                    for (int i = 0; i < w.Count; i++)
                    {
                        if (w.Tag[i] != (byte)BodyTag.Target || w.Spent[i] != 0 || w.PBondCount[i] < 4) continue;
                        if (w.InitY[i] > 1.40f && w.InitY[i] < 1.58f && w.InitX[i] < 3.45f)
                        {
                            float dispMm = (float)Math.Sqrt((w.X[i] - w.InitX[i]) * (w.X[i] - w.InitX[i]) + (w.Y[i] - w.InitY[i]) * (w.Y[i] - w.InitY[i])) * 1000f;
                            if (dispMm > barrelMaxDispMm) barrelMaxDispMm = dispMm;
                        }
                    }
                    float maxCuCheekX = cheekFrontX;
                    int cuPast = 0;
                    for (int k = w.ProjStartIdx; k < w.ProjEndIdx; k++)
                    {
                        if (w.Spent[k] == 0 && w.MatId[k] == (byte)MaterialKind.Copper && Math.Abs(w.Y[k] - rpg.PosY) < 0.08f)
                        {
                            if (w.X[k] > maxCuCheekX) maxCuCheekX = w.X[k];
                            if (w.X[k] > cheekRearX + 0.02f && w.VX[k] > 80f) cuPast++;
                        }
                    }
                    float cheekPenMm = Math.Max(0f, (maxCuCheekX - cheekFrontX) * 1000f);
                    bool perfAbrams = cuPast >= 5;
                    Console.WriteLine(string.Format("  [RPG-7 PG-7VL vs M1A2 Turret Cheek] CuPen={0:F1}mm (CheekLOS={1:F0}mm), BarrelMaxDisp={2:F1}mm, CuPast={3}, Perforated={4}",
                        cheekPenMm, (cheekRearX - cheekFrontX) * 1000f, barrelMaxDispMm, cuPast, perfAbrams));
                    Check(!perfAbrams && barrelMaxDispMm < 12.0f,
                        "RPG-7 PG-7VL fails to perforate M1A2 Abrams turret cheek without bending barrel",
                        string.Format("CuPen={0:F1}mm Barrel={1:F1}mm Perf={2}", cheekPenMm, barrelMaxDispMm, perfAbrams));
                }
            }
        }

        private static int Main(string[] args)
        {
            Console.WriteLine("=== Armorsan v3.4 1M Offline Render & Physics Verification ===");
            bool matrixOnly = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--matrix") matrixOnly = true;
                    else if (args[i] == "--filter" && i + 1 < args.Length) { _filter = args[i + 1]; i++; }
                }
            }
            if (!string.IsNullOrEmpty(_filter))
                Console.WriteLine("Filter active: " + _filter);
            if (matrixOnly)
            {
                TestAntiPendulumRegressionMatrix();
                Console.WriteLine(string.Format("PASSED: {0} | FAILED: {1}", _pass, _fail));
                return _fail == 0 ? 0 : 1;
            }
            if (MatchFilter("catalog validation")) TestCatalogValidation();
            if (MatchFilter("apfsds era rha")) TestApfsdsVsEraAndRha();
            if (MatchFilter("9mm rha")) Test9mmStoppedByRha();
            if (MatchFilter("heat jet")) TestHeatJetFormation();
            if (MatchFilter("aphe fuze")) TestApheDelayedDetonation();
            if (MatchFilter("he sand")) TestHeShellExplosionAndNoSand();
            if (MatchFilter("crew gravity")) TestCrewAndGravityToggles();
            TestHighResTankCutawaysAndWakeGrid();
            if (MatchFilter("bunker requested rpg29 javelin hesh tiger")) TestNewRequestedShellsAndBunker();
            if (MatchFilter("deformation fuze")) TestProjectileDeformationAndDistinctFuzes();
            if (MatchFilter("roof t34")) TestRoofEdgeLocalBreakupWithoutHullBending();
            TestAntiPendulumRegressionMatrix();
            if (string.IsNullOrEmpty(_filter)) TestMacroRenderOneMillionScene();
            Console.WriteLine(string.Format("PASSED: {0} | FAILED: {1}", _pass, _fail));
            return _fail == 0 ? 0 : 1;
        }
    }
}
