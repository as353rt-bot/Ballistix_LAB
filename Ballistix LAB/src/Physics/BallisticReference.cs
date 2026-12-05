using System;

namespace Armorsan.Physics
{
    public sealed class BallisticBenchmarkResult
    {
        public string FormulaName;
        public float ReferencePenetrationMm;
        public float NominalThicknessMm;
        public float SlopeDeg;
        public float EffectiveLosThicknessMm;
        public float PenetrationRatio;
        public string ExpectedOutcome;
        public string ShatterRiskNote;

        public string FormatSummary()
        {
            string note = string.IsNullOrEmpty(ShatterRiskNote) ? "" : (" [" + ShatterRiskNote + "]");
            string cmpTarget = (FormulaName == "Jacob de Marre" || FormulaName == "Hopkinson Spall")
                ? string.Format("T={0:F0}мм ({1:F0}° -> LOS={2:F0}мм)", NominalThicknessMm, SlopeDeg, EffectiveLosThicknessMm)
                : string.Format("LOS={0:F0}мм (T={1:F0}мм @ {2:F0}°)", EffectiveLosThicknessMm, NominalThicknessMm, SlopeDeg);
            return string.Format("{0}: P={1:F0}мм vs {2} -> {3}{4}",
                FormulaName, ReferencePenetrationMm, cmpTarget, ExpectedOutcome, note);
        }
    }

