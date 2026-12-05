using System;
using System.Collections.Generic;
using System.Text;

namespace Armorsan.Physics
{
    public sealed class PhysicsValidationException : Exception
    {
        public PhysicsValidationException(string message) : base(message) { }
    }

    /// <summary>
    /// Strict startup validator for all materials, shells, and target presets.
    /// Zero silent fallbacks: any missing or unphysical parameter throws PhysicsValidationException.
    /// </summary>
    public static class PhysicsCatalogValidator
    {
        public static void ValidateAllOrThrow()
        {
            List<string> errors = new List<string>();
            ValidateMaterials(errors);
            ValidateShells(errors);
            ValidateTargets(errors);

            if (errors.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Обнаружены ошибки физических параметров каталогов (" + errors.Count + "):");
                int maxShow = Math.Min(errors.Count, 25);
                for (int i = 0; i < maxShow; i++)
                {
                    sb.AppendLine(" - " + errors[i]);
                }
                if (errors.Count > maxShow)
                {
                    sb.AppendLine("... и ещё " + (errors.Count - maxShow) + " ошибок.");
                }
                throw new PhysicsValidationException(sb.ToString());
            }
        }

        private static void ValidateMaterials(List<string> errors)
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Array allKinds = Enum.GetValues(typeof(MaterialKind));
            for (int i = 0; i < allKinds.Length; i++)
            {
                MaterialKind kind = (MaterialKind)allKinds.GetValue(i);
                MaterialSpec m = MaterialCatalog.Get(kind);
                if (m == null || m.Kind != kind)
                {
                    errors.Add("MaterialKind." + kind + " не зарегистрирован в MaterialCatalog.");
                    continue;
                }
                if (string.IsNullOrWhiteSpace(m.Id))
                {
                    errors.Add("MaterialKind." + kind + ": пустой Id.");
                }
                else if (!ids.Add(m.Id))
                {
                    errors.Add("Material '" + m.Id + "': дублирующийся Id.");
                }

                if (kind == MaterialKind.Empty) continue;

                string tag = "Material[" + m.Id + "/" + m.Kind + "]";
                if (m.Category == MaterialCategory.Empty)
                    errors.Add(tag + ": не задана категория MaterialCategory.");
                if (m.Density <= 0f)
                    errors.Add(tag + ": Density <= 0.");
                if (m.SpecificHeatJPerKgK <= 0f)
                    errors.Add(tag + ": SpecificHeatJPerKgK <= 0.");
                if (m.MeltingTempK <= 200f)
                    errors.Add(tag + ": MeltingTempK <= 200 K.");

                switch (m.Category)
                {
                    case MaterialCategory.ArmorMetal:
                    case MaterialCategory.StructuralMetal:
                        if (m.YoungsModulusGPa <= 0f) errors.Add(tag + ": YoungsModulusGPa <= 0.");
                        if (m.BrinellHardness <= 0f) errors.Add(tag + ": BrinellHardness (BHN) <= 0.");
                        if (m.YieldStrengthMPa <= 0f) errors.Add(tag + ": YieldStrengthMPa <= 0.");
                        if (m.TensileStressMPa <= 0f) errors.Add(tag + ": TensileStressMPa <= 0.");
                        if (m.CompStressMPa <= 0f) errors.Add(tag + ": CompStressMPa <= 0.");
                        if (m.HardeningExp <= 0f) errors.Add(tag + ": HardeningExp <= 0.");
                        if (m.FractureStrainTension <= 0f) errors.Add(tag + ": FractureStrainTension <= 0.");
                        if (m.FractureStrainShear <= 0f) errors.Add(tag + ": FractureStrainShear <= 0.");
                        if (m.MeltingTempK <= 300f) errors.Add(tag + ": MeltingTempK <= 300 K.");
                        if (m.Kind != MaterialKind.TungstenCarbide && m.YieldStrengthMPa > m.TensileStressMPa)
                            errors.Add(tag + ": YieldStrengthMPa > TensileStressMPa.");
                        break;

                    case MaterialCategory.BrittleCeramicOrConcrete:
                        if (m.YoungsModulusGPa <= 0f) errors.Add(tag + ": YoungsModulusGPa <= 0.");
                        if (m.YieldStrengthMPa <= 0f) errors.Add(tag + ": YieldStrengthMPa <= 0.");
                        if (m.TensileStressMPa <= 0f) errors.Add(tag + ": TensileStressMPa <= 0.");
                        if (m.CompStressMPa <= m.TensileStressMPa) errors.Add(tag + ": CompStressMPa <= TensileStressMPa для хрупкого материала.");
                        if (m.FractureStrainTension <= 0f) errors.Add(tag + ": FractureStrainTension <= 0.");
                        if (m.FractureStrainShear <= 0f) errors.Add(tag + ": FractureStrainShear <= 0.");
                        if (m.MeltingTempK <= 300f) errors.Add(tag + ": MeltingTempK <= 300 K.");
                        break;

                    case MaterialCategory.PolymerOrComposite:
                        if (m.YoungsModulusGPa <= 0f) errors.Add(tag + ": YoungsModulusGPa <= 0.");
                        if (m.YieldStrengthMPa <= 0f) errors.Add(tag + ": YieldStrengthMPa <= 0.");
                        if (m.TensileStressMPa < m.YieldStrengthMPa) errors.Add(tag + ": TensileStressMPa < YieldStrengthMPa.");
                        if (m.FractureStrainTension <= 0f) errors.Add(tag + ": FractureStrainTension <= 0.");
                        if (m.FractureStrainShear <= 0f) errors.Add(tag + ": FractureStrainShear <= 0.");
                        if (m.MeltingTempK <= 300f) errors.Add(tag + ": MeltingTempK <= 300 K.");
                        break;

                    case MaterialCategory.ExplosiveOrPropellant:
                        if (!m.IsExplosive) errors.Add(tag + ": IsExplosive == false.");
                        if (m.DetonationEnergyJPerKg <= 0f) errors.Add(tag + ": DetonationEnergyJPerKg <= 0.");
                        if (m.ShockTriggerMS <= 0f) errors.Add(tag + ": ShockTriggerMS <= 0.");
                        if (m.TempTriggerK <= 300f) errors.Add(tag + ": TempTriggerK <= 300 K.");
                        if (m.MeltingTempK <= 300f) errors.Add(tag + ": MeltingTempK <= 300 K.");
                        break;

                    case MaterialCategory.Fluid:
                        if (m.Phase != MaterialPhase.Liquid) errors.Add(tag + ": Phase != Liquid.");
                        if (m.YoungsModulusGPa <= 0f) errors.Add(tag + ": YoungsModulusGPa <= 0.");
                        if (m.CompStressMPa <= 0f) errors.Add(tag + ": CompStressMPa <= 0.");
                        break;

                    case MaterialCategory.BioTissue:
                        if (m.YieldStrengthMPa <= 0f) errors.Add(tag + ": YieldStrengthMPa <= 0.");
                        if (m.TensileStressMPa < m.YieldStrengthMPa) errors.Add(tag + ": TensileStressMPa < YieldStrengthMPa.");
                        if (m.FractureStrainTension <= 0f) errors.Add(tag + ": FractureStrainTension <= 0.");
                        if (m.MeltingTempK <= 300f) errors.Add(tag + ": MeltingTempK <= 300 K.");
                        break;
                }
            }
        }

