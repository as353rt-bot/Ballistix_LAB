using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace Armorsan.Physics
{
    public enum BodyTag : byte
    {
        Target = 0,
        Projectile = 1,
        Debris = 2
    }

    public sealed class ProbeInfo
    {
        public bool Valid;
        public byte MatId;
        public string MaterialName;
        public float TempC;
        public float SpeedMS;
        public float Damage;
        public int IntactBonds;
        public BodyTag Tag;
    }

    public sealed class SimTelemetry
    {
        public double SimTimeUs;
        public int TotalParticles;
        public int AwakeParticles;
        public int IntactBonds;
        public int InitialBonds;
        public int BrokenBonds;
        public float ProjectileSpeedMS;
        public float InitialProjectileSpeedMS;
        public float ProjectileKineticKJ;
        public float InitialKineticKJ;
        public float MaxTempC;
        public float PenetrationDepthMm;
        public float PeakPressureMPa;
        public int Detonations;
        public bool AmmoCookoffTriggered;
        public bool CrewHitTriggered;
        public bool FuelFireTriggered;
        public bool EraTriggered;
        public string VerdictRu;
        public string FuzeNameRu;
        public string FuzeStatusRu;
        public float FuzeDelayS;
        public float FuzeRemainingS;
        public bool FuzeArmed;
        public string ReferenceNoteRu;
    }

    public struct FireballState
    {
        public float X;
        public float Y;
        public float EnergyJ;
        public float AgeS;
        public float LifeS;
        public float RadiusM;
        public float MaxRadiusM;
        public float ShockRadiusM;
        public float PrevShockM;
        public float ShockMaxM;
        public float ShockSpeedMS;
        public bool IsEra;
    }

    /// <summary>
    /// High-density 2D continuum particle-bond physics engine (supports 160,000+ particles).
    /// Uses coarse active-region wake cells so resting armor consumes near-zero CPU until
    /// struck by a projectile, spall cone, or blast wave. Completely silent (zero audio).
    /// </summary>
    public sealed class ParticleWorld
    {
        // Domain & lattice spacing
        public float OriginX = -1.6f;
        public float OriginY = -0.95f;
        public float DomainW = 6.5f;
        public float DomainH = 2.6f;
        public float H = 0.004f;
        public float ParticleRadius;
        public float Gravity = 9.81f;
        public bool EnableGravity = true;
        public float StrengthScale = 1.0f;
        public float HeatBoost = 1.0f;
        public float TargetStructuralDamping = 0f;
        public float TargetYieldScale = 1.0f;

        // Capacity & count
        public int MaxParticles = 240000;
        public int Count;

        // Struct-of-Arrays Particle State
        public float[] X;
        public float[] Y;
        public float[] VX;
        public float[] VY;
        public float[] AX;
        public float[] AY;
        public float[] Mass;
        public float[] InvMass;
        public float[] TempK;
        public float[] TempNext;
        public float[] HeatDelta;
        public float[] Damage;
        public float[] BurnLeft;
        public float[] FuzeTimerS;
        public byte[] FuzeArmed;
        public byte[] MatId;
        public byte[] Tag;
        public byte[] Fixed;
        public byte[] Reacted;
        public byte[] ColorJitter;
        public int[] PBondCount;
        public byte[] IsActive;
        public byte[] Spent;
        public float[] DetonateTimerS;
        public byte[] IsShapedLiner;
        public byte[] TargetGrounded;
        public float[] InitX;
        public float[] InitY;
        public byte[] SideWallAttached;
        public bool EnableHullSideSupport;
        private int[] _groundQueue;
        private int _lastGroundBrokenBonds = -1;

        // Precomputed flat material LUTs (zero MaterialCatalog.Get calls in hot loops)
        private const int MatLutSize = 64;
        private readonly float[] _matDensity = new float[MatLutSize];
        private readonly float[] _matStiffRel = new float[MatLutSize];
        private readonly float[] _matSpecificHeat = new float[MatLutSize];
        private readonly float[] _matMeltK = new float[MatLutSize];
        private readonly float[] _matInvMeltRange = new float[MatLutSize];
        private readonly float[] _matJcBOverA = new float[MatLutSize];
        private readonly float[] _matJcN = new float[MatLutSize];
        private readonly float[] _matJcC = new float[MatLutSize];
        private readonly float[] _matJcM = new float[MatLutSize];
        private readonly float[] _matFracTens = new float[MatLutSize];
        private readonly float[] _matFracShear = new float[MatLutSize];
        private readonly float[] _matFric = new float[MatLutSize];
        private readonly float[] _matHugZ = new float[MatLutSize];
        private readonly float[] _matHugRhoS = new float[MatLutSize];
        private readonly float[] _matMeltEnthalpyK = new float[MatLutSize];
        private readonly byte[] _matPhase = new byte[MatLutSize];
        private readonly byte[] _matIsExplosive = new byte[MatLutSize];
        private readonly byte[] _matIsEra = new byte[MatLutSize];
        private readonly byte[] _matIsMetal = new byte[MatLutSize];

        private void RefreshMaterialLuts()
        {
            for (int k = 0; k < MatLutSize; k++)
            {
                MaterialSpec sp = MaterialCatalog.Get((byte)k);
                _matDensity[k] = sp.Density;
                _matStiffRel[k] = sp.StiffnessRel;
                _matSpecificHeat[k] = Math.Max(50f, sp.SpecificHeatJPerKgK > 0f ? sp.SpecificHeatJPerKgK : sp.SpecificHeat);
                float tm = sp.MeltingTempK > 0f ? sp.MeltingTempK : sp.MeltingPointK;
                _matMeltK[k] = tm > 200f ? tm : 1800f;
                _matInvMeltRange[k] = 1.0f / Math.Max(100f, _matMeltK[k] - 293f);
                _matMeltEnthalpyK[k] = _matMeltK[k] + (sp.LatentHeatFusionJPerKg > 0f ? sp.LatentHeatFusionJPerKg / _matSpecificHeat[k] : 0f);
                _matJcBOverA[k] = sp.JcHardBOverA;
                _matJcN[k] = sp.HardeningExp > 0f ? sp.HardeningExp : sp.JcHardN;
                _matJcC[k] = sp.StrainRateCoeff > 0f ? sp.StrainRateCoeff : sp.JcRateC;
                _matJcM[k] = sp.ThermalSofteningExp > 0f ? sp.ThermalSofteningExp : sp.JcThermM;
                _matFracTens[k] = sp.FractureStrainTension > 0f ? sp.FractureStrainTension : sp.Ductility;
                _matFracShear[k] = sp.FractureStrainShear > 0f ? sp.FractureStrainShear : Math.Max(0.03f, sp.Ductility * 2.0f);
                _matFric[k] = sp.Friction;
                _matHugZ[k] = sp.Density * sp.HugoniotC0;
                _matHugRhoS[k] = sp.Density * sp.HugoniotS;
                _matPhase[k] = (byte)sp.Phase;
                _matIsExplosive[k] = sp.IsExplosive ? (byte)1 : (byte)0;
                _matIsEra[k] = sp.IsEraExplosive ? (byte)1 : (byte)0;
                _matIsMetal[k] = (sp.Category == MaterialCategory.ArmorMetal || sp.Category == MaterialCategory.StructuralMetal) ? (byte)1 : (byte)0;
            }
        }

        private static unsafe float FastLog2(float x)
        {
            int i = *(int*)&x;
            return i * 1.1920928955078125e-7f - 126.94269504f;
        }

        private static unsafe float FastPow2(float p)
        {
            float clipp = p < -126f ? -126f : p;
            int v = (int)((1 << 23) * (clipp + 126.94269504f));
            return *(float*)&v;
        }

        private static float FastPow01(float x, float p)
        {
            if (x <= 1e-6f) return 0f;
            if (x >= 1f) return 1f;
            return FastPow2(p * FastLog2(x));
        }

        private static float FastLn(float x)
        {
            return x <= 1e-6f ? -13.8f : FastLog2(x) * 0.69314718f;
        }

        // Incident bonds per particle (up to 6 on hex lattice)
        public int[] IncBondIdx;
        public sbyte[] IncBondSign;
        public int[] IncBondNum;

        // Bonds
        public int MaxBonds = 900000;
        public int BondCount;
        public int[] BI;
        public int[] BJ;
        public float[] BRestLen;
        public float[] BPlasticLen;
        public float[] BStiff;
        public float[] BYieldStrain;
        public float[] BFracStrain;
        public float[] BDuctLimit;
        public float[] BTau;
        public float[] BDmgState;
        public float[] BMaxStretch;
        public float[] BMinCompress;
        public float[] BDamp;
        public float[] BForceX;
        public float[] BForceY;
        public float[] BHeat;
        public float[] BDamage;
        public byte[] BIsBrittle;
        public byte[] BAlive;

        public float ProjAimDirX = 1f;
        public float ProjAimDirY = 0f;
        public float ProjOriginX = 0f;
        public float ProjOriginY = 0f;
        public float FloorY = -0.20f;

        // Spatial Hash Grid (Split Active vs Sleeping to eliminate clearing 2M ints per substep!)
        private int _hashW;
        private int _hashH;
        private float _hashCellSize;
        private int[] _gridHead;
        private int[] _gridNext;
        private int[] _sleepHead;
        private int[] _sleepNext;
        private int[] _touchedActiveCells;
        private int _touchedActiveCount;
        private int[] _touchedSleepCells;
        private int _touchedSleepCount;

        // Coarse Active-Wake Grid + Compacted Active Lists
        private int _wakeW;
        private int _wakeH;
        private float _wakeCellSize;
        private byte[] _wakeRaw;
        private byte[] _wakeHalo;
        private int[] _activeList;
        private int _activeCount;
        private int[] _allAwakeList;
        private int _allAwakeCount;
        private int[] _activeBondList;
        private int _activeBondCount;
        private int[] _bondSeen;
        private int _bondStamp = 1;
        private bool _gasHasEnergy;
        private int[] _detQueue;
        private int _detCount;
        private int _projImpactSawCount;
        private int _stepArmorContactCount;
        private int _stepArmorRhoSumInt;
        private float _projArmMm;
        private float _projNoseAxisMin = -9999f;
        private bool _trackApheNoseArm = false;
        private bool _heImpactTriggered;
        private bool _heFuzeWaveStarted;
        private float _heFuzeTimerS;
        private bool _apheFuzeArmed;
        private float _apheFuzeTimerS;
        private bool _projMottBroken;
        private float _projCasingMass;
        private float _projExplosiveMass;
        private float _projCaliberM;
        private float _projLengthM = 0.4f;
        private float _projGurneyVelMS;
        private float _projTandemSplitX;
        private bool _projHasPrecursorCharge;
        public float ProjFuzeDelayS = -1f;
        public float ProjArmorSensitivityMm = 15f;
        public float ProjFuzeDelayDistM = 0f;
        public float ProjTandemPrecursorDelayS = 0.00035f;
        public bool ProjIsTandem = false;
        public string ProjFuzeNameRu = "";
        public float ProjRealMassKg = 0f;
        public float ProjRealExplosiveKg = 0f;
        private float _projInitSimMassKg = 0f;

        // Expanding Fireball & Shockwave spheres
        public FireballState[] Fireballs = new FireballState[16];
        public int FireballCount;
        public bool HasGasOrFireballs { get { return _gasHasEnergy || FireballCount > 0; } }

        // Eulerian Blast Gas Pressure Grid (advected with charge momentum so flame follows the shell!)
        public int GasW = 280;
        public int GasH = 120;
        public float GasCell;
        public float GasCellVolume;
        public float[] GasEnergy;
        public float[] GasEnergyNext;
        public float[] GasVX;
        public float[] GasVY;
        public float[] GasVXNext;
        public float[] GasVYNext;
        public byte[] GasBlocked;
        public int GasMinGx;
        public int GasMaxGx;
        public int GasMinGy;
        public int GasMaxGy;
        private int _gasWorkStepInt;

        // Telemetry tracking
        public AmmoType ProjAmmoType = AmmoType.AP;
        public int ProjStartIdx = -1;
        public int ProjEndIdx = -1;
        public float TargetFrontX = 999f;
        public float ProjMaxX = -999f;
        public float ProjInitSpeedMS;
        public float ProjInitKineticKJ;
        public double SimTimeS;
        public int InitialBonds;
        public int BrokenBonds;
        public int Detonations;
        public int AwakeCount;
        public bool EraTriggered;
        public bool AmmoCookoffTriggered;
        public bool CrewHitTriggered;
        public bool FuelFireTriggered;

        private float _refStiffPerMass;
        private float _currentSubDt;
        private float _maxSoundSpeedInScene = 5110f;
        private bool _sleepHashBuilt;
        private Random _rng = new Random(1337);

        public ParticleWorld()
        {
            RefreshMaterialLuts();
            AllocateBuffers(MaxParticles, MaxBonds);
        }

        public void EnsureCapacity(int minParticles, int minBonds)
        {
            if (minParticles > MaxParticles || minBonds > MaxBonds)
            {
                AllocateBuffers(Math.Max(MaxParticles, minParticles), Math.Max(MaxBonds, minBonds));
            }
        }

        private void AllocateBuffers(int maxP, int maxB)
        {
            MaxParticles = maxP;
            MaxBonds = maxB;

            X = new float[maxP];
            Y = new float[maxP];
            VX = new float[maxP];
            VY = new float[maxP];
            AX = new float[maxP];
            AY = new float[maxP];
            Mass = new float[maxP];
            InvMass = new float[maxP];
            TempK = new float[maxP];
            TempNext = new float[maxP];
            HeatDelta = new float[maxP];
            Damage = new float[maxP];
            BurnLeft = new float[maxP];
            FuzeTimerS = new float[maxP];
            FuzeArmed = new byte[maxP];
            MatId = new byte[maxP];
            Tag = new byte[maxP];
            Fixed = new byte[maxP];
            Reacted = new byte[maxP];
            ColorJitter = new byte[maxP];
            PBondCount = new int[maxP];
            IsActive = new byte[maxP];
            Spent = new byte[maxP];
            DetonateTimerS = new float[maxP];
            IsShapedLiner = new byte[maxP];
            TargetGrounded = new byte[maxP];
            InitX = new float[maxP];
            InitY = new float[maxP];
            SideWallAttached = new byte[maxP];
            _groundQueue = new int[maxP];
            _detQueue = new int[maxP];

            IncBondIdx = new int[maxP * 6];
            IncBondSign = new sbyte[maxP * 6];
            IncBondNum = new int[maxP];

            BI = new int[maxB];
            BJ = new int[maxB];
            BRestLen = new float[maxB];
            BPlasticLen = new float[maxB];
            BStiff = new float[maxB];
            BYieldStrain = new float[maxB];
            BFracStrain = new float[maxB];
            BDuctLimit = new float[maxB];
            BTau = new float[maxB];
            BDmgState = new float[maxB];
            BMaxStretch = new float[maxB];
            BMinCompress = new float[maxB];
            BDamp = new float[maxB];
            BForceX = new float[maxB];
            BForceY = new float[maxB];
            BHeat = new float[maxB];
            BDamage = new float[maxB];
            BIsBrittle = new byte[maxB];
            BAlive = new byte[maxB];

            _gridNext = new int[maxP];
            _sleepNext = new int[maxP];
            _activeList = new int[maxP];
            _allAwakeList = new int[maxP];
            _touchedActiveCells = new int[maxP];
            _touchedSleepCells = new int[maxP];
            _activeBondList = new int[maxB];
            _bondSeen = new int[maxB];
            GasEnergy = new float[GasW * GasH];
            GasEnergyNext = new float[GasW * GasH];
            GasVX = new float[GasW * GasH];
            GasVY = new float[GasW * GasH];
            GasVXNext = new float[GasW * GasH];
            GasVYNext = new float[GasW * GasH];
            GasBlocked = new byte[GasW * GasH];
        }

        public void Reset(float h, float originX, float originY, float domainW, float domainH)
        {
            H = Math.Max(0.00020f, h);
            ParticleRadius = 0.50f * H;
            OriginX = originX;
            OriginY = originY;
            DomainW = domainW;
            DomainH = domainH;

            Count = 0;
            BondCount = 0;
            InitialBonds = 0;
            BrokenBonds = 0;
            Detonations = 0;
            AwakeCount = 0;
            _activeCount = 0;
            _allAwakeCount = 0;
            _touchedActiveCount = 0;
            _touchedSleepCount = 0;
            _activeBondCount = 0;
            _gasHasEnergy = false;
            _gasWorkStepInt = 0;
            FireballCount = 0;
            _detCount = 0;
            _projImpactSawCount = 0;
            _stepArmorContactCount = 0;
            _stepArmorRhoSumInt = 0;
            _trackApheNoseArm = false;
            _projNoseAxisMin = -9999f;
            _projArmMm = 0f;
            _heImpactTriggered = false;
            _heFuzeWaveStarted = false;
            _heFuzeTimerS = -1f;
            _apheFuzeArmed = false;
            _apheFuzeTimerS = -1f;
            _projMottBroken = false;
            _projCasingMass = 0f;
            _projExplosiveMass = 0f;
            _projCaliberM = 0.05f;
            _projLengthM = 0.4f;
            _projGurneyVelMS = 0f;
            _projTandemSplitX = 0f;
            _projHasPrecursorCharge = false;
            ProjFuzeDelayS = -1f;
            ProjArmorSensitivityMm = 15f;
            ProjFuzeDelayDistM = 0f;
            ProjTandemPrecursorDelayS = 0.00035f;
            ProjIsTandem = false;
            ProjFuzeNameRu = "";
            ProjAmmoType = AmmoType.AP;
            GasMinGx = 0; GasMaxGx = -1;
            GasMinGy = 0; GasMaxGy = -1;
            SimTimeS = 0.0;
            ProjStartIdx = -1;
            ProjEndIdx = -1;
            TargetFrontX = 999f;
            ProjMaxX = -999f;
            ProjInitSpeedMS = 0f;
            ProjInitKineticKJ = 0f;
            EraTriggered = false;
            AmmoCookoffTriggered = false;
            CrewHitTriggered = false;
            FuelFireTriggered = false;

            // Spatial hash (split active/sleep initialized cleanly once on Reset)
            _hashCellSize = H * 1.15f;
            _hashW = Math.Max(16, (int)Math.Ceiling(DomainW / _hashCellSize) + 4);
            _hashH = Math.Max(16, (int)Math.Ceiling(DomainH / _hashCellSize) + 4);
            int hashLen = _hashW * _hashH;
            if (_gridHead == null || _gridHead.Length < hashLen)
            {
                _gridHead = new int[hashLen];
                _sleepHead = new int[hashLen];
            }
            for (int k = 0; k < hashLen; k++)
            {
                _gridHead[k] = -1;
                _sleepHead[k] = -1;
            }

            // Coarse Wake grid (14 * H per cell for generous multi-substep cushion)
            _wakeCellSize = H * 14.0f;
            _wakeW = Math.Max(8, (int)Math.Ceiling(DomainW / _wakeCellSize) + 2);
            _wakeH = Math.Max(8, (int)Math.Ceiling(DomainH / _wakeCellSize) + 2);
            if (_wakeRaw == null || _wakeRaw.Length < _wakeW * _wakeH)
            {
                _wakeRaw = new byte[_wakeW * _wakeH];
                _wakeHalo = new byte[_wakeW * _wakeH];
            }

            // Gas pressure grid (~3*H resolution matching Armor Sandbox occupancy blocking)
            float targetGasCell = Math.Max(H * 3.0f, Math.Max(0.006f, DomainW / 320.0f));
            GasW = Math.Max(120, Math.Min(340, (int)Math.Ceiling(DomainW / targetGasCell)));
            GasCell = DomainW / GasW;
            GasH = Math.Max(48, (int)Math.Ceiling(DomainH / GasCell));
            GasCellVolume = GasCell * GasCell * 0.05f;
            int gLen = GasW * GasH;
            if (GasEnergy.Length < gLen)
            {
                GasEnergy = new float[gLen];
                GasEnergyNext = new float[gLen];
                GasVX = new float[gLen];
                GasVY = new float[gLen];
                GasVXNext = new float[gLen];
                GasVYNext = new float[gLen];
                GasBlocked = new byte[gLen];
            }
            Array.Clear(GasEnergy, 0, gLen);
            Array.Clear(GasEnergyNext, 0, gLen);
            Array.Clear(GasVX, 0, gLen);
            Array.Clear(GasVY, 0, gLen);
            Array.Clear(GasVXNext, 0, gLen);
            Array.Clear(GasVYNext, 0, gLen);
            Array.Clear(GasBlocked, 0, gLen);

            TargetStructuralDamping = 0f;
            TargetYieldScale = 1.0f;
            EnableHullSideSupport = false;
            _lastGroundBrokenBonds = -1;
            _sleepHashBuilt = false;
            _touchedSleepCount = 0;
            _touchedActiveCount = 0;
            Array.Clear(TargetGrounded, 0, TargetGrounded.Length);
            Array.Clear(SideWallAttached, 0, SideWallAttached.Length);
            RefreshMaterialLuts();

            // Real structural steel longitudinal wave speed (~5110 m/s for E=205 GPa, rho=7850 kg/m3)
            float cEff = 5110f;
            _refStiffPerMass = (cEff * cEff) / (H * H);
            _currentSubDt = 0.230f * H / 5110f;
            _maxSoundSpeedInScene = 5110f;
            FloorY = originY + 0.03f;
        }

        public int AddParticle(float x, float y, float vx, float vy, MaterialKind mat, BodyTag tag, bool isFixed)
        {
            if (Count >= MaxParticles) return -1;
            MaterialSpec spec = MaterialCatalog.Get(mat);
            if (spec.Kind == MaterialKind.Empty) return -1;

            int i = Count++;
            X[i] = x;
            Y[i] = y;
            InitX[i] = x;
            InitY[i] = y;
            SideWallAttached[i] = 0;
            VX[i] = vx;
            VY[i] = vy;
            AX[i] = 0f;
            AY[i] = 0f;

            float sliceDepth = 0.05f;
            float vol = H * H * 0.866f * sliceDepth;
            float m = Math.Max(1e-7f, spec.Density * vol);
            Mass[i] = m;
            InvMass[i] = isFixed ? 0f : (1.0f / m);

            TempK[i] = 293.15f;
            TempNext[i] = 293.15f;
            HeatDelta[i] = 0f;
            Damage[i] = 0f;
            BurnLeft[i] = spec.IsFlammable ? 3.5f : 0f;
            FuzeTimerS[i] = -1f;
            FuzeArmed[i] = 0;
            MatId[i] = (byte)mat;
            Tag[i] = (byte)tag;
            Fixed[i] = isFixed ? (byte)1 : (byte)0;
            Reacted[i] = 0;
            ColorJitter[i] = (byte)_rng.Next(0, 256);
            PBondCount[i] = 0;
            IncBondNum[i] = 0;
            Spent[i] = 0;
            DetonateTimerS[i] = -1f;
            IsShapedLiner[i] = 0;
            _sleepHashBuilt = false;
            IsActive[i] = (tag == BodyTag.Projectile || (vx * vx + vy * vy > 0.25f)) ? (byte)1 : (byte)0;

            if (tag == BodyTag.Target && !spec.IsModuleCrew && x < TargetFrontX)
            {
                TargetFrontX = x;
            }
            return i;
        }

        public void BuildLatticeBonds(int startIdx, int endIdx, bool bondOnlySameTag)
        {
            if (endIdx <= startIdx) return;

            float cellSz = H * 1.30f;
            int gw = Math.Max(8, (int)Math.Ceiling(DomainW / cellSz) + 4);
            int gh = Math.Max(8, (int)Math.Ceiling(DomainH / cellSz) + 4);
            int[] heads = new int[gw * gh];
            for (int k = 0; k < heads.Length; k++) heads[k] = -1;

            for (int i = startIdx; i < endIdx; i++)
            {
                int cx = ClampCell((int)Math.Floor((X[i] - OriginX) / cellSz) + 1, gw);
                int cy = ClampCell((int)Math.Floor((Y[i] - OriginY) / cellSz) + 1, gh);
                int cell = cy * gw + cx;
                _gridNext[i] = heads[cell];
                heads[cell] = i;
            }

            float maxDistSq = (H * 1.38f) * (H * 1.38f);

            for (int i = startIdx; i < endIdx; i++)
            {
                MaterialSpec si = MaterialCatalog.Get(MatId[i]);
                if (si.Phase == MaterialPhase.Liquid) continue;

                int cx = ClampCell((int)Math.Floor((X[i] - OriginX) / cellSz) + 1, gw);
                int cy = ClampCell((int)Math.Floor((Y[i] - OriginY) / cellSz) + 1, gh);

                for (int dy = -1; dy <= 1; dy++)
                {
                    int ny = cy + dy;
                    if (ny < 0 || ny >= gh) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = cx + dx;
                        if (nx < 0 || nx >= gw) continue;
                        int j = heads[ny * gw + nx];
                        while (j != -1)
                        {
                            if (j > i)
                            {
                                if (!bondOnlySameTag || Tag[i] == Tag[j])
                                {
                                    MaterialSpec sj = MaterialCatalog.Get(MatId[j]);
                                    if (sj.Phase != MaterialPhase.Liquid)
                                    {
                                        float rx = X[j] - X[i];
                                        float ry = Y[j] - Y[i];
                                        float dSq = rx * rx + ry * ry;
                                        if (dSq > 1e-12f && dSq <= maxDistSq)
                                        {
                                            if (si.IsModuleCrew == sj.IsModuleCrew)
                                            {
                                                AddBond(i, j, (float)Math.Sqrt(dSq), si, sj);
                                            }
                                        }
                                    }
                                }
                            }
                            j = _gridNext[j];
                        }
                    }
                }
            }

            InitialBonds = BondCount;
        }

        private void AddBond(int i, int j, float restLen, MaterialSpec si, MaterialSpec sj)
        {
            if (BondCount >= MaxBonds) return;
            if (IncBondNum[i] >= 6 || IncBondNum[j] >= 6) return;

            int b = BondCount++;
            BI[b] = i;
            BJ[b] = j;
            BRestLen[b] = restLen;
            BPlasticLen[b] = restLen;

            float kA = Mass[i] * _refStiffPerMass * Math.Max(0.03f, si.StiffnessRel);
            float kB = Mass[j] * _refStiffPerMass * Math.Max(0.03f, sj.StiffnessRel);
            float minMass = Math.Min(Mass[i], Mass[j]);
            float redMass = (Mass[i] * Mass[j]) / Math.Max(1e-9f, Mass[i] + Mass[j]);
            // Series spring stiffness for heterogeneous interfaces (e.g. steel-rubber / ceramic-polymer)
            float k = (2.0f * kA * kB) / Math.Max(1e-9f, kA + kB);
            float maxSafeK = minMass * (0.162f / (_currentSubDt * _currentSubDt));
            if (k > maxSafeK) k = maxSafeK;
            BStiff[b] = k;

            float minYield = Math.Min(si.YieldStrengthMPa, sj.YieldStrengthMPa) * StrengthScale;
            float minTensile = Math.Min(si.TensileStressMPa, sj.TensileStressMPa) * StrengthScale;
            float minE_MPa = Math.Max(500f, Math.Min(si.YoungsModulusGPa, sj.YoungsModulusGPa) * 1000f);
            float avgFracTens = 0.5f * (si.FractureStrainTension + sj.FractureStrainTension);
            bool isProjPair = (Tag[i] == (byte)BodyTag.Projectile && Tag[j] == (byte)BodyTag.Projectile);
            bool isTargetPair = (Tag[i] == (byte)BodyTag.Target && Tag[j] == (byte)BodyTag.Target);
            bool projPayloadBond = isProjPair && (si.IsExplosive || sj.IsExplosive);

            if (isProjPair && projPayloadBond)
            {
                k *= 0.40f;
                if (k > maxSafeK) k = maxSafeK;
                BStiff[b] = k;
            }

            bool isTargetSolid = isTargetPair && si.Phase == MaterialPhase.Solid && sj.Phase == MaterialPhase.Solid &&
                                 !si.IsExplosive && !sj.IsExplosive;
            bool isTrulyBrittle = (si.Category == MaterialCategory.BrittleCeramicOrConcrete ||
                                   sj.Category == MaterialCategory.BrittleCeramicOrConcrete ||
                                   si.Kind == MaterialKind.TungstenCarbide ||
                                   sj.Kind == MaterialKind.TungstenCarbide ||
                                   si.Kind == MaterialKind.CrewBone ||
                                   sj.Kind == MaterialKind.CrewBone);
            bool isMetallicBond = !isTrulyBrittle &&
                                  (si.Category == MaterialCategory.ArmorMetal || si.Category == MaterialCategory.StructuralMetal) &&
                                  (sj.Category == MaterialCategory.ArmorMetal || sj.Category == MaterialCategory.StructuralMetal);

            if (isTargetSolid)
            {
                k *= (isMetallicBond ? 1.15f : 1.05f);
                if (k > maxSafeK) k = maxSafeK;
                BStiff[b] = k;
            }

            // Elastic yield strain derived strictly from sigma_Y / E (with 2D hex lattice factor)
            float rawYieldStrain = (minYield / minE_MPa) * 1.75f;
            float yieldStrain = isMetallicBond
                ? Math.Max(0.0025f, Math.Min(0.010f, rawYieldStrain))
                : Math.Max(0.0025f, Math.Min(0.032f, rawYieldStrain));
            if (isTargetSolid && TargetYieldScale > 1.0f && !isMetallicBond)
            {
                yieldStrain = Math.Min(0.045f, yieldStrain * TargetYieldScale);
            }
            if (projPayloadBond) yieldStrain = Math.Max(yieldStrain, 0.012f);
            BYieldStrain[b] = yieldStrain;

            // Weibull grain strength heterogeneity so cracks form realistic fragments
            uint hSeed = (uint)((i * 73856093) ^ (j * 19349663) ^ (b * 83492791));
            float grainU = ((hSeed & 0xFFFFu) + 1u) / 65537.0f;
            float weibullMod = (si.Brittleness > 0.60f || sj.Brittleness > 0.60f) ? 6.0f : 9.0f;
            float weibullMul = (float)Math.Pow(-Math.Log(1.0 - grainU * 0.92), 1.0 / weibullMod);
            weibullMul = isMetallicBond
                ? Math.Max(0.85f, Math.Min(1.22f, weibullMul))
                : Math.Max(0.76f, Math.Min(1.26f, weibullMul));

            float fracStrain = isMetallicBond
                ? Math.Max(yieldStrain * 1.35f, Math.Min(0.12f, avgFracTens * 0.72f)) * weibullMul
                : Math.Max(yieldStrain * 1.35f, Math.Min(0.18f, avgFracTens * 0.78f)) * weibullMul;
            if (isTrulyBrittle)
            {
                fracStrain = (si.Brittleness < 0.80f && sj.Brittleness < 0.80f)
                    ? Math.Max(0.048f, avgFracTens * 2.4f) * weibullMul
                    : Math.Max(0.005f, Math.Min(0.024f, avgFracTens * 1.15f)) * weibullMul;
            }
            if (projPayloadBond) fracStrain = Math.Max(fracStrain, 0.045f);
            BFracStrain[b] = fracStrain;

            // 1 = brittle ceramics/glass/concrete/cast iron/WC/bone; 0 = ductile/armor metals & polymers
            BIsBrittle[b] = isTrulyBrittle ? (byte)1 : (byte)0;

            float ductLimit = isMetallicBond
                ? Math.Max(0.03f, Math.Min(0.22f, (si.Kind == MaterialKind.RhaSteel && sj.Kind == MaterialKind.RhaSteel) ? avgFracTens * 0.72f : avgFracTens * 1.05f)) * weibullMul
                : ((isTrulyBrittle && si.Brittleness < 0.80f && sj.Brittleness < 0.80f)
                    ? Math.Max(0.065f, avgFracTens * 3.0f) * weibullMul
                    : Math.Max(0.008f, Math.Min(0.85f, avgFracTens)) * weibullMul);
            if (projPayloadBond) ductLimit = Math.Max(ductLimit, 0.22f);
            BDuctLimit[b] = ductLimit;

            // Physical crack / shear release speed (~1600 m/s for metals, ~2600 m/s for brittle ceramics)
            float crackSpeed = isTrulyBrittle ? 2600f : (isMetallicBond ? 1650f : 1450f);
            BTau[b] = Math.Max(1e-7f, restLen / crackSpeed);
            BDmgState[b] = 0f;

            float snapExt = (si.Phase == MaterialPhase.Solid && sj.Phase == MaterialPhase.Solid)
                ? (isMetallicBond
                    ? Math.Max(0.045f, ductLimit * 1.02f + fracStrain * 0.25f)
                    : Math.Max(isTrulyBrittle ? 0.035f : 0.065f, ductLimit * 1.15f + fracStrain * 0.65f))
                : 0.25f;
            if (si.Kind == MaterialKind.Rubber || sj.Kind == MaterialKind.Rubber ||
                si.Kind == MaterialKind.NeraRubber || sj.Kind == MaterialKind.NeraRubber)
                snapExt = Math.Max(snapExt, 0.65f);
            BMaxStretch[b] = 1.0f + snapExt;

            float minComp = Math.Min(si.CompStressMPa, sj.CompStressMPa) * StrengthScale;
            float compStrain = isTrulyBrittle
                ? Math.Max(0.04f, Math.Min(0.10f, minComp / 22000f))
                : Math.Max(0.24f, Math.Min(0.45f, minComp / 7500f));
            BMinCompress[b] = 1.0f - compStrain;

            float avgDamp = 0.5f * (si.Damping + sj.Damping);
            float dampRatio = isTargetSolid && !isTrulyBrittle
                ? (0.24f + avgDamp * 0.50f)
                : (0.18f + avgDamp * 0.52f);
            BDamp[b] = (float)(2.0 * Math.Sqrt(k * minMass) * dampRatio);
            BAlive[b] = 1;

            // Track maximum actual lattice wave speed in scene using reduced mass mu (exact for homogeneous & heterogeneous bonds)
            if (k > 0f && redMass > 0f)
            {
                float cBond = restLen * (float)Math.Sqrt(k / (2.0f * redMass));
                if (cBond > _maxSoundSpeedInScene) _maxSoundSpeedInScene = cBond;
            }

            IncBondIdx[i * 6 + IncBondNum[i]] = b;
            IncBondSign[i * 6 + IncBondNum[i]] = 1;
            IncBondNum[i]++;
            PBondCount[i]++;

            IncBondIdx[j * 6 + IncBondNum[j]] = b;
            IncBondSign[j * 6 + IncBondNum[j]] = -1;
            IncBondNum[j]++;
            PBondCount[j]++;
        }

        public void RecordProjectileInitialStats(int startIdx, int endIdx)
        {
            RecordProjectileInitialStats(startIdx, endIdx, AmmoType.AP);
        }

        public void RecordProjectileInitialStats(int startIdx, int endIdx, AmmoType ammoType)
        {
            ProjStartIdx = startIdx;
            ProjEndIdx = endIdx;
            ProjAmmoType = ammoType;
            _projImpactSawCount = 0;
            _stepArmorContactCount = 0;
            _stepArmorRhoSumInt = 0;
            _projArmMm = 0f;
            _heImpactTriggered = false;
            _heFuzeWaveStarted = false;
            _heFuzeTimerS = -1f;
            _apheFuzeArmed = false;
            _apheFuzeTimerS = -1f;
            _projMottBroken = false;
            _projHasPrecursorCharge = false;
            _projCasingMass = 0f;
            _projExplosiveMass = 0f;
            _projCaliberM = 0.05f;
            _projLengthM = 0.4f;
            _projGurneyVelMS = 0f;
            if (endIdx <= startIdx) return;

            double sumV = 0;
            double sumKE = 0;
            double sumX = 0;
            double sumY = 0;
            double sumCasingM = 0;
            double sumExpM = 0;
            float projInitMaxX = -999f;
            float minPerp = 999f, maxPerp = -999f;
            float minAxis = 999f, maxAxis = -999f;
            float perpX = -ProjAimDirY, perpY = ProjAimDirX;
            bool isExpD = false;
            int n = endIdx - startIdx;
            for (int i = startIdx; i < endIdx; i++)
            {
                float spd2 = VX[i] * VX[i] + VY[i] * VY[i];
                sumV += Math.Sqrt(spd2);
                sumKE += 0.5 * Mass[i] * spd2;
                sumX += X[i];
                sumY += Y[i];
                if (X[i] > projInitMaxX) projInitMaxX = X[i];
                float aCoord = X[i] * ProjAimDirX + Y[i] * ProjAimDirY;
                if (aCoord < minAxis) minAxis = aCoord;
                if (aCoord > maxAxis) maxAxis = aCoord;
                float pCoord = X[i] * perpX + Y[i] * perpY;
                if (pCoord < minPerp) minPerp = pCoord;
                if (pCoord > maxPerp) maxPerp = pCoord;

                MaterialSpec sp = MaterialCatalog.Get(MatId[i]);
                if (sp.IsExplosive)
                {
                    sumExpM += Mass[i];
                    if (sp.Kind == MaterialKind.ExplosiveD) isExpD = true;
                }
                else
                {
                    sumCasingM += Mass[i];
                }
            }
            ProjInitSpeedMS = (float)(sumV / n);
            _projInitSimMassKg = (float)(sumCasingM + sumExpM);
            float eScale = (ProjRealMassKg > 0f && _projInitSimMassKg > 0f) ? (ProjRealMassKg / _projInitSimMassKg) : 1.0f;
            ProjInitKineticKJ = (float)(sumKE / 1000.0) * eScale;
            ProjOriginX = (float)(sumX / n);
            ProjOriginY = (float)(sumY / n);
            ProjMaxX = projInitMaxX;

            _projCasingMass = (float)sumCasingM;
            _projExplosiveMass = (float)sumExpM;
            _projCaliberM = Math.Max(0.025f, (maxPerp - minPerp) + H);
            _projLengthM = Math.Max(0.05f, (maxAxis - minAxis) + H);
            if (sumExpM > 1e-7 && sumCasingM > 1e-7)
            {
                // Real cylindrical/spherical Gurney equation: V = sqrt(2E) / sqrt(M/C + 0.5)
                float gurneySqrt2E = isExpD ? 2370f : 2700f;
                float mcEff = (float)(sumCasingM / sumExpM) * 2.2f;
                float geomFactor = (ammoType == AmmoType.APHE) ? 0.50f : 0.50f;
                float vG = gurneySqrt2E / (float)Math.Sqrt(mcEff + geomFactor);
                if (ammoType == AmmoType.APHE) _projGurneyVelMS = Math.Max(200f, Math.Min(480f, vG));
                else if (ammoType == AmmoType.HEAT) _projGurneyVelMS = 260f;
                else if (ammoType == AmmoType.HESH) _projGurneyVelMS = 480f;
                else _projGurneyVelMS = Math.Max(540f, Math.Min(980f, vG));
            }

            // Measure TargetFrontX along projectile aim corridor so high barrel overhang isn't miscounted as hull penetration!
            float avgY = (float)(sumY / n);
            float halfBand = Math.Max(0.16f, _projCaliberM * 0.55f);
            float frontAtCorridor = 999f;
            for (int k = 0; k < startIdx; k++)
            {
                if (Tag[k] == (byte)BodyTag.Target && Math.Abs(Y[k] - avgY) <= halfBand && X[k] >= projInitMaxX - 0.04f)
                {
                    if (X[k] < frontAtCorridor) frontAtCorridor = X[k];
                }
            }
            if (frontAtCorridor < 900f) TargetFrontX = frontAtCorridor;
        }

        public void RebuildTargetGrounded()
        {
            if (TargetStructuralDamping <= 0f || Count <= 0) return;
            _lastGroundBrokenBonds = BrokenBonds;
            int n = Count;
            Array.Clear(TargetGrounded, 0, n);
            int qHead = 0, qTail = 0;
            for (int i = 0; i < n; i++)
            {
                if (Fixed[i] != 0 && Spent[i] == 0)
                {
                    TargetGrounded[i] = 1;
                    _groundQueue[qTail++] = i;
                }
            }
            while (qHead < qTail)
            {
                int u = _groundQueue[qHead++];
                int bNum = IncBondNum[u];
                int baseOff = u * 6;
                for (int kb = 0; kb < bNum; kb++)
                {
                    int b = IncBondIdx[baseOff + kb];
                    if (BAlive[b] == 0) continue;
                    int v = BI[b] == u ? BJ[b] : BI[b];
                    if (TargetGrounded[v] == 0 && Spent[v] == 0)
                    {
                        TargetGrounded[v] = 1;
                        _groundQueue[qTail++] = v;
                    }
                }
            }
        }

        /// <summary>
        /// Anchors intact full-tank armor plates to out-of-plane 3D hull/turret sidewalls
        /// so severed 2D plate sections stay supported until locally damaged or torn loose.
        /// </summary>
        public void RebuildHullSideSupport()
        {
            if (Count <= 0) return;
            Array.Clear(SideWallAttached, 0, Count);
            if (!EnableHullSideSupport) return;
            for (int i = 0; i < Count; i++)
            {
                if (Tag[i] != (byte)BodyTag.Target || Fixed[i] != 0 || Spent[i] != 0) continue;
                if (PBondCount[i] < 4) continue;
                MaterialSpec sp = MaterialCatalog.Get(MatId[i]);
                if (sp.Phase != MaterialPhase.Solid || sp.IsExplosive || sp.IsFlammable ||
                    sp.IsModuleCrew || sp.IsModuleAmmo || sp.IsModuleFuel || sp.IsModuleEngine ||
                    sp.IsEraExplosive) continue;
                SideWallAttached[i] = 1;
            }
        }

        public void Step(double simDt)
        {
            if (Count == 0 || simDt <= 0.0) return;
            if (TargetStructuralDamping > 0f && _lastGroundBrokenBonds != BrokenBonds)
            {
                RebuildTargetGrounded();
            }

            float maxSpdSq = 400f * 400f;
            if (_activeCount > 0)
            {
                for (int k = 0; k < _activeCount; k++)
                {
                    int i = _activeList[k];
                    float s2 = VX[i] * VX[i] + VY[i] * VY[i];
                    if (s2 > maxSpdSq) maxSpdSq = s2;
                }
            }
            else
            {
                for (int i = 0; i < Count; i++)
                {
                    if (Fixed[i] != 0 || IsActive[i] == 0) continue;
                    float s2 = VX[i] * VX[i] + VY[i] * VY[i];
                    if (s2 > maxSpdSq) maxSpdSq = s2;
                }
            }
            float maxSpd = (float)Math.Sqrt(maxSpdSq);
            float safeDt = Math.Min(_currentSubDt, 0.24f * H / Math.Max(_maxSoundSpeedInScene, maxSpd + 1500f));
            int maxSub = (H < 0.0007f) ? 1600 : 800;
            int substeps = Math.Max(1, Math.Min(maxSub, (int)Math.Ceiling(simDt / safeDt)));
            float dt = (float)(simDt / substeps);
            int refreshMask = (Count > 250000) ? 15 : ((Count > 60000) ? 7 : 3);

            for (int s = 0; s < substeps; s++)
            {
                StepSingle(dt, (s & refreshMask) == 0);
                SimTimeS += dt;
            }
        }

        private void RebuildWakeAndStaticHash()
        {
            int n = Count;
            Array.Clear(_wakeRaw, 0, _wakeW * _wakeH);
            Array.Clear(_wakeHalo, 0, _wakeW * _wakeH);
            if (_gasHasEnergy) Array.Clear(GasBlocked, 0, GasW * GasH);

            float invHashCell = 1.0f / _hashCellSize;
            float invWakeCell = 1.0f / _wakeCellSize;
            float invGasCell = 1.0f / GasCell;
            bool gasNow = _gasHasEnergy;
            int wW = _wakeW;
            int wH = _wakeH;

            if (!gasNow && n > 90000)
            {
                int wakeChunk = Math.Max(4096, n / Math.Max(1, Environment.ProcessorCount * 2));
                Parallel.ForEach(Partitioner.Create(0, n, wakeChunk), delegate(Tuple<int, int> range)
                {
                    int s = range.Item1;
                    int e = range.Item2;
                    for (int i = s; i < e; i++)
                    {
                        if (Spent[i] != 0) continue;
                        float v2 = VX[i] * VX[i] + VY[i] * VY[i];
                        bool fast = (Tag[i] == (byte)BodyTag.Projectile || PBondCount[i] < 4) ? (v2 > 0.16f) : (v2 > 0.09f);
                        if (Tag[i] == (byte)BodyTag.Projectile || TempK[i] > 460f || fast || Reacted[i] != 0 || DetonateTimerS[i] >= 0f)
                        {
                            int wx = ClampCell((int)((X[i] - OriginX) * invWakeCell + 4096.0f) - 4095, wW);
                            int wy = ClampCell((int)((Y[i] - OriginY) * invWakeCell + 4096.0f) - 4095, wH);
                            _wakeRaw[wy * wW + wx] = 1;
                        }
                    }
                });
            }
            else
            {
                for (int i = 0; i < n; i++)
                {
                    if (Spent[i] != 0) continue;
                    float dxO = X[i] - OriginX;
                    float dyO = Y[i] - OriginY;

                    if (gasNow && Tag[i] == (byte)BodyTag.Target && PBondCount[i] > 0 &&
                        MatId[i] != (byte)MaterialKind.ExplosiveCompB && !MaterialCatalog.Get(MatId[i]).IsEraExplosive &&
                        MatId[i] != (byte)MaterialKind.Propellant && MatId[i] != (byte)MaterialKind.Diesel)
                    {
                        int gx = ClampCell((int)(dxO * invGasCell + 4096.0f) - 4096, GasW);
                        int gy = ClampCell((int)(dyO * invGasCell + 4096.0f) - 4096, GasH);
                        int gi = gy * GasW + gx;
                        if (GasBlocked[gi] < 250) GasBlocked[gi]++;
                    }

                    float v2 = VX[i] * VX[i] + VY[i] * VY[i];
                    bool fast = (Tag[i] == (byte)BodyTag.Projectile || PBondCount[i] < 4) ? (v2 > 0.16f) : (v2 > 0.09f);
                    if (Tag[i] == (byte)BodyTag.Projectile || TempK[i] > 460f || fast || Reacted[i] != 0 || DetonateTimerS[i] >= 0f)
                    {
                        int wx = ClampCell((int)(dxO * invWakeCell + 4096.0f) - 4095, wW);
                        int wy = ClampCell((int)(dyO * invWakeCell + 4096.0f) - 4095, wH);
                        _wakeRaw[wy * wW + wx] = 1;
                    }
                }
            }

            for (int f = 0; f < FireballCount; f++)
            {
                FireballState fb = Fireballs[f];
                float r = Math.Max(fb.ShockRadiusM + _wakeCellSize, fb.MaxRadiusM * 0.45f);
                int wx0 = ClampCell((int)((fb.X - r - OriginX) * invWakeCell + 4096.0f) - 4095, _wakeW);
                int wx1 = ClampCell((int)((fb.X + r - OriginX) * invWakeCell + 4096.0f) - 4095, _wakeW);
                int wy0 = ClampCell((int)((fb.Y - r - OriginY) * invWakeCell + 4096.0f) - 4095, _wakeH);
                int wy1 = ClampCell((int)((fb.Y + r - OriginY) * invWakeCell + 4095.0f) - 4095, _wakeH);
                for (int wy = wy0; wy <= wy1; wy++)
                {
                    int row = wy * _wakeW;
                    for (int wx = wx0; wx <= wx1; wx++) _wakeRaw[row + wx] = 1;
                }
            }

            if (gasNow)
            {
                float wakeGasMinE = Math.Max(1.0f, 1.5e5f * GasCellVolume);
                int gy0 = Math.Max(0, GasMinGy);
                int gy1 = Math.Min(GasH - 1, GasMaxGy);
                int gx0 = Math.Max(0, GasMinGx);
                int gx1 = Math.Min(GasW - 1, GasMaxGx);
                for (int gy = gy0; gy <= gy1; gy++)
                {
                    int row = gy * GasW;
                    float wyPos = (gy + 0.5f) * GasCell;
                    int wy = ClampCell((int)(wyPos * invWakeCell + 4096.0f) - 4095, _wakeH);
                    for (int gx = gx0; gx <= gx1; gx++)
                    {
                        if (GasEnergy[row + gx] > wakeGasMinE)
                        {
                            float wxPos = (gx + 0.5f) * GasCell;
                            int wx = ClampCell((int)(wxPos * invWakeCell + 4096.0f) - 4095, _wakeW);
                            _wakeRaw[wy * _wakeW + wx] = 1;
                        }
                    }
                }
            }

            // Expand halo around active wake cells (±2 on 1M scenes for 16-substep stride, ±1 otherwise)
            int haloR = (n > 250000) ? 2 : 1;
            for (int wy = 0; wy < _wakeH; wy++)
            {
                int row = wy * _wakeW;
                for (int wx = 0; wx < _wakeW; wx++)
                {
                    if (_wakeRaw[row + wx] == 0) continue;
                    for (int dy = -haloR; dy <= haloR; dy++)
                    {
                        int ny = wy + dy;
                        if (ny < 0 || ny >= _wakeH) continue;
                        for (int dx = -haloR; dx <= haloR; dx++)
                        {
                            int nx = wx + dx;
                            if (nx < 0 || nx >= _wakeW) continue;
                            _wakeHalo[ny * _wakeW + nx] = 1;
                        }
                    }
                }
            }

            int aCount = 0;
            int abCount = 0;
            int awakeNow = 0;
            bool needSleepRebuild = !_sleepHashBuilt;

            _bondStamp++;
            int bStamp = _bondStamp;
            for (int i = 0; i < n; i++)
            {
                if (Spent[i] != 0)
                {
                    IsActive[i] = 0;
                    continue;
                }
                byte wasAct = IsActive[i];
                int wx = ClampCell((int)((X[i] - OriginX) * invWakeCell + 4096.0f) - 4095, wW);
                int wy = ClampCell((int)((Y[i] - OriginY) * invWakeCell + 4096.0f) - 4095, wH);
                byte act = _wakeHalo[wy * wW + wx];
                if (act == 0)
                {
                    if (wasAct != 0)
                    {
                        IsActive[i] = 0;
                        needSleepRebuild = true;
                    }
                    continue;
                }

                IsActive[i] = 1;
                awakeNow++;
                if (Fixed[i] == 0)
                {
                    _activeList[aCount++] = i;
                }
                else
                {
                    AX[i] = 0f;
                    AY[i] = 0f;
                    VX[i] = 0f;
                    VY[i] = 0f;
                }

                int bNum = IncBondNum[i];
                int baseOff = i * 6;
                for (int kb = 0; kb < bNum; kb++)
                {
                    int b = IncBondIdx[baseOff + kb];
                    if (_bondSeen[b] != bStamp)
                    {
                        _bondSeen[b] = bStamp;
                        _activeBondList[abCount++] = b;
                    }
                }
            }

            if (needSleepRebuild)
            {
                for (int k = 0; k < _touchedSleepCount; k++) _sleepHead[_touchedSleepCells[k]] = -1;
                int sTouched = 0;
                for (int i = 0; i < n; i++)
                {
                    if (Spent[i] != 0) continue;
                    if (IsActive[i] == 0 || Fixed[i] != 0)
                    {
                        int scell = ClampCell((int)((Y[i] - OriginY) * invHashCell + 4096.0f) - 4095, _hashH) * _hashW
                                  + ClampCell((int)((X[i] - OriginX) * invHashCell + 4096.0f) - 4095, _hashW);
                        if (_sleepHead[scell] == -1) _touchedSleepCells[sTouched++] = scell;
                        _sleepNext[i] = _sleepHead[scell];
                        _sleepHead[scell] = i;
                    }
                }
                _touchedSleepCount = sTouched;
                _sleepHashBuilt = true;
            }

            AwakeCount = awakeNow;
            _activeCount = aCount;
            _activeBondCount = abCount;
            _allAwakeCount = aCount;
        }

        private void StepSingle(float dt, bool refreshWake)
        {
            if (refreshWake || _activeCount == 0)
            {
                RebuildWakeAndStaticHash();
            }

            _detCount = 0;
            _projImpactSawCount = 0;
            _stepArmorContactCount = 0;
            _stepArmorRhoSumInt = 0;
            _trackApheNoseArm = (ProjAmmoType == AmmoType.APHE && !_apheFuzeArmed && ProjStartIdx >= 0 && ProjEndIdx > ProjStartIdx);
            if (_trackApheNoseArm)
            {
                float maxAxis = -99999f;
                for (int pk = ProjStartIdx; pk < ProjEndIdx; pk++)
                {
                    if (Spent[pk] != 0) continue;
                    float ax = X[pk] * ProjAimDirX + Y[pk] * ProjAimDirY;
                    if (ax > maxAxis) maxAxis = ax;
                }
                _projNoseAxisMin = maxAxis - Math.Max(3.0f * H, _projLengthM * 0.24f);
            }

            // 1. Rebuild Spatial Hash ONLY for dynamic active particles (0(aCount), < 0.05ms!)
            for (int k = 0; k < _touchedActiveCount; k++) _gridHead[_touchedActiveCells[k]] = -1;
            int aTouched = 0;
            float invHashCell = 1.0f / _hashCellSize;
            float invGasCell = 1.0f / GasCell;
            bool gasNow = _gasHasEnergy;
            int aCount = _activeCount;
            int abCount = _activeBondCount;

            for (int k = 0; k < aCount; k++)
            {
                int i = _activeList[k];
                int cx = ClampCell((int)((X[i] - OriginX) * invHashCell + 4096.0f) - 4095, _hashW);
                int cy = ClampCell((int)((Y[i] - OriginY) * invHashCell + 4096.0f) - 4095, _hashH);
                int cell = cy * _hashW + cx;
                if (_gridHead[cell] == -1) _touchedActiveCells[aTouched++] = cell;
                _gridNext[i] = _gridHead[cell];
                _gridHead[cell] = i;
            }
            _touchedActiveCount = aTouched;

            // 2. Step Gas / Blast Pressure Grid (only when explosions / fires exist)
            if (gasNow)
            {
                StepGasGrid(dt);
            }

            // 3. Evaluate ONLY active cohesive bonds in parallel
            if (abCount > 0)
            {
                int bChunk = Math.Max(1024, abCount / Math.Max(1, Environment.ProcessorCount * 2));
                Parallel.ForEach(Partitioner.Create(0, abCount, bChunk), delegate(Tuple<int, int> range)
                {
                    int rangeStart = range.Item1;
                    int rangeEnd = range.Item2;
                    int localBroken = 0;
                    for (int idx = rangeStart; idx < rangeEnd; idx++)
                    {
                        int b = _activeBondList[idx];
                        BHeat[b] = 0f;
                        BDamage[b] = 0f;
                        if (BAlive[b] == 0)
                        {
                            BForceX[b] = 0f;
                            BForceY[b] = 0f;
                            continue;
                        }

                        int i = BI[b];
                        int j = BJ[b];
                        float dx = X[j] - X[i];
                        float dy = Y[j] - Y[i];
                        float distSq = dx * dx + dy * dy;
                        if (distSq < 1e-12f)
                        {
                            BForceX[b] = 0f;
                            BForceY[b] = 0f;
                            continue;
                        }

                        float dist = (float)Math.Sqrt(distSq);
                        float invDist = 1.0f / dist;
                        float nx = dx * invDist;
                        float ny = dy * invDist;

                        float L0 = BRestLen[b];
                        float Lp = BPlasticLen[b];
                        float elasticStrain = (dist - Lp) / L0;
                        float plasticStrain = (Lp - L0) / L0;

                        float avgT = 0.5f * (TempK[i] + TempK[j]);
                        byte mi = MatId[i];
                        byte mj = MatId[j];
                        // Johnson-Cook thermal softening (1 - (T*)^m) strictly using true solidus/melting T_melt
                        float thermalFactor = 1.0f;
                        float tNorm = 0f;
                        if (avgT > 293f)
                        {
                            float invRange = _matInvMeltRange[mi] > _matInvMeltRange[mj] ? _matInvMeltRange[mi] : _matInvMeltRange[mj];
                            tNorm = Math.Min(0.995f, (avgT - 293f) * invRange);
                            float jcM = 0.5f * (_matJcM[mi] + _matJcM[mj]);
                            thermalFactor = Math.Max(0.05f, 1.0f - FastPow01(tNorm, jcM));
                        }
                        // Enthalpy + Lindemann compression buffer only for full-melting bond rupture
                        float minMeltEnthalpy = _matMeltEnthalpyK[mi] < _matMeltEnthalpyK[mj] ? _matMeltEnthalpyK[mi] : _matMeltEnthalpyK[mj];
                        float compBoost = 1.0f + Math.Min(0.25f, Math.Max(0f, -elasticStrain) * 4.0f);
                        float effMelt = minMeltEnthalpy * compBoost;
                        if (avgT >= effMelt && (Math.Abs(plasticStrain) > 0.05f || elasticStrain > BFracStrain[b] * 0.20f))
                        {
                            BAlive[b] = 0;
                            BForceX[b] = 0f;
                            BForceY[b] = 0f;
                            localBroken++;
                            continue;
                        }

                        float totalRatio = dist / L0;
                        if (totalRatio > BMaxStretch[b] || plasticStrain > BDuctLimit[b] || (BIsBrittle[b] == 1 && totalRatio < BMinCompress[b]))
                        {
                            BAlive[b] = 0;
                            BForceX[b] = 0f;
                            BForceY[b] = 0f;
                            BHeat[b] = 16f * HeatBoost;
                            BDamage[b] = 0.25f;
                            localBroken++;
                            continue;
                        }

                        float elasticDiff = dist - Lp;
                        bool bothSolid = (_matPhase[mi] == (byte)MaterialPhase.Solid && _matPhase[mj] == (byte)MaterialPhase.Solid);
                        bool anyExplosive = (_matIsExplosive[mi] != 0 || _matIsExplosive[mj] != 0);

                        // Asymmetric fracture model:
                        // 1) Tension fracture (radial cracks, brittle shatter, rear-wall spalling)
                        float critFrac = BFracStrain[b] * thermalFactor;
                        bool isDuctileMetalBond = (BIsBrittle[b] == 0 && _matIsMetal[mi] != 0 && _matIsMetal[mj] != 0);
                        float spallStrain = isDuctileMetalBond
                            ? Math.Min(critFrac, Math.Max(0.014f, BYieldStrain[b] * 3.60f * thermalFactor))
                            : Math.Min(critFrac, Math.Max(0.015f, BYieldStrain[b] * 3.60f * thermalFactor));
                        if (elasticStrain > critFrac)
                        {
                            float over = (elasticStrain / Math.Max(1e-4f, critFrac)) - 1.0f;
                            float rateTerm = (BIsBrittle[b] == 1)
                                ? (0.35f * over + 0.95f * over * over)
                                : (0.28f * over + 0.85f * over * over);
                            float maxStepDmg = (BIsBrittle[b] == 1) ? 0.35f : 0.22f;
                            float dmgStep = Math.Min(maxStepDmg, Math.Max(0.002f, rateTerm * (dt / BTau[b])));
                            BDmgState[b] += dmgStep;
                            if (BDmgState[b] >= 1.0f)
                            {
                                BAlive[b] = 0;
                                BForceX[b] = 0f;
                                BForceY[b] = 0f;
                                BHeat[b] = 24f * HeatBoost;
                                BDamage[b] = 0.30f;
                                localBroken++;
                                continue;
                            }
                        }
                        // 1b) Grady-Kipp dynamic tensile spallation under high-strain-rate shock reflection (free-surface Hopkinson spall or brittle)
                        else if (bothSolid && !anyExplosive && Math.Abs(plasticStrain) < 0.012f && elasticStrain > spallStrain)
                        {
                            float vSep = (VX[j] - VX[i]) * nx + (VY[j] - VY[i]) * ny;
                            float minVSep = isDuctileMetalBond
                                ? ((PBondCount[i] < 6 || PBondCount[j] < 6) ? 38.0f : 58.0f)
                                : 62.0f;
                            if (vSep > minVSep)
                            {
                                float overSpall = (elasticStrain / Math.Max(1e-4f, spallStrain)) - 1.0f;
                                float vMul = Math.Min(3.0f, vSep / minVSep);
                                BDmgState[b] += Math.Min(0.50f, (0.20f + 0.38f * overSpall) * vMul);
                                if (BDmgState[b] >= 1.0f)
                                {
                                    BAlive[b] = 0;
                                    BForceX[b] = 0f;
                                    BForceY[b] = 0f;
                                    BHeat[b] = 24f * HeatBoost;
                                    BDamage[b] = 0.30f;
                                    localBroken++;
                                    continue;
                                }
                            }
                        }
                        // 2) Brittle compressive crushing ONLY for brittle ceramics/concrete/WC (never break ductile/armor metals from pure compression!)
                        else if (BIsBrittle[b] == 1 && (-elasticStrain) > critFrac * 1.55f)
                        {
                            float compThresh = critFrac * 1.55f;
                            float over = ((-elasticStrain) / Math.Max(1e-4f, compThresh)) - 1.0f;
                            float rateTerm = 0.32f * over + 0.90f * over * over;
                            BDmgState[b] += Math.Min(0.32f, Math.Max(0.003f, rateTerm * (dt / BTau[b])));
                            if (BDmgState[b] >= 1.0f)
                            {
                                BAlive[b] = 0;
                                BForceX[b] = 0f;
                                BForceY[b] = 0f;
                                BHeat[b] = 24f * HeatBoost;
                                BDamage[b] = 0.30f;
                                localBroken++;
                                continue;
                            }
                        }

                        // 3) Adiabatic shear-band / thermal-softening fracture under heavy plastic shear flow
                        if (bothSolid && !anyExplosive)
                        {
                            float shearLimit = 0.5f * (_matFracShear[mi] + _matFracShear[mj]);
                            float shearElasticGate = critFrac * 0.28f;
                            if ((-plasticStrain > shearLimit && -elasticStrain > shearElasticGate) || (tNorm >= 0.92f && Math.Abs(elasticStrain) > shearElasticGate))
                            {
                                float shearOver = Math.Max(0.15f, (-plasticStrain - shearLimit) / Math.Max(0.02f, shearLimit));
                                if (tNorm >= 0.92f) shearOver = Math.Max(shearOver, (tNorm - 0.90f) * 18f);
                                float rateTerm = 0.35f * shearOver + 0.95f * shearOver * shearOver;
                                BDmgState[b] += Math.Min(0.45f, Math.Max(0.004f, rateTerm * (dt / BTau[b])));
                                if (BDmgState[b] >= 1.0f)
                                {
                                    BAlive[b] = 0;
                                    BForceX[b] = 0f;
                                    BForceY[b] = 0f;
                                    BHeat[b] = 30f * HeatBoost;
                                    BDamage[b] = 0.32f;
                                    localBroken++;
                                    continue;
                                }
                            }
                        }

                        // Johnson-Cook strain hardening (1 + (B/A)*|eps|^n) & strain-rate sensitivity (1 + C*ln(edot*))
                        float rvxJ = VX[j] - VX[i];
                        float rvyJ = VY[j] - VY[i];
                        float absEps = Math.Min(1.0f, Math.Abs(plasticStrain));
                        float jcBOverA = 0.5f * (_matJcBOverA[mi] + _matJcBOverA[mj]);
                        float jcN = 0.5f * (_matJcN[mi] + _matJcN[mj]);
                        float harden = 1.0f + (absEps > 1e-4f ? jcBOverA * FastPow01(absEps, jcN) : 0f);
                        float relSpdJ = (float)Math.Sqrt(rvxJ * rvxJ + rvyJ * rvyJ);
                        float edot = relSpdJ / Math.Max(0.0002f, L0);
                        float jcC = 0.5f * (_matJcC[mi] + _matJcC[mj]);
                        float rateMul = (edot > 1.0f) ? (1.0f + jcC * Math.Min(14f, FastLn(edot))) : 1.0f;
                        float yieldLen = BYieldStrain[b] * L0 * thermalFactor * harden * rateMul;

                        if (Math.Abs(elasticDiff) > yieldLen)
                        {
                            float excess = elasticDiff - Math.Sign(elasticDiff) * yieldLen;
                            // Instantaneous 100% return-mapping for target metals (zero rubber rebound), 0.75f for projectile impact smoothness
                            bool isMetalBond = (_matIsMetal[mi] != 0 && _matIsMetal[mj] != 0);
                            float flowRate = (BIsBrittle[b] == 1) ? 0.005f : (isMetalBond ? (Tag[i] == (byte)BodyTag.Target ? 1.0f : 0.75f) : 0.05f);
                            float flow = excess * flowRate;
                            float nextLp = Lp + flow;
                            float minLp = L0 * (BIsBrittle[b] == 1 ? 0.89f : 0.48f);
                            float maxLp = L0 * (1.0f + BDuctLimit[b]);
                            if (nextLp < minLp) { flow = minLp - Lp; nextLp = minLp; }
                            else if (nextLp > maxLp) { flow = maxLp - Lp; nextLp = maxLp; }
                            Lp = nextLp;
                            BPlasticLen[b] = Lp;
                            elasticDiff = dist - Lp;

                            // Taylor-Quinney adiabatic heating: 90% of plastic work converts directly to temperature rise
                            float avgM = 0.5f * (Mass[i] + Mass[j]);
                            float avgCp = 0.5f * (_matSpecificHeat[mi] + _matSpecificHeat[mj]);
                            float workJ = BStiff[b] * thermalFactor * yieldLen * Math.Abs(flow);
                            BHeat[b] = Math.Min(140f, (workJ / Math.Max(1e-6f, 2.0f * avgM * avgCp)) * 0.90f * HeatBoost);
                            BDamage[b] = 0.015f;
                        }

                        float intactMul = BDmgState[b] > 0.1f ? Math.Max(0.25f, 1.0f - BDmgState[b] * 0.65f) : 1.0f;
                        float kEff = BStiff[b] * thermalFactor * intactMul;
                        float dEff = BDamp[b] * (float)Math.Sqrt(thermalFactor * intactMul);
                        float rvx = VX[j] - VX[i];
                        float rvy = VY[j] - VY[i];
                        float relVelAlong = rvx * nx + rvy * ny;
                        // Von Neumann-Richtmyer asymmetric elastic viscosity: 100% on compression, 0.20x on elastic tension/unloading
                        if (relVelAlong > 0f && bothSolid && !anyExplosive && Math.Abs(plasticStrain) < 0.012f && BDmgState[b] < 0.05f)
                            dEff *= 0.20f;

                        float dampF = dEff * relVelAlong;
                        float minM = Math.Min(Mass[i], Mass[j]);
                        float maxDampF = minM * Math.Abs(relVelAlong) * 0.40f / dt;
                        if (Math.Abs(dampF) > maxDampF) dampF = Math.Sign(dampF) * maxDampF;

                        float fMag = kEff * elasticDiff + dampF;
                        BForceX[b] = fMag * nx;
                        BForceY[b] = fMag * ny;
                    }
                    if (localBroken > 0) System.Threading.Interlocked.Add(ref BrokenBonds, localBroken);
                });
            }

            // 4. Force summation & non-bonded contact solver (ONLY active particles!)
            float contactDist = H * 0.94f;
            float contactDistSq = contactDist * contactDist;
            float dtSafeMaxStiffPerMass = 0.085f / (dt * dt);
            float contactStiffBase = Math.Min(_refStiffPerMass * 2.45f, dtSafeMaxStiffPerMass);

            if (aCount > 0)
            {
                int pChunk = Math.Max(512, aCount / Math.Max(1, Environment.ProcessorCount * 2));
                Parallel.ForEach(Partitioner.Create(0, aCount, pChunk), delegate(Tuple<int, int> range)
                {
                    int rangeStart = range.Item1;
                    int rangeEnd = range.Item2;
                    for (int idx = rangeStart; idx < rangeEnd; idx++)
                    {
                        int i = _activeList[idx];

                float px = X[i];
                float py = Y[i];
                float vx = VX[i];
                float vy = VY[i];
                float m_i = Mass[i];
                float invM = InvMass[i];
                MaterialSpec si = MaterialCatalog.Get(MatId[i]);

                float fx = 0f;
                float fy = EnableGravity ? (-m_i * Gravity) : 0f;
                float heatGain = HeatDelta[i];
                HeatDelta[i] = 0f;

                int bNum = IncBondNum[i];
                int aliveNow = 0;
                int baseOffset = i * 6;
                float dmgAcc = 0f;
                bool neighborDetonated = false;
                for (int k = 0; k < bNum; k++)
                {
                    int b = IncBondIdx[baseOffset + k];
                    int other = BI[b] == i ? BJ[b] : BI[b];
                    if (Reacted[other] != 0) neighborDetonated = true;
                    heatGain += BHeat[b];
                    dmgAcc += BDamage[b];
                    if (BAlive[b] != 0)
                    {
                        aliveNow++;
                        float sgn = IncBondSign[baseOffset + k];
                        fx += sgn * BForceX[b];
                        fy += sgn * BForceY[b];
                    }
                }
                if (dmgAcc > 0f) Damage[i] = Math.Min(1f, Damage[i] + dmgAcc);
                PBondCount[i] = aliveNow;

                // Spatial Hash Contacts (no Math.Floor)
                int cx = ClampCell((int)((px - OriginX) * invHashCell + 4096.0f) - 4095, _hashW);
                int cy = ClampCell((int)((py - OriginY) * invHashCell + 4096.0f) - 4095, _hashH);
                float maxImpactSpeed = 0f;
                float maxDenseArmorRho = 0f;

                for (int dy = -1; dy <= 1; dy++)
                {
                    int ny = cy + dy;
                    if (ny < 0 || ny >= _hashH) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = cx + dx;
                        if (nx < 0 || nx >= _hashW) continue;

                        int cell = ny * _hashW + nx;
                        for (int listPass = 0; listPass < 2; listPass++)
                        {
                        int j = (listPass == 0) ? _gridHead[cell] : _sleepHead[cell];
                        while (j != -1)
                        {
                            if (j != i && Spent[j] == 0 && (listPass == 0 || (IsActive[j] == 0 || Fixed[j] != 0)))
                            {
                                float rx = px - X[j];
                                float ry = py - Y[j];
                                float dSq = rx * rx + ry * ry;
                                if (dSq > 1e-12f && dSq < contactDistSq)
                                {
                                    bool bonded = false;
                                    for (int kb = 0; kb < bNum; kb++)
                                    {
                                        int b = IncBondIdx[baseOffset + kb];
                                        if (BAlive[b] != 0 && (BI[b] == j || BJ[b] == j))
                                        {
                                            bonded = true;
                                            break;
                                        }
                                    }

                                    if (!bonded)
                                    {
                                        float dist = (float)Math.Sqrt(dSq);
                                        float invD = 1.0f / dist;
                                        float cnx = rx * invD;
                                        float cny = ry * invD;
                                        float overlap = contactDist - dist;

                                        byte mi = MatId[i];
                                        byte mj = MatId[j];
                                        float minMass = Math.Min(m_i, Mass[j]);
                                        float effStiffRel = Math.Max(0.42f, 0.5f * (_matStiffRel[mi] + _matStiffRel[mj]));
                                        float stiff = Math.Min(minMass * contactStiffBase * effStiffRel, minMass * dtSafeMaxStiffPerMass);
                                        bool bothSolid = (_matPhase[mi] == (byte)MaterialPhase.Solid && _matPhase[mj] == (byte)MaterialPhase.Solid);
                                        if (!bothSolid)
                                        {
                                            stiff = minMass * contactStiffBase * 0.28f;
                                        }

                                        // Dynamic smoothed local surface normal from live target bonds (works at any crater depth, eliminates hex staircase biting)
                                        if (bothSolid && Tag[i] != Tag[j] && (Tag[i] == (byte)BodyTag.Projectile || Tag[j] == (byte)BodyTag.Projectile))
                                        {
                                            int armorIdx = (Tag[j] == (byte)BodyTag.Target) ? j : i;
                                            int abNum = IncBondNum[armorIdx];
                                            if (PBondCount[armorIdx] >= 2 && PBondCount[armorIdx] < 6 && abNum > 0)
                                            {
                                                float sOutX = 0f, sOutY = 0f;
                                                int abOff = armorIdx * 6;
                                                for (int ak = 0; ak < abNum; ak++)
                                                {
                                                    int ab = IncBondIdx[abOff + ak];
                                                    if (BAlive[ab] == 0) continue;
                                                    int av = (BI[ab] == armorIdx) ? BJ[ab] : BI[ab];
                                                    sOutX -= (X[av] - X[armorIdx]);
                                                    sOutY -= (Y[av] - Y[armorIdx]);
                                                }
                                                float sLenSq = sOutX * sOutX + sOutY * sOutY;
                                                if (sLenSq > 1e-8f)
                                                {
                                                    float sInv = 1.0f / (float)Math.Sqrt(sLenSq);
                                                    float sgn = (Tag[j] == (byte)BodyTag.Target) ? 1.0f : -1.0f;
                                                    float snx = sOutX * sInv * sgn;
                                                    float sny = sOutY * sInv * sgn;
                                                    if (cnx * snx + cny * sny > 0.15f)
                                                    {
                                                        float bx = cnx * 0.55f + snx * 0.45f;
                                                        float by = cny * 0.55f + sny * 0.45f;
                                                        float bLenSq = bx * bx + by * by;
                                                        if (bLenSq > 1e-6f)
                                                        {
                                                            float bInv = 1.0f / (float)Math.Sqrt(bLenSq);
                                                            cnx = bx * bInv;
                                                            cny = by * bInv;
                                                        }
                                                    }
                                                }
                                            }
                                        }

                                        float rvx = vx - VX[j];
                                        float rvy = vy - VY[j];
                                        float vRelN = rvx * cnx + rvy * cny;

                                        if (vRelN < -maxImpactSpeed) maxImpactSpeed = -vRelN;

                                        if (_trackApheNoseArm && Tag[i] == (byte)BodyTag.Projectile &&
                                            (px * ProjAimDirX + py * ProjAimDirY) >= _projNoseAxisMin &&
                                            Tag[j] == (byte)BodyTag.Target && PBondCount[j] >= 2 &&
                                            _matPhase[mj] == (byte)MaterialPhase.Solid && _matDensity[mj] >= 1850f && vRelN < -65f)
                                        {
                                            if (_matDensity[mj] > maxDenseArmorRho) maxDenseArmorRho = _matDensity[mj];
                                        }

                                        bool iDebris = (PBondCount[i] == 0);
                                        bool jDebris = (PBondCount[j] == 0);
                                        bool anyDebris = (iDebris || jDebris);
                                        bool bothDebris = (iDebris && jDebris);
                                        bool isProjVsIntactTarget = (Tag[i] != Tag[j]) &&
                                            ((Tag[i] == (byte)BodyTag.Projectile && PBondCount[j] >= 1) ||
                                             (Tag[j] == (byte)BodyTag.Projectile && PBondCount[i] >= 1));

                                        bool isProjVsTarget = (Tag[i] != Tag[j] && (Tag[i] == (byte)BodyTag.Projectile || Tag[j] == (byte)BodyTag.Projectile));
                                        bool isTargetDustOnly = (Tag[i] == (byte)BodyTag.Target && Tag[j] == (byte)BodyTag.Target);

                                        if (bothDebris && bothSolid && isTargetDustOnly)
                                        {
                                            // 3D Z-evacuation of pulverized target dust/debris: ~75% escapes out-of-plane, inelastic collisions
                                            float debrisContact = contactDist * 0.48f;
                                            if (dist >= debrisContact)
                                            {
                                                j = (listPass == 0) ? _gridNext[j] : _sleepNext[j];
                                                continue;
                                            }
                                            overlap = debrisContact - dist;
                                        }

                                        float contactDampRatio = bothSolid ? (anyDebris ? 0.92f : 0.52f) : 0.82f;
                                        bool isHeatJetVsTarget = (ProjAmmoType == AmmoType.HEAT && isProjVsTarget);
                                        float pushGain = bothSolid
                                            ? ((isProjVsIntactTarget || isHeatJetVsTarget) ? 0.68f : (bothDebris ? 0.10f : (anyDebris ? 0.16f : 0.68f)))
                                            : 0.42f;
                                        float frictionMeltMul = 1.0f;
                                        // Molten / near-melt detached metal (T >= 0.85 * T_melt): zero out shear viscosity/friction
                                        // so liquid metal flows laterally, while keeping >= 45% normal inertial repulsion (Tate-Alekseevskii rho*u^2)
                                        if (bothSolid && anyDebris)
                                        {
                                            float rTi = TempK[i] / _matMeltK[mi];
                                            float rTj = TempK[j] / _matMeltK[mj];
                                            float rMax = rTi > rTj ? rTi : rTj;
                                            if (rMax > 0.85f)
                                            {
                                                float normalRelief = Math.Max(0.45f, 1.0f - (rMax - 0.85f) * 3.5f);
                                                pushGain *= normalRelief;
                                                frictionMeltMul = Math.Max(0.02f, 1.0f - (rMax - 0.85f) * 6.5f);
                                            }
                                        }
                                        float relSpdSq = rvx * rvx + rvy * rvy;
                                        float damp = (float)(2.0 * Math.Sqrt(stiff * minMass) * contactDampRatio);
                                        float pushSpring = (vRelN < 0f)
                                            ? (stiff * overlap * pushGain)
                                            : ((!anyDebris && overlap > contactDist * 0.35f) ? stiff * overlap * 0.22f : 0f);
                                        float fn = pushSpring - damp * vRelN;
                                        if (bothSolid && (isProjVsIntactTarget || isHeatJetVsTarget || !anyDebris) && vRelN < -220f)
                                        {
                                            // Rankine-Hugoniot nonlinear shock term (rho * S * up^2) via acoustic impedance matching Z = rho * C0
                                            float zI = _matHugZ[mi];
                                            float zJ = _matHugZ[mj];
                                            float up = Math.Abs(vRelN) * (zJ / Math.Max(1f, zI + zJ));
                                            float fHug = _matHugRhoS[mi] * up * up * (H * 0.05f);
                                            float fMaxSafe = m_i * Math.Abs(vRelN) * 0.24f / dt;
                                            fn += Math.Min(fMaxSafe, fHug * 0.45f);
                                        }
                                        if (fn > 0f)
                                        {
                                            float capScaleV = isProjVsTarget ? 0.85f : 0.42f;
                                            float approachCap = Math.Max(0f, -vRelN) * capScaleV / dt;
                                            float maxFn = minMass * (approachCap + 0.018f * overlap / (dt * dt));
                                            if (fn > maxFn) fn = maxFn;
                                            // Target/filler dust hitting intact 3D structural wall/barrel/roof loses 90% impulse in Z-scatter
                                            if (bothSolid && !iDebris && jDebris && Tag[i] == (byte)BodyTag.Target && Tag[j] == (byte)BodyTag.Target && PBondCount[i] >= 4)
                                            {
                                                fn *= 0.10f;
                                            }
                                            fx += fn * cnx;
                                            fy += fn * cny;

                                            float tx = -cny;
                                            float ty = cnx;
                                            float vt = rvx * tx + rvy * ty;
                                            float mu = 0.5f * (_matFric[mi] + _matFric[mj]) * frictionMeltMul;
                                            if (bothSolid && relSpdSq > 320f * 320f)
                                            {
                                                // Adiabatic thermal slip during high-velocity ballistic impact
                                                float relSpd = Math.Min(1350f, (float)Math.Sqrt(relSpdSq));
                                                float slipFactor = Math.Max(0.08f, 1.0f - (relSpd - 320f) / 1050f);
                                                mu *= slipFactor;
                                            }
                                            float ft = -Math.Sign(vt) * Math.Min(mu * fn, Math.Abs(vt) * minMass * 0.25f / dt);
                                            fx += ft * tx;
                                            fy += ft * ty;

                                            if (vRelN < -180f || Math.Abs(vt) > 220f)
                                            {
                                                float impactKE = 0.5f * minMass * (vRelN * vRelN + 0.35f * vt * vt);
                                                if (TempK[i] < _matMeltK[mi] * 0.90f)
                                                {
                                                    heatGain += Math.Min(260f, (impactKE / (m_i * _matSpecificHeat[mi])) * 0.22f * HeatBoost);
                                                }
                                            }
                                        }

                                        float dT = TempK[j] - TempK[i];
                                        if (Math.Abs(dT) > 5f)
                                        {
                                            heatGain += dT * 0.02f;
                                        }
                                    }
                                }
                            }
                            j = (listPass == 0) ? _gridNext[j] : _sleepNext[j];
                        }
                        }
                    }
                }

                // Eulerian Gas Pressure Force (Armor Sandbox H.applyForces: checks center + 4 neighbors so solid steel walls feel boundary pressure!)
                int gx = ClampCell((int)((px - OriginX) * invGasCell + 4096.0f) - 4096, GasW);
                int gy = ClampCell((int)((py - OriginY) * invGasCell + 4096.0f) - 4096, GasH);
                int gi = gy * GasW + gx;
                if (gasNow)
                {
                    float eC = GasEnergy[gi];
                    float eR = gx + 1 < GasW ? GasEnergy[gi + 1] : 0f;
                    float eL = gx > 0 ? GasEnergy[gi - 1] : 0f;
                    float eU = gy + 1 < GasH ? GasEnergy[gi + GasW] : 0f;
                    float eD = gy > 0 ? GasEnergy[gi - GasW] : 0f;

                    if (eC > 0.05f || eR > 0.05f || eL > 0.05f || eU > 0.05f || eD > 0.05f)
                    {
                        float maxEPerCell = 1.0e10f * GasCellVolume;
                        float cR = eR > maxEPerCell ? maxEPerCell : eR;
                        float cL = eL > maxEPerCell ? maxEPerCell : eL;
                        float cU = eU > maxEPerCell ? maxEPerCell : eU;
                        float cD = eD > maxEPerCell ? maxEPerCell : eD;

                        float gradPX = (cR - cL) / (2f * GasCell * GasCellVolume);
                        float gradPY = (cU - cD) / (2f * GasCell * GasCellVolume);
                        float partVol = H * H * 0.866f * 0.05f;
                        float gfx = -gradPX * partVol;
                        float gfy = -gradPY * partVol;
                        bool isIntactTargetBulk = (Tag[i] == (byte)BodyTag.Target && PBondCount[i] >= 5 && Damage[i] < 0.025f);
                        if (isIntactTargetBulk)
                        {
                            // Inner intact steel plate layers are shielded from sub-grid gas flow inside the hull
                            gfx *= 0.25f;
                            gfy *= 0.25f;
                        }

                        float maxGasAccel = isIntactTargetBulk
                            ? 2.2e5f
                            : (Tag[i] == (byte)BodyTag.Target && PBondCount[i] >= 3 ? 3.6e5f : 1.4e6f);
                        float maxGasF = m_i * maxGasAccel;
                        float gfSq = gfx * gfx + gfy * gfy;
                        if (gfSq > maxGasF * maxGasF)
                        {
                            float sc = maxGasF / (float)Math.Sqrt(gfSq);
                            gfx *= sc;
                            gfy *= sc;
                        }
                        fx += gfx;
                        fy += gfy;

                        float dvx = gfx * invM * dt;
                        float dvy = gfy * invM * dt;
                        float workDone = m_i * (vx * dvx + 0.5f * dvx * dvx + vy * dvy + 0.5f * dvy * dvy);
                        if (workDone > 0f)
                        {
                            // Accumulate in millijoules so sub-millimeter / fine grids don't truncate to zero!
                            int wMj = (int)Math.Min(20000000f, workDone * 1000f);
                            if (wMj > 0) System.Threading.Interlocked.Add(ref _gasWorkStepInt, wMj);
                        }

                        // Realistic bounded convective heating from hot blast gas (never spontaneously melts solid steel hulls into sand)
                        if (eC > 0.05f)
                        {
                            float pAt = eC / GasCellVolume;
                            float gasTempCap = Math.Min(si.MeltingPointK * 0.84f, 1550f);
                            if (TempK[i] < gasTempCap)
                            {
                                float qJ = Math.Min(eC * 0.008f, Math.Max(0f, gasTempCap - TempK[i]) * m_i * si.SpecificHeat * 0.04f);
                                heatGain += qJ / Math.Max(1e-6f, m_i * si.SpecificHeat);
                            }
                            if (pAt > 4.0e6f && si.IsModuleCrew) CrewHitTriggered = true;
                        }
                    }
                }

                if (Tag[i] == (byte)BodyTag.Projectile && maxImpactSpeed >= 50f)
                {
                    System.Threading.Interlocked.Increment(ref _projImpactSawCount);
                }
                if (Tag[i] == (byte)BodyTag.Projectile && maxDenseArmorRho > 0f)
                {
                    System.Threading.Interlocked.Increment(ref _stepArmorContactCount);
                    System.Threading.Interlocked.Add(ref _stepArmorRhoSumInt, (int)maxDenseArmorRho);
                }

                if (maxImpactSpeed > 75f || TempK[i] > 650f)
                {
                    if (si.IsModuleCrew) CrewHitTriggered = true;
                    if (si.IsModuleAmmo && maxImpactSpeed > 95f) AmmoCookoffTriggered = true;
                    if (si.IsModuleFuel && TempK[i] > si.IgnitionTempK) FuelFireTriggered = true;
                }

                float tNew = TempK[i] + heatGain;
                if (tNew > 293.15f)
                {
                    tNew -= (tNew - 293.15f) * dt * 2.5f;
                }

                if (si.IsFlammable && tNew >= si.IgnitionTempK && BurnLeft[i] > 0f)
                {
                    // dt-scaled temperature rise during combustion (gas deposit runs sequentially below for zero thread races)
                    BurnLeft[i] -= Math.Min(BurnLeft[i], dt * 14.0f);
                    if (tNew < 1380f) tNew = Math.Min(1380f, tNew + dt * 4200f);
                    if (si.IsModuleFuel) FuelFireTriggered = true;
                }

                if (si.IsExplosive && Reacted[i] == 0 && Spent[i] == 0)
                {
                    bool frontArrived = false;
                    if (DetonateTimerS[i] >= 0f)
                    {
                        DetonateTimerS[i] -= dt;
                        if (DetonateTimerS[i] <= 0f) frontArrived = true;
                    }

                    bool isProjExp = (Tag[i] == (byte)BodyTag.Projectile);
                    bool projectileFillerWaitingFuze = isProjExp && (
                        ((ProjAmmoType == AmmoType.HE || ProjAmmoType == AmmoType.HESH) && !_heFuzeWaveStarted && ProjFuzeDelayS > 0.00001f) ||
                        (ProjAmmoType == AmmoType.HEAT && (DetonateTimerS[i] > 0.00002f || (!_heImpactTriggered && ProjFuzeDelayS > 0.00001f))) ||
                        (ProjAmmoType == AmmoType.APHE && (!_apheFuzeArmed || _apheFuzeTimerS > 0f))
                    );
                    bool allowHeatTrigger = !projectileFillerWaitingFuze || (tNew >= Math.Max(si.TempTriggerK + 320f, 880f));
                    bool triggerHeat = allowHeatTrigger && (tNew >= si.TempTriggerK);
                    bool triggerDirect = (si.Kind != MaterialKind.ExplosiveD) &&
                        (!projectileFillerWaitingFuze || maxImpactSpeed >= 1850f) &&
                        (maxImpactSpeed >= si.ShockTriggerMS);
                    if (frontArrived || triggerHeat || neighborDetonated || triggerDirect)
                    {
                        Reacted[i] = 1;
                        tNew = 3200f;
                        int slot = System.Threading.Interlocked.Increment(ref _detCount) - 1;
                        if (slot < _detQueue.Length) _detQueue[slot] = i;
                    }
                }

                if (ProjAmmoType == AmmoType.HEAT && (si.Kind == MaterialKind.Copper || IsShapedLiner[i] != 0) && Tag[i] == (byte)BodyTag.Projectile && neighborDetonated && Reacted[i] == 0)
                {
                    Reacted[i] = 1;
                    // Birkhoff-Taylor shaped-charge liner collapse: hypervelocity tip (~6200-7100 m/s scaled by explosive charge) down centerline
                    float expJetScale = ProjRealExplosiveKg > 0.01f
                        ? Math.Max(0.78f, Math.Min(1.05f, (float)Math.Pow(ProjRealExplosiveKg / 1.6f, 0.30)))
                        : 1.0f;
                    float relPerp = (px - ProjOriginX) * (-ProjAimDirY) + (py - ProjOriginY) * ProjAimDirX;
                    float rNorm = Math.Min(1.0f, Math.Abs(relPerp) / Math.Max(0.005f, _projCaliberM * 0.48f));
                    float jetSpeed = (6800f - 4100f * rNorm) * expJetScale;
                    float pinchVel = Math.Max(-1350f, Math.Min(1350f, -relPerp * 32000f));
                    fx += (ProjAimDirX * jetSpeed + (-ProjAimDirY) * pinchVel) * m_i / dt;
                    fy += (ProjAimDirY * jetSpeed + ProjAimDirX * pinchVel) * m_i / dt;
                    tNew = 1480f;
                }

                if (EnableHullSideSupport && SideWallAttached[i] != 0)
                {
                    float ddx = px - InitX[i];
                    float ddy = py - InitY[i];
                    if (Damage[i] >= 0.35f || PBondCount[i] < 4 || tNew >= si.MeltingPointK * 0.85f)
                    {
                        SideWallAttached[i] = 0;
                    }
                    else
                    {
                        // 2.5D smooth plastic-hinge welded-hull shear support:
                        // holds intact far glacis/roof/barrel rigid (< 3.5 mm), tapers smoothly with Damage so craters dish plastically without guillotine shear
                        const float elasticYieldM = 0.0035f;
                        float dmgHinge = 1.0f - Math.Min(0.65f, Damage[i] * 1.8f);
                        float fYieldMax = 7.4e6f * dmgHinge * m_i;
                        float dispSq = ddx * ddx + ddy * ddy;
                        if (dispSq <= elasticYieldM * elasticYieldM)
                        {
                            float kSide = 0.0013f * dmgHinge * m_i * _refStiffPerMass;
                            float cSide = (float)(2.0 * Math.Sqrt(kSide * m_i) * 0.45f);
                            float sfx = -(kSide * ddx + cSide * VX[i]);
                            float sfy = -(kSide * ddy + cSide * VY[i]);
                            float sfSq = sfx * sfx + sfy * sfy;
                            if (sfSq > fYieldMax * fYieldMax)
                            {
                                float sc = fYieldMax / (float)Math.Sqrt(sfSq);
                                sfx *= sc;
                                sfy *= sc;
                            }
                            fx += sfx;
                            fy += sfy;
                        }
                        else
                        {
                            float spdSq = VX[i] * VX[i] + VY[i] * VY[i];
                            if (spdSq > 1e-4f)
                            {
                                float spd = (float)Math.Sqrt(spdSq);
                                float dragF = Math.Min(fYieldMax, m_i * spd / (dt * 2.0f));
                                fx -= dragF * (VX[i] / spd);
                                fy -= dragF * (VY[i] / spd);
                            }
                        }
                    }
                }

                AX[i] = fx * invM;
                AY[i] = fy * invM;
                TempNext[i] = Math.Min(4500f, tNew);
                    }
                });
            }

            // 5. Parallel Integration Pass (ONLY active particles!)
            if (aCount > 0)
            {
                int pChunk = Math.Max(512, aCount / Math.Max(1, Environment.ProcessorCount * 2));
                Parallel.ForEach(Partitioner.Create(0, aCount, pChunk), delegate(Tuple<int, int> range)
                {
                    int rangeStart = range.Item1;
                    int rangeEnd = range.Item2;
                    for (int idx = rangeStart; idx < rangeEnd; idx++)
                    {
                        int i = _activeList[idx];

                        TempK[i] = TempNext[i];
                        float vx = VX[i] + AX[i] * dt;
                        float vy = VY[i] + AY[i] * dt;

                        if (PBondCount[i] == 0)
                        {
                            float drag = 1.0f - Math.Min(0.15f, dt * 18.0f);
                            vx *= drag;
                            vy *= drag;
                        }
                        else if (TargetStructuralDamping > 0f && TargetGrounded[i] != 0 &&
                                 PBondCount[i] >= 4 && Damage[i] < 0.05f)
                        {
                            float spdSq = vx * vx + vy * vy;
                            if (spdSq < 100f * 100f)
                            {
                                float fade = spdSq < 45f * 45f ? 1.0f : (1.0f - ((float)Math.Sqrt(spdSq) - 45f) / 55f);
                                float sDamp = 1.0f / (1.0f + TargetStructuralDamping * fade * dt);
                                vx *= sDamp;
                                vy *= sDamp;
                            }
                        }

                        float sSq = vx * vx + vy * vy;
                        if (sSq > 7600f * 7600f)
                        {
                            float sc = 7600f / (float)Math.Sqrt(sSq);
                            vx *= sc;
                            vy *= sc;
                        }

                        float px = X[i] + vx * dt;
                        float py = Y[i] + vy * dt;

                        float floorY = FloorY;
                        if (py < floorY)
                        {
                            py = floorY;
                            vy = Math.Abs(vy) * 0.25f;
                            vx *= (1.0f - Math.Min(0.30f, dt * 120.0f));
                        }
                        if (px < OriginX + 0.02f) { px = OriginX + 0.02f; vx = Math.Abs(vx) * 0.3f; }
                        if (px > OriginX + DomainW - 0.02f) { px = OriginX + DomainW - 0.02f; vx = -Math.Abs(vx) * 0.3f; }
                        if (py > OriginY + DomainH - 0.02f) { py = OriginY + DomainH - 0.02f; vy = -Math.Abs(vy) * 0.3f; }

                        VX[i] = vx;
                        VY[i] = vy;
                        X[i] = px;
                        Y[i] = py;

                        if (Tag[i] == (byte)BodyTag.Projectile && Spent[i] == 0 && px > ProjMaxX)
                        {
                            ProjMaxX = px;
                        }
                    }
                });
            }

            ProcessFuzeDetonationsAndFireballs(dt);
        }

        private void ProcessFuzeDetonationsAndFireballs(float dt)
        {
            // 1. Coherent Projectile Fuzes (Distinct per-shell fuze timers: delayed nose crush for HE/HESH, tandem piezo for HEAT, inertial + pyrotechnic retarder for APHE)
            if (ProjStartIdx >= 0 && ProjEndIdx > ProjStartIdx)
            {
                if ((ProjAmmoType == AmmoType.HE || ProjAmmoType == AmmoType.HESH))
                {
                    if (!_heImpactTriggered && _projImpactSawCount > 0)
                    {
                        _heImpactTriggered = true;
                        float defaultDelay = (ProjAmmoType == AmmoType.HESH)
                            ? 0.00022f
                            : Math.Max(0.00005f, (_projLengthM * 0.25f) / Math.Max(200f, ProjInitSpeedMS));
                        _heFuzeTimerS = ProjFuzeDelayS >= 0f ? ProjFuzeDelayS : defaultDelay;
                    }
                    if (_heImpactTriggered && !_heFuzeWaveStarted)
                    {
                        _heFuzeTimerS -= dt;
                        if (_heFuzeTimerS > 0f)
                        {
                            // Glowing pyrotechnic delay composition on metal fuze plug during countdown (non-explosive parts only)
                            float tailX = 999f, noseX = -999f;
                            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                            {
                                if (Spent[k] != 0) continue;
                                if (X[k] < tailX) tailX = X[k];
                                if (X[k] > noseX) noseX = X[k];
                            }
                            float span = Math.Max(0.04f, noseX - tailX);
                            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                            {
                                if (Spent[k] != 0 || MaterialCatalog.Get(MatId[k]).IsExplosive) continue;
                                bool isFuzePlug = (ProjAmmoType == AmmoType.HESH)
                                    ? (X[k] <= tailX + span * 0.14f)
                                    : (X[k] >= noseX - span * 0.14f || X[k] <= tailX + span * 0.12f);
                                if (isFuzePlug && TempK[k] < 920f) TempK[k] = 920f;
                            }
                        }
                        else
                        {
                            _heFuzeWaveStarted = true;
                            // HESH initiates from base rear forward into the squashed pat; HE initiates from nose contact backward
                            float initX = (ProjAmmoType == AmmoType.HESH) ? 999f : -999f;
                            float initY = ProjOriginY;
                            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                            {
                                if (Spent[k] != 0) continue;
                                if (ProjAmmoType == AmmoType.HESH)
                                {
                                    if (MatId[k] == (byte)MaterialKind.ExplosiveCompB && X[k] < initX) { initX = X[k]; initY = Y[k]; }
                                }
                                else if (X[k] > initX)
                                {
                                    initX = X[k]; initY = Y[k];
                                }
                            }
                            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                            {
                                if (Spent[k] != 0 || Reacted[k] != 0) continue;
                                if (MatId[k] == (byte)MaterialKind.ExplosiveCompB && DetonateTimerS[k] < 0f)
                                {
                                    float dx = X[k] - initX;
                                    float dy = Y[k] - initY;
                                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                                    DetonateTimerS[k] = dist <= 2.5f * H ? 0f : (dist / 7800f);
                                }
                            }
                        }
                    }
                }
                else if (ProjAmmoType == AmmoType.HEAT && !_heImpactTriggered && _projImpactSawCount > 0)
                {
                    _heImpactTriggered = true;
                    float tailX = 999f, noseX = -999f;
                    for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                    {
                        if (Spent[k] != 0) continue;
                        if (X[k] < tailX) tailX = X[k];
                        if (X[k] > noseX) noseX = X[k];
                    }
                    float span = Math.Max(0.05f, noseX - tailX);
                    float splitX = tailX + span * 0.60f;
                    _projTandemSplitX = splitX;
                    bool hasPrecursorCharge = false;
                    if (ProjIsTandem)
                    {
                        for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                        {
                            if (Spent[k] == 0 && MatId[k] == (byte)MaterialKind.ExplosiveCompB && X[k] >= splitX && X[k] < tailX + span * 0.88f)
                            {
                                hasPrecursorCharge = true;
                                break;
                            }
                        }
                    }
                    _projHasPrecursorCharge = hasPrecursorCharge;
                    float piezoBase = ProjFuzeDelayS >= 0f ? ProjFuzeDelayS : 0.000015f;
                    float mainDelayBase = hasPrecursorCharge ? (piezoBase + Math.Max(0.00005f, ProjTandemPrecursorDelayS)) : piezoBase;
                    for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                    {
                        if (Spent[k] != 0 || Reacted[k] != 0) continue;
                        if (MatId[k] == (byte)MaterialKind.ExplosiveCompB && DetonateTimerS[k] < 0f)
                        {
                            if (X[k] >= tailX + span * 0.88f)
                            {
                                DetonateTimerS[k] = piezoBase * 0.5f;
                            }
                            else if (hasPrecursorCharge && X[k] >= splitX)
                            {
                                DetonateTimerS[k] = piezoBase + Math.Max(0f, (X[k] - splitX) / 7600f);
                            }
                            else
                            {
                                DetonateTimerS[k] = mainDelayBase + Math.Max(0f, (X[k] - tailX) / 7600f);
                            }
                        }
                    }
                }
                else if (ProjAmmoType == AmmoType.APHE)
                {
                    double spdSum = 0.0;
                    int spdCnt = 0;
                    for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                    {
                        if (Spent[k] != 0) continue;
                        byte mk = MatId[k];
                        if (mk == (byte)MaterialKind.HighHardnessSteel || mk == (byte)MaterialKind.ExplosiveD ||
                            mk == (byte)MaterialKind.CastArmor || mk == (byte)MaterialKind.RhaSteel)
                        {
                            spdSum += Math.Sqrt(VX[k] * VX[k] + VY[k] * VY[k]);
                            spdCnt++;
                        }
                    }
                    float curAvgSpd = spdCnt > 0 ? (float)(spdSum / spdCnt) : ProjInitSpeedMS;
                    if (!_apheFuzeArmed)
                    {
                        if (_stepArmorContactCount > 0)
                        {
                            float avgRho = (float)_stepArmorRhoSumInt / _stepArmorContactCount;
                            float eqRatio = Math.Max(0.25f, Math.Min(1.30f, avgRho / 7850f));
                            _projArmMm += Math.Max(140f, curAvgSpd) * dt * 1000f * eqRatio;
                        }
                        float armNeedMm = Math.Max(2.0f, ProjArmorSensitivityMm);
                        bool decelArmed = (_stepArmorContactCount > 0 && curAvgSpd < ProjInitSpeedMS * 0.90f && _projArmMm >= Math.Min(6.0f, armNeedMm * 0.4f));
                        if (_projImpactSawCount > 0 && (_projArmMm >= armNeedMm || decelArmed))
                        {
                            _apheFuzeArmed = true;
                            _apheFuzeTimerS = ProjFuzeDelayS >= 0f
                                ? ProjFuzeDelayS
                                : Math.Max(0.00018f, (_projLengthM * 0.68f) / Math.Max(220f, ProjInitSpeedMS));
                        }
                    }
                    if (_apheFuzeArmed)
                    {
                        _apheFuzeTimerS -= dt;
                        if (_apheFuzeTimerS > 0f)
                        {
                            // Glowing pyrotechnic base retarder powder train during countdown (non-explosive base plug glows orange-hot)
                            float tailX = 999f, noseX = -999f;
                            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                            {
                                if (Spent[k] != 0) continue;
                                if (X[k] < tailX) tailX = X[k];
                                if (X[k] > noseX) noseX = X[k];
                            }
                            float span = Math.Max(0.03f, noseX - tailX);
                            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                            {
                                if (Spent[k] != 0 || MaterialCatalog.Get(MatId[k]).IsExplosive) continue;
                                if (X[k] <= tailX + span * 0.14f && TempK[k] < 1180f) TempK[k] = 1180f;
                            }
                        }
                        else
                        {
                            float rearX = 999f, rearY = ProjOriginY;
                            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                            {
                                if (Spent[k] != 0 || MatId[k] != (byte)MaterialKind.ExplosiveD) continue;
                                if (X[k] < rearX) { rearX = X[k]; rearY = Y[k]; }
                            }
                            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
                            {
                                if (Spent[k] != 0 || Reacted[k] != 0 || MatId[k] != (byte)MaterialKind.ExplosiveD) continue;
                                if (DetonateTimerS[k] < 0f)
                                {
                                    float dx = X[k] - rearX;
                                    float dy = Y[k] - rearY;
                                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                                    DetonateTimerS[k] = dist <= 2.5f * H ? 0f : (dist / 7150f);
                                }
                            }
                        }
                    }
                }
            }

            // 2. Consume detonated explosives directly into occluded Eulerian gas pressure (Armor Sandbox style — NO fake fireball circle!)
            int detTotal = Math.Min(_detCount, _detQueue.Length);
            if (detTotal > 0)
            {
                float invHashCell = 1.0f / _hashCellSize;
                float invGasCell = 1.0f / GasCell;
                float cascadeR = H * 2.45f;
                float cascadeRSq = cascadeR * cascadeR;
                float directR = H * 1.55f;
                float contactR = H * 3.20f;
                float contactRSq = contactR * contactR;
                const int MaxCjContacts = 48;
                int[] cjIdx = new int[MaxCjContacts];
                float[] cjNx = new float[MaxCjContacts];
                float[] cjNy = new float[MaxCjContacts];
                float[] cjW = new float[MaxCjContacts];

                // Batch detonated projectile explosive mass into 8 axial slices -> O(detTotal + ProjCount) Gurney acceleration!
                const int GurneyBins = 8;
                double[] binMass = null;
                double[] binSumX = null;
                double[] binSumY = null;
                bool hasProjExpDet = false;

                for (int q = 0; q < detTotal; q++)
                {
                    int d = _detQueue[q];
                    if (Spent[d] != 0) continue;

                    Spent[d] = 1;
                    IsActive[d] = 0;
                    Reacted[d] = 1;
                    DetonateTimerS[d] = -1f;
                    Detonations++;

                    MaterialSpec sd = MaterialCatalog.Get(MatId[d]);
                    if (sd.IsEraExplosive) EraTriggered = true;
                    else if (sd.Kind == MaterialKind.Propellant) AmmoCookoffTriggered = true;

                    float vxD = VX[d];
                    float vyD = VY[d];
                    float keD = 0.5f * Mass[d] * (vxD * vxD + vyD * vyD);
                    float rawE = sd.DetonationEnergyJPerKg * Mass[d] + keD * 0.25f;
                    bool isEra = sd.IsEraExplosive;
                    bool isAphe = (sd.Kind == MaterialKind.ExplosiveD);
                    bool isProp = (sd.Kind == MaterialKind.Propellant);
                    bool isShaped = (ProjAmmoType == AmmoType.HEAT && Tag[d] == (byte)BodyTag.Projectile);

                    // 2D-to-3D blast energy -> velocity-advected Eulerian gas + direct CJ contact shock coupling
                    float yieldMul = isEra ? 0.18f : (isShaped ? 0.14f : (isAphe ? 0.11f : (isProp ? 0.18f : 0.095f)));
                    float expMassScale = (Tag[d] == (byte)BodyTag.Projectile && ProjRealExplosiveKg > 0f && _projExplosiveMass > 0f)
                        ? Math.Min(1.0f, ProjRealExplosiveKg / _projExplosiveMass)
                        : 1.0f;
                    float eAvail = rawE * yieldMul * expMassScale;
                    float zExp = sd.Density * 7400f;

                    // Inside-out Gurney casing breakup & directional fragmentation (Mott cleavage + linear O(Proj) impulse!)
                    if (Tag[d] == (byte)BodyTag.Projectile && ProjStartIdx >= 0 && ProjEndIdx > ProjStartIdx)
                    {
                        if (!_projMottBroken)
                        {
                            _projMottBroken = true;
                            ApplyMottCasingBreakup();
                        }
                        if (_projGurneyVelMS > 10f && _projExplosiveMass > 1e-7f)
                        {
                            if (binMass == null)
                            {
                                binMass = new double[GurneyBins];
                                binSumX = new double[GurneyBins];
                                binSumY = new double[GurneyBins];
                            }
                            float relA = (X[d] - ProjOriginX) * ProjAimDirX + (Y[d] - ProjOriginY) * ProjAimDirY;
                            float u = (relA / Math.Max(0.05f, _projLengthM)) + 0.5f;
                            int bi = Math.Max(0, Math.Min(GurneyBins - 1, (int)(u * GurneyBins)));
                            binMass[bi] += Mass[d];
                            binSumX[bi] += X[d] * Mass[d];
                            binSumY[bi] += Y[d] * Mass[d];
                            hasProjExpDet = true;
                        }
                    }

                    // Break all bonds cleanly
                    int bNum = IncBondNum[d];
                    int bOff = d * 6;
                    for (int kb = 0; kb < bNum; kb++)
                    {
                        int b = IncBondIdx[bOff + kb];
                        if (BAlive[b] != 0)
                        {
                            BAlive[b] = 0;
                            if (PBondCount[BI[b]] > 0) PBondCount[BI[b]]--;
                            if (PBondCount[BJ[b]] > 0) PBondCount[BJ[b]]--;
                        }
                    }
                    PBondCount[d] = 0;
                    VX[d] = 0f;
                    VY[d] = 0f;
                    AX[d] = 0f;
                    AY[d] = 0f;

                    // Spatial proximity detonation cascade + direct CJ contact shock detection
                    int cjCount = 0;
                    int cx = ClampCell((int)((X[d] - OriginX) * invHashCell + 4096.0f) - 4095, _hashW);
                    int cy = ClampCell((int)((Y[d] - OriginY) * invHashCell + 4096.0f) - 4095, _hashH);
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        int ny = cy + dy;
                        if (ny < 0 || ny >= _hashH) continue;
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int nx = cx + dx;
                            if (nx < 0 || nx >= _hashW) continue;
                            int cell = ny * _hashW + nx;
                            for (int listPass = 0; listPass < 2; listPass++)
                            {
                                int n = (listPass == 0) ? _gridHead[cell] : _sleepHead[cell];
                                while (n != -1)
                                {
                                    if (Spent[n] == 0 && Reacted[n] == 0 && (listPass == 0 || IsActive[n] == 0 || Fixed[n] != 0))
                                    {
                                        byte mn = MatId[n];
                                        if (_matIsExplosive[mn] != 0)
                                        {
                                            float rrx = X[n] - X[d];
                                            float rry = Y[n] - Y[d];
                                            float d2 = rrx * rrx + rry * rry;
                                            if (d2 <= cascadeRSq)
                                            {
                                                float dist = (float)Math.Sqrt(d2);
                                                bool sameBodyOrTouch = (Tag[n] == Tag[d] && MatId[n] == MatId[d]) || dist <= directR;
                                                if (sameBodyOrTouch)
                                                {
                                                    float arrT = dist / 7400f;
                                                    if (DetonateTimerS[n] < 0f || ((ProjAmmoType != AmmoType.HEAT || !_projHasPrecursorCharge || X[n] >= _projTandemSplitX) && arrT < DetonateTimerS[n]))
                                                    {
                                                        DetonateTimerS[n] = arrT;
                                                    }
                                                }
                                            }
                                        }
                                        else if (cjCount < MaxCjContacts && Tag[n] == (byte)BodyTag.Target && Fixed[n] == 0 && _matPhase[mn] == (byte)MaterialPhase.Solid)
                                        {
                                            float rrx = X[n] - X[d];
                                            float rry = Y[n] - Y[d];
                                            float d2 = rrx * rrx + rry * rry;
                                            if (d2 <= contactRSq && d2 > 1e-12f)
                                            {
                                                float dist = (float)Math.Sqrt(d2);
                                                float invDist = 1.0f / dist;
                                                float zT = _matHugZ[mn];
                                                float tImp = (2.0f * zT) / Math.Max(1.0f, zT + zExp);
                                                float w = (1.0f - dist / contactR) * tImp;
                                                if (w > 0f)
                                                {
                                                    cjIdx[cjCount] = n;
                                                    cjNx[cjCount] = rrx * invDist;
                                                    cjNy[cjCount] = rry * invDist;
                                                    cjW[cjCount] = w;
                                                    cjCount++;
                                                }
                                            }
                                        }
                                    }
                                    n = (listPass == 0) ? _gridNext[n] : _sleepNext[n];
                                }
                            }
                        }
                    }

                    // Direct Chapman-Jouguet (CJ) contact shock impulse into contacting solid target particles
                    float usedShockE = 0f;
                    if (cjCount > 0 && eAvail > 0f)
                    {
                        float shockFrac = isEra ? 0.36f : (isProp ? 0.05f : (isShaped ? 0.10f : (isAphe ? 0.10f : 0.35f)));
                        float shockBudget = eAvail * shockFrac;
                        double sumW2OverM = 0.0;
                        for (int k = 0; k < cjCount; k++)
                        {
                            float mN = Math.Max(1e-7f, Mass[cjIdx[k]]);
                            double wk = cjW[k];
                            sumW2OverM += (wk * wk) / mN;
                        }
                        if (sumW2OverM > 1e-12)
                        {
                            float alpha = (float)Math.Sqrt(2.0 * shockBudget / sumW2OverM);
                            for (int k = 0; k < cjCount; k++)
                            {
                                int n = cjIdx[k];
                                float mN = Math.Max(1e-7f, Mass[n]);
                                float dv = Math.Min(600f, alpha * cjW[k] / mN);
                                float oldKe = 0.5f * mN * (VX[n] * VX[n] + VY[n] * VY[n]);
                                VX[n] += dv * cjNx[k];
                                VY[n] += dv * cjNy[k];
                                IsActive[n] = 1;
                                float newKe = 0.5f * mN * (VX[n] * VX[n] + VY[n] * VY[n]);
                                if (newKe > oldKe) usedShockE += (newKe - oldKe);
                            }
                        }
                    }

                    int gx = ClampCell((int)((X[d] - OriginX) * invGasCell + 4096.0f) - 4096, GasW);
                    int gy = ClampCell((int)((Y[d] - OriginY) * invGasCell + 4096.0f) - 4096, GasH);
                    DepositGasCell(gx, gy, Math.Max(0f, eAvail - usedShockE), vxD, vyD);
                }
                if (hasProjExpDet)
                {
                    ApplyGurneyStepBins(binMass, binSumX, binSumY, GurneyBins);
                }
            }

            // 3. Deterministic sequential fuel combustion gas release (modest 1-3 MPa fire glow, zero race conditions)
            if (_activeCount > 0)
            {
                float invGas = 1.0f / GasCell;
                float fireCapE = 2.6e6f * GasCellVolume;
                for (int idx = 0; idx < _activeCount; idx++)
                {
                    int i = _activeList[idx];
                    if (BurnLeft[i] <= 0f || Spent[i] != 0) continue;
                    MaterialSpec sBurn = MaterialCatalog.Get(MatId[i]);
                    if (sBurn.IsFlammable && TempK[i] >= sBurn.IgnitionTempK)
                    {
                        int gx = ClampCell((int)((X[i] - OriginX) * invGas + 4096.0f) - 4096, GasW);
                        int gy = ClampCell((int)((Y[i] - OriginY) * invGas + 4096.0f) - 4096, GasH);
                        int gi = gy * GasW + gx;
                        if (GasEnergy[gi] < fireCapE)
                        {
                            float dep = Math.Min(fireCapE * 0.12f, sBurn.BurnEnergyJPerKg * Mass[i] * dt * 0.25f);
                            if (dep > 0f) DepositGasCell(gx, gy, dep, VX[i], VY[i]);
                        }
                    }
                }
            }
        }

        private void ApplyMottCasingBreakup()
        {
            double sx = 0, sy = 0, svx = 0, svy = 0, sm = 0;
            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
            {
                if (Spent[k] != 0) continue;
                sx += X[k] * Mass[k];
                sy += Y[k] * Mass[k];
                svx += VX[k] * Mass[k];
                svy += VY[k] * Mass[k];
                sm += Mass[k];
            }
            if (sm <= 1e-9) return;
            float cx = (float)(sx / sm);
            float cy = (float)(sy / sm);
            float meanSpd = (float)Math.Sqrt((svx / sm) * (svx / sm) + (svy / sm) * (svy / sm));
            float fwdX = meanSpd > 20f ? (float)(svx / sm / meanSpd) : ProjAimDirX;
            float fwdY = meanSpd > 20f ? (float)(svy / sm / meanSpd) : ProjAimDirY;

            // Natural Mott azimuthal + hoop cleavage lines break jacket into solid spinning chunks (NOT sand!)
            int nSectors = (ProjAmmoType == AmmoType.HE) ? 10 : 8;
            float ringStep = Math.Max(H * 3.0f, _projCaliberM * 0.40f);
            double twoPiInv = nSectors / (2.0 * Math.PI);

            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
            {
                if (Spent[k] != 0) continue;
                MaterialSpec sk = MaterialCatalog.Get(MatId[k]);
                if (sk.IsExplosive || (ProjAmmoType == AmmoType.HEAT && (sk.Kind == MaterialKind.Copper || IsShapedLiner[k] != 0))) continue;

                int bNum = IncBondNum[k];
                int bOff = k * 6;
                for (int kb = 0; kb < bNum; kb++)
                {
                    int b = IncBondIdx[bOff + kb];
                    if (BAlive[b] == 0) continue;
                    int other = BI[b] == k ? BJ[b] : BI[b];
                    if (other < k || Tag[other] != (byte)BodyTag.Projectile || Spent[other] != 0) continue;
                    MaterialSpec so = MaterialCatalog.Get(MatId[other]);
                    if (so.IsExplosive || (ProjAmmoType == AmmoType.HEAT && (so.Kind == MaterialKind.Copper || IsShapedLiner[other] != 0))) continue;

                    // Keep solid nose penetrator tip on APHE intact as a chunky plug forward of cavity
                    float dotK = (X[k] - cx) * fwdX + (Y[k] - cy) * fwdY;
                    if (ProjAmmoType == AmmoType.APHE && dotK > _projCaliberM * 0.72f) continue;

                    double thK = Math.Atan2(Y[k] - cy, X[k] - cx) + Math.PI;
                    double thO = Math.Atan2(Y[other] - cy, X[other] - cx) + Math.PI;
                    int secK = (int)Math.Floor(thK * twoPiInv) % nSectors;
                    int secO = (int)Math.Floor(thO * twoPiInv) % nSectors;

                    float rK = (float)Math.Sqrt((X[k] - cx) * (X[k] - cx) + (Y[k] - cy) * (Y[k] - cy));
                    float rO = (float)Math.Sqrt((X[other] - cx) * (X[other] - cx) + (Y[other] - cy) * (Y[other] - cy));
                    int ringK = (int)Math.Floor(rK / ringStep);
                    int ringO = (int)Math.Floor(rO / ringStep);

                    if (secK != secO || (ProjAmmoType == AmmoType.HE && ringK != ringO))
                    {
                        BAlive[b] = 0;
                        if (PBondCount[BI[b]] > 0) PBondCount[BI[b]]--;
                        if (PBondCount[BJ[b]] > 0) PBondCount[BJ[b]]--;
                        BDamage[b] = 0.65f;
                        System.Threading.Interlocked.Increment(ref BrokenBonds);
                    }
                }
            }
        }

        private void ApplyGurneyStepBins(double[] binMass, double[] binSumX, double[] binSumY, int binCount)
        {
            float rEff = Math.Max(H * 3.8f, _projCaliberM * 0.92f);
            float rEffSq = rEff * rEff;

            float[] cx = new float[binCount];
            float[] cy = new float[binCount];
            float[] bm = new float[binCount];
            double[] sumW = new double[binCount];
            int activeBins = 0;

            for (int b = 0; b < binCount; b++)
            {
                if (binMass[b] <= 1e-12) continue;
                cx[activeBins] = (float)(binSumX[b] / binMass[b]);
                cy[activeBins] = (float)(binSumY[b] / binMass[b]);
                bm[activeBins] = (float)binMass[b];
                activeBins++;
            }
            if (activeBins == 0) return;

            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
            {
                if (Spent[k] != 0) continue;
                MaterialSpec sk = MaterialCatalog.Get(MatId[k]);
                if (sk.IsExplosive || (ProjAmmoType == AmmoType.HEAT && (sk.Kind == MaterialKind.Copper || IsShapedLiner[k] != 0))) continue;

                float mk = Mass[k];
                float pkx = X[k], pky = Y[k];
                for (int ab = 0; ab < activeBins; ab++)
                {
                    float rx = pkx - cx[ab];
                    float ry = pky - cy[ab];
                    float d2 = rx * rx + ry * ry;
                    if (d2 <= rEffSq)
                    {
                        float dist = (float)Math.Sqrt(d2);
                        sumW[ab] += mk * (1.0f - dist / rEff);
                    }
                }
            }

            float[] dvBase = new float[activeBins];
            bool anyValid = false;
            for (int ab = 0; ab < activeBins; ab++)
            {
                if (sumW[ab] <= 1e-8) continue;
                float expFrac = bm[ab] / Math.Max(1e-6f, _projExplosiveMass);
                float impulseTotal = _projCasingMass * _projGurneyVelMS * expFrac;
                dvBase[ab] = (float)(impulseTotal / sumW[ab]);
                anyValid = true;
            }
            if (!anyValid) return;

            float fwdWeight = (ProjAmmoType == AmmoType.APHE) ? 0.65f : 0.25f;
            float radWeight = (ProjAmmoType == AmmoType.APHE) ? 0.78f : 0.94f;

            for (int k = ProjStartIdx; k < ProjEndIdx; k++)
            {
                if (Spent[k] != 0) continue;
                MaterialSpec sk = MaterialCatalog.Get(MatId[k]);
                if (sk.IsExplosive || (ProjAmmoType == AmmoType.HEAT && (sk.Kind == MaterialKind.Copper || IsShapedLiner[k] != 0))) continue;

                float pkx = X[k], pky = Y[k];
                float accVx = 0f, accVy = 0f, maxFalloff = 0f;
                for (int ab = 0; ab < activeBins; ab++)
                {
                    if (dvBase[ab] <= 0f) continue;
                    float rx = pkx - cx[ab];
                    float ry = pky - cy[ab];
                    float d2 = rx * rx + ry * ry;
                    if (d2 > rEffSq) continue;
                    float dist = (float)Math.Sqrt(d2);
                    float falloff = Math.Max(0f, 1.0f - dist / rEff);
                    if (falloff > maxFalloff) maxFalloff = falloff;

                    float ux, uy;
                    if (dist > 1e-5f) { ux = rx / dist; uy = ry / dist; }
                    else { ux = -ProjAimDirY; uy = ProjAimDirX; }

                    float bx = ux * radWeight + ProjAimDirX * fwdWeight;
                    float by = uy * radWeight + ProjAimDirY * fwdWeight;
                    float bLen = (float)Math.Sqrt(bx * bx + by * by);
                    if (bLen > 1e-5f) { bx /= bLen; by /= bLen; }

                    float dv = Math.Min(1200f, dvBase[ab] * falloff);
                    accVx += bx * dv;
                    accVy += by * dv;
                }

                if (maxFalloff > 0f)
                {
                    VX[k] += accVx;
                    VY[k] += accVy;
                    IsActive[k] = 1;
                    float fragHeatK = Math.Min(sk.MeltingPointK * 0.85f, 880f + 950f * maxFalloff);
                    if (TempK[k] < fragHeatK) TempK[k] = TempK[k] + (fragHeatK - TempK[k]) * 0.55f;
                }
            }
        }

        private void DepositGasCell(int gx, int gy, float amount, float velX, float velY)
        {
            if (amount <= 0f) return;
            _gasHasEnergy = true;
            int idx = gy * GasW + gx;
            float oldE = GasEnergy[idx];
            float newE = oldE + amount;
            if (newE > 1e-6f)
            {
                GasVX[idx] = (GasVX[idx] * oldE + velX * amount) / newE;
                GasVY[idx] = (GasVY[idx] * oldE + velY * amount) / newE;
            }
            GasEnergy[idx] = newE;

            int minX = Math.Max(0, gx - 2), maxX = Math.Min(GasW - 1, gx + 2);
            int minY = Math.Max(0, gy - 2), maxY = Math.Min(GasH - 1, gy + 2);
            if (GasMaxGx < GasMinGx)
            {
                GasMinGx = minX; GasMaxGx = maxX;
                GasMinGy = minY; GasMaxGy = maxY;
            }
            else
            {
                if (minX < GasMinGx) GasMinGx = minX;
                if (maxX > GasMaxGx) GasMaxGx = maxX;
                if (minY < GasMinGy) GasMinGy = minY;
                if (maxY > GasMaxGy) GasMaxGy = maxY;
            }
        }

        private void StepGasGrid(float dt)
        {
            int w = GasW;
            int h = GasH;
            if (GasMaxGx < GasMinGx || GasMaxGy < GasMinGy)
            {
                _gasHasEnergy = false;
                _gasWorkStepInt = 0;
                return;
            }

            float invCellVol = 1.0f / Math.Max(1e-12f, GasCellVolume);

            int gx0 = Math.Max(0, GasMinGx - 2);
            int gx1 = Math.Min(w - 1, GasMaxGx + 2);
            int gy0 = Math.Max(0, GasMinGy - 2);
            int gy1 = Math.Min(h - 1, GasMaxGy + 2);

            if (_gasWorkStepInt > 0)
            {
                double totalE = 0.0;
                for (int y = gy0; y <= gy1; y++)
                {
                    int row = y * w;
                    for (int x = gx0; x <= gx1; x++) totalE += GasEnergy[row + x];
                }
                if (totalE > 1e-6)
                {
                    float keep = (float)Math.Max(0.25, 1.0 - (_gasWorkStepInt * 0.001) / totalE);
                    if (keep < 0.9999f)
                    {
                        for (int y = gy0; y <= gy1; y++)
                        {
                            int row = y * w;
                            for (int x = gx0; x <= gx1; x++) GasEnergy[row + x] *= keep;
                        }
                    }
                }
                _gasWorkStepInt = 0;
            }

            float peakE = 0f;
            float maxAdvSpd = 0f;
            for (int y = gy0; y <= gy1; y++)
            {
                int row = y * w;
                for (int x = gx0; x <= gx1; x++)
                {
                    int idx = row + x;
                    float e = GasEnergy[idx];
                    if (e > 0f)
                    {
                        if (e > peakE) peakE = e;
                        float spd = Math.Abs(GasVX[idx]) + Math.Abs(GasVY[idx]);
                        if (spd > maxAdvSpd) maxAdvSpd = spd;
                    }
                }
            }
            float peakP = peakE * invCellVol;
            float spreadSpeed = peakP > 3.0e8f
                ? Math.Min(2600f, 850f + 750f * (float)Math.Sqrt(Math.Min(1.0e10f, peakP) / 1.0e10f))
                : 850f;

            float totalCfl = (spreadSpeed + maxAdvSpd) * dt / GasCell;
            int subSteps = Math.Max(1, Math.Min(8, (int)Math.Ceiling(totalCfl / 0.25f)));
            float uDiff = Math.Min(0.14f, (spreadSpeed * dt / GasCell) / subSteps);
            float subDt = dt / subSteps;
            float invGasCell = 1.0f / GasCell;
            float cutE = 30000.0f * GasCellVolume; // 30 kPa tight clean cutoff
            float velDrag = (float)Math.Exp(-subDt * 210.0);

            for (int sub = 0; sub < subSteps; sub++)
            {
                for (int y = gy0; y <= gy1; y++)
                {
                    int row = y * w;
                    for (int x = gx0; x <= gx1; x++)
                    {
                        int idx = row + x;
                        GasEnergyNext[idx] = 0f;
                        GasVXNext[idx] = 0f;
                        GasVYNext[idx] = 0f;
                    }
                }

                for (int y = gy0; y <= gy1; y++)
                {
                    int row = y * w;
                    for (int x = gx0; x <= gx1; x++)
                    {
                        int idx = row + x;
                        float e = GasEnergy[idx];
                        if (e <= 0f) continue;

                        float vx = GasVX[idx] * velDrag;
                        float vy = GasVY[idx] * velDrag;

                        // Upwind momentum advection so flame follows projectile & shrapnel cone!
                        float ax = vx * subDt * invGasCell;
                        float ay = vy * subDt * invGasCell;
                        float absAx = Math.Abs(ax);
                        float absAy = Math.Abs(ay);
                        float advSum = absAx + absAy;
                        if (advSum > 0.48f)
                        {
                            float s = 0.48f / advSum;
                            ax *= s; ay *= s;
                            absAx *= s; absAy *= s;
                        }

                        float flowDiff = e * uDiff * 0.25f;
                        float stayE = e;
                        int openNbr = 0;

                        if (ax > 0f)
                        {
                            float mv = e * absAx;
                            if (x + 1 < w && GasBlocked[idx + 1] < 3) { GasEnergyNext[idx + 1] += mv; GasVXNext[idx + 1] += mv * vx; GasVYNext[idx + 1] += mv * vy; stayE -= mv; }
                            else vx *= -0.15f;
                        }
                        else if (ax < 0f)
                        {
                            float mv = e * absAx;
                            if (x > 0 && GasBlocked[idx - 1] < 3) { GasEnergyNext[idx - 1] += mv; GasVXNext[idx - 1] += mv * vx; GasVYNext[idx - 1] += mv * vy; stayE -= mv; }
                            else vx *= -0.15f;
                        }

                        if (ay > 0f)
                        {
                            float mv = e * absAy;
                            if (y + 1 < h && GasBlocked[idx + w] < 3) { GasEnergyNext[idx + w] += mv; GasVXNext[idx + w] += mv * vx; GasVYNext[idx + w] += mv * vy; stayE -= mv; }
                            else vy *= -0.15f;
                        }
                        else if (ay < 0f)
                        {
                            float mv = e * absAy;
                            if (y > 0 && GasBlocked[idx - w] < 3) { GasEnergyNext[idx - w] += mv; GasVXNext[idx - w] += mv * vx; GasVYNext[idx - w] += mv * vy; stayE -= mv; }
                            else vy *= -0.15f;
                        }

                        if (stayE < 0f) stayE = 0f;

                        // Isotropic pressure spread into open neighbors
                        if (x > 0 && GasBlocked[idx - 1] < 3) { float dE = Math.Min(stayE, flowDiff); GasEnergyNext[idx - 1] += dE; GasVXNext[idx - 1] += dE * (vx - 180f); GasVYNext[idx - 1] += dE * vy; stayE -= dE; openNbr++; }
                        else if (x == 0) { stayE = Math.Max(0f, stayE - flowDiff); openNbr++; }

                        if (x + 1 < w && GasBlocked[idx + 1] < 3) { float dE = Math.Min(stayE, flowDiff); GasEnergyNext[idx + 1] += dE; GasVXNext[idx + 1] += dE * (vx + 180f); GasVYNext[idx + 1] += dE * vy; stayE -= dE; openNbr++; }
                        else if (x + 1 == w) { stayE = Math.Max(0f, stayE - flowDiff); openNbr++; }

                        if (y > 0 && GasBlocked[idx - w] < 3) { float dE = Math.Min(stayE, flowDiff); GasEnergyNext[idx - w] += dE; GasVXNext[idx - w] += dE * vx; GasVYNext[idx - w] += dE * (vy - 180f); stayE -= dE; openNbr++; }
                        else if (y == 0) { stayE = Math.Max(0f, stayE - flowDiff); openNbr++; }

                        if (y + 1 < h && GasBlocked[idx + w] < 3) { float dE = Math.Min(stayE, flowDiff); GasEnergyNext[idx + w] += dE; GasVXNext[idx + w] += dE * vx; GasVYNext[idx + w] += dE * (vy + 180f); stayE -= dE; openNbr++; }
                        else if (y + 1 == h) { stayE = Math.Max(0f, stayE - flowDiff); openNbr++; }

                        // 3D out-of-plane gas relief scaled by characteristic charge radius R_charge ~ (ExplosiveMassKg)^(1/3)
                        // Prevents small/external charges (59g APHE, 260g ERA, 730g RPG-7) from acting as trapped 2D mines in narrow slots (openNbr == 0)
                        // while preserving massive 125 kg (Sturmtiger) and 6.25 kg (152mm HE) hull-breaching blast pressure!
                        float charR = ProjRealExplosiveKg > 0.001f
                            ? (float)Math.Pow(ProjRealExplosiveKg, 1.0 / 3.0)
                            : 0.64f; // ERA tile (~0.26 kg) default when KE rod triggers ERA
                        float invCharR = Math.Max(0.20f, Math.Min(2.20f, 1.0f / charR));
                        float pCell = stayE * invCellVol;
                        float ventFrac = openNbr * 0.25f;
                        float rate = (380.0f + 1900.0f * Math.Min(1.0f, pCell / 2.2e7f)) * Math.Min(1.6f, invCharR);
                        if (openNbr == 0 && pCell > 1.5e6f)
                        {
                            rate += 1600.0f * invCharR * Math.Min(1.0f, pCell / 1.8e7f);
                        }
                        if (openNbr > 0)
                        {
                            rate += 4800.0f * ventFrac * invCharR * Math.Min(1.0f, pCell / 2.5e7f);
                            if (pCell > 4.0e6f) rate += 7500.0f * ventFrac * invCharR;
                        }
                        stayE /= (1.0f + subDt * rate);

                        GasEnergyNext[idx] += stayE;
                        GasVXNext[idx] += stayE * vx;
                        GasVYNext[idx] += stayE * vy;
                    }
                }

                for (int y = gy0; y <= gy1; y++)
                {
                    int row = y * w;
                    for (int x = gx0; x <= gx1; x++)
                    {
                        int idx = row + x;
                        float nv = GasEnergyNext[idx];
                        if (nv < cutE)
                        {
                            GasEnergy[idx] = 0f;
                            GasVX[idx] = 0f;
                            GasVY[idx] = 0f;
                        }
                        else
                        {
                            GasEnergy[idx] = nv;
                            GasVX[idx] = GasVXNext[idx] / nv;
                            GasVY[idx] = GasVYNext[idx] / nv;
                        }
                    }
                }
            }

            int minX = w, maxX = -1, minY = h, maxY = -1;
            float maxE = 0f;
            for (int y = gy0; y <= gy1; y++)
            {
                int row = y * w;
                for (int x = gx0; x <= gx1; x++)
                {
                    float e = GasEnergy[row + x];
                    if (e >= cutE)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                        if (e > maxE) maxE = e;
                    }
                }
            }
            GasMinGx = minX;
            GasMaxGx = maxX;
            GasMinGy = minY;
            GasMaxGy = maxY;
            _gasHasEnergy = (maxE >= cutE);
        }

        public ProbeInfo ProbeAt(float worldX, float worldY)
        {
            ProbeInfo info = new ProbeInfo();
            float bestDistSq = (H * 2.5f) * (H * 2.5f);
            int bestIdx = -1;

            for (int i = 0; i < Count; i++)
            {
                if (Spent[i] != 0) continue;
                float dx = X[i] - worldX;
                float dy = Y[i] - worldY;
                float d2 = dx * dx + dy * dy;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
            {
                MaterialSpec spec = MaterialCatalog.Get(MatId[bestIdx]);
                info.Valid = true;
                info.MatId = MatId[bestIdx];
                info.MaterialName = spec.NameRu;
                info.TempC = TempK[bestIdx] - 273.15f;
                info.SpeedMS = (float)Math.Sqrt(VX[bestIdx] * VX[bestIdx] + VY[bestIdx] * VY[bestIdx]);
                info.Damage = Damage[bestIdx];
                info.IntactBonds = PBondCount[bestIdx];
                info.Tag = (BodyTag)Tag[bestIdx];
            }
            return info;
        }

        public SimTelemetry GatherTelemetry()
        {
            SimTelemetry tel = new SimTelemetry();
            tel.SimTimeUs = SimTimeS * 1000000.0;
            tel.TotalParticles = Count;
            tel.AwakeParticles = AwakeCount;
            tel.InitialBonds = InitialBonds;
            tel.BrokenBonds = BrokenBonds;
            tel.IntactBonds = Math.Max(0, InitialBonds - BrokenBonds);
            tel.InitialProjectileSpeedMS = ProjInitSpeedMS;
            tel.InitialKineticKJ = ProjInitKineticKJ;
            tel.Detonations = Detonations;
            tel.EraTriggered = EraTriggered;
            tel.AmmoCookoffTriggered = AmmoCookoffTriggered;
            tel.CrewHitTriggered = CrewHitTriggered;
            tel.FuelFireTriggered = FuelFireTriggered;

            float maxT = 293.15f;
            for (int i = 0; i < Count; i++)
            {
                if (TempK[i] > maxT) maxT = TempK[i];
            }
            tel.MaxTempC = maxT - 273.15f;

            float peakE = 0f;
            for (int i = 0; i < GasEnergy.Length; i++)
            {
                if (GasEnergy[i] > peakE) peakE = GasEnergy[i];
            }
            tel.PeakPressureMPa = (GasCellVolume > 1e-12f) ? (peakE / GasCellVolume / 1000000.0f) : 0f;

            if (ProjStartIdx >= 0 && ProjEndIdx > ProjStartIdx)
            {
                double sumV = 0;
                double sumKE = 0;
                int aliveProj = 0;
                for (int i = ProjStartIdx; i < ProjEndIdx; i++)
                {
                    if (Spent[i] != 0) continue;
                    float s2 = VX[i] * VX[i] + VY[i] * VY[i];
                    sumV += Math.Sqrt(s2);
                    sumKE += 0.5 * Mass[i] * s2;
                    aliveProj++;
                }
                tel.ProjectileSpeedMS = aliveProj > 0 ? (float)(sumV / aliveProj) : 0f;
                float eScale = (ProjRealMassKg > 0f && _projInitSimMassKg > 0f) ? (ProjRealMassKg / _projInitSimMassKg) : 1.0f;
                tel.ProjectileKineticKJ = (float)(sumKE / 1000.0) * eScale;
            }

            if (TargetFrontX < 900f && ProjMaxX > TargetFrontX)
            {
                tel.PenetrationDepthMm = (ProjMaxX - TargetFrontX) * 1000f;
            }

            tel.FuzeNameRu = ProjFuzeNameRu;
            tel.FuzeDelayS = Math.Max(0f, ProjFuzeDelayS);
            if (ProjAmmoType == AmmoType.APHE)
            {
                tel.FuzeArmed = _apheFuzeArmed;
                tel.FuzeRemainingS = _apheFuzeArmed ? Math.Max(0f, _apheFuzeTimerS) : Math.Max(0f, ProjFuzeDelayS);
                if (Detonations > 0 && (!_apheFuzeArmed || _apheFuzeTimerS <= 0f))
                    tel.FuzeStatusRu = string.Format("СРАБОТАЛ ({0})", string.IsNullOrEmpty(ProjFuzeNameRu) ? "Донный" : ProjFuzeNameRu);
                else if (_apheFuzeArmed && _apheFuzeTimerS > 0f)
                    tel.FuzeStatusRu = string.Format("ГОРИТ ЗАМЕДЛИТЕЛЬ: {0:F2} мс ({1:F5} с)", _apheFuzeTimerS * 1000f, _apheFuzeTimerS);
                else
                    tel.FuzeStatusRu = string.Format("Ждёт >{0:F0}мм RHA ({1:F2}мс={2:F5}с)", ProjArmorSensitivityMm, tel.FuzeDelayS * 1000f, tel.FuzeDelayS);
            }
            else if (ProjAmmoType == AmmoType.HE || ProjAmmoType == AmmoType.HESH || ProjAmmoType == AmmoType.HEAT)
            {
                tel.FuzeArmed = _heImpactTriggered;
                tel.FuzeRemainingS = _heImpactTriggered ? Math.Max(0f, _heFuzeTimerS) : Math.Max(0f, ProjFuzeDelayS);
                if (Detonations > 0 && (_heFuzeWaveStarted || _heFuzeTimerS <= 0f))
                    tel.FuzeStatusRu = string.Format("СРАБОТАЛ ({0})", string.IsNullOrEmpty(ProjFuzeNameRu) ? "Ударн." : ProjFuzeNameRu);
                else if (_heImpactTriggered && !_heFuzeWaveStarted && _heFuzeTimerS > 0f)
                    tel.FuzeStatusRu = string.Format("ЗАМЕДЛИТЕЛЬ: {0:F2} мс ({1:F5} с)", _heFuzeTimerS * 1000f, _heFuzeTimerS);
                else
                    tel.FuzeStatusRu = string.Format("Взведён ({0}: {1:F2}мс={2:F5}с)", string.IsNullOrEmpty(ProjFuzeNameRu) ? "Контактн." : ProjFuzeNameRu, tel.FuzeDelayS * 1000f, tel.FuzeDelayS);
            }
            else
            {
                tel.FuzeStatusRu = "Нет ВВ (кинетический)";
            }

            if (AmmoCookoffTriggered) tel.VerdictRu = "ПОДРЫВ БОЕУКЛАДКИ!";
            else if (FuelFireTriggered) tel.VerdictRu = "ПОЖАР ТОПЛИВА";
            else if (CrewHitTriggered) tel.VerdictRu = "ПОРАЖЕНИЕ ЭКИПАЖА";
            else if (EraTriggered) tel.VerdictRu = "СРАБОТАЛА ДЗ (ERA)";
            else if (BrokenBonds > 40) tel.VerdictRu = "РАЗРУШЕНИЕ БРОНИ";
            else if (BrokenBonds > 5) tel.VerdictRu = "УДАР / ДЕФОРМАЦИЯ";
            else tel.VerdictRu = "ГОТОВО К ПУСКУ";

            return tel;
        }

        private static int ClampCell(int v, int max)
        {
            if (v < 0) return 0;
            if (v >= max) return max - 1;
            return v;
        }
    }
}
