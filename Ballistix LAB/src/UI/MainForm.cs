using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using Armorsan.Physics;

namespace Armorsan.UI
{
    public enum AppScreen
    {
        MainMenu = 0,
        Simulation = 1,
        TargetEditor = 2,
        ProjectileEditor = 3,
        RenderMode = 4
    }

    public sealed class MainForm : Form
    {
        // Core Simulation State (strictly zero audio)
        private readonly ParticleWorld _world = new ParticleWorld();
        private readonly Timer _timer = new Timer();

        private int _selectedTargetIdx = 0;
        private bool _includeCrew = false;
        private bool _enableGravity = true;
        private PixelGridBlueprint _activeTargetBp;
        private ShellSpec _activeShell;
        private PixelGridBlueprint _projEditBp;

        private float _qualityFactor = 1.0f; // 0.72 low, 1.0 med, 1.25 high
        private double _speedMultiplier = 1.0;
        private const double BaseSimStepPerFrameS = 0.000012; // 12 us/frame at 1x
        private bool _updatingUi;
        private AppScreen _currentScreen = AppScreen.MainMenu;

        // Palette
        private static readonly Color BgVoid = Color.FromArgb(11, 14, 19);
        private static readonly Color BgPanel = Color.FromArgb(17, 22, 31);
        private static readonly Color BgCard = Color.FromArgb(24, 32, 45);
        private static readonly Color BorderCol = Color.FromArgb(48, 63, 86);
        private static readonly Color TextMain = Color.FromArgb(234, 240, 248);
        private static readonly Color TextMuted = Color.FromArgb(148, 166, 192);
        private static readonly Color AccentAmber = Color.FromArgb(232, 158, 42);
        private static readonly Color AccentCyan = Color.FromArgb(68, 164, 245);
        private static readonly Color AccentGreen = Color.FromArgb(52, 174, 102);

        // Containers
        private Panel _menuPanel;
        private Panel _workspacePanel;
        private Panel _topBar;
        private SimCanvas _simCanvas;
        private Panel _simSidebar;
        private PaintEditorControl _paintCanvas;
        private Panel _paintSidebar;
        private RenderModeControl _renderModeControl;

        // Top Bar Animated Controls
        private AnimatedButton _tabSim, _tabTargetEd, _tabProjEd, _tabRender;
        private AnimatedButton _btnPlayPause, _btnStep, _btnReset;
        private AnimatedButton _btnSpd5, _btnSpd1, _btnSpd02, _btnSpd004;
        private AnimatedButton _btnViewNorm, _btnViewHeat, _btnViewSpd, _btnViewDmg, _btnViewXray;
        private AnimatedButton _btnCrewTop, _btnGravTop, _btnGrid, _btnFitTop, _btnMenuTop;
        private Label _lblTopClock;
        private Panel _langPanel, _langCard;

        // Sim Sidebar Controls
        private PictureBox _picTargetPreview;
        private AnimatedButton _btnSideCrew, _btnSideGrav;
        private Label _lblTargetTitle, _lblTargetSpec;
        private ComboBox _cmbShellPreset;
        private Label _lblShellDesc, _lblTelemetry;
        private NumericUpDown _numVel, _numAng, _numCal, _numLen, _numFuze;

        // Paint Sidebar Controls
        private ComboBox _cmbPaintMat;
        private Label _lblPaintMatDesc;
        private NumericUpDown _numNib;
        private AnimatedButton _btnToolBrush, _btnToolLine, _btnToolRect, _btnToolEllipse, _btnToolBucket, _btnToolPick;
        private CheckBox _chkMirror, _chkGrid, _chkAnchorBottom;
        private Panel _moduleStampsPanel;

        public MainForm()
        {
            Text = "Ballistix LAB";
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min(1540, Math.Max(1180, (int)(wa.Width * 0.92)));
            int h = Math.Min(900, Math.Max(700, (int)(wa.Height * 0.90)));
            Size = new Size(w, h);
            MinimumSize = new Size(1160, 680);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            BackColor = BgVoid;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9.0f);
            KeyPreview = true;

            _selectedTargetIdx = 0;
            _activeTargetBp = SceneAssembler.AllTargets[0].BuildBlueprint(_includeCrew);
            _activeShell = ShellCatalog.GetClone(0);
            _activeShell.PosX = SceneAssembler.AllTargets[0].RecommendedShellX;
            _activeShell.PosY = SceneAssembler.AllTargets[0].RecommendedShellY;
            _activeShell.AngleDeg = SceneAssembler.AllTargets[0].RecommendedShellAngle;
            _projEditBp = BuildBlueprintFromShell(_activeShell);

            BuildMainMenu();
            BuildWorkspace();
            BuildLanguageScreen();
            SwitchScreen(AppScreen.MainMenu);
            if (_langPanel != null) { _langPanel.Visible = true; _langPanel.BringToFront(); CenterLanguageCard(); }
            SetupEmbeddedIntro();
            Shown += delegate
            {
                CenterLanguageCard();
                CenterMenuCard();
                StartEmbeddedIntro();
            };

            _timer.Interval = 16;
            _timer.Tick += OnSimTick;
            _timer.Start();
        }

        // =====================================================================
        // MAIN MENU
        // =====================================================================

        private Panel _menuCard;