        private static void ValidateShells(List<string> errors)
        {
            IList<ShellSpec> all = ShellCatalog.All;
            if (all == null || all.Count == 0)
            {
                errors.Add("ShellCatalog пуст.");
                return;
            }

            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < all.Count; i++)
            {
                ShellSpec s = all[i];
                if (s == null)
                {
                    errors.Add("ShellCatalog[" + i + "] == null.");
                    continue;
                }

                string tag = "Shell[" + (s.Id ?? ("#" + i)) + "]";
                if (string.IsNullOrWhiteSpace(s.Id))
                    errors.Add(tag + ": пустой Id.");
                else if (!ids.Add(s.Id))
                    errors.Add(tag + ": дублирующийся Id.");

                if (string.IsNullOrWhiteSpace(s.NameRu))
                    errors.Add(tag + ": пустое NameRu.");
                if (s.GunCaliberMm <= 0f)
                    errors.Add(tag + ": GunCaliberMm <= 0.");
                if (s.CoreDiameterMm <= 0f)
                    errors.Add(tag + ": CoreDiameterMm <= 0.");
                if (s.CoreDiameterMm > s.GunCaliberMm + 0.01f)
                    errors.Add(tag + ": CoreDiameterMm (" + s.CoreDiameterMm + ") > GunCaliberMm (" + s.GunCaliberMm + ").");
                if (s.LengthMm <= 0f)
                    errors.Add(tag + ": LengthMm <= 0.");
                if (s.ActiveCoreLengthMm <= 0f)
                    errors.Add(tag + ": ActiveCoreLengthMm <= 0.");
                if (s.ActiveCoreLengthMm > s.LengthMm + 0.01f)
                    errors.Add(tag + ": ActiveCoreLengthMm (" + s.ActiveCoreLengthMm + ") > LengthMm (" + s.LengthMm + ").");
                if (s.MassKg <= 0f)
                    errors.Add(tag + ": MassKg <= 0.");
                if (s.MuzzleVelocityMs <= 0f)
                    errors.Add(tag + ": MuzzleVelocityMs <= 0.");
                if (s.BallisticDragCoeff < 0f)
                    errors.Add(tag + ": BallisticDragCoeff < 0.");
                if (s.CoreMaterial == MaterialKind.Empty)
                    errors.Add(tag + ": CoreMaterial == Empty.");
                if (s.BodyMaterial == MaterialKind.Empty)
                    errors.Add(tag + ": BodyMaterial == Empty.");

                if (s.Type == AmmoType.APFSDS)
                {
                    if (s.CoreDiameterMm >= s.GunCaliberMm)
                        errors.Add(tag + ": APFSDS должен иметь CoreDiameterMm < GunCaliberMm.");
                    float ld = s.ActiveCoreLengthMm / Math.Max(0.1f, s.CoreDiameterMm);
                    if (ld < 4.0f)
                        errors.Add(tag + ": APFSDS L/d слишком мало (" + ld.ToString("0.0") + ").");
                }
                else if (s.Type == AmmoType.APDS || s.Type == AmmoType.APCR)
                {
                    if (s.CoreDiameterMm >= s.GunCaliberMm)
                        errors.Add(tag + ": " + s.Type + " должен иметь CoreDiameterMm < GunCaliberMm.");
                }

                if (s.Type == AmmoType.APHE)
                {
                    if (!s.HasExplosiveCore) errors.Add(tag + ": APHE должен иметь HasExplosiveCore = true.");
                    if (s.ExplosiveMassKg <= 0f) errors.Add(tag + ": APHE ExplosiveMassKg <= 0.");
                    if (s.TntEquivalentKg <= 0f) errors.Add(tag + ": APHE TntEquivalentKg <= 0.");
                    if (s.FuseSensitivityMm <= 0f) errors.Add(tag + ": APHE FuseSensitivityMm <= 0.");
                    if (s.FuseDelayM <= 0f) errors.Add(tag + ": APHE FuseDelayM <= 0.");
                }
                else if (s.Type == AmmoType.HEAT || s.Type == AmmoType.HE || s.Type == AmmoType.HESH)
                {
                    if (!s.HasExplosiveCore) errors.Add(tag + ": " + s.Type + " должен иметь HasExplosiveCore = true.");
                    if (s.ExplosiveMassKg <= 0f) errors.Add(tag + ": " + s.Type + " ExplosiveMassKg <= 0.");
                    if (s.TntEquivalentKg <= 0f) errors.Add(tag + ": " + s.Type + " TntEquivalentKg <= 0.");
                }

                if (s.IsTandem)
                {
                    if (s.PrecursorExplosiveMassKg <= 0f) errors.Add(tag + ": Tandem PrecursorExplosiveMassKg <= 0.");
                    if (s.TandemPrecursorDelayMs <= 0f) errors.Add(tag + ": Tandem TandemPrecursorDelayMs <= 0.");
                }
            }
        }

        private static void ValidateTargets(List<string> errors)
        {
            IList<TargetPreset> targets = SceneAssembler.AllTargets;
            if (targets == null || targets.Count == 0)
            {
                errors.Add("SceneAssembler.AllTargets пуст.");
                return;
            }

            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < targets.Count; i++)
            {
                TargetPreset t = targets[i];
                if (t == null)
                {
                    errors.Add("TargetPreset[" + i + "] == null.");
                    continue;
                }

                string tag = "Target[" + (t.Id ?? ("#" + i)) + "]";
                if (string.IsNullOrWhiteSpace(t.Id))
                    errors.Add(tag + ": пустой Id.");
                else if (!ids.Add(t.Id))
                    errors.Add(tag + ": дублирующийся Id.");

                if (string.IsNullOrWhiteSpace(t.NameRu))
                    errors.Add(tag + ": пустое NameRu.");
                if (t.BuildBlueprint == null)
                {
                    errors.Add(tag + ": BuildBlueprint == null.");
                    continue;
                }

                PixelGridBlueprint bp = t.BuildBlueprint(false);
                if (bp == null || bp.Width <= 0 || bp.Height <= 0 || bp.Cells == null)
                {
                    errors.Add(tag + ": невалидный PixelGridBlueprint.");
                    continue;
                }

                int nonEmpty = 0;
                for (int c = 0; c < bp.Cells.Length; c++)
                {
                    if (bp.Cells[c] != 0)
                    {
                        nonEmpty++;
                        break;
                    }
                }
                if (nonEmpty == 0)
                    errors.Add(tag + ": пустая геометрия (нет ни одной частицы).");
            }
        }
    }
}
