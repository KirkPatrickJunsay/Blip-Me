using System.ComponentModel;
using BlipMe.App.ViewModels;
using Microsoft.Maui.Layouts;
using Microsoft.Maui.Storage;

namespace BlipMe.App.Views;

public partial class HomePage : ContentPage
{
    private const int StarCount = 30;
    private const int DebrisCount = 16;

    private readonly HomeViewModel _vm;
    private readonly Random _rng = new();
    private readonly List<View> _stars = new();
    private readonly List<BoxView> _debris = new();
    private readonly string[] _enemySprites = { "enemy.png", "enemy_2.png", "enemy_3.png", "enemy_4.png" };
    private Image? _ufo;
    private BoxView? _shootingStar;
    private Image? _ally;
    private Image? _ally2;
    private Image? _ally3;
    private Image? _allyLaser;
    private Image? _shieldDome;
    private readonly string[] _flameFrames = { "flame1.png", "flame2.png", "flame3.png", "flame4.png", "flame5.png", "flame6.png" };
    private Image? _boss;
    private BoxView? _bossHpBg;
    private BoxView? _bossHpFill;
    private Image? _powerup;
    private Image? _asteroid;
    private Image? _turret;
    private Image? _turretLaser;
    private readonly List<Image> _parts = new();
    private Image? _damage;
    private int _shipDamage;

    private CancellationTokenSource? _sceneCts;
    private double _sceneH = 460;    // updated from the scene's measured height
    private double _starMs = 9000;
    private bool _built;
    private bool _onboardingChecked;

    public HomePage(HomeViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        _vm.PropertyChanged += OnViewModelPropertyChanged;
        Scene.SizeChanged += (_, _) =>
        {
            if (Scene.Height > 0) _sceneH = Scene.Height;
            ShipGroup.TranslationY = ShipBaseY;
        };
    }