        private void BuildLanguageScreen()
        {
            _langPanel = new Panel();
            _langPanel.Dock = DockStyle.Fill;
            _langPanel.BackColor = BgVoid;
            Controls.Add(_langPanel);

            _langCard = new Panel();
            _langCard.Size = new Size(520, 310);
            _langCard.BackColor = Color.FromArgb(16, 21, 30);
            _langCard.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen bp = new Pen(Color.FromArgb(52, 72, 102), 1.5f))
                {
                    pe.Graphics.DrawRectangle(bp, 0, 0, _langCard.Width - 1, _langCard.Height - 1);
                }
            };
            _langPanel.Controls.Add(_langCard);
            _langPanel.Layout += delegate { CenterLanguageCard(); };
            _langPanel.Resize += delegate { CenterLanguageCard(); };
            Resize += delegate { CenterLanguageCard(); };

            Label title = new Label();
            title.Text = "BALLISTIX LAB";
            title.Font = new Font("Segoe UI", 30f, FontStyle.Bold);
            title.ForeColor = AccentAmber;
            title.TextAlign = ContentAlignment.MiddleCenter;
            title.SetBounds(20, 22, 480, 52);
            _langCard.Controls.Add(title);

            Label prompt = new Label();
            prompt.Text = "Выберите язык интерфейса  •  Select Interface Language";
            prompt.Font = new Font("Segoe UI", 10.2f, FontStyle.Bold);
            prompt.ForeColor = TextMain;
            prompt.TextAlign = ContentAlignment.MiddleCenter;
            prompt.SetBounds(20, 84, 480, 32);
            _langCard.Controls.Add(prompt);

            AnimatedButton bRu = MakeMenuCardButton(
                "РУССКИЙ",
                "Русский интерфейс и названия техники",
                Color.FromArgb(26, 48, 78), AccentCyan,
                32, 136, 220, 92);
            bRu.Click += delegate { ChooseLanguage(AppLang.Ru); };
            _langCard.Controls.Add(bRu);

            AnimatedButton bEn = MakeMenuCardButton(
                "ENGLISH",
                "English UI & vehicle names",
                Color.FromArgb(34, 86, 56), AccentGreen,
                268, 136, 220, 92);
            bEn.Click += delegate { ChooseLanguage(AppLang.En); };
            _langCard.Controls.Add(bEn);

            Label note = new Label();
            note.Text = "Язык всегда можно переключить в главном меню  •  Can be changed in Main Menu";
            note.Font = new Font("Segoe UI", 8.2f);
            note.ForeColor = TextMuted;
            note.TextAlign = ContentAlignment.MiddleCenter;
            note.SetBounds(20, 248, 480, 34);
            _langCard.Controls.Add(note);

            CenterLanguageCard();
        }

        private void CenterLanguageCard()
        {
            if (_langPanel == null || _langCard == null) return;
            int pw = _langPanel.ClientSize.Width > 0 ? _langPanel.ClientSize.Width : ClientSize.Width;
            int ph = _langPanel.ClientSize.Height > 0 ? _langPanel.ClientSize.Height : ClientSize.Height;
            _langCard.Location = new Point(
                Math.Max(12, (pw - _langCard.Width) / 2),
                Math.Max(12, (ph - _langCard.Height) / 2));
        }

        private void ChooseLanguage(AppLang lang)
        {
            Loc.Lang = lang;
            if (_langPanel != null) _langPanel.Visible = false;
            ApplyLocalization();
            SwitchScreen(AppScreen.MainMenu);
        }

        private void ApplyLocalization()
        {
            PopulateMenuCard();
            if (_tabSim != null) _tabSim.Text = Loc.T("Полигон", "Range");
            if (_tabTargetEd != null) _tabTargetEd.Text = Loc.T("Цель", "Target");
            if (_tabProjEd != null) _tabProjEd.Text = Loc.T("Снаряд", "Shell");
            if (_tabRender != null) _tabRender.Text = Loc.T("Рендер 1M", "Render 1M");
            if (_btnStep != null) _btnStep.Text = Loc.T("Шаг", "Step");
            if (_btnReset != null) _btnReset.Text = Loc.T("Сброс", "Reset");
            if (_btnViewNorm != null) _btnViewNorm.Text = Loc.T("Обычн.", "Normal");
            if (_btnViewHeat != null) _btnViewHeat.Text = Loc.T("Тепло", "Heat");
            if (_btnViewSpd != null) _btnViewSpd.Text = Loc.T("Скор.", "Speed");
            if (_btnViewDmg != null) _btnViewDmg.Text = Loc.T("Повр.", "Dmg");
            if (_btnViewXray != null) _btnViewXray.Text = Loc.T("Рентген", "X-Ray");
            if (_btnCrewTop != null) _btnCrewTop.Text = Loc.T("Люди", "Crew");
            if (_btnGrid != null) _btnGrid.Text = Loc.T("Сетка", "Grid");
            if (_btnFitTop != null) _btnFitTop.Text = Loc.T("Вмест.", "Fit");
            if (_btnMenuTop != null) _btnMenuTop.Text = Loc.T("Меню", "Menu");

            int selShell = _cmbShellPreset != null ? _cmbShellPreset.SelectedIndex : 0;
            BuildSimSidebar();
            if (_cmbShellPreset != null && selShell >= 0 && selShell < _cmbShellPreset.Items.Count)
            {
                _updatingUi = true;
                _cmbShellPreset.SelectedIndex = selShell;
                _updatingUi = false;
            }
            BuildPaintSidebar();
            if (_renderModeControl != null) _renderModeControl.RefreshLocalization();
            RefreshTopButtons();
            UpdateTelemetryLabel();
            if (_simCanvas != null) _simCanvas.Invalidate();
        }

        private void BuildMainMenu()
        {
            _menuPanel = new Panel();
            _menuPanel.Dock = DockStyle.Fill;
            _menuPanel.BackColor = BgVoid;
            Controls.Add(_menuPanel);

            _menuCard = new Panel();
            _menuCard.Size = new Size(640, 646);
            _menuCard.BackColor = Color.FromArgb(16, 21, 30);
            _menuCard.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen bp = new Pen(Color.FromArgb(52, 72, 102), 1.5f))
                {
                    pe.Graphics.DrawRectangle(bp, 0, 0, _menuCard.Width - 1, _menuCard.Height - 1);
                }
            };
            _menuPanel.Controls.Add(_menuCard);

            _menuPanel.Layout += delegate { CenterMenuCard(); };
            _menuPanel.Resize += delegate { CenterMenuCard(); };
            Resize += delegate { CenterMenuCard(); };

            PopulateMenuCard();
            CenterMenuCard();
        }

        private void PopulateMenuCard()
        {
            _menuCard.Controls.Clear();

            Label title = new Label();
            title.Text = "BALLISTIX LAB";
            title.Font = new Font("Segoe UI", 34f, FontStyle.Bold);
            title.ForeColor = AccentAmber;
            title.TextAlign = ContentAlignment.MiddleCenter;
            title.SetBounds(20, 20, 600, 58);
            _menuCard.Controls.Add(title);

            AnimatedButton btnLang = MakeTopBtn(Loc.IsEn ? "Lang: EN" : "Язык: RU", 92, AccentCyan);
            btnLang.Location = new Point(526, 22);
            btnLang.Click += delegate
            {
                Loc.Lang = Loc.IsEn ? AppLang.Ru : AppLang.En;
                ApplyLocalization();
            };
            _menuCard.Controls.Add(btnLang);
            btnLang.BringToFront();

            Label sub = new Label();
            sub.Text = Loc.T(
                "Физическая 2D-песочница пробития брони на сплошных частицах\nМногослойная ДЗ, композиты, реалистичные танки в разрезе (~120 000 частиц)",
                "2D Continuum-Particle Armor Penetration & Ballistics Sandbox\nMulti-layer ERA, composites, realistic cutaway tanks (~120,000 particles)");
            sub.Font = new Font("Segoe UI", 9.0f);
            sub.ForeColor = Color.FromArgb(174, 190, 212);
            sub.TextAlign = ContentAlignment.MiddleCenter;
            sub.SetBounds(20, 82, 600, 44);
            _menuCard.Controls.Add(sub);

            AnimatedButton bSim = MakeMenuCardButton(
                Loc.T("ЗАПУСТИТЬ ПОЛИГОН", "LAUNCH FIRING RANGE"),
                Loc.T("Перейти на стрельбище (перетащите снаряд мышью, Пробел — огонь)", "Open firing range (drag shell with mouse, Space — fire)"),
                Color.FromArgb(34, 86, 56), AccentGreen,
                28, 138, 584, 72);
            bSim.Click += delegate
            {
                SwitchScreen(AppScreen.Simulation);
                RebuildScene(true);
            };
            _menuCard.Controls.Add(bSim);

            AnimatedButton bGallery = MakeMenuCardButton(
                Loc.T("ВЫБОР ТАНКА И БРОНЕПРЕГРАДЫ", "SELECT TANK & ARMOR TARGET"),
                Loc.T("23 цели: Т-72Б, Leopard 2A6, M1A2, ИС-2, Пантера, Т-34-76, БТР, ДОТ", "23 targets: T-72B, Leopard 2A6, M1A2, IS-2, Panther, T-34-76, APC, Bunker"),
                Color.FromArgb(26, 48, 78), AccentCyan,
                28, 222, 584, 66);
            bGallery.Click += delegate { OpenTargetPickerAndLaunch(true); };
            _menuCard.Controls.Add(bGallery);

            AnimatedButton bRender1M = MakeMenuCardButton(
                Loc.T("РЕЖИМ РЕНДЕРА — 1 000 000 ЧАСТИЦ", "RENDER MODE — 1,000,000 PARTICLES"),
                Loc.T("Только броня и снаряд крупным планом: оффлайн-генерация → видео", "Close-up armor & shell only: offline high-precision frame bake → video"),
                Color.FromArgb(44, 28, 68), Color.FromArgb(178, 118, 255),
                28, 300, 584, 68);
            bRender1M.Click += delegate { SwitchScreen(AppScreen.RenderMode); };
            _menuCard.Controls.Add(bRender1M);

            AnimatedButton bTargetEd = MakeMenuCardButton(
                Loc.T("КОНСТРУКТОР ЦЕЛЕЙ", "TARGET CONSTRUCTOR"),
                Loc.T("Редактор брони и модулей", "Armor & module blueprint editor"),
                BgCard, Color.FromArgb(95, 165, 235),
                28, 380, 284, 62);
            bTargetEd.Click += delegate { SwitchScreen(AppScreen.TargetEditor); };
            _menuCard.Controls.Add(bTargetEd);

            AnimatedButton bProjEd = MakeMenuCardButton(
                Loc.T("КОНСТРУКТОР СНАРЯДА", "SHELL CONSTRUCTOR"),
                Loc.T("Свой боеприпас и форма", "Custom projectile & shape"),
                BgCard, AccentAmber,
                328, 380, 284, 62);
            bProjEd.Click += delegate { SwitchScreen(AppScreen.ProjectileEditor); };
            _menuCard.Controls.Add(bProjEd);

            AnimatedButton bSettings = MakeMenuCardButton(
                Loc.T("КАЧЕСТВО И ЧАСТИЦЫ", "QUALITY & PARTICLES"),
                Loc.T("До ~138 000 частиц (Полигон)", "Up to ~138,000 particles (Range)"),
                BgCard, Color.FromArgb(130, 150, 180),
                28, 454, 284, 58);
            bSettings.Click += delegate { ShowSettingsDialog(); };
            _menuCard.Controls.Add(bSettings);

            AnimatedButton bExit = MakeMenuCardButton(
                Loc.T("ВЫХОД", "EXIT"),
                Loc.T("Закрыть приложение", "Close application"),
                Color.FromArgb(46, 24, 28), Color.FromArgb(220, 82, 82),
                328, 454, 284, 58);
            bExit.Click += delegate { Close(); };
            _menuCard.Controls.Add(bExit);

            Label foot = new Label();
            foot.Text = Loc.T(
                "ЛКМ — перетащить снаряд/вектор • ПКМ/Колесо — камера • Пробел — старт/пауза\nR — сбросить сцену • T — выбор танка • F1..F4 — режимы • Без звука",
                "LMB — drag shell/vector • RMB/Wheel — camera • Space — start/pause\nR — reset scene • T — pick tank • F1..F4 — modes • Silent");
            foot.Font = new Font("Segoe UI", 8.2f);
            foot.ForeColor = TextMuted;
            foot.TextAlign = ContentAlignment.MiddleCenter;
            foot.SetBounds(20, 528, 600, 68);
            _menuCard.Controls.Add(foot);
        }

        private void CenterMenuCard()
        {
            if (_menuPanel == null || _menuCard == null) return;
            int pw = _menuPanel.ClientSize.Width > 0 ? _menuPanel.ClientSize.Width : ClientSize.Width;
            int ph = _menuPanel.ClientSize.Height > 0 ? _menuPanel.ClientSize.Height : ClientSize.Height;
            _menuCard.Location = new Point(
                Math.Max(12, (pw - _menuCard.Width) / 2),
                Math.Max(12, (ph - _menuCard.Height) / 2));
        }

        private static AnimatedButton MakeMenuCardButton(string title, string subtitle, Color bg, Color accent, int x, int y, int w, int h)
        {
            AnimatedButton b = new AnimatedButton();
            b.Text = title;
            b.SubtitleText = subtitle;
            b.BaseColor = bg;
            b.AccentColor = accent;
            b.CornerRadius = 9;
            b.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            b.SetBounds(x, y, w, h);
            return b;
        }

        // =====================================================================
        // WORKSPACE
        // =====================================================================

        private void BuildWorkspace()
        {
            _workspacePanel = new Panel();
            _workspacePanel.Dock = DockStyle.Fill;
            _workspacePanel.BackColor = BgVoid;
            Controls.Add(_workspacePanel);

            // Top Command Toolbar
            _topBar = new Panel();
            _topBar.Dock = DockStyle.Top;
            _topBar.Height = 46;
            _topBar.BackColor = BgPanel;
            _topBar.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(BorderCol, 1f))
                {
                    pe.Graphics.DrawLine(p, 0, _topBar.Height - 1, _topBar.Width, _topBar.Height - 1);
                }
            };
            _workspacePanel.Controls.Add(_topBar);

            FlowLayoutPanel topFlow = new FlowLayoutPanel();
            topFlow.Dock = DockStyle.Fill;
            topFlow.FlowDirection = FlowDirection.LeftToRight;
            topFlow.WrapContents = false;
            topFlow.Padding = new Padding(8, 6, 8, 5);
            topFlow.BackColor = Color.Transparent;
            _topBar.Controls.Add(topFlow);

            _tabSim = MakeTopBtn("Полигон", 78, Color.FromArgb(48, 128, 214));
            _tabSim.Click += delegate { SwitchScreen(AppScreen.Simulation); };
            topFlow.Controls.Add(_tabSim);

            _tabTargetEd = MakeTopBtn("Цель", 56, Color.FromArgb(48, 128, 214));
            _tabTargetEd.Click += delegate { SwitchScreen(AppScreen.TargetEditor); };
            topFlow.Controls.Add(_tabTargetEd);

            _tabProjEd = MakeTopBtn("Снаряд", 70, AccentAmber);
            _tabProjEd.Click += delegate { SwitchScreen(AppScreen.ProjectileEditor); };
            topFlow.Controls.Add(_tabProjEd);

            _tabRender = MakeTopBtn("Рендер 1M", 96, Color.FromArgb(178, 118, 255));
            _tabRender.Click += delegate { SwitchScreen(AppScreen.RenderMode); };
            topFlow.Controls.Add(_tabRender);

            topFlow.Controls.Add(MakeTopSep());

            _btnPlayPause = MakeTopBtn("ОГОНЬ!", 78, AccentGreen);
            _btnPlayPause.BaseColor = Color.FromArgb(30, 82, 52);
            _btnPlayPause.Click += delegate { TogglePlayPause(); };
            topFlow.Controls.Add(_btnPlayPause);

            _btnStep = MakeTopBtn("Шаг", 48, AccentCyan);
            _btnStep.Click += delegate { StepOnce(); };
            topFlow.Controls.Add(_btnStep);

            _btnReset = MakeTopBtn("Сброс", 60, AccentAmber);
            _btnReset.Click += delegate { RebuildScene(false); };
            topFlow.Controls.Add(_btnReset);

            topFlow.Controls.Add(MakeTopSep());

            _btnSpd5 = MakeTopBtn("5x", 34, AccentCyan);
            _btnSpd5.Click += delegate { SetSpeed(5.0); };
            _btnSpd1 = MakeTopBtn("1x", 34, AccentCyan);
            _btnSpd1.Click += delegate { SetSpeed(1.0); };
            _btnSpd02 = MakeTopBtn("0.2x", 46, AccentCyan);
            _btnSpd02.Click += delegate { SetSpeed(0.20); };
            _btnSpd004 = MakeTopBtn("0.04x", 52, AccentCyan);
            _btnSpd004.Click += delegate { SetSpeed(0.04); };
            topFlow.Controls.Add(_btnSpd5);
            topFlow.Controls.Add(_btnSpd1);
            topFlow.Controls.Add(_btnSpd02);
            topFlow.Controls.Add(_btnSpd004);

            topFlow.Controls.Add(MakeTopSep());

            _btnViewNorm = MakeTopBtn("Обычн.", 74, AccentCyan);
            _btnViewNorm.Click += delegate { SetViewMode(SimViewMode.Normal); };
            _btnViewHeat = MakeTopBtn("Тепло", 60, AccentAmber);
            _btnViewHeat.Click += delegate { SetViewMode(SimViewMode.Heat); };
            _btnViewSpd = MakeTopBtn("Скор.", 58, Color.FromArgb(90, 210, 180));
            _btnViewSpd.Click += delegate { SetViewMode(SimViewMode.Speed); };
            _btnViewDmg = MakeTopBtn("Повр.", 62, Color.FromArgb(235, 95, 95));
            _btnViewDmg.Click += delegate { SetViewMode(SimViewMode.Damage); };
            _btnViewXray = MakeTopBtn("Рентген", 76, Color.FromArgb(160, 128, 250));
            _btnViewXray.Click += delegate { SetViewMode(SimViewMode.XRay); };
            topFlow.Controls.Add(_btnViewNorm);
            topFlow.Controls.Add(_btnViewHeat);
            topFlow.Controls.Add(_btnViewSpd);
            topFlow.Controls.Add(_btnViewDmg);
            topFlow.Controls.Add(_btnViewXray);

            topFlow.Controls.Add(MakeTopSep());

            _btnCrewTop = MakeTopBtn("Люди", 60, AccentGreen);
            _btnCrewTop.Click += delegate { ToggleCrew(); };
            topFlow.Controls.Add(_btnCrewTop);

            _btnGravTop = MakeTopBtn("9.8g", 52, AccentCyan);
            _btnGravTop.Click += delegate { ToggleGravity(); };
            topFlow.Controls.Add(_btnGravTop);

            _btnGrid = MakeTopBtn("Сетка", 58, AccentCyan);
            _btnGrid.IsSelected = true;
            _btnGrid.Click += delegate
            {
                _simCanvas.ShowGrid = !_simCanvas.ShowGrid;
                _paintCanvas.ShowGrid = _simCanvas.ShowGrid;
                _btnGrid.IsSelected = _simCanvas.ShowGrid;
                _simCanvas.Invalidate();
                _paintCanvas.Invalidate();
            };
            topFlow.Controls.Add(_btnGrid);

            _btnFitTop = MakeTopBtn(Loc.T("Вмест.", "Fit"), 64, AccentCyan);
            _btnFitTop.Click += delegate
            {
                if (_currentScreen == AppScreen.Simulation) _simCanvas.FitCameraToWorld();
                else _paintCanvas.FitView();
            };
            topFlow.Controls.Add(_btnFitTop);

            _btnMenuTop = MakeTopBtn(Loc.T("Меню", "Menu"), 62, Color.FromArgb(220, 100, 100));
            _btnMenuTop.Click += delegate { SwitchScreen(AppScreen.MainMenu); };
            topFlow.Controls.Add(_btnMenuTop);

            _lblTopClock = new Label();
            _lblTopClock.AutoSize = false;
            _lblTopClock.Size = new Size(164, 28);
            _lblTopClock.ForeColor = Color.FromArgb(145, 215, 255);
            _lblTopClock.Font = new Font("Consolas", 8.0f, FontStyle.Bold);
            _lblTopClock.TextAlign = ContentAlignment.MiddleRight;
            _lblTopClock.Margin = new Padding(4, 2, 0, 0);
            _lblTopClock.Text = "t=0 мкс | 0 ч.";
            topFlow.Controls.Add(_lblTopClock);

            // Right Sidebars (clean 348px width so Russian UI never cramps)
            _simSidebar = new Panel();
            _simSidebar.Dock = DockStyle.Right;
            _simSidebar.Width = 348;
            _simSidebar.BackColor = BgPanel;
            _simSidebar.AutoScroll = true;
            _workspacePanel.Controls.Add(_simSidebar);

            _paintSidebar = new Panel();
            _paintSidebar.Dock = DockStyle.Right;
            _paintSidebar.Width = 348;
            _paintSidebar.BackColor = BgPanel;
            _paintSidebar.AutoScroll = true;
            _workspacePanel.Controls.Add(_paintSidebar);

            // Simulation Canvas
            _simCanvas = new SimCanvas();
            _simCanvas.Dock = DockStyle.Fill;
            _simCanvas.World = _world;
            _simCanvas.ActiveShell = _activeShell;
            _simCanvas.OnShellEdited = delegate
            {
                if (_updatingUi) return;
                SyncShellFieldsFromActive();
                RebuildScene(false);
            };
            _workspacePanel.Controls.Add(_simCanvas);

            // Paint Editor Canvas
            _paintCanvas = new PaintEditorControl();
            _paintCanvas.Dock = DockStyle.Fill;
            _paintCanvas.OnMaterialPicked = delegate(MaterialKind mk) { SelectPaintMaterial(mk); };
            _workspacePanel.Controls.Add(_paintCanvas);

            // Offline 1M Macro Render Mode Control
            _renderModeControl = new RenderModeControl();
            _renderModeControl.Dock = DockStyle.Fill;
            _renderModeControl.Visible = false;
            _workspacePanel.Controls.Add(_renderModeControl);

            BuildSimSidebar();
            BuildPaintSidebar();

            // Z-order in WinForms: SendToBack = docks FIRST to outer edge; BringToFront = Fill remaining area
            _simCanvas.BringToFront();
            _paintCanvas.BringToFront();
            _simSidebar.SendToBack();
            _paintSidebar.SendToBack();
            _topBar.SendToBack();
        }

        private void BuildSimSidebar()
        {
            _simSidebar.Controls.Clear();
            int y = 10;

            AddHeader(_simSidebar, Loc.T("1. ТЕХНИКА И БРОНЕПРЕГРАДА", "1. VEHICLE & ARMOR TARGET"), ref y);

            // Interactive Thumbnail Box showing the live cutaway silhouette
            _picTargetPreview = new PictureBox();
            _picTargetPreview.SetBounds(12, y, 318, 94);
            _picTargetPreview.SizeMode = PictureBoxSizeMode.Zoom;
            _picTargetPreview.BackColor = Color.FromArgb(14, 19, 28);
            _picTargetPreview.BorderStyle = BorderStyle.FixedSingle;
            _picTargetPreview.Cursor = Cursors.Hand;
            _picTargetPreview.Click += delegate { OpenTargetPickerAndLaunch(false); };
            _simSidebar.Controls.Add(_picTargetPreview);
            y += 98;

            _lblTargetTitle = new Label();
            _lblTargetTitle.SetBounds(12, y, 318, 22);
            _lblTargetTitle.Font = new Font("Segoe UI", 9.6f, FontStyle.Bold);
            _lblTargetTitle.ForeColor = TextMain;
            _simSidebar.Controls.Add(_lblTargetTitle);
            y += 22;

            _lblTargetSpec = new Label();
            _lblTargetSpec.SetBounds(12, y, 318, 38);
            _lblTargetSpec.UseCompatibleTextRendering = true;
            _lblTargetSpec.Font = new Font("Segoe UI", 8.0f);
            _lblTargetSpec.ForeColor = Color.FromArgb(132, 188, 245);
            _simSidebar.Controls.Add(_lblTargetSpec);
            y += 40;

            AnimatedButton btnPickTarget = MakeSideAnimBtn(Loc.T("ВЫБРАТЬ ТАНК / ПРЕГРАДУ...", "SELECT TANK / TARGET..."), 12, y, 318, 34, Color.FromArgb(28, 56, 92), AccentCyan);
            btnPickTarget.Click += delegate { OpenTargetPickerAndLaunch(false); };
            _simSidebar.Controls.Add(btnPickTarget);
            y += 40;

            AnimatedButton btnEditTarget = MakeSideAnimBtn(Loc.T("Открыть текущую цель в редакторе", "Open current target in editor"), 12, y, 318, 28, BgCard, AccentCyan);
            btnEditTarget.Click += delegate { SwitchScreen(AppScreen.TargetEditor); };
            _simSidebar.Controls.Add(btnEditTarget);
            y += 34;

            _btnSideCrew = MakeSideAnimBtn(Loc.T("Экипаж: ВЫКЛ", "Crew: OFF"), 12, y, 155, 32, BgCard, AccentGreen);
            _btnSideCrew.Click += delegate { ToggleCrew(); };
            _simSidebar.Controls.Add(_btnSideCrew);

            _btnSideGrav = MakeSideAnimBtn(Loc.T("Грав.: 9.8 м/с²", "Grav.: 9.8 m/s²"), 175, y, 155, 32, Color.FromArgb(24, 52, 80), AccentCyan);
            _btnSideGrav.Click += delegate { ToggleGravity(); };
            _simSidebar.Controls.Add(_btnSideGrav);
            y += 40;

            AddHeader(_simSidebar, Loc.T("2. БОЕПРИПАС (перетащите мышью)", "2. PROJECTILE (drag with mouse)"), ref y);

            _cmbShellPreset = MakeCombo(318, y);
            _cmbShellPreset.Location = new Point(12, y);
            _cmbShellPreset.MaxDropDownItems = 18;
            _cmbShellPreset.DropDownHeight = 380;
            for (int i = 0; i < ShellCatalog.All.Count; i++)
            {
                _cmbShellPreset.Items.Add(Loc.ShellName(ShellCatalog.All[i]));
            }
            _cmbShellPreset.SelectedIndex = 0;
            _cmbShellPreset.SelectedIndexChanged += delegate
            {
                if (_updatingUi) return;
                int idx = _cmbShellPreset.SelectedIndex;
                if (idx >= 0 && idx < ShellCatalog.All.Count)
                {
                    float ang = _activeShell.AngleDeg;
                    _activeShell = ShellCatalog.GetClone(idx);
                    TargetPreset tp = (_selectedTargetIdx >= 0 && _selectedTargetIdx < SceneAssembler.AllTargets.Count)
                        ? SceneAssembler.AllTargets[_selectedTargetIdx]
                        : null;
                    if (tp != null)
                    {
                        _activeShell.PosX = tp.RecommendedShellX;
                        _activeShell.PosY = tp.RecommendedShellY;
                        _activeShell.AngleDeg = tp.RecommendedShellAngle;
                    }
                    else
                    {
                        _activeShell.AngleDeg = ang;
                    }
                    SceneAssembler.EnsureShellClearance(_activeTargetBp, tp, _activeShell);
                    _projEditBp = BuildBlueprintFromShell(_activeShell);
                    _simCanvas.ActiveShell = _activeShell;
                    SyncShellFieldsFromActive();
                    RebuildScene(true);
                }
            };
            _simSidebar.Controls.Add(_cmbShellPreset);
            y += 28;

            _lblShellDesc = new Label();
            _lblShellDesc.SetBounds(12, y, 318, 128);
            _lblShellDesc.BackColor = Color.FromArgb(14, 19, 27);
            _lblShellDesc.ForeColor = Color.FromArgb(175, 210, 242);
            _lblShellDesc.Font = new Font("Segoe UI", 7.8f);
            _lblShellDesc.Padding = new Padding(6, 5, 6, 5);
            _lblShellDesc.BorderStyle = BorderStyle.FixedSingle;
            _lblShellDesc.UseCompatibleTextRendering = true;
            _simSidebar.Controls.Add(_lblShellDesc);
            y += 134;

            _numVel = AddNumericRow(_simSidebar, Loc.T("Скорость (м/с):", "Velocity (m/s):"), 100, 4500, 25, 0, ref y);
            _numAng = AddNumericRow(_simSidebar, Loc.T("Угол атаки (°):", "Impact angle (deg):"), -75, 75, 1, 1, ref y);
            _numCal = AddNumericRow(_simSidebar, Loc.T("Калибр (мм):", "Caliber (mm):"), 5, 900, 2, 0, ref y);
            _numLen = AddNumericRow(_simSidebar, Loc.T("Длина снаряда (мм):", "Shell length (mm):"), 10, 4000, 10, 0, ref y);
            _numFuze = AddNumericRow(_simSidebar, Loc.T("Взрыватель (мс):", "Fuze delay (ms):"), 0, 100, 0.05m, 2, ref y);

            Label lblFuzeSec = new Label();
            lblFuzeSec.Name = "_lblFuzeSec";
            lblFuzeSec.SetBounds(12, y - 4, 318, 18);
            lblFuzeSec.ForeColor = AccentAmber;
            lblFuzeSec.Font = new Font("Consolas", 7.8f);
            lblFuzeSec.UseCompatibleTextRendering = true;
            _simSidebar.Controls.Add(lblFuzeSec);
            y += 18;

            EventHandler syncFromUi = delegate
            {
                _activeShell.VelocityMS = (float)_numVel.Value;
                _activeShell.AngleDeg = (float)_numAng.Value;
                _activeShell.CaliberMm = (float)_numCal.Value;
                _activeShell.LengthMm = (float)_numLen.Value;
                _activeShell.FuzeDelayMs = (float)_numFuze.Value;
                if (_activeShell.Type == AmmoType.APHE || _activeShell.Type == AmmoType.HE ||
                    _activeShell.Type == AmmoType.HESH || _activeShell.Type == AmmoType.HEAT || _activeShell.HasExplosiveCore)
                {
                    float fMs = (float)_numFuze.Value;
                    lblFuzeSec.Text = fMs <= 0.001f
                        ? string.Format("= 0.00000 с (Мгнов.) | {0}", _activeShell.FuzeNameRu ?? "Взрыватель")
                        : string.Format("= {0:F5} с | {1}", fMs * 0.001f, _activeShell.FuzeNameRu ?? "Замедлитель");
                }
                else
                {
                    lblFuzeSec.Text = Loc.T("Кинетический (без ВВ и взрывателя)", "Kinetic (no HE or fuze)");
                }
            };

            EventHandler shellChanged = delegate
            {
                if (_updatingUi) return;
                syncFromUi(null, EventArgs.Empty);
                if (!_simCanvas.HasStarted) RebuildScene(false);
            };
            _numVel.ValueChanged += shellChanged;
            _numAng.ValueChanged += shellChanged;
            _numCal.ValueChanged += shellChanged;
            _numLen.ValueChanged += shellChanged;
            _numFuze.ValueChanged += shellChanged;

            AnimatedButton bApply = MakeSideAnimBtn(Loc.T("Применить", "Apply"), 12, y, 154, 30, Color.FromArgb(30, 56, 86), AccentCyan);
            bApply.Click += delegate
            {
                syncFromUi(null, EventArgs.Empty);
                RebuildScene(false);
            };
            _simSidebar.Controls.Add(bApply);

            AnimatedButton bEdS = MakeSideAnimBtn(Loc.T("Свой снаряд", "Custom shell"), 174, y, 156, 30, BgCard, AccentAmber);
            bEdS.Click += delegate { SwitchScreen(AppScreen.ProjectileEditor); };
            _simSidebar.Controls.Add(bEdS);
            y += 38;

            AddHeader(_simSidebar, Loc.T("3. ТЕЛЕМЕТРИЯ И МОДУЛИ", "3. TELEMETRY & MODULES"), ref y);

            _lblTelemetry = new Label();
            _lblTelemetry.SetBounds(12, y, 318, 232);
            _lblTelemetry.BackColor = Color.FromArgb(14, 19, 27);
            _lblTelemetry.ForeColor = TextMain;
            _lblTelemetry.Font = new Font("Consolas", 8.4f);
            _lblTelemetry.Padding = new Padding(9);
            _lblTelemetry.BorderStyle = BorderStyle.FixedSingle;
            _simSidebar.Controls.Add(_lblTelemetry);

            UpdateTargetPreviewCard();
            SyncShellFieldsFromActive();
        }

        private void BuildPaintSidebar()
        {
            _paintSidebar.Controls.Clear();
            int y = 10;

            AddHeader(_paintSidebar, Loc.T("МАТЕРИАЛ И КИСТЬ", "MATERIAL & BRUSH"), ref y);

            _cmbPaintMat = MakeCombo(318, y);
            _cmbPaintMat.Location = new Point(12, y);
            IList<MaterialSpec> mats = MaterialCatalog.Editable;
            _cmbPaintMat.Items.Add(Loc.MaterialName(MaterialCatalog.Get(MaterialKind.Empty)));
            for (int i = 0; i < mats.Count; i++)
            {
                _cmbPaintMat.Items.Add(Loc.MaterialName(mats[i]));
            }
            _cmbPaintMat.SelectedIndex = 1;
            _cmbPaintMat.SelectedIndexChanged += delegate
            {
                int i = _cmbPaintMat.SelectedIndex;
                MaterialSpec ms = i == 0
                    ? MaterialCatalog.Get(MaterialKind.Empty)
                    : (i - 1 < MaterialCatalog.Editable.Count ? MaterialCatalog.Editable[i - 1] : null);
                if (ms != null)
                {
                    _paintCanvas.ActiveMaterial = ms.Kind;
                    _lblPaintMatDesc.Text = ms.Kind == MaterialKind.Empty
                        ? Loc.T("Ластик (удаляет частицы)", "Eraser (removes particles)")
                        : string.Format(Loc.T("{0:F0} кг/м³ | Предел: {1:F0} МПа\n{2}", "{0:F0} kg/m³ | Yield: {1:F0} MPa\n{2}"),
                            ms.Density, ms.YieldStressMPa, Loc.MaterialDesc(ms));
                }
            };
            _paintSidebar.Controls.Add(_cmbPaintMat);
            y += 28;

            _lblPaintMatDesc = MakeMutedLabel(_paintSidebar, "", 318, 36, ref y);
            _lblPaintMatDesc.Location = new Point(12, _lblPaintMatDesc.Location.Y);

            _numNib = AddNumericRow(_paintSidebar, Loc.T("Размер кисти (яч.):", "Brush size (cells):"), 1, 20, 1, 0, ref y);
            _numNib.Value = 4;
            _numNib.ValueChanged += delegate { _paintCanvas.NibSize = (int)_numNib.Value; };

            AddHeader(_paintSidebar, Loc.T("ИНСТРУМЕНТЫ РИСОВАНИЯ", "DRAWING TOOLS"), ref y);

            _btnToolBrush = MakeSideAnimBtn(Loc.T("Кисть", "Brush"), 12, y, 102, 28, BgCard, AccentCyan);
            _btnToolLine = MakeSideAnimBtn(Loc.T("Линия", "Line"), 120, y, 102, 28, BgCard, AccentCyan);
            _btnToolRect = MakeSideAnimBtn(Loc.T("Прямоуг.", "Rect"), 228, y, 102, 28, BgCard, AccentCyan);
            y += 32;
            _btnToolEllipse = MakeSideAnimBtn(Loc.T("Овал/Круг", "Ellipse"), 12, y, 102, 28, BgCard, AccentCyan);
            _btnToolBucket = MakeSideAnimBtn(Loc.T("Заливка", "Fill"), 120, y, 102, 28, BgCard, AccentCyan);
            _btnToolPick = MakeSideAnimBtn(Loc.T("Пипетка", "Picker"), 228, y, 102, 28, BgCard, AccentCyan);
            y += 36;

            _btnToolBrush.Click += delegate { SetPaintTool(PaintTool.Brush); };
            _btnToolLine.Click += delegate { SetPaintTool(PaintTool.Line); };
            _btnToolRect.Click += delegate { SetPaintTool(PaintTool.Rect); };
            _btnToolEllipse.Click += delegate { SetPaintTool(PaintTool.Ellipse); };
            _btnToolBucket.Click += delegate { SetPaintTool(PaintTool.Bucket); };
            _btnToolPick.Click += delegate { SetPaintTool(PaintTool.Pick); };

            _paintSidebar.Controls.Add(_btnToolBrush);
            _paintSidebar.Controls.Add(_btnToolLine);
            _paintSidebar.Controls.Add(_btnToolRect);
            _paintSidebar.Controls.Add(_btnToolEllipse);
            _paintSidebar.Controls.Add(_btnToolBucket);
            _paintSidebar.Controls.Add(_btnToolPick);

            AnimatedButton bUndo = MakeSideAnimBtn(Loc.T("Откат (Ctrl+Z)", "Undo (Ctrl+Z)"), 12, y, 318, 28, BgCard, AccentAmber);
            bUndo.Click += delegate { _paintCanvas.Undo(); };
            _paintSidebar.Controls.Add(bUndo);
            y += 34;

            _chkMirror = new CheckBox { Text = Loc.T("Зеркально по X", "Mirror X"), ForeColor = TextMain, AutoSize = true, Location = new Point(14, y) };
            _chkMirror.CheckedChanged += delegate { _paintCanvas.MirrorX = _chkMirror.Checked; };
            _paintSidebar.Controls.Add(_chkMirror);

            _chkGrid = new CheckBox { Text = Loc.T("Сетка", "Grid"), Checked = true, ForeColor = TextMain, AutoSize = true, Location = new Point(156, y) };
            _chkGrid.CheckedChanged += delegate { _paintCanvas.ShowGrid = _chkGrid.Checked; _paintCanvas.Invalidate(); };
            _paintSidebar.Controls.Add(_chkGrid);
            y += 26;

            _chkAnchorBottom = new CheckBox { Text = Loc.T("Закрепить низ цели к земле", "Anchor bottom to ground"), Checked = true, ForeColor = TextMain, AutoSize = true, Location = new Point(14, y) };
            _chkAnchorBottom.CheckedChanged += delegate
            {
                if (_paintCanvas.Blueprint != null) _paintCanvas.Blueprint.AnchorBottom = _chkAnchorBottom.Checked;
            };
            _paintSidebar.Controls.Add(_chkAnchorBottom);
            y += 28;

            _moduleStampsPanel = new Panel();
            _moduleStampsPanel.Location = new Point(12, y);
            _moduleStampsPanel.Size = new Size(318, 128);
            _paintSidebar.Controls.Add(_moduleStampsPanel);

            int sy = 0;
            AddHeader(_moduleStampsPanel, Loc.T("БЫСТРЫЕ ШТАМПЫ И МОДУЛИ", "QUICK STAMPS & MODULES"), ref sy);
            _moduleStampsPanel.Controls[0].Location = new Point(0, 0);

            AnimatedButton msPlate = MakeSideAnimBtn(Loc.T("+ Плита 80 мм", "+ 80mm Plate"), 0, sy, 154, 28, BgCard, AccentCyan);
            msPlate.Click += delegate { StampRectInCenter(16, 44, MaterialKind.RhaSteel); };
            AnimatedButton msEra = MakeSideAnimBtn(Loc.T("+ Блок ДЗ", "+ ERA Block"), 162, sy, 154, 28, BgCard, AccentCyan);
            msEra.Click += delegate { StampEraCenter(); };
            sy += 32;

            AnimatedButton msAmmo = MakeSideAnimBtn(Loc.T("+ Боеукладка", "+ Ammo Rack"), 0, sy, 154, 28, BgCard, AccentAmber);
            msAmmo.Click += delegate { StampRectInCenter(24, 10, MaterialKind.ExplosiveCompB); };
            AnimatedButton msFuel = MakeSideAnimBtn(Loc.T("+ Топливный бак", "+ Fuel Tank"), 162, sy, 154, 28, BgCard, AccentAmber);
            msFuel.Click += delegate { StampRectInCenter(22, 18, MaterialKind.Diesel); };
            sy += 32;

            AnimatedButton msCrew = MakeSideAnimBtn(Loc.T("+ Экипаж", "+ Crew"), 0, sy, 154, 28, BgCard, AccentGreen);
            msCrew.Click += delegate { StampRectInCenter(12, 22, MaterialKind.CrewFlesh); };
            AnimatedButton msClear = MakeSideAnimBtn(Loc.T("Очистить холст", "Clear Canvas"), 162, sy, 154, 28, Color.FromArgb(48, 26, 30), Color.FromArgb(225, 85, 85));
            msClear.Click += delegate
            {
                if (_paintCanvas.Blueprint != null)
                {
                    _paintCanvas.PushUndo();
                    Array.Clear(_paintCanvas.Blueprint.Cells, 0, _paintCanvas.Blueprint.Cells.Length);
                    _paintCanvas.Invalidate();
                }
            };
            sy += 32;

            _moduleStampsPanel.Controls.Add(msPlate);
            _moduleStampsPanel.Controls.Add(msEra);
            _moduleStampsPanel.Controls.Add(msAmmo);
            _moduleStampsPanel.Controls.Add(msFuel);
            _moduleStampsPanel.Controls.Add(msCrew);
            _moduleStampsPanel.Controls.Add(msClear);

            y += 134;

            AnimatedButton bSave = MakeSideAnimBtn(Loc.T("Сохранить (.json)", "Save (.json)"), 12, y, 154, 28, BgCard, AccentCyan);
            bSave.Click += delegate { SaveCurrentBlueprint(); };
            AnimatedButton bLoad = MakeSideAnimBtn(Loc.T("Загрузить (.json)", "Load (.json)"), 176, y, 154, 28, BgCard, AccentCyan);
            bLoad.Click += delegate { LoadBlueprintFile(); };
            _paintSidebar.Controls.Add(bSave);
            _paintSidebar.Controls.Add(bLoad);
            y += 38;

            AnimatedButton bApplyTest = MakeSideAnimBtn(Loc.T("ПРИМЕНИТЬ НА ПОЛИГОН", "APPLY TO FIRING RANGE"), 12, y, 318, 40, Color.FromArgb(34, 92, 58), AccentGreen);
            bApplyTest.Font = new Font("Segoe UI", 9.6f, FontStyle.Bold);
            bApplyTest.Click += delegate { ApplyEditorAndTest(); };
            _paintSidebar.Controls.Add(bApplyTest);

            _cmbPaintMat.SelectedIndex = 1;
            SetPaintTool(PaintTool.Brush);
        }

        // =====================================================================
        // TARGET GALLERY SELECTION & SCENE CONTROL
        // =====================================================================

        private void OpenTargetPickerAndLaunch(bool switchToSimOnOk)
        {
            using (TargetPickerDialog dlg = new TargetPickerDialog(_selectedTargetIdx))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    SelectTargetPreset(dlg.SelectedIndex);
                    if (switchToSimOnOk || _currentScreen == AppScreen.MainMenu)
                    {
                        SwitchScreen(AppScreen.Simulation);
                    }
                    RebuildScene(true);
                }
            }
        }

        private void ToggleCrew()
        {
            _includeCrew = !_includeCrew;
            if (_selectedTargetIdx >= 0 && _selectedTargetIdx < SceneAssembler.AllTargets.Count)
            {
                _activeTargetBp = SceneAssembler.AllTargets[_selectedTargetIdx].BuildBlueprint(_includeCrew);
                UpdateTargetPreviewCard();
                RebuildScene(false);
            }
            else
            {
                RefreshTopButtons();
            }
        }

        private void ToggleGravity()
        {
            _enableGravity = !_enableGravity;
            _world.EnableGravity = _enableGravity;
            RefreshTopButtons();
            UpdateTelemetryLabel();
        }

        private void SelectTargetPreset(int idx)
        {
            if (idx < 0 || idx >= SceneAssembler.AllTargets.Count) return;
            _selectedTargetIdx = idx;
            TargetPreset tp = SceneAssembler.AllTargets[idx];
            _activeTargetBp = tp.BuildBlueprint(_includeCrew);
            _activeShell.PosX = tp.RecommendedShellX;
            _activeShell.PosY = tp.RecommendedShellY;
            _activeShell.AngleDeg = tp.RecommendedShellAngle;
            SceneAssembler.EnsureShellClearance(_activeTargetBp, tp, _activeShell);
            SyncShellFieldsFromActive();
            UpdateTargetPreviewCard();
        }

        private void UpdateTargetPreviewCard()
        {
            if (_selectedTargetIdx >= 0 && _selectedTargetIdx < SceneAssembler.AllTargets.Count)
            {
                TargetPreset tp = SceneAssembler.AllTargets[_selectedTargetIdx];
                _picTargetPreview.Image = _activeTargetBp != null
                    ? BlueprintPreviewRenderer.RenderThumbnail(_activeTargetBp, 318, 94)
                    : BlueprintPreviewRenderer.GetCachedPresetThumbnail(tp, 318, 94);
                _lblTargetTitle.Text = Loc.TargetName(tp);
                _lblTargetSpec.Text = Loc.TargetSummary(tp);
            }
            else if (_activeTargetBp != null)
            {
                _picTargetPreview.Image = BlueprintPreviewRenderer.RenderThumbnail(_activeTargetBp, 318, 94);
                _lblTargetTitle.Text = _activeTargetBp.NameRu;
                _lblTargetSpec.Text = Loc.T("Пользовательский чертёж", "Custom Blueprint");
            }
        }

        private void SwitchScreen(AppScreen scr)
        {
            if (_currentScreen == AppScreen.RenderMode && scr != AppScreen.RenderMode && _renderModeControl != null)
            {
                _renderModeControl.CancelActiveRender();
            }

            _currentScreen = scr;
            if (scr == AppScreen.MainMenu)
            {
                _menuPanel.Visible = true;
                _workspacePanel.Visible = false;
                _menuPanel.BringToFront();
                CenterMenuCard();
                return;
            }

            _menuPanel.Visible = false;
            _workspacePanel.Visible = true;
            _workspacePanel.BringToFront();

            _tabSim.IsSelected = (scr == AppScreen.Simulation);
            _tabTargetEd.IsSelected = (scr == AppScreen.TargetEditor);
            _tabProjEd.IsSelected = (scr == AppScreen.ProjectileEditor);
            _tabRender.IsSelected = (scr == AppScreen.RenderMode);

            if (scr == AppScreen.Simulation)
            {
                _renderModeControl.Visible = false;
                _simSidebar.Visible = true;
                _simCanvas.Visible = true;
                _paintSidebar.Visible = false;
                _paintCanvas.Visible = false;
                RebuildScene(true);
            }
            else if (scr == AppScreen.TargetEditor)
            {
                _renderModeControl.Visible = false;
                _simSidebar.Visible = false;
                _simCanvas.Visible = false;
                _paintSidebar.Visible = true;
                _paintCanvas.Visible = true;
                _paintCanvas.IsProjectileEditor = false;
                _moduleStampsPanel.Visible = true;
                _chkAnchorBottom.Visible = true;
                _chkAnchorBottom.Checked = _activeTargetBp.AnchorBottom;
                _paintCanvas.SetBlueprint(_activeTargetBp.Clone());
            }
            else if (scr == AppScreen.ProjectileEditor)
            {
                _renderModeControl.Visible = false;
                _simSidebar.Visible = false;
                _simCanvas.Visible = false;
                _paintSidebar.Visible = true;
                _paintCanvas.Visible = true;
                _paintCanvas.IsProjectileEditor = true;
                _moduleStampsPanel.Visible = false;
                _chkAnchorBottom.Visible = false;
                _paintCanvas.SetBlueprint(_projEditBp.Clone());
            }
            else if (scr == AppScreen.RenderMode)
            {
                _simSidebar.Visible = false;
                _simCanvas.Visible = false;
                _paintSidebar.Visible = false;
                _paintCanvas.Visible = false;
                _renderModeControl.Visible = true;
                _renderModeControl.BringToFront();
                _topBar.SendToBack();
                _lblTopClock.Text = Loc.T("~1 000 000 ч.", "~1,000,000 p.");
                if (_cmbShellPreset != null && _cmbShellPreset.SelectedIndex >= 0 && !_renderModeControl.IsRendering)
                {
                    _renderModeControl.SetInitialShell(_cmbShellPreset.SelectedIndex);
                }
            }

            RefreshTopButtons();
        }

        private void RebuildScene(bool fitCamera)
        {
            _simCanvas.HasStarted = false;
            _simCanvas.IsPaused = true;
            _simCanvas.ActiveShell = _activeShell;
            _world.EnableGravity = _enableGravity;
            SceneAssembler.AssembleScene(_world, _activeTargetBp, _activeShell, _qualityFactor);
            _world.EnableGravity = _enableGravity;
            if (fitCamera)
            {
                _simCanvas.FitCameraToWorld();
            }
            UpdateTelemetryLabel();
            RefreshTopButtons();
            _simCanvas.Invalidate();
        }

        private void TogglePlayPause()
        {
            if (_currentScreen != AppScreen.Simulation) SwitchScreen(AppScreen.Simulation);
            if (!_simCanvas.HasStarted)
            {
                _simCanvas.HasStarted = true;
                _simCanvas.IsPaused = false;
            }
            else
            {
                _simCanvas.IsPaused = !_simCanvas.IsPaused;
            }
            RefreshTopButtons();
        }

        private void StepOnce()
        {
            if (_currentScreen != AppScreen.Simulation) SwitchScreen(AppScreen.Simulation);
            _simCanvas.HasStarted = true;
            _simCanvas.IsPaused = true;
            _world.Step(BaseSimStepPerFrameS * _speedMultiplier);
            UpdateTelemetryLabel();
            RefreshTopButtons();
            _simCanvas.Invalidate();
        }

        private void SetSpeed(double spd)
        {
            _speedMultiplier = spd;
            RefreshTopButtons();
        }

        private void SetViewMode(SimViewMode mode)
        {
            _simCanvas.ViewMode = mode;
            RefreshTopButtons();
            _simCanvas.Invalidate();
        }

        private void RefreshTopButtons()
        {
            if (!_simCanvas.HasStarted)
            {
                _btnPlayPause.Text = Loc.T("ОГОНЬ!", "FIRE!");
                _btnPlayPause.BaseColor = Color.FromArgb(30, 82, 52);
                _btnPlayPause.AccentColor = AccentGreen;
            }
            else if (_simCanvas.IsPaused)
            {
                _btnPlayPause.Text = Loc.T("ПУСК", "PLAY");
                _btnPlayPause.BaseColor = Color.FromArgb(30, 68, 108);
                _btnPlayPause.AccentColor = AccentCyan;
            }
            else
            {
                _btnPlayPause.Text = Loc.T("ПАУЗА", "PAUSE");
                _btnPlayPause.BaseColor = Color.FromArgb(106, 68, 24);
                _btnPlayPause.AccentColor = AccentAmber;
            }

            _btnSpd5.IsSelected = Math.Abs(_speedMultiplier - 5.0) < 0.01;
            _btnSpd1.IsSelected = Math.Abs(_speedMultiplier - 1.0) < 0.01;
            _btnSpd02.IsSelected = Math.Abs(_speedMultiplier - 0.20) < 0.01;
            _btnSpd004.IsSelected = Math.Abs(_speedMultiplier - 0.04) < 0.01;

            _btnViewNorm.IsSelected = _simCanvas.ViewMode == SimViewMode.Normal;
            _btnViewHeat.IsSelected = _simCanvas.ViewMode == SimViewMode.Heat;
            _btnViewSpd.IsSelected = _simCanvas.ViewMode == SimViewMode.Speed;
            _btnViewDmg.IsSelected = _simCanvas.ViewMode == SimViewMode.Damage;
            _btnViewXray.IsSelected = _simCanvas.ViewMode == SimViewMode.XRay;

            _btnCrewTop.IsSelected = _includeCrew;
            _btnGravTop.IsSelected = _enableGravity;
            _btnGravTop.Text = _enableGravity ? "9.8g" : "0g";
            if (_btnSideCrew != null)
            {
                _btnSideCrew.IsSelected = _includeCrew;
                _btnSideCrew.Text = _includeCrew ? Loc.T("Экипаж: ВКЛ", "Crew: ON") : Loc.T("Экипаж: ВЫКЛ", "Crew: OFF");
                _btnSideCrew.SelectedBaseColor = Color.FromArgb(26, 76, 48);
            }
            if (_btnSideGrav != null)
            {
                _btnSideGrav.IsSelected = _enableGravity;
                _btnSideGrav.Text = _enableGravity ? Loc.T("Грав.: 9.8 м/с²", "Grav.: 9.8 m/s²") : Loc.T("Грав.: 0g (выкл)", "Grav.: 0g (OFF)");
                _btnSideGrav.SelectedBaseColor = Color.FromArgb(24, 58, 92);
            }

            _btnGrid.IsSelected = _simCanvas.ShowGrid;
        }

        private void OnSimTick(object sender, EventArgs e)
        {
            if (IsDisposed || _currentScreen != AppScreen.Simulation) return;
            if (!_simCanvas.IsPaused && _simCanvas.HasStarted)
            {
                _world.Step(BaseSimStepPerFrameS * _speedMultiplier);
                UpdateTelemetryLabel();
                _simCanvas.Invalidate();
            }
        }

        private void UpdateTelemetryLabel()
        {
            SimTelemetry tel = _world.GatherTelemetry();
            _lblTopClock.Text = string.Format(Loc.T("t={0:F0} мкс | {1} ч.", "t={0:F0} us | {1} p."), tel.SimTimeUs, tel.TotalParticles);

            string modules = "";
            if (tel.EraTriggered) modules += Loc.T("ДЗ: СРАБОТАЛА\n", "ERA: TRIGGERED\n");
            if (tel.AmmoCookoffTriggered) modules += Loc.T("БК: ДЕТОНАЦИЯ!\n", "AMMO: DETONATION!\n");
            if (tel.FuelFireTriggered) modules += Loc.T("Топливо: ПОЖАР!\n", "Fuel: FIRE!\n");
            if (tel.CrewHitTriggered) modules += Loc.T("Экипаж: ПОРАЖЁН\n", "Crew: HIT\n");
            if (modules == "") modules = Loc.T("Модули: не задеты\n", "Modules: intact\n");

            string fuzeLine = string.IsNullOrEmpty(tel.FuzeStatusRu)
                ? ""
                : string.Format(Loc.T("Взрыватель: {0}\n", "Fuze: {0}\n"), Loc.TranslateFuzeStatus(tel.FuzeStatusRu));

            _lblTelemetry.Text = string.Format(
                Loc.T("Статус: {0}\n{14}Скорость: {1:F0} → {2:F0} м/с\nЭнергия: {3:F0} → {4:F0} кДж\nПроникновение: {5:F1} мм\nЧастицы (акт): {6} ({7})\nРазрушено связей: {8}\nМакс. темп.: {9:F0} °C | {10:F1} МПа\nГравитация: {11} | Экипаж: {12}\n{13}",
                      "Status: {0}\n{14}Velocity: {1:F0} → {2:F0} m/s\nEnergy: {3:F0} → {4:F0} kJ\nPenetration: {5:F1} mm\nParticles (act): {6} ({7})\nBroken bonds: {8}\nMax temp: {9:F0} °C | {10:F1} MPa\nGravity: {11} | Crew: {12}\n{13}"),
                Loc.TranslateVerdict(tel.VerdictRu),
                tel.InitialProjectileSpeedMS, tel.ProjectileSpeedMS,
                tel.InitialKineticKJ, tel.ProjectileKineticKJ,
                tel.PenetrationDepthMm,
                tel.TotalParticles, tel.AwakeParticles,
                tel.BrokenBonds,
                tel.MaxTempC,
                tel.PeakPressureMPa,
                _enableGravity ? Loc.T("9.81 м/с²", "9.81 m/s²") : Loc.T("ВЫКЛ (0g)", "OFF (0g)"),
                _includeCrew ? Loc.T("ВКЛ", "ON") : Loc.T("ВЫКЛ", "OFF"),
                modules,
                fuzeLine);
        }

        private void SyncShellFieldsFromActive()
        {
            _updatingUi = true;
            _numVel.Value = ClampDec(_activeShell.VelocityMS, _numVel);
            _numAng.Value = ClampDec(_activeShell.AngleDeg, _numAng);
            _numCal.Value = ClampDec(_activeShell.CaliberMm, _numCal);
            _numLen.Value = ClampDec(_activeShell.LengthMm, _numLen);
            float effFuzeMs = _activeShell.GetEffectiveFuzeDelayS() * 1000f;
            bool hasFuze = (_activeShell.HasExplosiveCore || _activeShell.Type == AmmoType.APHE ||
                _activeShell.Type == AmmoType.HE || _activeShell.Type == AmmoType.HESH || _activeShell.Type == AmmoType.HEAT);
            _numFuze.Enabled = hasFuze;
            _numFuze.Value = ClampDec(effFuzeMs, _numFuze);

            string comp = Loc.ShellComp(_activeShell);
            string pen = !string.IsNullOrEmpty(_activeShell.PenetrationRhaRu) ? _activeShell.PenetrationRhaRu : Loc.T("расчётная", "computed");
            string fWork = Loc.IsEn ? "" : (!string.IsNullOrEmpty(_activeShell.FuzeHowItWorksRu) ? _activeShell.FuzeHowItWorksRu : "—");
            string fValTxt = hasFuze
                ? string.Format(Loc.T("{0:F2} мс ({1:F5} с, чувств. {2:F0} мм)", "{0:F2} ms ({1:F5} s, sens. {2:F0} mm)"), effFuzeMs, effFuzeMs * 0.001f, _activeShell.ArmorSensitivityMm)
                : Loc.T("нет (кинетический)", "none (kinetic)");
            _lblShellDesc.Text = string.Format(
                Loc.T("Состав: {0}\nПробитие (RHA): {1}\nВзрыватель ({2}): {3}\n{4}",
                      "Composition: {0}\nPenetration (RHA): {1}\nFuze ({2}): {3}\n{4}"),
                comp, pen, _activeShell.FuzeNameRu ?? "—", fValTxt, fWork);

            Control[] secArr = _simSidebar.Controls.Find("_lblFuzeSec", false);
            if (secArr != null && secArr.Length > 0 && secArr[0] is Label)
            {
                ((Label)secArr[0]).Text = !hasFuze
                    ? Loc.T("Кинетический (без ВВ и взрывателя)", "Kinetic (no HE or fuze)")
                    : (effFuzeMs <= 0.001f
                        ? string.Format(Loc.T("= 0.00000 с (Мгнов.) | {0}", "= 0.00000 s (Instant) | {0}"), _activeShell.FuzeNameRu ?? Loc.T("Взрыватель", "Fuze"))
                        : string.Format(Loc.T("= {0:F5} с | {1}", "= {0:F5} s | {1}"), effFuzeMs * 0.001f, _activeShell.FuzeNameRu ?? Loc.T("Замедлитель", "Delay")));
            }
            _updatingUi = false;
        }

        private PixelGridBlueprint BuildBlueprintFromShell(ShellSpec s)
        {
            float cellMm = Math.Max(s.LengthMm < 120f ? 1.5f : 3.5f, Math.Max(s.LengthMm / 108f, s.CaliberMm / 44f));
            int w = 130;
            int h = 56;
            PixelGridBlueprint bp = new PixelGridBlueprint(w, h, cellMm);
            bp.NameRu = s.NameRu;
            bp.AnchorBottom = false;

            float cellM = cellMm * 0.001f;
            float cx = w * cellM * 0.5f;
            float cy = h * cellM * 0.5f;
            float lenM = Math.Min(w * cellM * 0.85f, s.LengthMm * 0.001f);
            float calM = Math.Min(h * cellM * 0.85f, s.CaliberMm * 0.001f);
            bp.FillWorldRect(0, 0, cx, cy, lenM, calM, 0f, s.CoreMaterial);
            if (s.HasExplosiveCore)
            {
                bp.FillWorldRect(0, 0, cx - lenM * 0.1f, cy, lenM * 0.45f, calM * 0.5f, 0f, s.FillerMaterial);
            }
            return bp;
        }

        private void ApplyEditorAndTest()
        {
            if (_paintCanvas.Blueprint == null || _paintCanvas.Blueprint.CountNonEmptyCells() < 4)
            {
                MessageBox.Show(this, "Холст пустой — нарисуйте броню или снаряд (минимум 4 ячейки) перед запуском!", "Пустой чертёж", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_currentScreen == AppScreen.TargetEditor)
            {
                _selectedTargetIdx = -1;
                _activeTargetBp = _paintCanvas.Blueprint;
                UpdateTargetPreviewCard();
            }
            else if (_currentScreen == AppScreen.ProjectileEditor)
            {
                PixelGridBlueprint pbp = _paintCanvas.Blueprint;
                _activeShell.Type = AmmoType.Custom;
                _activeShell.CustomW = pbp.Width;
                _activeShell.CustomH = pbp.Height;
                _activeShell.CustomCellMm = pbp.CellSizeMm;
                _activeShell.CustomBaseLenMm = pbp.Width * pbp.CellSizeMm;
                _activeShell.CustomBaseCalMm = pbp.Height * pbp.CellSizeMm;
                _activeShell.LengthMm = _activeShell.CustomBaseLenMm;
                _activeShell.CaliberMm = _activeShell.CustomBaseCalMm;
                _activeShell.CustomCells = (byte[])pbp.Cells.Clone();
                bool hasExp = false;
                for (int i = 0; i < pbp.Cells.Length; i++)
                {
                    if (pbp.Cells[i] != 0 && MaterialCatalog.Get(pbp.Cells[i]).IsExplosive) { hasExp = true; break; }
                }
                _activeShell.HasExplosiveCore = hasExp;
                _activeShell.NameRu = pbp.NameRu;
                _activeShell.CompositionRu = "Пользовательская схема из редактора";
                _activeShell.PenetrationRhaRu = "расчётная (по материалам сетки)";
                _projEditBp = pbp;
                SyncShellFieldsFromActive();
            }
            SwitchScreen(AppScreen.Simulation);
            RebuildScene(true);
        }

        private void SetPaintTool(PaintTool tool)
        {
            _paintCanvas.ActiveTool = tool;
            _btnToolBrush.IsSelected = tool == PaintTool.Brush;
            _btnToolLine.IsSelected = tool == PaintTool.Line;
            _btnToolRect.IsSelected = tool == PaintTool.Rect;
            _btnToolEllipse.IsSelected = tool == PaintTool.Ellipse;
            _btnToolBucket.IsSelected = tool == PaintTool.Bucket;
            _btnToolPick.IsSelected = tool == PaintTool.Pick;
        }

        private void SelectPaintMaterial(MaterialKind mk)
        {
            if (mk == MaterialKind.Empty)
            {
                _cmbPaintMat.SelectedIndex = 0;
                return;
            }
            IList<MaterialSpec> all = MaterialCatalog.Editable;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Kind == mk)
                {
                    _cmbPaintMat.SelectedIndex = i + 1;
                    break;
                }
            }
        }

        private void StampRectInCenter(int cw, int ch, MaterialKind mk)
        {
            PixelGridBlueprint bp = _paintCanvas.Blueprint;
            if (bp == null) return;
            _paintCanvas.PushUndo();
            int cx = bp.Width / 2;
            int cy = bp.Height / 2;
            bp.FillRect(cx - cw / 2, cy - ch / 2, cx + cw / 2, cy + ch / 2, mk);
            _paintCanvas.Invalidate();
        }

        private void StampEraCenter()
        {
            PixelGridBlueprint bp = _paintCanvas.Blueprint;
            if (bp == null) return;
            _paintCanvas.PushUndo();
            int cx = bp.Width / 2;
            int cy = bp.Height / 2;
            bp.FillRect(cx - 5, cy - 12, cx - 3, cy + 12, MaterialKind.HighHardnessSteel);
            bp.FillRect(cx - 2, cy - 11, cx + 2, cy + 11, MaterialKind.EraExplosive);
            bp.FillRect(cx + 3, cy - 12, cx + 5, cy + 12, MaterialKind.HighHardnessSteel);
            _paintCanvas.Invalidate();
        }

        private void SaveCurrentBlueprint()
        {
            if (_paintCanvas.Blueprint == null) return;
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "Ballistix LAB Blueprint (*.json)|*.json";
                sfd.FileName = (_paintCanvas.Blueprint.NameRu ?? "blueprint") + ".json";
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    SceneAssembler.SaveBlueprintJson(sfd.FileName, _paintCanvas.Blueprint);
                }
            }
        }

        private void LoadBlueprintFile()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "Ballistix LAB Blueprint (*.json)|*.json";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        PixelGridBlueprint bp = SceneAssembler.LoadBlueprintJson(ofd.FileName);
                        _paintCanvas.SetBlueprint(bp);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, "Не удалось загрузить чертёж:\n" + ex.Message, "Ошибка файла", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
        }

        private void ShowSettingsDialog()
        {
            using (Form dlg = new Form())
            {
                dlg.Text = Loc.T("Настройки симуляции — Ballistix LAB", "Simulation Settings — Ballistix LAB");
                dlg.Size = new Size(440, 260);
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = BgPanel;
                dlg.ForeColor = TextMain;

                Label ql = new Label { Text = Loc.T("Детализация частиц (WakeGrid оптимизация):", "Particle resolution (WakeGrid optimization):"), Location = new Point(20, 20), Size = new Size(380, 22), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
                ComboBox qc = new ComboBox { Location = new Point(20, 48), Width = 380, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = BgCard, ForeColor = TextMain, Font = new Font("Segoe UI", 9.5f) };
                qc.Items.Add(Loc.T("Низкое (~85 000 частиц, максимум FPS)", "Low (~85,000 particles, max FPS)"));
                qc.Items.Add(Loc.T("Стандартное (~118 000 частиц, рекомендуемо)", "Standard (~118,000 particles, recommended)"));
                qc.Items.Add(Loc.T("Высокое (~138 000 частиц, ультра-реализм)", "High (~138,000 particles, ultra realism)"));
                qc.SelectedIndex = _qualityFactor < 0.85f ? 0 : (_qualityFactor > 1.10f ? 2 : 1);

                Label info = new Label
                {
                    Text = Loc.T(
                        "Многопоточный солвер (CPU WakeGrid) автоматически усыпляет нетронутую часть танка и рассчитывает до ~120 000–140 000 частиц в реальном времени.",
                        "Multi-threaded WakeGrid solver automatically sleeps intact hull regions and simulates up to ~120,000–140,000 particles in real time."),
                    Location = new Point(20, 92),
                    Size = new Size(380, 48),
                    ForeColor = TextMuted,
                    Font = new Font("Segoe UI", 8.5f)
                };

                AnimatedButton ok = new AnimatedButton
                {
                    Text = Loc.T("Применить и обновить", "Apply & Rebuild"),
                    Location = new Point(210, 158),
                    Size = new Size(190, 38),
                    BaseColor = Color.FromArgb(30, 82, 52),
                    AccentColor = AccentGreen
                };
                ok.Click += delegate
                {
                    _qualityFactor = qc.SelectedIndex == 0 ? 0.72f : (qc.SelectedIndex == 2 ? 1.25f : 1.0f);
                    dlg.Close();
                    if (_currentScreen == AppScreen.Simulation) RebuildScene(false);
                };

                AnimatedButton cancel = new AnimatedButton
                {
                    Text = Loc.T("Отмена", "Cancel"),
                    Location = new Point(20, 158),
                    Size = new Size(110, 38),
                    BaseColor = BgCard,
                    AccentColor = TextMuted
                };
                cancel.Click += delegate { dlg.Close(); };

                dlg.Controls.AddRange(new Control[] { ql, qc, info, cancel, ok });
                dlg.ShowDialog(this);
            }
        }

        private bool IsTypingInput()
        {
            Control ac = ActiveControl;
            return ac is TextBoxBase || ac is NumericUpDown || (ac != null && ac.Parent is NumericUpDown);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_langPanel != null && _langPanel.Visible)
            {
                if (keyData == Keys.Escape || keyData == Keys.Enter)
                {
                    ChooseLanguage(AppLang.Ru);
                    return true;
                }
                return base.ProcessCmdKey(ref msg, keyData);
            }
            if (keyData == Keys.Escape)
            {
                if (_currentScreen == AppScreen.MainMenu)
                {
                    SwitchScreen(AppScreen.Simulation);
                    RebuildScene(true);
                }
                else
                {
                    SwitchScreen(AppScreen.MainMenu);
                }
                return true;
            }
            if (keyData == Keys.F1) { SwitchScreen(AppScreen.Simulation); return true; }
            if (keyData == Keys.F2) { SwitchScreen(AppScreen.TargetEditor); return true; }
            if (keyData == Keys.F3) { SwitchScreen(AppScreen.ProjectileEditor); return true; }
            if (keyData == Keys.F4) { SwitchScreen(AppScreen.RenderMode); return true; }
            if (keyData == Keys.T && !IsTypingInput())
            {
                OpenTargetPickerAndLaunch(true);
                return true;
            }

            if (_currentScreen == AppScreen.RenderMode)
            {
                if (keyData == Keys.Space && !IsTypingInput())
                {
                    _renderModeControl.TogglePlayback();
                    return true;
                }
            }
            else if (_currentScreen == AppScreen.Simulation)
            {
                if (keyData == Keys.Space && !IsTypingInput())
                {
                    TogglePlayPause();
                    return true;
                }
                if (keyData == Keys.R && !IsTypingInput())
                {
                    RebuildScene(false);
                    return true;
                }
                if (keyData == Keys.C && !IsTypingInput())
                {
                    ToggleCrew();
                    return true;
                }
                if (keyData == Keys.G && !IsTypingInput())
                {
                    ToggleGravity();
                    return true;
                }
            }
            else if (_currentScreen == AppScreen.TargetEditor || _currentScreen == AppScreen.ProjectileEditor)
            {
                if (keyData == (Keys.Control | Keys.Z))
                {
                    _paintCanvas.Undo();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // =====================================================================
        // UI FACTORIES
        // =====================================================================

        private static AnimatedButton MakeTopBtn(string text, int w, Color accent)
        {
            AnimatedButton b = new AnimatedButton();
            b.Text = text;
            b.Size = new Size(w, 32);
            b.BaseColor = BgCard;
            b.AccentColor = accent;
            b.CornerRadius = 6;
            b.Font = new Font("Segoe UI", 8.0f, FontStyle.Bold);
            b.Margin = new Padding(1, 0, 1, 0);
            return b;
        }

        private Panel MakeTopSep()
        {
            Panel p = new Panel();
            p.Width = 1;
            p.Height = 24;
            p.BackColor = BorderCol;
            p.Margin = new Padding(4, 4, 4, 4);
            return p;
        }

        private static void AddHeader(Panel p, string title, ref int y)
        {
            Label l = new Label();
            l.Text = title;
            l.Location = new Point(12, y);
            l.Size = new Size(318, 20);
            l.ForeColor = AccentAmber;
            l.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            p.Controls.Add(l);
            y += 23;
        }

        private static Label MakeMutedLabel(Panel p, string text, int w, int h, ref int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(12, y);
            l.Size = new Size(w, h);
            l.ForeColor = TextMuted;
            l.Font = new Font("Segoe UI", 7.8f);
            p.Controls.Add(l);
            y += h + 4;
            return l;
        }

        private static ComboBox MakeCombo(int w, int y)
        {
            ComboBox c = new ComboBox();
            c.Location = new Point(12, y);
            c.Width = w;
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.BackColor = BgCard;
            c.ForeColor = TextMain;
            c.Font = new Font("Segoe UI", 8.8f);
            return c;
        }

        private static AnimatedButton MakeSideAnimBtn(string text, int x, int y, int w, int h, Color bg, Color accent)
        {
            AnimatedButton b = new AnimatedButton();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.BaseColor = bg;
            b.AccentColor = accent;
            b.CornerRadius = 6;
            b.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            return b;
        }

        private static NumericUpDown AddNumericRow(Panel p, string label, decimal min, decimal max, decimal inc, int dec, ref int y)
        {
            Label l = new Label();
            l.Text = label;
            l.Location = new Point(12, y + 3);
            l.Size = new Size(198, 20);
            l.ForeColor = TextMain;
            l.Font = new Font("Segoe UI", 8.6f);

            NumericUpDown n = new NumericUpDown();
            n.Location = new Point(218, y);
            n.Width = 112;
            n.Minimum = min;
            n.Maximum = max;
            n.Increment = inc;
            n.DecimalPlaces = dec;
            n.BackColor = BgCard;
            n.ForeColor = TextMain;
            n.BorderStyle = BorderStyle.FixedSingle;
            n.Font = new Font("Consolas", 9.0f);

            p.Controls.Add(l);
            p.Controls.Add(n);
            y += 28;
            return n;
        }

        private static decimal ClampDec(float val, NumericUpDown n)
        {
            decimal d = (decimal)val;
            if (d < n.Minimum) return n.Minimum;
            if (d > n.Maximum) return n.Maximum;
            return Math.Round(d, n.DecimalPlaces);
        }

        private ElementHost _introHost;
        private System.Windows.Controls.MediaElement _introMedia;
        private bool _introFinished;

        private void SetupEmbeddedIntro()
        {
            string introPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ballistix_intro.mp4");
            if (!File.Exists(introPath))
            {
                _introFinished = true;
                return;
            }
            try
            {
                _introMedia = new System.Windows.Controls.MediaElement
                {
                    LoadedBehavior = System.Windows.Controls.MediaState.Manual,
                    UnloadedBehavior = System.Windows.Controls.MediaState.Stop,
                    Stretch = System.Windows.Media.Stretch.Uniform,
                    Volume = 1.0,
                    Source = new Uri(introPath, UriKind.Absolute)
                };
                _introMedia.MediaEnded += (s, e) => FinishEmbeddedIntro();
                _introMedia.MediaFailed += (s, e) => FinishEmbeddedIntro();

                _introHost = new ElementHost
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.Black,
                    Child = _introMedia
                };
                Controls.Add(_introHost);
                _introHost.BringToFront();

                KeyDown += (s, e) =>
                {
                    if (!_introFinished && (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
                        FinishEmbeddedIntro();
                };
                _introHost.MouseDown += (s, e) => FinishEmbeddedIntro();
            }
            catch
            {
                _introFinished = true;
            }
        }

        private void StartEmbeddedIntro()
        {
            if (_introFinished || _introMedia == null) return;
            try
            {
                _introMedia.Play();
            }
            catch
            {
                FinishEmbeddedIntro();
            }
        }

        private void FinishEmbeddedIntro()
        {
            if (_introFinished) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(FinishEmbeddedIntro));
                return;
            }
            _introFinished = true;
            try
            {
                if (_introMedia != null)
                {
                    _introMedia.Stop();
                    _introMedia.Close();
                    _introMedia = null;
                }
                if (_introHost != null)
                {
                    Controls.Remove(_introHost);
                    _introHost.Dispose();
                    _introHost = null;
                }
            }
            catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            if (_renderModeControl != null) _renderModeControl.CancelActiveRender();
            base.OnFormClosed(e);
        }
    }
}