    /// <summary>
    /// Analytical terminal ballistics reference (Lanz-Odermatt, Jacob de Marre, Birkhoff, Hopkinson spall).
    /// STRICTLY for calibration unit-tests and read-only telemetry comparison.
    /// Never modifies ParticleWorld forces, trajectories, or penetration outcomes.
    /// </summary>
    public static class BallisticReference
    {
        public static BallisticBenchmarkResult Evaluate(
            ShellSpec shell,
            MaterialSpec targetArmor,
            float plateThicknessMm,
            float slopeDegFromNormal)
        {
            if (shell == null || targetArmor == null)
                return new BallisticBenchmarkResult { FormulaName = "N/A", ExpectedOutcome = "N/A" };

            float thetaRad = Math.Max(0f, Math.Min(82f, slopeDegFromNormal)) * (float)(Math.PI / 180.0);
            float cosTheta = Math.Max(0.14f, (float)Math.Cos(thetaRad));
            float losMm = plateThicknessMm / cosTheta;
            float armorBhn = targetArmor.BrinellHardness > 10f ? targetArmor.BrinellHardness : 300f;
            float armorRho = Math.Max(500f, targetArmor.Density);

            MaterialSpec core = MaterialCatalog.Get(shell.CoreMaterial);
            float coreRho = Math.Max(500f, core.Density);
            float v = shell.MuzzleVelocityMs > 0f ? shell.MuzzleVelocityMs : shell.VelocityMS;

            if (shell.Type == AmmoType.APFSDS)
            {
                // Lanz-Odermatt perforation equation (1995/2002) for long-rod penetrators
                float lw = Math.Max(20f, shell.ActiveCoreLengthMm);
                float d = Math.Max(2f, shell.CoreDiameterMm);
                float ld = lw / d;
                float sTanh = (float)Math.Tanh(0.283f + 0.0656f * ld);

                // DU vs WHA vs Steel empirical constants (Odermatt)
                bool isDu = (core.Kind == MaterialKind.DepletedUranium);
                float a = isDu ? 0.825f : 0.994f;
                float c0 = isDu ? 4.4f : 5.5f;
                float c1 = isDu ? 0.0f : -0.0045f;
                float bhnExp = isDu ? 0.22f : 0.25f;
                float vKmS = v * 0.001f;
                float armorResistanceTerm = Math.Max(0.5f, c0 + c1 * armorBhn) * (float)Math.Pow(armorBhn, bhnExp) / Math.Max(0.2f, coreRho * 0.001f * vKmS * vKmS);

                // Obliquity factor cos(theta)^(-0.22) for LOS perforation of long rods
                float pNorm = lw * a * sTanh * (float)Math.Sqrt(coreRho / armorRho) * (float)Math.Exp(-armorResistanceTerm);
                float pLos = pNorm * (float)Math.Pow(cosTheta, -0.22f);

                return new BallisticBenchmarkResult
                {
                    FormulaName = "Lanz-Odermatt",
                    ReferencePenetrationMm = pLos,
                    NominalThicknessMm = plateThicknessMm,
                    SlopeDeg = slopeDegFromNormal,
                    EffectiveLosThicknessMm = losMm,
                    PenetrationRatio = pLos / Math.Max(1f, losMm),
                    ExpectedOutcome = pLos >= losMm ? "ПРОБИТИЕ" : "НЕПРОБИТИЕ",
                    ShatterRiskNote = ""
                };
            }

            if (shell.Type == AmmoType.HEAT)
            {
                // Birkhoff hydrodynamic jet penetration: P = L_jet * sqrt(rho_liner / rho_target)
                MaterialSpec liner = MaterialCatalog.Get(shell.LinerMaterial);
                float linerRho = Math.Max(1000f, liner.Density);
                float coneDia = shell.CoreDiameterMm > 0f ? shell.CoreDiameterMm : shell.GunCaliberMm;
                float effJetLength = coneDia * (shell.IsTandem ? 5.6f : 4.6f);
                float pLos = effJetLength * (float)Math.Sqrt(linerRho / armorRho);

                return new BallisticBenchmarkResult
                {
                    FormulaName = "Birkhoff",
                    ReferencePenetrationMm = pLos,
                    NominalThicknessMm = plateThicknessMm,
                    SlopeDeg = slopeDegFromNormal,
                    EffectiveLosThicknessMm = losMm,
                    PenetrationRatio = pLos / Math.Max(1f, losMm),
                    ExpectedOutcome = pLos >= losMm ? "ПРОБИТИЕ" : "НЕПРОБИТИЕ",
                    ShatterRiskNote = shell.IsTandem ? "Тандем (прекурсор снимает ДЗ)" : ""
                };
            }

            if (shell.Type == AmmoType.HE || shell.Type == AmmoType.HESH)
            {
                // Hopkinson spall / blast breach estimate based on TNT equivalent & armor tensile strength
                float tntKg = Math.Max(0.05f, shell.TntEquivalentKg);
                float spallLimitMm = 52f * (float)Math.Pow(tntKg, 0.38f) * (300f / Math.Max(120f, armorBhn)) * (float)Math.Pow(cosTheta, 0.35f);
                bool spall = spallLimitMm >= plateThicknessMm * 0.72f;
                return new BallisticBenchmarkResult
                {
                    FormulaName = "Hopkinson Spall",
                    ReferencePenetrationMm = spallLimitMm,
                    NominalThicknessMm = plateThicknessMm,
                    SlopeDeg = slopeDegFromNormal,
                    EffectiveLosThicknessMm = losMm,
                    PenetrationRatio = spallLimitMm / Math.Max(1f, plateThicknessMm),
                    ExpectedOutcome = spall ? "ОТКОЛ (SPALL)" : "ПОВЕРХНОСТНОЕ ПОВРЕЖДЕНИЕ",
                    ShatterRiskNote = ""
                };
            }

            // Jacob de Marre + Slope Effect + Overmatch + Shatter Risk (AP, APHE, APDS, APCR)
            float dCalMm = Math.Max(4f, shell.CoreDiameterMm);
            float dDm = dCalMm * 0.01f;
            float mKg = Math.Max(0.005f, shell.MassKg);
            // Calibrated De Marre K for RHA 300 BHN (m in kg, v in m/s, d in dm -> P in mm)
            float kDeMarre = (shell.Type == AmmoType.APDS || shell.Type == AmmoType.APCR) ? 0.0044f : 0.0038f;
            float pVertical = kDeMarre * (float)Math.Pow(mKg, 0.50) * (float)Math.Pow(v, 1.40) / (float)Math.Pow(dDm, 0.75);
            pVertical *= (float)Math.Pow(300f / armorBhn, 0.35f);

            // Overmatch & slope multiplier: APCBC with armor cap normalizes better than uncapped AP/APCR
            float overmatch = dCalMm / Math.Max(1f, plateThicknessMm);
            float slopeExp = shell.HasArmorCap ? 1.18f : (shell.Type == AmmoType.APCR ? 1.65f : 1.38f);
            float slopeFactor = (float)Math.Pow(cosTheta, slopeExp) * Math.Min(1.25f, Math.Max(0.85f, (float)Math.Pow(overmatch, 0.12f)));

            string shatter = "";
            if (core.Kind == MaterialKind.TungstenCarbide && slopeDegFromNormal >= 52f)
            {
                slopeFactor *= 0.65f;
                shatter = "Высокий риск скола WC-сердечника на >52°";
            }

            float pAtAngle = pVertical * slopeFactor;
            return new BallisticBenchmarkResult
            {
                FormulaName = "Jacob de Marre",
                ReferencePenetrationMm = pAtAngle,
                NominalThicknessMm = plateThicknessMm,
                SlopeDeg = slopeDegFromNormal,
                EffectiveLosThicknessMm = losMm,
                PenetrationRatio = pAtAngle / Math.Max(1f, plateThicknessMm),
                ExpectedOutcome = pAtAngle >= plateThicknessMm ? "ПРОБИТИЕ" : "НЕПРОБИТИЕ / РИКОШЕТ",
                ShatterRiskNote = shatter
            };
        }
    }
}