    // Ship sits in the lower part of the scene so the dogfight has the upper area to play in.
    private double ShipBaseY => _sceneH * 0.26;
    private double EnemyBaseY => -_sceneH * 0.24;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_vm.StartCommand.CanExecute(null))
            _vm.StartCommand.Execute(null);

        _vm.Acknowledge(); // opening the app stops "needs you" re-alerts

        BuildSceneElements();
        RestartScene(_vm.AnimationKey);

        // First-run setup wizard
        if (!_onboardingChecked)
        {
            _onboardingChecked = true;
            if (!Preferences.Get(OnboardingPage.SeenKey, false))
                Dispatcher.Dispatch(async () =>
                {
                    try { await Navigation.PushModalAsync(new OnboardingPage()); }
                    catch { /* ignore */ }
                });
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _sceneCts?.Cancel();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HomeViewModel.AnimationKey))
            RestartScene(_vm.AnimationKey);
    }

    // ---- one-time scene construction ----

    private void BuildSceneElements()
    {
        if (_built) return;
        _built = true;

        for (int i = 0; i < StarCount; i++)
        {
            double size = 2 + _rng.NextDouble() * 2.5;
            var star = new BoxView
            {
                Color = Colors.White,
                Opacity = 0.3 + _rng.NextDouble() * 0.6,
                CornerRadius = 2,
                WidthRequest = size,
                HeightRequest = size
            };
            AbsoluteLayout.SetLayoutFlags(star, AbsoluteLayoutFlags.XProportional);
            AbsoluteLayout.SetLayoutBounds(star, new Rect(0.02 + _rng.NextDouble() * 0.96, 0, size, size));
            star.TranslationY = _rng.NextDouble() * 600;
            StarLayer.Children.Add(star);
            _stars.Add(star);
        }

        Color[] sparks = { Color.FromArgb("#FBBF24"), Color.FromArgb("#F59E0B"), Color.FromArgb("#F87171"), Color.FromArgb("#D1D5DB") };
        for (int i = 0; i < DebrisCount; i++)
        {
            double size = 3 + _rng.NextDouble() * 4;
            var bit = new BoxView
            {
                Color = sparks[i % sparks.Length],
                CornerRadius = 1,
                WidthRequest = size,
                HeightRequest = size,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                IsVisible = false,
                Opacity = 0
            };
            Scene.Children.Add(bit);
            _debris.Add(bit);
        }

        // cameo props
        _shootingStar = new BoxView
        {
            Color = Colors.White, CornerRadius = 2, WidthRequest = 4, HeightRequest = 26,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_shootingStar);

        _ufo = new Image
        {
            Source = "ufo_green.png", WidthRequest = 42, Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_ufo);

        _asteroid = new Image
        {
            Source = "asteroid.png", WidthRequest = 74, Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_asteroid);

        _powerup = new Image
        {
            Source = "powerup.png", WidthRequest = 36, Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_powerup);

        // planet defense turret + its friendly bolt
        _turret = new Image
        {
            Source = "turret.png", WidthRequest = 50, Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_turret);

        _turretLaser = new Image
        {
            Source = "laser_up.png", WidthRequest = 7, HeightRequest = 34,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_turretLaser);

        // ship-part debris chunks flung by explosions
        string[] partSrc = { "part1.png", "part2.png", "part3.png" };
        for (int i = 0; i < 5; i++)
        {
            var part = new Image
            {
                Source = partSrc[i % partSrc.Length], WidthRequest = 20, Aspect = Aspect.AspectFit,
                HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
                IsVisible = false, Opacity = 0
            };
            Scene.Children.Add(part);
            _parts.Add(part);
        }

        // battle-damage decal overlaid on the hero (same size/position as the ship)
        _damage = new Image
        {
            Source = "ship_dmg1.png", WidthRequest = 128, Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        ShipGroup.Children.Add(_damage);

        _allyLaser = new Image
        {
            Source = "laser_up.png", WidthRequest = 8, HeightRequest = 40,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_allyLaser);

        _ally = new Image
        {
            Source = "ally.png", WidthRequest = 96, Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_ally);

        _ally2 = new Image
        {
            Source = "ally2.png", WidthRequest = 84, Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_ally2);

        _ally3 = new Image
        {
            Source = "ally3.png", WidthRequest = 84, Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_ally3);

        _shieldDome = new Image
        {
            Source = "shield.png", WidthRequest = 156, Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_shieldDome);

        // boss + its health bar
        _boss = new Image
        {
            Source = "boss.png", WidthRequest = 150, Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false, Opacity = 0
        };
        Scene.Children.Add(_boss);

        _bossHpBg = new BoxView
        {
            Color = Color.FromArgb("#33FFFFFF"), CornerRadius = 3,
            WidthRequest = 96, HeightRequest = 6,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false
        };
        Scene.Children.Add(_bossHpBg);

        _bossHpFill = new BoxView
        {
            Color = Color.FromArgb("#EF4444"), CornerRadius = 3,
            WidthRequest = 96, HeightRequest = 6, AnchorX = 0,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            IsVisible = false
        };
        Scene.Children.Add(_bossHpFill);
    }

    // ---- state → animation orchestration ----

    private void RestartScene(string key)
    {
        _sceneCts?.Cancel();
        _sceneCts = new CancellationTokenSource();
        var ct = _sceneCts.Token;

        Flame.Opacity = 0;
        Flame.Scale = 1;
        Accent.IsVisible = false;
        Accent.Opacity = 0;
        Meteor.IsVisible = false;

        foreach (var el in new View[] { Enemy, LaserUp, LaserDown, Ship, Shield, Burst, Core })
            el.CancelAnimations();
        Enemy.IsVisible = false; Enemy.Opacity = 0; Enemy.TranslationX = 0; Enemy.TranslationY = -320;
        LaserUp.IsVisible = false; LaserDown.IsVisible = false;
        Shield.IsVisible = false; Shield.Opacity = 0;
        Burst.IsVisible = false; Core.IsVisible = false;
        Ship.Opacity = 1;
        Ship.Rotation = 0;
        ShipGroup.CancelAnimations();
        ShipGroup.TranslationX = 0;
        ShipGroup.TranslationY = ShipBaseY;
        foreach (var d in _debris) { d.IsVisible = false; d.Opacity = 0; }
        if (_shootingStar is not null) { _shootingStar.CancelAnimations(); _shootingStar.IsVisible = false; }
        if (_ufo is not null) { _ufo.CancelAnimations(); _ufo.IsVisible = false; _ufo.Rotation = 0; }
        if (_asteroid is not null) { _asteroid.CancelAnimations(); _asteroid.IsVisible = false; }
        if (_powerup is not null) { _powerup.CancelAnimations(); _powerup.IsVisible = false; }
        if (_turret is not null) { _turret.CancelAnimations(); _turret.IsVisible = false; }
        if (_turretLaser is not null) { _turretLaser.CancelAnimations(); _turretLaser.IsVisible = false; }
        foreach (var p in _parts) { p.CancelAnimations(); p.IsVisible = false; }
        Ship.Scale = 1;
        Ship.Source = _vm.ShipImage; // clear any in-progress ship upgrade
        _shipDamage = 0;
        if (_damage is not null) { _damage.IsVisible = false; _damage.Opacity = 0; }
        if (_ally is not null) { _ally.CancelAnimations(); _ally.IsVisible = false; }
        if (_ally2 is not null) { _ally2.CancelAnimations(); _ally2.IsVisible = false; }
        if (_ally3 is not null) { _ally3.CancelAnimations(); _ally3.IsVisible = false; }
        if (_allyLaser is not null) { _allyLaser.CancelAnimations(); _allyLaser.IsVisible = false; }
        if (_shieldDome is not null) { _shieldDome.CancelAnimations(); _shieldDome.IsVisible = false; }
        if (_boss is not null) { _boss.CancelAnimations(); _boss.IsVisible = false; }
        if (_bossHpBg is not null) { _bossHpBg.IsVisible = false; }
        if (_bossHpFill is not null) { _bossHpFill.CancelAnimations(); _bossHpFill.IsVisible = false; }

        _starMs = key switch { "busy" => 1100, "waiting" => 5000, "done" => 16000, _ => 20000 };

        foreach (var s in _stars)
            _ = StarLoopAsync(s, ct);

        _ = ShipLoopAsync(key, ct);

        if (key is "done" or "idle")
        {
            _ = ShowPlanetAsync(ct);
            _ = TurretLoopAsync(ct);
        }
        else
            _ = HidePlanetAsync();

        switch (key)
        {
            case "busy":
                _ = FlameLoopAsync(strong: true, ct);
                _ = MeteorLoopAsync(ct);
                _ = CombatLoopAsync(ct);
                _ = DodgeLoopAsync(ct);
                _ = RepairLoopAsync(ct);
                break;
            case "waiting":
                _ = FlameLoopAsync(strong: false, ct);
                _ = ShowAccentAsync("state_waiting.png", pop: false, ct);
                _ = PingLoopAsync(ct);
                break;
            case "done":
                _ = ShowAccentAsync("state_done.png", pop: true, ct);
                break;
        }

        // random cameos keep every state feeling fresh
        _ = AmbientLoopAsync(key, ct);

        // status badge "breathes" — faster when busy, calmer when idle
        _ = StatusPulseLoopAsync(key, ct);
    }

    private async Task StatusPulseLoopAsync(string key, CancellationToken ct)
    {
        uint period = key switch { "busy" => 850, "waiting" => 1200, "done" => 2000, _ => 2600 };
        try
        {
            while (!ct.IsCancellationRequested)
            {
                StatusPulse.Scale = 0.85;
                StatusPulse.Opacity = 0.35;
                await Task.WhenAll(
                    StatusPulse.ScaleTo(1.5, period, Easing.CubicOut),
                    StatusPulse.FadeTo(0, period, Easing.CubicOut));
            }
        }
        catch (TaskCanceledException) { }
    }

    // ---- random ambient cameos (all states) ----

    private async Task AmbientLoopAsync(string key, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(_rng.Next(4500, 9500), ct);
                if (ct.IsCancellationRequested) return;

                // weighted random pick
                int roll = _rng.Next(100);
                if (roll < 18) await ShootingStarAsync(ct);
                else if (roll < 32) await TwinkleAsync(ct);
                else if (roll < 44) await UfoDriftAsync(ct);
                else if (roll < 55) await BigAsteroidAsync(ct);
                else if (roll < 67) await CollectPowerupAsync(ct);
                else if (roll < 83 && (key == "busy" || key == "waiting")) await AllyJoinAsync(key, ct);
                else if (roll < 92 && key == "busy") await UpgradeShipAsync(ct);
                else if (key == "busy") await BarrelRollAsync(ct);
                else await ShootingStarAsync(ct);
            }
        }
        catch (TaskCanceledException) { }
    }

    private async Task ShootingStarAsync(CancellationToken ct)
    {
        if (_shootingStar is null) return;
        double w = Scene.Width > 0 ? Scene.Width : 360;
        bool ltr = _rng.Next(2) == 0;
        double startX = ltr ? -w * 0.35 : w * 0.35;
        double endX = -startX;
        double startY = -_sceneH * (0.30 + _rng.NextDouble() * 0.15);
        double endY = startY + _sceneH * 0.5;
        _shootingStar.Rotation = ltr ? 32 : -32;
        _shootingStar.TranslationX = startX;
        _shootingStar.TranslationY = startY;
        _shootingStar.Opacity = 0.95;
        _shootingStar.IsVisible = true;
        try
        {
            await Task.WhenAll(
                _shootingStar.TranslateTo(endX, endY, 620, Easing.CubicIn),
                _shootingStar.FadeTo(0, 620, Easing.CubicIn));
        }
        catch (TaskCanceledException) { }
        _shootingStar.IsVisible = false;
    }

    private async Task TwinkleAsync(CancellationToken ct)
    {
        if (_stars.Count == 0) return;
        async Task Twinkle(View s)
        {
            try
            {
                await s.ScaleTo(2.6, 320, Easing.SinInOut);
                await s.ScaleTo(1.0, 320, Easing.SinInOut);
            }
            catch (TaskCanceledException) { s.Scale = 1; }
        }
        var tasks = new List<Task>();
        for (int i = 0; i < 4; i++) tasks.Add(Twinkle(_stars[_rng.Next(_stars.Count)]));
        try { await Task.WhenAll(tasks); } catch (TaskCanceledException) { }
    }

    // A distant UFO saucer cruises across, slowly spinning (a saucer has no "nose",
    // so a horizontal drift reads naturally).
    private async Task UfoDriftAsync(CancellationToken ct)
    {
        if (_ufo is null) return;
        double w = Scene.Width > 0 ? Scene.Width : 360;
        bool ltr = _rng.Next(2) == 0;
        double y = -_sceneH * (0.30 + _rng.NextDouble() * 0.12);
        _ufo.Rotation = 0;
        _ufo.TranslationX = ltr ? -w * 0.62 : w * 0.62;
        _ufo.TranslationY = y;
        _ufo.Opacity = 0.6;
        _ufo.IsVisible = true;
        try
        {
            await Task.WhenAll(
                _ufo.TranslateTo(-_ufo.TranslationX, y, 3400, Easing.Linear),
                _ufo.RotateTo(ltr ? 720 : -720, 3400, Easing.Linear));
        }
        catch (TaskCanceledException) { }
        _ufo.Rotation = 0;
        _ufo.IsVisible = false;
    }

    // A large asteroid tumbles slowly across the background.
    private async Task BigAsteroidAsync(CancellationToken ct)
    {
        if (_asteroid is null) return;
        double w = Scene.Width > 0 ? Scene.Width : 360;
        bool ltr = _rng.Next(2) == 0;
        double y0 = -_sceneH * 0.36, y1 = -_sceneH * 0.04;
        _asteroid.Opacity = 0.85;
        _asteroid.Rotation = 0;
        _asteroid.TranslationX = ltr ? -w * 0.6 : w * 0.6;
        _asteroid.TranslationY = y0;
        _asteroid.IsVisible = true;
        try
        {
            await Task.WhenAll(
                _asteroid.TranslateTo(ltr ? w * 0.6 : -w * 0.6, y1, 4400, Easing.Linear),
                _asteroid.RotateTo(ltr ? 320 : -320, 4400, Easing.Linear));
        }
        catch (TaskCanceledException) { }
        _asteroid.Rotation = 0;
        _asteroid.IsVisible = false;
    }

    // A power-up drifts down to the hero, who "collects" it — the payoff varies by type.
    private async Task CollectPowerupAsync(CancellationToken ct)
    {
        if (_powerup is null) return;
        int kind = _rng.Next(3); // 0 shield, 1 rapid-fire bolt, 2 star sparkle
        _powerup.Source = kind switch { 0 => "pow_shield.png", 1 => "pow_bolt.png", _ => "pow_star.png" };
        _powerup.TranslationX = ShipGroup.TranslationX + Ship.TranslationX + _rng.Next(-30, 31);
        _powerup.TranslationY = -_sceneH * 0.34;
        _powerup.Opacity = 1; _powerup.Scale = 1; _powerup.Rotation = 0;
        _powerup.IsVisible = true;
        try
        {
            await Task.WhenAll(
                _powerup.TranslateTo(ShipGroup.TranslationX + Ship.TranslationX, ShipBaseY, 1700, Easing.SinIn),
                _powerup.RotateTo(360, 1700, Easing.Linear));
            await Task.WhenAll(_powerup.ScaleTo(1.9, 150, Easing.CubicOut), _powerup.FadeTo(0, 200, Easing.CubicOut));
            _powerup.IsVisible = false;
            _ = HeroBounceAsync();
            switch (kind)
            {
                case 0: _ = PowerShieldAsync(); break;
                case 1: _ = PowerRapidFireAsync(ct); break;
                default: _ = PowerSparkleAsync(); break;
            }
        }
        catch (TaskCanceledException) { Ship.Scale = 1; _powerup.IsVisible = false; }
    }

    private async Task HeroBounceAsync()
    {
        try { await Ship.ScaleTo(1.15, 130, Easing.CubicOut); await Ship.ScaleTo(1.0, 170, Easing.CubicIn); }
        catch (TaskCanceledException) { Ship.Scale = 1; }
    }

    private async Task PowerShieldAsync()
    {
        double sx = ShipGroup.TranslationX + Ship.TranslationX;
        double sy = ShipGroup.TranslationY + Ship.TranslationY;
        Shield.Stroke = new SolidColorBrush(Color.FromArgb("#22C55E"));
        Shield.TranslationX = sx; Shield.TranslationY = sy;
        Shield.Scale = 0.8; Shield.Opacity = 0.9; Shield.IsVisible = true;
        if (_shieldDome is not null)
        {
            _shieldDome.TranslationX = sx; _shieldDome.TranslationY = sy;
            _shieldDome.Scale = 0.8; _shieldDome.Opacity = 0.9; _shieldDome.IsVisible = true;
        }
        try
        {
            var t = new List<Task> { Shield.ScaleTo(1.4, 440, Easing.CubicOut), Shield.FadeTo(0, 500, Easing.CubicOut) };
            if (_shieldDome is not null)
            {
                t.Add(_shieldDome.ScaleTo(1.45, 440, Easing.CubicOut));
                t.Add(_shieldDome.FadeTo(0, 500, Easing.CubicOut));
            }
            await Task.WhenAll(t);
        }
        catch (TaskCanceledException) { }
        Shield.IsVisible = false;
        if (_shieldDome is not null) _shieldDome.IsVisible = false;
        Shield.Stroke = new SolidColorBrush(Color.FromArgb("#38BDF8")); // restore default shield tint
    }

    private async Task PowerRapidFireAsync(CancellationToken ct)
    {
        for (int i = 0; i < 3 && !ct.IsCancellationRequested; i++)
        {
            double shipX = ShipGroup.TranslationX + Ship.TranslationX;
            double shipY = ShipGroup.TranslationY + Ship.TranslationY;
            await FireAsync(LaserUp, shipX, shipY, EnemyBaseY + 30, Enemy, ct);
            await Task.Delay(90, ct);
        }
    }

    private async Task PowerSparkleAsync()
    {
        double x = ShipGroup.TranslationX + Ship.TranslationX;
        double y = ShipGroup.TranslationY + Ship.TranslationY;
        int n = Math.Min(6, _debris.Count);
        var tasks = new List<Task>();
        for (int i = 0; i < n; i++)
        {
            var d = _debris[i];
            double a = i / (double)n * Math.PI * 2;
            d.TranslationX = x; d.TranslationY = y; d.Opacity = 1; d.Scale = 1; d.IsVisible = true;
            tasks.Add(d.TranslateTo(x + Math.Cos(a) * 46, y + Math.Sin(a) * 46, 380, Easing.CubicOut));
            tasks.Add(d.FadeTo(0, 380, Easing.CubicIn));
        }
        try { await Task.WhenAll(tasks); } catch (TaskCanceledException) { }
        for (int i = 0; i < n; i++) _debris[i].IsVisible = false;
    }

    // ---- ship battle damage ----

    private void TakeDamage()
    {
        if (_damage is null) return;
        _shipDamage = Math.Min(3, _shipDamage + 1);
        _damage.Source = $"ship_dmg{_shipDamage}.png";
        _damage.Opacity = 0.5 + 0.16 * _shipDamage; // brown scorch, heavier with more hits
        _damage.IsVisible = true;
    }

    private async Task RepairLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(3500, ct);
                if (_shipDamage > 0 && _damage is not null)
                {
                    _shipDamage--;
                    if (_shipDamage == 0)
                    {
                        _damage.IsVisible = false;
                    }
                    else
                    {
                        _damage.Source = $"ship_dmg{_shipDamage}.png";
                        _damage.Opacity = 0.5 + 0.16 * _shipDamage;
                    }
                }
            }
        }
        catch (TaskCanceledException) { }
    }

    // ---- planet defense turret (Done / Idle) ----

    private async Task TurretLoopAsync(CancellationToken ct)
    {
        if (_turret is null) return;
        double w = Scene.Width > 0 ? Scene.Width : 360;
        double x = -w * 0.16;      // on the planet, to the side of the hero
        double y = _sceneH * 0.44; // on the planet's visible surface
        _turret.TranslationX = x;
        _turret.TranslationY = y;
        _turret.Opacity = 1;
        _turret.IsVisible = true;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(_rng.Next(2400, 4400), ct);
                if (ct.IsCancellationRequested) break;
                await TurretFireAsync(x, y, ct);
            }
        }
        catch (TaskCanceledException) { }
        _turret.IsVisible = false;
    }

    private async Task TurretFireAsync(double x, double fromY, CancellationToken ct)
    {
        if (_turretLaser is null) return;
        _turretLaser.TranslationX = x;
        _turretLaser.TranslationY = fromY - 24;
        _turretLaser.Opacity = 1;
        _turretLaser.IsVisible = true;
        try { await _turretLaser.TranslateTo(x, -_sceneH * 0.5, 560, Easing.Linear); }
        catch (TaskCanceledException) { }
        _turretLaser.IsVisible = false;
    }

    private async Task BarrelRollAsync(CancellationToken ct)
    {
        try
        {
            Ship.Rotation = 0;
            await Ship.RotateTo(360, 620, Easing.CubicInOut);
            Ship.Rotation = 0;
        }
        catch (TaskCanceledException) { }
    }

    // A wingman warps in, flies formation beside the protagonist (firing support if busy),
    // then breaks off and leaves after a few moments.
    private async Task AllyJoinAsync(string key, CancellationToken ct)
    {
        if (_ally is null) return;
        bool squadron = _rng.Next(100) < 45 && _ally2 is not null && _ally3 is not null;

        var runs = new List<Task> { WingmanRunAsync(_ally, 88, ShipBaseY + 10, key, true, ct) };
        if (squadron)
        {
            runs.Add(WingmanRunAsync(_ally2!, 150, ShipBaseY - 22, key, false, ct));
            runs.Add(WingmanRunAsync(_ally3!, -58, ShipBaseY + 16, key, false, ct));
        }
        try { await Task.WhenAll(runs); } catch (TaskCanceledException) { }
    }

    private async Task WingmanRunAsync(Image ally, double fx, double fy, string key, bool canFire, CancellationToken ct)
    {
        ally.Rotation = 0;
        ally.Opacity = 0;
        ally.TranslationX = fx + (fx >= 0 ? 80 : -80);
        ally.TranslationY = _sceneH * 0.62;      // enters from below
        ally.IsVisible = true;
        try
        {
            await Task.WhenAll(
                ally.TranslateTo(fx, fy, 700, Easing.CubicOut),
                ally.FadeTo(1, 500, Easing.CubicOut));

            for (int i = 0; i < 4 && !ct.IsCancellationRequested; i++)
            {
                if (canFire && key == "busy" && i % 2 == 0) _ = AllyFireAsync(fx, fy);
                await ally.TranslateTo(fx, fy - 8, 720, Easing.SinInOut);
                if (ct.IsCancellationRequested) break;
                await ally.TranslateTo(fx, fy, 720, Easing.SinInOut);
            }

            await Task.WhenAll(
                ally.TranslateTo(fx + (fx >= 0 ? 200 : -200), -_sceneH * 0.5, 720, Easing.CubicIn),
                ally.FadeTo(0, 720, Easing.CubicIn));
        }
        catch (TaskCanceledException) { }
        ally.IsVisible = false;
    }

    private async Task AllyFireAsync(double x, double y)
    {
        if (_allyLaser is null) return;
        _allyLaser.TranslationX = x;
        _allyLaser.TranslationY = y;
        _allyLaser.Opacity = 1;
        _allyLaser.IsVisible = true;
        try { await _allyLaser.TranslateTo(x, EnemyBaseY + 34, 230, Easing.Linear); }
        catch (TaskCanceledException) { }
        _allyLaser.IsVisible = false;
    }

    // ---- ambient loops ----

    private async Task StarLoopAsync(View star, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                double from = star.TranslationY;
                double dist = (_sceneH + 8) - from;
                var dur = (uint)Math.Max(16, dist / _sceneH * _starMs);
                await star.TranslateTo(0, _sceneH + 8, dur, Easing.Linear);
                if (ct.IsCancellationRequested) return;
                star.TranslationY = -8;
            }
        }
        catch (TaskCanceledException) { }
    }

    private async Task ShipLoopAsync(string key, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                switch (key)
                {
                    case "busy":
                        await Ship.TranslateTo(_rng.Next(-3, 4), -4 + _rng.Next(-3, 4), 70, Easing.Linear);
                        break;
                    case "waiting":
                        await Ship.TranslateTo(0, -9, 850, Easing.SinInOut);
                        if (ct.IsCancellationRequested) return;
                        await Ship.TranslateTo(0, 0, 850, Easing.SinInOut);
                        break;
                    default:
                        await Ship.TranslateTo(0, -6, 1700, Easing.SinInOut);
                        if (ct.IsCancellationRequested) return;
                        await Ship.TranslateTo(0, 6, 1700, Easing.SinInOut);
                        break;
                }
            }
        }
        catch (TaskCanceledException) { }
    }

    private async Task FlameLoopAsync(bool strong, CancellationToken ct)
    {
        Flame.IsVisible = true;
        Flame.Opacity = strong ? 1 : 0.7;
        double hi = strong ? 1.35 : 0.9, lo = strong ? 0.75 : 0.55;
        uint d = strong ? 90u : 260u;
        int frame = 0;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                // cycle the exhaust frames for a live flicker
                Flame.Source = _flameFrames[frame++ % _flameFrames.Length];
                await Flame.ScaleTo(hi, d, Easing.SinInOut);
                Flame.Opacity = strong ? 0.7 + _rng.NextDouble() * 0.3 : 0.6;
                if (ct.IsCancellationRequested) return;
                await Flame.ScaleTo(lo, d, Easing.SinInOut);
            }
        }
        catch (TaskCanceledException) { }
    }

    // The hero briefly evolves into a sleeker ship class, then reverts.
    private async Task UpgradeShipAsync(CancellationToken ct)
    {
        string up = _rng.Next(2) == 0 ? "ship_up1.png" : "ship_up2.png";
        // clear battle damage — the upgrade is a fresh hull
        _shipDamage = 0;
        if (_damage is not null) _damage.IsVisible = false;
        try
        {
            await Ship.ScaleTo(1.35, 160, Easing.CubicOut);
            Ship.Source = up;
            _ = FlashAsync(Ship);
            await Ship.ScaleTo(1.0, 160, Easing.CubicIn);
            await Task.Delay(_rng.Next(6000, 10000), ct);
            await Ship.ScaleTo(1.25, 140, Easing.CubicOut);
            Ship.Source = _vm.ShipImage; // back to the standard hull
            await Ship.ScaleTo(1.0, 140, Easing.CubicIn);
        }
        catch (TaskCanceledException) { Ship.Scale = 1; }
    }

    private async Task ShowAccentAsync(string source, bool pop, CancellationToken ct)
    {
        Accent.Source = source;
        Accent.IsVisible = true;
        try
        {
            if (pop)
            {
                Accent.Scale = 0.4;
                Accent.Opacity = 1;
                await Accent.ScaleTo(1.18, 240, Easing.CubicOut);
                await Accent.ScaleTo(1.0, 160, Easing.CubicIn);
            }
            else
            {
                Accent.Opacity = 1;
                while (!ct.IsCancellationRequested)
                {
                    await Accent.ScaleTo(1.15, 500, Easing.SinInOut);
                    if (ct.IsCancellationRequested) return;
                    await Accent.ScaleTo(1.0, 500, Easing.SinInOut);
                }
            }
        }
        catch (TaskCanceledException) { }
    }

    private async Task MeteorLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(_rng.Next(1300, 2800), ct);
                if (ct.IsCancellationRequested) return;
                double w = Scene.Width > 0 ? Scene.Width : 360;
                Meteor.Rotation = 45;
                Meteor.Opacity = 0.85;
                Meteor.TranslationX = w * 0.65;
                Meteor.TranslationY = -40;
                Meteor.IsVisible = true;
                await Meteor.TranslateTo(-60, _sceneH + 40, 700, Easing.Linear);
                Meteor.IsVisible = false;
            }
        }
        catch (TaskCanceledException) { }
    }

    private async Task ShowPlanetAsync(CancellationToken ct)
    {
        Planet.IsVisible = true;
        try
        {
            await Task.WhenAll(Planet.TranslateTo(0, 150, 900, Easing.CubicOut), Planet.FadeTo(1, 900, Easing.CubicOut));
            while (!ct.IsCancellationRequested)
            {
                await Planet.TranslateTo(0, 158, 3000, Easing.SinInOut);
                if (ct.IsCancellationRequested) return;
                await Planet.TranslateTo(0, 150, 3000, Easing.SinInOut);
            }
        }
        catch (TaskCanceledException) { }
    }

    private async Task HidePlanetAsync()
    {
        if (!Planet.IsVisible) return;
        try { await Task.WhenAll(Planet.FadeTo(0, 400), Planet.TranslateTo(0, 320, 400, Easing.CubicIn)); }
        catch (TaskCanceledException) { }
        Planet.IsVisible = false;
    }

    private async Task PingLoopAsync(CancellationToken ct)
    {
        Ping.Stroke = new SolidColorBrush(Colors.Orange);
        Ping.TranslationX = 0;
        Ping.TranslationY = ShipBaseY;
        Ping.IsVisible = true;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                Ping.Scale = 0.3;
                Ping.Opacity = 0.8;
                await Task.WhenAll(Ping.ScaleTo(2.4, 1400, Easing.CubicOut), Ping.FadeTo(0, 1400, Easing.CubicOut));
            }
        }
        catch (TaskCanceledException) { }
        Ping.IsVisible = false;
    }

    // ---- busy dogfight ----

    private async Task CombatLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(_rng.Next(1500, 3400), ct);
                if (ct.IsCancellationRequested) return;

                // occasionally a boss shows up instead of a regular fighter
                if (_rng.Next(100) < 20)
                {
                    await BossFightAsync(ct);
                    continue;
                }

                double hover = EnemyBaseY;
                double muzzle = hover + 34;
                double w = Scene.Width > 0 ? Scene.Width : 360;

                // vary the foe and where it warps in from
                Enemy.Source = _enemySprites[_rng.Next(_enemySprites.Length)];
                double entryX = new[] { 0.0, -w * 0.28, w * 0.28 }[_rng.Next(3)];
                Enemy.TranslationX = entryX;
                Enemy.TranslationY = -_sceneH * 0.55 - 60;
                Enemy.Opacity = 1;
                Enemy.IsVisible = true;
                await Enemy.TranslateTo(0, hover, 550, Easing.CubicOut);

                using var strafeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                _ = EnemyStrafeAsync(hover, strafeCts.Token);

                int volleys = _rng.Next(2, 5);
                for (int i = 0; i < volleys && !ct.IsCancellationRequested; i++)
                {
                    double shipX = ShipGroup.TranslationX + Ship.TranslationX;
                    double shipY = ShipGroup.TranslationY + Ship.TranslationY;
                    await FireAsync(LaserUp, shipX, shipY, muzzle, Enemy, ct);
                    await Task.Delay(_rng.Next(220, 500), ct);
                    if (ct.IsCancellationRequested) break;

                    // enemy fires straight down its own line; if the hero has weaved clear it misses,
                    // otherwise the shield takes the hit.
                    double sX = ShipGroup.TranslationX + Ship.TranslationX;
                    double sY = ShipGroup.TranslationY + Ship.TranslationY;
                    await FireAsync(LaserDown, Enemy.TranslationX, muzzle, sY, Ship, ct);
                    if (!ct.IsCancellationRequested && Math.Abs(sX - Enemy.TranslationX) < 48)
                    {
                        _ = ShieldFlareAsync();
                        TakeDamage();
                    }
                    await Task.Delay(_rng.Next(220, 500), ct);
                }

                strafeCts.Cancel();
                if (ct.IsCancellationRequested) return;

                double ex = Enemy.TranslationX, ey = Enemy.TranslationY;
                Enemy.CancelAnimations();

                // ~70% destroyed (explodes), ~30% it breaks off and flees
                if (_rng.Next(100) < 70)
                {
                    Enemy.IsVisible = false;
                    await ExplodeAsync(ex, ey, ct);
                }
                else
                {
                    bool left = _rng.Next(2) == 0;
                    await Task.WhenAll(
                        Enemy.TranslateTo(left ? -w * 0.7 : w * 0.7, -_sceneH * 0.6, 620, Easing.CubicIn),
                        Enemy.FadeTo(0, 620, Easing.CubicIn));
                    Enemy.IsVisible = false;
                }
            }
        }
        catch (TaskCanceledException) { }
    }

    // A big boss saucer: warps in, takes many hits (health bar), returns spread fire,
    // then goes down in a chain of explosions.
    private async Task BossFightAsync(CancellationToken ct)
    {
        if (_boss is null || _bossHpBg is null || _bossHpFill is null) return;
        double hover = EnemyBaseY;

        _boss.Scale = 1; _boss.Opacity = 1; _boss.TranslationX = 0;
        _boss.TranslationY = -_sceneH * 0.6 - 90;
        _boss.IsVisible = true;
        await _boss.TranslateTo(0, hover, 850, Easing.CubicOut);

        SetBossHp(hover, 1.0);
        _bossHpBg.IsVisible = true;
        _bossHpFill.IsVisible = true;

        using var bobCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _ = BossBobAsync(hover, bobCts.Token);

        const int hp = 7;
        try
        {
            for (int shot = 0; shot < hp && !ct.IsCancellationRequested; shot++)
            {
                double shipX = ShipGroup.TranslationX + Ship.TranslationX;
                double shipY = ShipGroup.TranslationY + Ship.TranslationY;
                await FireAsync(LaserUp, shipX, shipY, hover + 40, _boss, ct);
                SetBossHp(hover, (double)(hp - shot - 1) / hp);

                // boss answers with a 3-way spread every couple of hits
                if (shot % 2 == 1)
                {
                    foreach (var off in new[] { -42.0, 0.0, 42.0 })
                    {
                        double sX = ShipGroup.TranslationX + Ship.TranslationX;
                        double sY = ShipGroup.TranslationY + Ship.TranslationY;
                        await FireAsync(LaserDown, off, hover + 40, sY, Ship, ct);
                        if (!ct.IsCancellationRequested && Math.Abs(sX - off) < 42)
                        {
                            _ = ShieldFlareAsync();
                            TakeDamage();
                        }
                    }
                }
                await Task.Delay(_rng.Next(240, 460), ct);
            }
        }
        catch (TaskCanceledException) { }

        bobCts.Cancel();
        if (ct.IsCancellationRequested) return;

        double ex = _boss.TranslationX, ey = _boss.TranslationY;
        _bossHpBg.IsVisible = false;
        _bossHpFill.IsVisible = false;
        _boss.CancelAnimations();
        _ = _boss.FadeTo(0, 800);
        await BossExplodeAsync(ex, ey, ct);
        _boss.IsVisible = false;
    }

    private void SetBossHp(double hover, double frac)
    {
        if (_bossHpBg is null || _bossHpFill is null) return;
        double y = hover - 80;
        _bossHpBg.TranslationX = 0; _bossHpBg.TranslationY = y;
        _bossHpFill.TranslationX = 0; _bossHpFill.TranslationY = y;
        _bossHpFill.ScaleX = Math.Clamp(frac, 0, 1);
    }

    private async Task BossBobAsync(double hover, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await _boss!.TranslateTo(0, hover - 8, 1100, Easing.SinInOut);
                if (ct.IsCancellationRequested) return;
                await _boss.TranslateTo(0, hover + 8, 1100, Easing.SinInOut);
            }
        }
        catch (TaskCanceledException) { }
    }

    private async Task BossExplodeAsync(double x, double y, CancellationToken ct)
    {
        var offsets = new[] { (-46.0, -22.0), (44.0, 12.0), (-28.0, 34.0) };
        foreach (var (dx, dy) in offsets)
        {
            if (ct.IsCancellationRequested) return;
            await ExplodeAsync(x + dx, y + dy, ct);
        }
        if (!ct.IsCancellationRequested)
            await ExplodeAsync(x, y, ct); // final blast
    }

    // The hero weaves left/right occasionally to slip out of the enemy's line of fire.
    private async Task DodgeLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(_rng.Next(1300, 3000), ct);
                double w = Scene.Width > 0 ? Scene.Width : 360;
                double max = Math.Min(95, w * 0.17);
                double target = new[] { -1.0, 1.0, 0.0 }[_rng.Next(3)] * (max * (0.55 + _rng.NextDouble() * 0.45));
                await ShipGroup.TranslateTo(target, ShipBaseY, 340, Easing.CubicInOut);
            }
        }
        catch (TaskCanceledException) { }
    }

    private async Task EnemyStrafeAsync(double hover, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Enemy.TranslateTo(48, hover, 700, Easing.SinInOut);
                if (ct.IsCancellationRequested) return;
                await Enemy.TranslateTo(-48, hover, 700, Easing.SinInOut);
            }
        }
        catch (TaskCanceledException) { }
    }

    private async Task FireAsync(Image laser, double x, double startY, double endY, VisualElement target, CancellationToken ct)
    {
        laser.TranslationX = x;
        laser.TranslationY = startY;
        laser.Opacity = 1;
        laser.IsVisible = true;
        try { await laser.TranslateTo(x, endY, 210, Easing.Linear); }
        catch (TaskCanceledException) { }
        laser.IsVisible = false;
        if (ct.IsCancellationRequested) return;

        // Enemy hits flash immediately; the ship's outcome (shield vs. clean dodge) is decided by the caller.
        if (target != Ship)
            _ = FlashAsync(target);
    }

    private async Task ShieldFlareAsync()
    {
        double sx = ShipGroup.TranslationX + Ship.TranslationX;
        double sy = ShipGroup.TranslationY + Ship.TranslationY;
        Shield.TranslationX = sx; Shield.TranslationY = sy;
        Shield.Scale = 0.85; Shield.Opacity = 0.85; Shield.IsVisible = true;
        if (_shieldDome is not null)
        {
            _shieldDome.TranslationX = sx; _shieldDome.TranslationY = sy;
            _shieldDome.Scale = 0.82; _shieldDome.Opacity = 0.95; _shieldDome.IsVisible = true;
        }
        try
        {
            var t = new List<Task> { Shield.ScaleTo(1.2, 280, Easing.CubicOut), Shield.FadeTo(0, 320, Easing.CubicOut) };
            if (_shieldDome is not null)
            {
                t.Add(_shieldDome.ScaleTo(1.28, 280, Easing.CubicOut));
                t.Add(_shieldDome.FadeTo(0, 340, Easing.CubicOut));
            }
            await Task.WhenAll(t);
        }
        catch (TaskCanceledException) { }
        Shield.IsVisible = false;
        if (_shieldDome is not null) _shieldDome.IsVisible = false;
    }

    private async Task ExplodeAsync(double x, double y, CancellationToken ct)
    {
        Core.TranslationX = x; Core.TranslationY = y; Core.Scale = 0.3; Core.Opacity = 1; Core.IsVisible = true;
        Burst.TranslationX = x; Burst.TranslationY = y; Burst.Scale = 0.3; Burst.Opacity = 1; Burst.IsVisible = true;

        var tasks = new List<Task>
        {
            // bright fireball flash that lingers a beat, then a wide shockwave ring
            Core.ScaleTo(2.3, 300, Easing.CubicOut), Core.FadeTo(0, 520, Easing.CubicIn),
            Burst.ScaleTo(4.2, 700, Easing.CubicOut), Burst.FadeTo(0, 700, Easing.CubicOut)
        };

        for (int i = 0; i < _debris.Count; i++)
        {
            var d = _debris[i];
            double angle = (i / (double)_debris.Count) * Math.PI * 2 + _rng.NextDouble();
            double dist = 80 + _rng.NextDouble() * 130;
            d.TranslationX = x; d.TranslationY = y; d.Opacity = 1; d.Scale = 1; d.Rotation = 0; d.IsVisible = true;
            tasks.Add(d.TranslateTo(x + Math.Cos(angle) * dist, y + Math.Sin(angle) * dist, 680, Easing.CubicOut));
            tasks.Add(d.FadeTo(0, 680, Easing.CubicIn));
            tasks.Add(d.RotateTo(_rng.Next(-260, 260), 680));
        }

        // recognizable ship-part chunks fly out too
        for (int i = 0; i < _parts.Count; i++)
        {
            var p = _parts[i];
            double angle = (i / (double)_parts.Count) * Math.PI * 2 + _rng.NextDouble() * 0.6;
            double dist = 75 + _rng.NextDouble() * 115;
            p.TranslationX = x; p.TranslationY = y; p.Opacity = 1; p.Scale = 1; p.Rotation = 0; p.IsVisible = true;
            tasks.Add(p.TranslateTo(x + Math.Cos(angle) * dist, y + Math.Sin(angle) * dist, 700, Easing.CubicOut));
            tasks.Add(p.FadeTo(0, 700, Easing.CubicIn));
            tasks.Add(p.RotateTo(_rng.Next(-340, 340), 700));
        }

        try { await Task.WhenAll(tasks); }
        catch (TaskCanceledException) { }

        Core.IsVisible = false;
        Burst.IsVisible = false;
        foreach (var d in _debris) d.IsVisible = false;
        foreach (var p in _parts) p.IsVisible = false;
    }

    private static async Task FlashAsync(VisualElement v)
    {
        try { await v.FadeTo(0.35, 60); await v.FadeTo(1, 130); }
        catch (TaskCanceledException) { }
    }
}
