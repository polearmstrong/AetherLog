using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Aion2Companion.Overlay;

/// <summary>
/// Rich custom WPF vector art and Aion 2 MMO HUD primitives for AetherLog v7.9.
/// Hardware-accelerated vector emblems, beveled MMO skill slots with cooldown sweeps,
/// framed aura tiles, rarity item frames, glowing faceted Aether crystals, and a 3D isometric
/// Hidden Cube emblem — using strictly frozen/cached brushes, geometries, and point collections
/// (zero DropShadowEffect/BlurEffect software shader passes, zero per-frame brush GC churn).
/// </summary>
public static class OverlayVisuals
{
    private const int MaxSolidBrushCacheEntries = 1024;
    private const int MaxGradientCacheEntries = 512;

    private static readonly FontFamily MonoFont = new("Consolas");

    private static readonly ConcurrentDictionary<Color, SolidColorBrush> SolidBrushCache = new();
    private static readonly ConcurrentDictionary<(Color Start, Color End, int AngleHundredths), LinearGradientBrush> AngleLinearGradientCache = new();
    private static readonly ConcurrentDictionary<(Color Start, Color End, Point StartPt, Point EndPt), LinearGradientBrush> PointLinearGradientCache = new();
    private static readonly ConcurrentDictionary<(Color Center, Color Edge), RadialGradientBrush> RadialGradientCache = new();

    // Pre-parsed, frozen static geometries (eliminates repeated Geometry.Parse allocations per frame)
    private static readonly Geometry CubeSeamGeometry = ParseFrozenGeometry("M 15,21.5 L 32,31.5 L 49,21.5 M 32,31.5 L 32,51.5");
    private static readonly Geometry KeyGeometry = ParseFrozenGeometry(
        "M 7.5,4 A 4.5,4.5 0 1 0 11.4,10.7 L 19.8,19.1 L 21.6,17.3 L 20.1,15.8 L 21.4,14.5 L 19.7,12.8 L 18.4,14.1 L 13.0,8.7 A 4.5,4.5 0 0 0 7.5,4 Z M 7.5,6.4 A 2.1,2.1 0 1 1 7.5,10.6 A 2.1,2.1 0 1 1 7.5,6.4 Z");
    private static readonly Geometry WingGeometry = ParseFrozenGeometry("M 3,19 C 5,11 11,5 21,4 C 19,8 17,10.5 13.5,11.5 C 16.5,11.5 18.5,11 20,10.5 C 18,14 15,15.5 11.5,15.8 C 14.2,16.2 16,16 17.5,15.5 C 14.5,18.8 9.5,20 3,19 Z");
    private static readonly Geometry CrownGeometry = ParseFrozenGeometry("M 3,18 L 2,8 L 7.5,12.5 L 12,5.5 L 16.5,12.5 L 22,8 L 21,18 Z M 4,20 L 20,20 L 20,18.5 L 4,18.5 Z");
    private static readonly Geometry ShieldOuterGeometry = ParseFrozenGeometry("M 12,2.5 L 20,5.5 L 20,11.5 C 20,16.5 16.5,20 12,22 C 7.5,20 4,16.5 4,11.5 L 4,5.5 Z");
    private static readonly Geometry ShieldHighlightGeometry = ParseFrozenGeometry("M 12,4.5 L 18,6.7 L 18,11.5 C 18,15.3 15.4,18.1 12,19.8 Z");
    private static readonly Geometry SkullGeometry = ParseFrozenGeometry("M 12,3 C 7,3 4,6.5 4,11 C 4,13.8 5.4,16 7.5,17.2 L 7.5,20.5 L 16.5,20.5 L 16.5,17.2 C 18.6,16 20,13.8 20,11 C 20,6.5 17,3 12,3 Z");
    private static readonly Geometry SkullTeethGeometry = ParseFrozenGeometry("M 10.2,17.8 L 10.2,20.5 M 12,17.8 L 12,20.5 M 13.8,17.8 L 13.8,20.5");
    private static readonly Geometry ChainGeometry = ParseFrozenGeometry("M 9.5,14.5 L 14.5,9.5 M 8.5,11.2 L 5.8,13.9 A 3.4,3.4 0 1 0 10.6,18.7 L 13.3,16.0 M 15.5,12.8 L 18.2,10.1 A 3.4,3.4 0 1 0 13.4,5.3 L 10.7,8.0");
    private static readonly Geometry ApStarGeometry = ParseFrozenGeometry("M 12,2 L 15,8 L 22,9 L 16.5,14 L 18,21 L 12,17.5 L 6,21 L 7.5,14 L 2,9 L 9,8 Z");
    private static readonly Geometry TargetCrosshairGeometry = ParseFrozenGeometry("M 12,1.5 L 12,6 M 12,18 L 12,22.5 M 1.5,12 L 6,12 M 18,12 L 22.5,12");
    private static readonly Geometry SwordGeometry = ParseFrozenGeometry("M 20.5,3.5 L 15,4.2 L 7.5,12.5 L 5,10 L 3.5,11.5 L 7,15 L 4,18 L 6,20 L 9,17 L 12.5,20.5 L 14,19 L 11.5,16.5 L 19.8,9 Z");
    private static readonly Geometry FlameGeometry = ParseFrozenGeometry("M 12.5,2.5 C 14.5,6.8 18.8,9.2 18.8,14.2 C 18.8,18.2 15.8,21.5 12,21.5 C 8.2,21.5 5.2,18.2 5.2,14.2 C 5.2,11.2 7,9 8.6,7.4 C 8.4,9.5 9.6,10.8 10.5,10.8 C 10.2,7.8 11.4,4.8 12.5,2.5 Z");
    private static readonly Geometry BuffChevronGeometry = ParseFrozenGeometry("M 5,13 L 12,6 L 19,13 M 5,19 L 12,12 L 19,19");
    private static readonly Geometry ChestGeometry = ParseFrozenGeometry("M 3,8.5 C 3,6.5 5,5 8,5 L 16,5 C 19,5 21,6.5 21,8.5 L 21,18.5 C 21,19.8 19.8,20.5 18.5,20.5 L 5.5,20.5 C 4.2,20.5 3,19.8 3,18.5 Z");
    private static readonly Geometry ClockHandsGeometry = ParseFrozenGeometry("M 12,7 L 12,12 L 15.8,14.2");

    // v7.14 Spawn Pop-up Toast Vector Geometries (Field Boss, World Boss, Event — frozen, zero BlurEffect)
    private static readonly Geometry FieldBossHornsGeometry = ParseFrozenGeometry(
        "M 11,14 C 5.5,11.5 3.5,6.5 6.5,2.5 C 7.2,6.5 9.8,9 14.5,10.5 Z M 37,14 C 42.5,11.5 44.5,6.5 41.5,2.5 C 40.8,6.5 38.2,9 33.5,10.5 Z");
    private static readonly Geometry FieldBossSkullGeometry = ParseFrozenGeometry(
        "M 24,7.5 C 15.5,7.5 10.5,13 10.5,20.5 C 10.5,25.5 13,29.5 16.5,31.5 L 16.5,37.5 L 31.5,37.5 L 31.5,31.5 C 35,29.5 37.5,25.5 37.5,20.5 C 37.5,13 32.5,7.5 24,7.5 Z");
    private static readonly Geometry FieldBossBladesGeometry = ParseFrozenGeometry(
        "M 6,41 L 15.5,31.5 M 42,41 L 32.5,31.5 M 8.5,35.5 L 12.5,39.5 M 39.5,35.5 L 35.5,39.5");
    private static readonly Geometry FieldBossJawTeethGeometry = ParseFrozenGeometry(
        "M 20.5,33 L 20.5,37.5 M 24,33 L 24,37.5 M 27.5,33 L 27.5,37.5");
    private static readonly Geometry FieldBossEyeLeftGeometry = ParseFrozenGeometry("M 15.2,20.5 L 21.5,22.5 L 18.0,25.5 Z");
    private static readonly Geometry FieldBossEyeRightGeometry = ParseFrozenGeometry("M 32.8,20.5 L 26.5,22.5 L 30.0,25.5 Z");

    private static readonly Geometry WorldBossWingsGeometry = ParseFrozenGeometry(
        "M 11,31 C 5,27 3,20 4.5,13.5 C 7.5,17 10.5,19 14,19.5 C 11,22 10.5,26.5 13,31 Z M 37,31 C 43,27 45,20 43.5,13.5 C 40.5,17 37.5,19 34,19.5 C 37,22 37.5,26.5 35,31 Z");
    private static readonly Geometry WorldBossCrownGeometry = ParseFrozenGeometry(
        "M 10,33 L 8.5,16.5 L 16.5,23.5 L 24,9.5 L 31.5,23.5 L 39.5,16.5 L 38,33 Z");
    private static readonly Geometry WorldBossCrownBaseGeometry = ParseFrozenGeometry(
        "M 11,35.5 L 37,35.5 L 37,39 L 11,39 Z");
    private static readonly PointCollection WorldBossCenterGemPoints = FreezePoints(
        new Point(24, 21), new Point(28, 26), new Point(24, 31), new Point(20, 26));

    private static readonly Geometry EventPortalArcGeometry = ParseFrozenGeometry(
        "M 24,5 A 19,19 0 1 1 5.8,29.5");
    private static readonly PointCollection EventStarOuterPoints = FreezePoints(
        new Point(24, 6), new Point(28, 18.5), new Point(41, 24), new Point(28, 29.5),
        new Point(24, 42), new Point(20, 29.5), new Point(7, 24), new Point(20, 18.5));
    private static readonly PointCollection EventStarInnerPoints = FreezePoints(
        new Point(24, 14), new Point(26.8, 21.2), new Point(34, 24), new Point(26.8, 26.8),
        new Point(24, 34), new Point(21.2, 26.8), new Point(14, 24), new Point(21.2, 21.2));
    private static readonly DoubleCollection EventPortalDashArray = FreezeDashArray(3.5, 2.5);

    // Pre-built, frozen static PointCollections & DashArrays
    private static readonly DoubleCollection RadarDashArray = FreezeDashArray(4, 3);

    private static readonly Point CubeTop = new(32, 12);
    private static readonly Point CubeRightTop = new(49, 21.5);
    private static readonly Point CubeRightBot = new(49, 41.5);
    private static readonly Point CubeBot = new(32, 51.5);
    private static readonly Point CubeLeftBot = new(15, 41.5);
    private static readonly Point CubeLeftTop = new(15, 21.5);
    private static readonly Point CubeCenter = new(32, 31.5);
    private static readonly Point[] CubeSparkles = [CubeTop, CubeCenter, CubeRightTop, CubeLeftTop];

    private static readonly PointCollection CubeTopFacePoints = FreezePoints(CubeTop, CubeRightTop, CubeCenter, CubeLeftTop);
    private static readonly PointCollection CubeLeftFacePoints = FreezePoints(CubeLeftTop, CubeCenter, CubeBot, CubeLeftBot);
    private static readonly PointCollection CubeRightFacePoints = FreezePoints(CubeRightTop, CubeRightBot, CubeBot, CubeCenter);
    private static readonly PointCollection CubeCoreDiamondPoints = FreezePoints(new Point(32, 23.5), new Point(38.5, 31.5), new Point(32, 39.5), new Point(25.5, 31.5));

    private static readonly PointCollection CrystalOuterPoints = FreezePoints(
        new Point(18, 1.5), new Point(32.5, 8.5), new Point(32.5, 15.5),
        new Point(18, 22.5), new Point(3.5, 15.5), new Point(3.5, 8.5));
    private static readonly PointCollection CrystalHaloPoints = FreezePoints(
        new Point(18, 0), new Point(35, 8), new Point(35, 16),
        new Point(18, 24), new Point(1, 16), new Point(1, 8));
    private static readonly PointCollection CrystalSpecularPoints = FreezePoints(
        new Point(18, 2.5), new Point(30.5, 8.8), new Point(18, 12.2), new Point(5.5, 8.8));
    private static readonly PointCollection CrystalCorePoints = FreezePoints(
        new Point(18, 6.5), new Point(24.5, 12), new Point(18, 17.5), new Point(11.5, 12));

    private static readonly PointCollection BoltPoints = FreezePoints(
        new Point(13.5, 2), new Point(5, 13.5), new Point(11.2, 13.5),
        new Point(9.5, 22), new Point(19, 10.2), new Point(12.8, 10.2));
    private static readonly PointCollection CoinDiamondPoints = FreezePoints(
        new Point(12, 6.5), new Point(16, 12), new Point(12, 17.5), new Point(8, 12));
    private static readonly PointCollection ApDiamondPoints = FreezePoints(
        new Point(12, 7.5), new Point(14.5, 12), new Point(12, 15.5), new Point(9.5, 12));
    private static readonly PointCollection CrystalBadgeOuterPoints = FreezePoints(
        new Point(12, 2), new Point(19.5, 9), new Point(16.5, 21.5), new Point(7.5, 21.5), new Point(4.5, 9));
    private static readonly PointCollection CrystalBadgeTopPoints = FreezePoints(
        new Point(12, 3), new Point(18, 9), new Point(12, 12.5), new Point(6, 9));
    private static readonly PointCollection CubeBadgeTopPoints = FreezePoints(
        new Point(12, 2.5), new Point(20.5, 7.2), new Point(12, 12), new Point(3.5, 7.2));
    private static readonly PointCollection CubeBadgeLeftPoints = FreezePoints(
        new Point(3.5, 7.2), new Point(12, 12), new Point(12, 21.5), new Point(3.5, 16.8));
    private static readonly PointCollection CubeBadgeRightPoints = FreezePoints(
        new Point(20.5, 7.2), new Point(20.5, 16.8), new Point(12, 21.5), new Point(12, 12));
    private static readonly PointCollection DispelPoints = FreezePoints(
        new Point(12, 2), new Point(14.5, 9.5), new Point(22, 12), new Point(14.5, 14.5),
        new Point(12, 22), new Point(9.5, 14.5), new Point(2, 12), new Point(9.5, 9.5));
    private static readonly PointCollection DefaultDiamondPoints = FreezePoints(
        new Point(12, 3), new Point(21, 12), new Point(12, 21), new Point(3, 12));

    // Frequently reused frozen gradients
    private static readonly LinearGradientBrush KeyGoldGradient = CreateFrozenLinearGradient(
        Color.FromRgb(0xFE, 0xF0, 0x8A), Color.FromRgb(0xD9, 0x77, 0x06), new Point(0, 0), new Point(1, 1));
    private static readonly LinearGradientBrush UnlitCrystalGradient = CreateFrozenLinearGradient(
        Color.FromArgb(0x45, 0x33, 0x41, 0x55), Color.FromArgb(0x60, 0x0F, 0x17, 0x2A), new Point(0, 0), new Point(0, 1));
    private static readonly LinearGradientBrush ActionSlotBgGradient = CreateFrozenLinearGradient(
        Color.FromRgb(0x17, 0x20, 0x35), Color.FromRgb(0x08, 0x0C, 0x16), 90);
    private static readonly LinearGradientBrush ActionSlotCdFrameGradient = CreateFrozenLinearGradient(
        Color.FromRgb(0x47, 0x55, 0x69), Color.FromRgb(0x1E, 0x29, 0x3B), 90);
    private static readonly LinearGradientBrush ActionSlotGlossCdGradient = CreateFrozenLinearGradient(
        Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 90);
    private static readonly LinearGradientBrush ActionSlotGlossReadyGradient = CreateFrozenLinearGradient(
        Color.FromArgb(0x2C, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 90);
    private static readonly LinearGradientBrush AuraBottomScrimGradient = CreateFrozenLinearGradient(
        Color.FromArgb(0x00, 0x05, 0x08, 0x12), Color.FromArgb(0xCC, 0x05, 0x08, 0x12), new Point(0, 0.25), new Point(0, 1.0));

    /// <summary>
    /// Returns a cached, frozen <see cref="SolidColorBrush"/> for <paramref name="color"/>.
    /// Eliminates per-frame SolidColorBrush heap allocations and WPF change-tracking overhead.
    /// </summary>
    public static SolidColorBrush GetFrozenBrush(Color color)
    {
        if (SolidBrushCache.TryGetValue(color, out var cached))
        {
            return cached;
        }

        var brush = new SolidColorBrush(color);
        if (brush.CanFreeze)
        {
            brush.Freeze();
        }

        if (SolidBrushCache.Count < MaxSolidBrushCacheEntries)
        {
            SolidBrushCache.TryAdd(color, brush);
        }

        return brush;
    }

    public static LinearGradientBrush CreateFrozenLinearGradient(Color start, Color end, double angle)
    {
        double safeAngle = double.IsNaN(angle) || double.IsInfinity(angle) ? 0.0 : angle;
        var key = (start, end, (int)Math.Round(safeAngle * 100.0));
        if (AngleLinearGradientCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var brush = new LinearGradientBrush(start, end, safeAngle);
        if (brush.CanFreeze)
        {
            brush.Freeze();
        }

        if (AngleLinearGradientCache.Count < MaxGradientCacheEntries)
        {
            AngleLinearGradientCache.TryAdd(key, brush);
        }

        return brush;
    }

    public static LinearGradientBrush CreateFrozenLinearGradient(Color start, Color end, Point startPoint, Point endPoint)
    {
        var key = (start, end, startPoint, endPoint);
        if (PointLinearGradientCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var brush = new LinearGradientBrush(start, end, startPoint, endPoint);
        if (brush.CanFreeze)
        {
            brush.Freeze();
        }

        if (PointLinearGradientCache.Count < MaxGradientCacheEntries)
        {
            PointLinearGradientCache.TryAdd(key, brush);
        }

        return brush;
    }

    public static RadialGradientBrush CreateFrozenRadialGradient(Color center, Color edge)
    {
        var key = (center, edge);
        if (RadialGradientCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var brush = new RadialGradientBrush(center, edge);
        if (brush.CanFreeze)
        {
            brush.Freeze();
        }

        if (RadialGradientCache.Count < MaxGradientCacheEntries)
        {
            RadialGradientCache.TryAdd(key, brush);
        }

        return brush;
    }

    private static RadialGradientBrush CreateFrozenRadialGradient3(
        Color stop0, double offset0,
        Color stop1, double offset1,
        Color stop2, double offset2)
    {
        var brush = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 0.5),
            Center = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        brush.GradientStops.Add(new GradientStop(stop0, offset0));
        brush.GradientStops.Add(new GradientStop(stop1, offset1));
        brush.GradientStops.Add(new GradientStop(stop2, offset2));
        if (brush.CanFreeze)
        {
            brush.Freeze();
        }

        return brush;
    }

    private static Geometry ParseFrozenGeometry(string pathData)
    {
        var geo = Geometry.Parse(pathData);
        if (geo.CanFreeze && !geo.IsFrozen)
        {
            geo.Freeze();
        }

        return geo;
    }

    private static PointCollection FreezePoints(params Point[] points)
    {
        var col = new PointCollection(points);
        if (col.CanFreeze)
        {
            col.Freeze();
        }

        return col;
    }

    private static DoubleCollection FreezeDashArray(params double[] values)
    {
        var col = new DoubleCollection(values);
        if (col.CanFreeze)
        {
            col.Freeze();
        }

        return col;
    }

    private static double SafeDimension(double value, double fallback, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return Math.Clamp(fallback, min, max);
        }

        return Math.Clamp(value, min, max);
    }

    private static double SafeNonNegative(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
        {
            return 0.0;
        }

        return value;
    }

    /// <summary>
    /// 3D Isometric Glowing Vector Cube with 3 lit polygon faces (top cyan/gold highlight,
    /// left violet midtone, right deep abyssal shade), glowing inner crystal diamond,
    /// glowing corner highlights, and concentric radar pulse rings when nearby.
    /// </summary>
    public static FrameworkElement BuildHiddenCubeEmblem(bool nearby, double size, Color primary, Color accent)
    {
        double safeSize = SafeDimension(size, 32, 8, 256);
        var canvas = new Canvas { Width = 64, Height = 64 };

        // Soft ambient radial aura behind cube (pure vector gradient, zero BlurEffect)
        var glowBrush = CreateFrozenRadialGradient3(
            WithAlpha(nearby ? primary : accent, nearby ? (byte)0x88 : (byte)0x42), 0.0,
            WithAlpha(accent, nearby ? (byte)0x38 : (byte)0x18), 0.58,
            Color.FromArgb(0x00, accent.R, accent.G, accent.B), 1.0);
        var auraEllipse = new Ellipse { Width = 62, Height = 62, Fill = glowBrush };
        Canvas.SetLeft(auraEllipse, 1);
        Canvas.SetTop(auraEllipse, 1);
        canvas.Children.Add(auraEllipse);

        // Concentric radar rings when a Hidden Cube is nearby
        if (nearby)
        {
            var outerRing = new Ellipse
            {
                Width = 60,
                Height = 60,
                Stroke = GetFrozenBrush(WithAlpha(primary, 0x88)),
                StrokeThickness = 1.2,
                StrokeDashArray = RadarDashArray
            };
            Canvas.SetLeft(outerRing, 2);
            Canvas.SetTop(outerRing, 2);
            canvas.Children.Add(outerRing);

            var innerRing = new Ellipse
            {
                Width = 48,
                Height = 48,
                Stroke = GetFrozenBrush(WithAlpha(Lighten(primary, 0.35), 0xAA)),
                StrokeThickness = 1.1
            };
            Canvas.SetLeft(innerRing, 8);
            Canvas.SetTop(innerRing, 8);
            canvas.Children.Add(innerRing);
        }

        // Top Face (bright cyan / golden highlight)
        var topFill = CreateFrozenLinearGradient(
            nearby ? Color.FromRgb(0xFE, 0xF0, 0x8A) : Lighten(primary, 0.45),
            primary,
            new Point(0.2, 0),
            new Point(0.8, 1));
        canvas.Children.Add(new Polygon
        {
            Points = CubeTopFacePoints,
            Fill = topFill,
            Stroke = GetFrozenBrush(WithAlpha(Lighten(primary, 0.55), 0xE6)),
            StrokeThickness = 0.9,
            StrokeLineJoin = PenLineJoin.Round
        });

        // Left Face (violet / aether midtone)
        var leftFill = CreateFrozenLinearGradient(
            Lighten(accent, 0.15),
            Darken(accent, 0.28),
            new Point(0, 0),
            new Point(1, 1));
        canvas.Children.Add(new Polygon
        {
            Points = CubeLeftFacePoints,
            Fill = leftFill,
            Stroke = GetFrozenBrush(WithAlpha(Lighten(accent, 0.35), 0xCC)),
            StrokeThickness = 0.9,
            StrokeLineJoin = PenLineJoin.Round
        });

        // Right Face (deep abyssal shade)
        var rightFill = CreateFrozenLinearGradient(
            Darken(accent, 0.38),
            Color.FromRgb(0x0B, 0x10, 0x26),
            new Point(0, 0),
            new Point(1, 1));
        canvas.Children.Add(new Polygon
        {
            Points = CubeRightFacePoints,
            Fill = rightFill,
            Stroke = GetFrozenBrush(WithAlpha(primary, 0x99)),
            StrokeThickness = 0.9,
            StrokeLineJoin = PenLineJoin.Round
        });

        // Glowing central Y-ridge seam highlight
        canvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = CubeSeamGeometry,
            Stroke = GetFrozenBrush(WithAlpha(nearby ? Color.FromRgb(0xEC, 0xFE, 0xFF) : Lighten(primary, 0.55), 0xDD)),
            StrokeThickness = 1.35,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });

        // Inner Glowing Aether Crystal Diamond at the core
        canvas.Children.Add(new Polygon
        {
            Points = CubeCoreDiamondPoints,
            Fill = CreateFrozenLinearGradient(
                Color.FromArgb(0xF0, 0xFF, 0xFF, 0xFF),
                WithAlpha(nearby ? Color.FromRgb(0x38, 0xBD, 0xF8) : primary, 0xDD),
                new Point(0.5, 0),
                new Point(0.5, 1)),
            Stroke = GetFrozenBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF)),
            StrokeThickness = 0.8
        });

        // Specular corner sparkle vertices
        var centerSparkleBrush = GetFrozenBrush(Colors.White);
        var cornerSparkleBrush = GetFrozenBrush(Lighten(primary, 0.65));
        foreach (var pt in CubeSparkles)
        {
            bool isCenter = pt == CubeCenter;
            double r = isCenter ? 2.4 : 1.7;
            var dot = new Ellipse
            {
                Width = r * 2,
                Height = r * 2,
                Fill = isCenter ? centerSparkleBrush : cornerSparkleBrush
            };
            Canvas.SetLeft(dot, pt.X - r);
            Canvas.SetTop(dot, pt.Y - r);
            canvas.Children.Add(dot);
        }

        return new Viewbox
        {
            Width = safeSize,
            Height = safeSize,
            Stretch = Stretch.Uniform,
            Child = canvas
        };
    }

    /// <summary>
    /// Crisp golden ornate vector Key icon for Hidden Cube keys remaining.
    /// </summary>
    public static FrameworkElement BuildKeyEmblem(double size)
    {
        double safeSize = SafeDimension(size, 16, 8, 128);
        var canvas = new Canvas { Width = 24, Height = 24 };

        var keyPath = new System.Windows.Shapes.Path
        {
            Data = KeyGeometry,
            Fill = KeyGoldGradient,
            Stroke = GetFrozenBrush(Color.FromRgb(0xFF, 0xFB, 0xEB)),
            StrokeThickness = 0.65,
            StrokeLineJoin = PenLineJoin.Round
        };
        canvas.Children.Add(keyPath);

        return new Viewbox
        {
            Width = safeSize,
            Height = safeSize,
            Stretch = Stretch.Uniform,
            Child = canvas
        };
    }

    /// <summary>
    /// Crisp, high-contrast vector category emblem for the Live Boss / Event Spawn Pop-up Toast:
    /// Field Boss (crimson/amber horned boss skull + crossed blades),
    /// World Boss (ornate golden winged dragon crown + ruby gem),
    /// Event (luminous cyan/violet Aether star + rift portal rings).
    /// 100% frozen geometries &amp; brushes, zero DropShadowEffect/BlurEffect.
    /// </summary>
    public static FrameworkElement BuildTimerPopupCategoryIcon(TimerPopupKind kind, double size, bool spawned)
    {
        double safeSize = SafeDimension(size, 36, 16, 96);
        var canvas = new Canvas { Width = 48, Height = 48 };

        switch (kind)
        {
            case TimerPopupKind.FieldBoss:
            {
                Color primary = spawned ? Color.FromRgb(0xFB, 0x71, 0x85) : Color.FromRgb(0xEF, 0x44, 0x44);
                Color accent = Color.FromRgb(0xF5, 0x9E, 0x0B);

                var aura = new Ellipse
                {
                    Width = 46,
                    Height = 46,
                    Fill = CreateFrozenRadialGradient3(
                        WithAlpha(accent, spawned ? (byte)0x90 : (byte)0x55), 0.0,
                        WithAlpha(primary, spawned ? (byte)0x52 : (byte)0x28), 0.58,
                        Color.FromArgb(0x00, primary.R, primary.G, primary.B), 1.0)
                };
                Canvas.SetLeft(aura, 1);
                Canvas.SetTop(aura, 1);
                canvas.Children.Add(aura);

                // Crossed blades behind skull
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = FieldBossBladesGeometry,
                    Stroke = CreateFrozenLinearGradient(Color.FromRgb(0xFE, 0xF3, 0xC7), accent, new Point(0, 0), new Point(1, 1)),
                    StrokeThickness = 2.6,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });

                // Demon/Boss horns
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = FieldBossHornsGeometry,
                    Fill = CreateFrozenLinearGradient(Color.FromRgb(0xFD, 0xE6, 0x8A), Color.FromRgb(0xEA, 0x58, 0x0C), new Point(0.5, 0), new Point(0.5, 1)),
                    Stroke = GetFrozenBrush(Color.FromRgb(0xFF, 0xFB, 0xEB)),
                    StrokeThickness = 0.75,
                    StrokeLineJoin = PenLineJoin.Round
                });

                // Boss Skull
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = FieldBossSkullGeometry,
                    Fill = CreateFrozenLinearGradient(
                        spawned ? Color.FromRgb(0xFF, 0xE4, 0xE6) : Color.FromRgb(0xFC, 0xA5, 0xA5),
                        Color.FromRgb(0x99, 0x1B, 0x1B),
                        new Point(0.3, 0),
                        new Point(0.7, 1)),
                    Stroke = GetFrozenBrush(Color.FromRgb(0xFE, 0xCA, 0xCA)),
                    StrokeThickness = 1.05,
                    StrokeLineJoin = PenLineJoin.Round
                });

                // Glowing eyes
                var eyeBrush = GetFrozenBrush(spawned ? Color.FromRgb(0xFF, 0xFB, 0xEB) : Color.FromRgb(0xFD, 0xE0, 0x47));
                canvas.Children.Add(new System.Windows.Shapes.Path { Data = FieldBossEyeLeftGeometry, Fill = eyeBrush });
                canvas.Children.Add(new System.Windows.Shapes.Path { Data = FieldBossEyeRightGeometry, Fill = eyeBrush });

                // Jaw teeth grooves
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = FieldBossJawTeethGeometry,
                    Stroke = GetFrozenBrush(Color.FromRgb(0x1E, 0x09, 0x0E)),
                    StrokeThickness = 1.5
                });
                break;
            }

            case TimerPopupKind.WorldBoss:
            {
                Color goldBright = Color.FromRgb(0xFE, 0xF0, 0x8A);
                Color goldMid = Color.FromRgb(0xF5, 0x9E, 0x0B);
                Color goldDeep = Color.FromRgb(0xB4, 0x53, 0x09);

                var aura = new Ellipse
                {
                    Width = 46,
                    Height = 46,
                    Fill = CreateFrozenRadialGradient3(
                        WithAlpha(goldBright, spawned ? (byte)0x9C : (byte)0x5C), 0.0,
                        WithAlpha(goldMid, spawned ? (byte)0x55 : (byte)0x2A), 0.58,
                        Color.FromArgb(0x00, goldMid.R, goldMid.G, goldMid.B), 1.0)
                };
                Canvas.SetLeft(aura, 1);
                Canvas.SetTop(aura, 1);
                canvas.Children.Add(aura);

                // Ornate flared dragon wings flanking the crown
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = WorldBossWingsGeometry,
                    Fill = CreateFrozenLinearGradient(goldBright, goldDeep, new Point(0, 0), new Point(1, 1)),
                    Stroke = GetFrozenBrush(Color.FromRgb(0xFF, 0xFB, 0xEB)),
                    StrokeThickness = 0.75,
                    StrokeLineJoin = PenLineJoin.Round
                });

                // Ornate multi-spired golden sovereign crown
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = WorldBossCrownGeometry,
                    Fill = CreateFrozenLinearGradient(goldBright, goldMid, new Point(0.5, 0), new Point(0.5, 1)),
                    Stroke = GetFrozenBrush(Color.FromRgb(0xFF, 0xFB, 0xEB)),
                    StrokeThickness = 1.1,
                    StrokeLineJoin = PenLineJoin.Round
                });

                // Crown base band
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = WorldBossCrownBaseGeometry,
                    Fill = CreateFrozenLinearGradient(goldMid, goldDeep, new Point(0, 0), new Point(1, 0)),
                    Stroke = GetFrozenBrush(goldBright),
                    StrokeThickness = 0.8
                });

                // Radiant center ruby/amber gem
                canvas.Children.Add(new Polygon
                {
                    Points = WorldBossCenterGemPoints,
                    Fill = CreateFrozenLinearGradient(
                        spawned ? Colors.White : Color.FromRgb(0xFD, 0xA4, 0xAF),
                        Color.FromRgb(0xDC, 0x26, 0x26),
                        new Point(0.5, 0),
                        new Point(0.5, 1)),
                    Stroke = GetFrozenBrush(Color.FromRgb(0xFF, 0xFB, 0xEB)),
                    StrokeThickness = 0.9
                });

                // Crown spire pearls
                var pearlBrush = GetFrozenBrush(Colors.White);
                var pTop = new Ellipse { Width = 3.8, Height = 3.8, Fill = pearlBrush };
                Canvas.SetLeft(pTop, 22.1); Canvas.SetTop(pTop, 6.8);
                canvas.Children.Add(pTop);
                break;
            }

            default: // Event (luminous cyan/violet star + rift portal emblem)
            {
                Color cyan = Color.FromRgb(0x38, 0xBD, 0xF8);
                Color violet = Color.FromRgb(0xA8, 0x55, 0xF7);

                var aura = new Ellipse
                {
                    Width = 46,
                    Height = 46,
                    Fill = CreateFrozenRadialGradient3(
                        WithAlpha(cyan, spawned ? (byte)0x99 : (byte)0x5C), 0.0,
                        WithAlpha(violet, spawned ? (byte)0x55 : (byte)0x2E), 0.60,
                        Color.FromArgb(0x00, violet.R, violet.G, violet.B), 1.0)
                };
                Canvas.SetLeft(aura, 1);
                Canvas.SetTop(aura, 1);
                canvas.Children.Add(aura);

                // Dashed outer rift portal ring
                var outerRing = new Ellipse
                {
                    Width = 38,
                    Height = 38,
                    Stroke = GetFrozenBrush(WithAlpha(violet, spawned ? (byte)0xEE : (byte)0xBB)),
                    StrokeThickness = 1.6,
                    StrokeDashArray = EventPortalDashArray
                };
                Canvas.SetLeft(outerRing, 5);
                Canvas.SetTop(outerRing, 5);
                canvas.Children.Add(outerRing);

                // Swirling inner portal arc
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = EventPortalArcGeometry,
                    Stroke = CreateFrozenLinearGradient(Color.FromRgb(0xE0, 0xF2, 0xFE), cyan, new Point(0, 0), new Point(1, 1)),
                    StrokeThickness = 1.8,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });

                // Luminous 4-point Aether star
                canvas.Children.Add(new Polygon
                {
                    Points = EventStarOuterPoints,
                    Fill = CreateFrozenLinearGradient(Color.FromRgb(0xE0, 0xF2, 0xFE), violet, new Point(0.2, 0), new Point(0.8, 1)),
                    Stroke = GetFrozenBrush(Color.FromRgb(0xEC, 0xFE, 0xFF)),
                    StrokeThickness = 1.0,
                    StrokeLineJoin = PenLineJoin.Round
                });

                // Bright white-cyan core star
                canvas.Children.Add(new Polygon
                {
                    Points = EventStarInnerPoints,
                    Fill = GetFrozenBrush(spawned ? Colors.White : Color.FromArgb(0xEE, 0xEC, 0xFE, 0xFF))
                });
                break;
            }
        }

        return new Viewbox
        {
            Width = safeSize,
            Height = safeSize,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = canvas
        };
    }

    /// <summary>
    /// Faceted glowing Aether Diamond/Crystal pip for Class Stacks.
    /// </summary>
    public static FrameworkElement BuildCrystalPip(bool lit, double w, double h, Color accent)
    {
        double cw = SafeDimension(w, 24, 12, 160);
        double ch = SafeDimension(h, 18, 12, 160);
        var canvas = new Canvas { Width = 36, Height = 24 };

        if (lit)
        {
            canvas.Children.Add(new Polygon
            {
                Points = CrystalHaloPoints,
                Fill = GetFrozenBrush(WithAlpha(accent, 0x3C))
            });
        }

        // Main faceted body
        var bodyFill = lit
            ? CreateFrozenLinearGradient(Lighten(accent, 0.45), Darken(accent, 0.25), new Point(0.2, 0), new Point(0.8, 1))
            : UnlitCrystalGradient;

        canvas.Children.Add(new Polygon
        {
            Points = CrystalOuterPoints,
            Fill = bodyFill,
            Stroke = GetFrozenBrush(lit ? Lighten(accent, 0.65) : Color.FromArgb(0x55, 0x64, 0x74, 0x8B)),
            StrokeThickness = lit ? 1.3 : 1.0,
            StrokeLineJoin = PenLineJoin.Round
        });

        // Top specular facet
        canvas.Children.Add(new Polygon
        {
            Points = CrystalSpecularPoints,
            Fill = GetFrozenBrush(lit ? Color.FromArgb(0x78, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF))
        });

        // Inner bright crystal core when lit
        if (lit)
        {
            canvas.Children.Add(new Polygon
            {
                Points = CrystalCorePoints,
                Fill = CreateFrozenLinearGradient(
                    Color.FromArgb(0xF0, 0xFF, 0xFF, 0xFF),
                    WithAlpha(Lighten(accent, 0.35), 0xCC),
                    new Point(0.5, 0),
                    new Point(0.5, 1))
            });
        }

        return new Viewbox
        {
            Width = cw,
            Height = ch,
            Stretch = Stretch.Fill,
            Margin = new Thickness(1.5, 0, 1.5, 0),
            Child = canvas
        };
    }

    /// <summary>
    /// True MMO Action Bar Skill Slot: beveled obsidian frame, full-bleed PlayNC Skill Icon
    /// (or crisp category vector emblem — NEVER ugly text abbreviations!), dark vertical cooldown
    /// sweep curtain proportional to RemainingSeconds/TotalSeconds, glowing ready rim,
    /// corner keycap badge, and bold countdown timer.
    /// </summary>
    public static FrameworkElement BuildActionBarSlot(
        BitmapImage? icon,
        string skillName,
        string hotkey,
        double remainingSeconds,
        double totalSeconds,
        double slotSize,
        Color accent,
        double cdFontSize,
        int slotIndex = 0,
        bool showKeybind = true,
        bool showCooldownNumber = true)
    {
        double safeSlot = SafeDimension(slotSize, 40, 20, 128);
        double safeRem = SafeNonNegative(remainingSeconds);
        double safeTotalRaw = SafeNonNegative(totalSeconds);
        bool compactSlot = safeSlot < 34;

        bool onCd = safeRem > 0.05;
        double safeTotal = Math.Max(safeRem, safeTotalRaw > 0.1 ? safeTotalRaw : 1.0);
        double cdFraction = onCd ? Math.Clamp(safeRem / safeTotal, 0.06, 1.0) : 0.0;

        Color readyRim = Lighten(accent, 0.30);
        var frameBrush = onCd
            ? ActionSlotCdFrameGradient
            : CreateFrozenLinearGradient(Color.FromRgb(0xF5, 0xD0, 0x7A), readyRim, 45);

        double corner = Math.Clamp(safeSlot * 0.16, 4.0, 8.0);
        var outer = new Border
        {
            Width = safeSlot,
            Height = safeSlot,
            Margin = new Thickness(2, 0, 2, 0),
            CornerRadius = new CornerRadius(corner),
            BorderBrush = frameBrush,
            BorderThickness = new Thickness(onCd ? 1.1 : 1.5),
            Background = ActionSlotBgGradient,
            ClipToBounds = true,
            ToolTip = string.IsNullOrWhiteSpace(skillName) ? $"Skill {hotkey}" : skillName
        };

        var grid = new Grid();

        // Layer 1: Full-bleed PlayNC Skill Icon OR crisp category vector emblem (zero text abbreviations!)
        if (icon is not null)
        {
            var img = new Image
            {
                Source = icon,
                Stretch = Stretch.UniformToFill,
                Opacity = onCd ? 0.48 : 0.98
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            grid.Children.Add(img);
        }
        else
        {
            string kind = InferSkillVectorKind(skillName, slotIndex);
            Color embColor = InferSkillVectorColor(kind, accent);
            var embWrap = new Grid
            {
                Background = CreateFrozenRadialGradient(
                    WithAlpha(embColor, onCd ? (byte)0x26 : (byte)0x52),
                    Color.FromArgb(0x00, 0x08, 0x0C, 0x16))
            };
            var emblem = BuildVectorBadgeIcon(kind, Math.Clamp(safeSlot * 0.52, 12, 32), onCd ? Color.FromRgb(0x94, 0xA3, 0xB8) : Lighten(embColor, 0.25));
            emblem.Opacity = onCd ? 0.55 : 0.96;
            embWrap.Children.Add(emblem);
            grid.Children.Add(embWrap);
        }

        // Layer 2: Inner bevel & subtle top specular gloss
        grid.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(Math.Max(2.0, corner - 1.0)),
            BorderBrush = GetFrozenBrush(onCd ? Color.FromArgb(0x28, 0x00, 0x00, 0x00) : Color.FromArgb(0x45, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            IsHitTestVisible = false
        });
        grid.Children.Add(new Border
        {
            Height = Math.Clamp(safeSlot * 0.34, 6, safeSlot * 0.4),
            VerticalAlignment = VerticalAlignment.Top,
            Background = onCd ? ActionSlotGlossCdGradient : ActionSlotGlossReadyGradient,
            IsHitTestVisible = false
        });

        // Layer 3: Dark vertical cooldown sweep curtain proportional to RemainingSeconds / TotalSeconds
        if (onCd)
        {
            double curtainH = Math.Clamp(safeSlot * cdFraction, Math.Min(4.0, safeSlot), safeSlot);
            var curtain = new Border
            {
                Height = curtainH,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = GetFrozenBrush(Color.FromArgb(0xBC, 0x04, 0x07, 0x11)),
                BorderBrush = GetFrozenBrush(Color.FromArgb(0xDD, 0xFD, 0xE0, 0x47)),
                BorderThickness = new Thickness(0, 1.4, 0, 0),
                IsHitTestVisible = false
            };
            grid.Children.Add(curtain);
        }

        // Layer 4: Corner Keycap Badge (top-left)
        if (showKeybind)
        {
            string keyLabel = string.IsNullOrWhiteSpace(hotkey)
                ? (slotIndex + 1).ToString(CultureInfo.InvariantCulture)
                : hotkey.Trim();
            var keycap = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = compactSlot ? new Thickness(1.5, 1.5, 0, 0) : new Thickness(2, 2, 0, 0),
                Padding = compactSlot ? new Thickness(2.0, 0, 2.0, 0) : new Thickness(3.5, 0.5, 3.5, 0.5),
                CornerRadius = new CornerRadius(3),
                Background = GetFrozenBrush(Color.FromArgb(0xDD, 0x07, 0x0B, 0x15)),
                BorderBrush = GetFrozenBrush(onCd ? Color.FromArgb(0x55, 0x94, 0xA3, 0xB8) : WithAlpha(readyRim, 0x99)),
                BorderThickness = new Thickness(0.8),
                Child = new TextBlock
                {
                    Text = keyLabel,
                    Foreground = GetFrozenBrush(Color.FromRgb(0xF1, 0xF5, 0xF9)),
                    FontFamily = MonoFont,
                    FontSize = compactSlot ? Math.Clamp(safeSlot * 0.22, 7.5, 9.5) : Math.Clamp(safeSlot * 0.21, 8.5, 11.0),
                    FontWeight = FontWeights.Bold
                }
            };
            grid.Children.Add(keycap);
        }

        // Layer 5: Ready gleam indicator OR centered bold cooldown timer (compact-safe spacing)
        if (onCd && showCooldownNumber)
        {
            string cdText = safeRem >= 10.0
                ? $"{Math.Ceiling(safeRem):0}"
                : $"{safeRem:0.0}";

            double minCdFont = compactSlot ? 8.0 : 10.0;
            double maxCdFont = Math.Max(minCdFont, safeSlot * 0.34);
            double effectiveCdFont = SafeDimension(cdFontSize, safeSlot * 0.28, minCdFont, maxCdFont);

            var cdPill = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = compactSlot ? VerticalAlignment.Bottom : VerticalAlignment.Center,
                Margin = compactSlot
                    ? new Thickness(0, 0, 0, 1.5)
                    : new Thickness(0, showKeybind ? 6 : 0, 0, 0),
                Padding = compactSlot ? new Thickness(2.5, 0, 2.5, 0) : new Thickness(4, 1, 4, 1),
                CornerRadius = new CornerRadius(4),
                Background = GetFrozenBrush(Color.FromArgb(0xB8, 0x05, 0x08, 0x12)),
                Child = new TextBlock
                {
                    Text = cdText,
                    Foreground = GetFrozenBrush(safeRem <= 2.5 ? Color.FromRgb(0xFB, 0x71, 0x85) : Color.FromRgb(0xFD, 0xE0, 0x47)),
                    FontFamily = MonoFont,
                    FontSize = effectiveCdFont,
                    FontWeight = FontWeights.Bold
                }
            };
            grid.Children.Add(cdPill);
        }
        else if (!onCd)
        {
            double dotSize = compactSlot ? 4.0 : 5.0;
            var readyDot = new Ellipse
            {
                Width = dotSize,
                Height = dotSize,
                Fill = GetFrozenBrush(Color.FromRgb(0x4A, 0xDE, 0x80)),
                Stroke = GetFrozenBrush(Color.FromArgb(0xCC, 0x05, 0x2E, 0x16)),
                StrokeThickness = 0.8,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 2.5, 2.5)
            };
            grid.Children.Add(readyDot);
        }

        outer.Child = grid;
        return outer;
    }

    /// <summary>
    /// True MMO Buff / Debuff Icon Tile (34x34 to 42x42 framed square tile):
    /// PlayNC Skill Icon or crisp vector emblem, bottom duration progress fill bar,
    /// golden corner Stack badge (x3), centered remaining seconds, and emerald/crimson/amber glow border.
    /// </summary>
    public static FrameworkElement BuildAuraTile(
        BitmapImage? icon,
        string name,
        int stacks,
        double remainingSeconds,
        double durationSeconds,
        bool isDebuff,
        bool dispellable,
        double tileSize,
        double fontSize)
    {
        double safeTile = SafeDimension(tileSize, 36, 20, 96);
        double safeRem = SafeNonNegative(remainingSeconds);
        double safeDur = SafeNonNegative(durationSeconds);
        bool compactTile = safeTile < 32;

        Color borderCol = dispellable
            ? Color.FromRgb(0xF5, 0x9E, 0x0B)
            : isDebuff
                ? Color.FromRgb(0xEF, 0x44, 0x44)
                : Color.FromRgb(0x22, 0xC5, 0x5E);

        double ratio = safeDur > 0.1
            ? Math.Clamp(safeRem / safeDur, 0.0, 1.0)
            : (safeRem > 0 ? 1.0 : 0.0);

        var outer = new Border
        {
            Width = safeTile,
            Height = safeTile,
            Margin = new Thickness(0, 0, 4, 4),
            CornerRadius = new CornerRadius(Math.Clamp(safeTile * 0.16, 4.0, 7.0)),
            Background = CreateFrozenLinearGradient(
                WithAlpha(borderCol, 0x2C),
                Color.FromRgb(0x09, 0x0E, 0x1B),
                90),
            BorderBrush = GetFrozenBrush(borderCol),
            BorderThickness = new Thickness(dispellable ? 1.7 : 1.3),
            ClipToBounds = true,
            ToolTip = string.IsNullOrWhiteSpace(name)
                ? (isDebuff ? "Debuff" : "Buff")
                : $"{name} ({safeRem:0.0}s{(stacks > 1 ? $" · x{stacks}" : "")})"
        };

        var grid = new Grid();

        // Layer 1: Skill Icon or crisp vector Buff/Debuff emblem
        if (icon is not null)
        {
            var img = new Image { Source = icon, Stretch = Stretch.UniformToFill, Opacity = 0.92 };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            grid.Children.Add(img);
        }
        else
        {
            string vecKind = InferAuraVectorKind(name, isDebuff, dispellable);
            var emb = BuildVectorBadgeIcon(vecKind, Math.Clamp(safeTile * 0.54, 12, 24), Lighten(borderCol, 0.22));
            emb.Margin = new Thickness(0, 0, 0, compactTile ? 2.5 : 4);
            grid.Children.Add(emb);
        }

        // Layer 2: Dark bottom scrim for legible countdown text
        grid.Children.Add(new Border
        {
            Background = AuraBottomScrimGradient,
            IsHitTestVisible = false
        });

        // Layer 3: Centered / lower-center remaining seconds
        if (safeRem > 0.05)
        {
            string secText = safeRem >= 60
                ? $"{Math.Floor(safeRem / 60):0}m"
                : safeRem >= 10
                    ? $"{safeRem:0}"
                    : $"{safeRem:0.0}";

            double minSecFont = compactTile ? 8.0 : 9.5;
            double maxSecFont = Math.Max(minSecFont, safeTile * 0.30);
            double effectiveSecFont = SafeDimension(fontSize, safeTile * 0.27, minSecFont, maxSecFont);

            grid.Children.Add(new TextBlock
            {
                Text = secText,
                Foreground = GetFrozenBrush(safeRem <= 3.0 && isDebuff ? Color.FromRgb(0xFE, 0xCA, 0xCA) : Colors.White),
                FontFamily = MonoFont,
                FontSize = effectiveSecFont,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, compactTile ? 3.5 : 4.5)
            });
        }

        // Layer 4: Golden corner Stack badge (x3)
        if (stacks > 1)
        {
            var stackBadge = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 1.5, 1.5, 0),
                Padding = compactTile ? new Thickness(1.5, 0, 1.5, 0) : new Thickness(2.5, 0, 2.5, 0),
                CornerRadius = new CornerRadius(3),
                Background = GetFrozenBrush(Color.FromArgb(0xE8, 0x14, 0x10, 0x06)),
                BorderBrush = GetFrozenBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                BorderThickness = new Thickness(0.8),
                Child = new TextBlock
                {
                    Text = $"x{stacks}",
                    Foreground = GetFrozenBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
                    FontFamily = MonoFont,
                    FontSize = Math.Clamp(safeTile * 0.22, 7.5, 10.0),
                    FontWeight = FontWeights.Bold
                }
            };
            grid.Children.Add(stackBadge);
        }

        // Layer 5: Bottom duration progress bar
        var barTrack = new Border
        {
            Height = compactTile ? 2.5 : 3.2,
            VerticalAlignment = VerticalAlignment.Bottom,
            Background = GetFrozenBrush(Color.FromArgb(0xAA, 0x05, 0x08, 0x12)),
            IsHitTestVisible = false
        };
        if (ratio > 0.01)
        {
            var barGrid = new Grid();
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0, 1.0 - ratio), GridUnitType.Star) });
            var fill = new Border
            {
                Background = CreateFrozenLinearGradient(borderCol, Lighten(borderCol, 0.35), 0)
            };
            Grid.SetColumn(fill, 0);
            barGrid.Children.Add(fill);
            barTrack.Child = barGrid;
        }
        grid.Children.Add(barTrack);

        outer.Child = grid;
        return outer;
    }

    /// <summary>
    /// Authentic Aion 2 Rarity Framed Item Slot (Heroic=Red, Unique=Gold, Special=Cyan, Rare=Blue)
    /// with PlayNC item icon or faceted rarity crystal/chest vector art + inner glow.
    /// </summary>
    public static FrameworkElement BuildRarityItemSlot(BitmapImage? icon, string? rarity, double size)
    {
        double safeSize = SafeDimension(size, 28, 12, 128);
        Color rCol = ResolveRarityColor(rarity);

        var frame = new Border
        {
            Width = safeSize,
            Height = safeSize,
            CornerRadius = new CornerRadius(Math.Clamp(safeSize * 0.18, 3.0, 12.0)),
            BorderBrush = CreateFrozenLinearGradient(Lighten(rCol, 0.28), Darken(rCol, 0.20), 45),
            BorderThickness = new Thickness(safeSize >= 30 ? 1.5 : 1.1),
            Background = CreateFrozenRadialGradient(
                WithAlpha(rCol, 0x42),
                Color.FromRgb(0x0B, 0x10, 0x1E)),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Center
        };

        var grid = new Grid();
        if (icon is not null)
        {
            var img = new Image { Source = icon, Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            grid.Children.Add(img);
        }
        else
        {
            string kind = (rarity ?? "").Trim().ToLowerInvariant() is "heroic" or "epic" or "unique"
                ? "chest"
                : "crystal";
            grid.Children.Add(BuildVectorBadgeIcon(kind, Math.Clamp(safeSize * 0.62, 10, 26), Lighten(rCol, 0.18)));
        }

        // Top-left rarity gem glint
        double glintSize = Math.Clamp(safeSize * 0.24, 4.0, safeSize * 0.40);
        var glint = new Polygon
        {
            Points = FreezePoints(new Point(0, 0), new Point(glintSize, 0), new Point(0, glintSize)),
            Fill = GetFrozenBrush(WithAlpha(Lighten(rCol, 0.35), 0xCC)),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false
        };
        grid.Children.Add(glint);

        frame.Child = grid;
        return frame;
    }

    /// <summary>
    /// Crisp framed mini skill icon (for Damage Numbers, Damage Taken, Death Recap, Skill Popups, Class Stacks).
    /// Renders loaded PlayNC icon or crisp vector fallback emblem — never blank!
    /// </summary>
    public static Border BuildFramedSkillIcon(
        BitmapImage? icon,
        string fallbackKind,
        double size,
        Color accentColor)
    {
        double safeSize = SafeDimension(size, 24, 12, 128);
        var box = new Border
        {
            Width = safeSize,
            Height = safeSize,
            CornerRadius = new CornerRadius(Math.Clamp(safeSize * 0.2, 3.0, 12.0)),
            BorderBrush = GetFrozenBrush(WithAlpha(accentColor, 0xBB)),
            BorderThickness = new Thickness(1),
            Background = CreateFrozenRadialGradient(
                WithAlpha(accentColor, 0x3A),
                Color.FromRgb(0x0B, 0x10, 0x1D)),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (icon is not null)
        {
            var img = new Image { Source = icon, Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            box.Child = img;
        }
        else
        {
            box.Child = BuildVectorBadgeIcon(fallbackKind, Math.Clamp(safeSize * 0.64, 9, 24), Lighten(accentColor, 0.25));
        }

        return box;
    }

    /// <summary>
    /// Crisp WPF Path/Polygon vector icons for all MMO HUD categories:
    /// "wing", "crown", "shield", "skull", "chain", "bolt", "coin", "ap",
    /// "crystal", "target", "cube", "sword", "flame", "buff", "dispel", "chest", "clock".
    /// </summary>
    public static FrameworkElement BuildVectorBadgeIcon(string kind, double size, Color color)
    {
        double safeSize = SafeDimension(size, 16, 8, 128);
        var canvas = new Canvas { Width = 24, Height = 24 };
        var fillGrad = CreateFrozenLinearGradient(Lighten(color, 0.32), Darken(color, 0.15), new Point(0, 0), new Point(1, 1));
        var brightStroke = GetFrozenBrush(Lighten(color, 0.55));
        string normalized = (kind ?? "").Trim().ToLowerInvariant();

        switch (normalized)
        {
            case "wing":
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = WingGeometry,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.7,
                    StrokeLineJoin = PenLineJoin.Round
                });
                break;

            case "crown":
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = CrownGeometry,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.7,
                    StrokeLineJoin = PenLineJoin.Round
                });
                break;

            case "shield":
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = ShieldOuterGeometry,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.9,
                    StrokeLineJoin = PenLineJoin.Round
                });
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = ShieldHighlightGeometry,
                    Fill = GetFrozenBrush(Color.FromArgb(0x36, 0xFF, 0xFF, 0xFF))
                });
                break;

            case "skull":
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = SkullGeometry,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.75
                });
                var skullDark = GetFrozenBrush(Color.FromRgb(0x09, 0x0D, 0x18));
                var eyeL = new Ellipse { Width = 3.2, Height = 3.2, Fill = skullDark };
                Canvas.SetLeft(eyeL, 7.2); Canvas.SetTop(eyeL, 10.2);
                var eyeR = new Ellipse { Width = 3.2, Height = 3.2, Fill = skullDark };
                Canvas.SetLeft(eyeR, 13.6); Canvas.SetTop(eyeR, 10.2);
                canvas.Children.Add(eyeL);
                canvas.Children.Add(eyeR);
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = SkullTeethGeometry,
                    Stroke = skullDark,
                    StrokeThickness = 1.1
                });
                break;

            case "chain":
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = ChainGeometry,
                    Stroke = fillGrad,
                    StrokeThickness = 2.4,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
                break;

            case "bolt":
                canvas.Children.Add(new Polygon
                {
                    Points = BoltPoints,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.75,
                    StrokeLineJoin = PenLineJoin.Round
                });
                break;

            case "coin":
                var coinOuter = new Ellipse
                {
                    Width = 19,
                    Height = 19,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 1.2
                };
                Canvas.SetLeft(coinOuter, 2.5); Canvas.SetTop(coinOuter, 2.5);
                canvas.Children.Add(coinOuter);
                canvas.Children.Add(new Polygon
                {
                    Points = CoinDiamondPoints,
                    Fill = GetFrozenBrush(Color.FromArgb(0xCC, 0x0F, 0x17, 0x2A)),
                    Stroke = brightStroke,
                    StrokeThickness = 0.7
                });
                break;

            case "ap":
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = ApStarGeometry,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.8,
                    StrokeLineJoin = PenLineJoin.Round
                });
                canvas.Children.Add(new Polygon
                {
                    Points = ApDiamondPoints,
                    Fill = GetFrozenBrush(Color.FromArgb(0xD8, 0xFF, 0xFF, 0xFF))
                });
                break;

            case "crystal":
                canvas.Children.Add(new Polygon
                {
                    Points = CrystalBadgeOuterPoints,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.9,
                    StrokeLineJoin = PenLineJoin.Round
                });
                canvas.Children.Add(new Polygon
                {
                    Points = CrystalBadgeTopPoints,
                    Fill = GetFrozenBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF))
                });
                break;

            case "target":
                var ring = new Ellipse { Width = 15, Height = 15, Stroke = fillGrad, StrokeThickness = 1.9 };
                Canvas.SetLeft(ring, 4.5); Canvas.SetTop(ring, 4.5);
                canvas.Children.Add(ring);
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = TargetCrosshairGeometry,
                    Stroke = brightStroke,
                    StrokeThickness = 1.8,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
                var centerDot = new Ellipse { Width = 4.5, Height = 4.5, Fill = fillGrad };
                Canvas.SetLeft(centerDot, 9.75); Canvas.SetTop(centerDot, 9.75);
                canvas.Children.Add(centerDot);
                break;

            case "cube":
                canvas.Children.Add(new Polygon
                {
                    Points = CubeBadgeTopPoints,
                    Fill = GetFrozenBrush(Lighten(color, 0.35)),
                    Stroke = brightStroke,
                    StrokeThickness = 0.7
                });
                canvas.Children.Add(new Polygon
                {
                    Points = CubeBadgeLeftPoints,
                    Fill = GetFrozenBrush(color),
                    Stroke = brightStroke,
                    StrokeThickness = 0.7
                });
                canvas.Children.Add(new Polygon
                {
                    Points = CubeBadgeRightPoints,
                    Fill = GetFrozenBrush(Darken(color, 0.35)),
                    Stroke = brightStroke,
                    StrokeThickness = 0.7
                });
                break;

            case "sword":
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = SwordGeometry,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.75,
                    StrokeLineJoin = PenLineJoin.Round
                });
                break;

            case "flame":
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = FlameGeometry,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.75
                });
                break;

            case "buff":
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = BuffChevronGeometry,
                    Stroke = fillGrad,
                    StrokeThickness = 2.6,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
                break;

            case "dispel":
                canvas.Children.Add(new Polygon
                {
                    Points = DispelPoints,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.75
                });
                break;

            case "chest":
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = ChestGeometry,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.9
                });
                var chestDark = GetFrozenBrush(Color.FromRgb(0x0B, 0x10, 0x1D));
                canvas.Children.Add(new Line { X1 = 3, Y1 = 11.5, X2 = 21, Y2 = 11.5, Stroke = chestDark, StrokeThickness = 1.6 });
                var clasp = new Rectangle
                {
                    Width = 4.2,
                    Height = 5.2,
                    RadiusX = 1,
                    RadiusY = 1,
                    Fill = GetFrozenBrush(Color.FromRgb(0xFE, 0xF0, 0x8A)),
                    Stroke = chestDark,
                    StrokeThickness = 0.8
                };
                Canvas.SetLeft(clasp, 9.9); Canvas.SetTop(clasp, 9.2);
                canvas.Children.Add(clasp);
                break;

            case "clock":
                var dial = new Ellipse
                {
                    Width = 18,
                    Height = 18,
                    Stroke = fillGrad,
                    StrokeThickness = 1.9,
                    Fill = GetFrozenBrush(WithAlpha(color, 0x22))
                };
                Canvas.SetLeft(dial, 3); Canvas.SetTop(dial, 3);
                canvas.Children.Add(dial);
                canvas.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = ClockHandsGeometry,
                    Stroke = brightStroke,
                    StrokeThickness = 1.9,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
                break;

            default:
                canvas.Children.Add(new Polygon
                {
                    Points = DefaultDiamondPoints,
                    Fill = fillGrad,
                    Stroke = brightStroke,
                    StrokeThickness = 0.85
                });
                break;
        }

        return new Viewbox
        {
            Width = safeSize,
            Height = safeSize,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = canvas
        };
    }

    public static string InferSkillVectorKind(string? skillName, int index = 0)
    {
        string n = (skillName ?? "").Trim().ToLowerInvariant();
        if (n.Contains("shield") || n.Contains("stance") || n.Contains("guard") || n.Contains("aegis") || n.Contains("barrier") || n.Contains("iron") || n.Contains("block") || n.Contains("schutz"))
            return "shield";
        if (n.Contains("dash") || n.Contains("wing") || n.Contains("flight") || n.Contains("glide") || n.Contains("leap") || n.Contains("evade") || n.Contains("sprint"))
            return "wing";
        if (n.Contains("lightning") || n.Contains("thunder") || n.Contains("shock") || n.Contains("bolt") || n.Contains("storm") || n.Contains("spark") || n.Contains("blitz"))
            return "bolt";
        if (n.Contains("burn") || n.Contains("flame") || n.Contains("fire") || n.Contains("wrath") || n.Contains("inferno") || n.Contains("blaze") || n.Contains("curse"))
            return "flame";
        if (n.Contains("aether") || n.Contains("soul") || n.Contains("mana") || n.Contains("spirit") || n.Contains("crystal") || n.Contains("void") || n.Contains("resonance"))
            return "crystal";
        if (n.Contains("strike") || n.Contains("cleave") || n.Contains("slash") || n.Contains("blade") || n.Contains("breaker") || n.Contains("smash") || n.Contains("pierce") || n.Contains("cut"))
            return "sword";

        int positiveIdx = Math.Abs(index);
        return (positiveIdx % 5) switch
        {
            0 => "sword",
            1 => "bolt",
            2 => "crystal",
            3 => "flame",
            _ => "shield"
        };
    }

    private static Color InferSkillVectorColor(string kind, Color accent) => kind switch
    {
        "shield" => Color.FromRgb(0x38, 0xBD, 0xF8),
        "wing" => Color.FromRgb(0x2D, 0xD4, 0xBF),
        "bolt" => Color.FromRgb(0xFA, 0xCC, 0x15),
        "flame" => Color.FromRgb(0xFB, 0x71, 0x85),
        "crystal" => Color.FromRgb(0xC0, 0x84, 0xFC),
        "sword" => Color.FromRgb(0x60, 0xA5, 0xFA),
        _ => accent
    };

    private static string InferAuraVectorKind(string? auraName, bool isDebuff, bool dispellable)
    {
        if (dispellable) return "dispel";
        string n = (auraName ?? "").Trim().ToLowerInvariant();
        if (n.Contains("stun") || n.Contains("root") || n.Contains("bind") || n.Contains("silence") || n.Contains("fear") || n.Contains("sleep") || n.Contains("chain"))
            return "chain";
        if (n.Contains("shield") || n.Contains("barrier") || n.Contains("guard") || n.Contains("armor"))
            return "shield";
        if (n.Contains("bleed") || n.Contains("burn") || n.Contains("curse") || n.Contains("poison") || n.Contains("dot"))
            return "flame";
        if (n.Contains("haste") || n.Contains("speed") || n.Contains("fury") || n.Contains("crit") || n.Contains("attack"))
            return "bolt";
        if (n.Contains("aether") || n.Contains("mana") || n.Contains("spirit"))
            return "crystal";

        return isDebuff ? "flame" : "buff";
    }

    public static Color ResolveRarityColor(string? rarity)
    {
        return (rarity ?? "").Trim().ToLowerInvariant() switch
        {
            "heroic" or "epic" => Color.FromRgb(0xEF, 0x44, 0x44),
            "unique" => Color.FromRgb(0xF5, 0x9E, 0x0B),
            "special" or "legend" or "legendary" => Color.FromRgb(0x38, 0xBD, 0xF8),
            "rare" => Color.FromRgb(0x60, 0xA5, 0xFA),
            _ => Color.FromRgb(0x94, 0xA3, 0xB8)
        };
    }

    public static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    public static Color Lighten(Color c, double factor)
    {
        double f = double.IsNaN(factor) || double.IsInfinity(factor) ? 0.0 : Math.Clamp(factor, 0.0, 1.0);
        byte r = (byte)Math.Clamp(c.R + (255 - c.R) * f, 0, 255);
        byte g = (byte)Math.Clamp(c.G + (255 - c.G) * f, 0, 255);
        byte b = (byte)Math.Clamp(c.B + (255 - c.B) * f, 0, 255);
        return Color.FromRgb(r, g, b);
    }

    public static Color Darken(Color c, double factor)
    {
        double f = double.IsNaN(factor) || double.IsInfinity(factor) ? 0.0 : Math.Clamp(factor, 0.0, 1.0);
        double keep = 1.0 - f;
        return Color.FromRgb(
            (byte)Math.Clamp(c.R * keep, 0, 255),
            (byte)Math.Clamp(c.G * keep, 0, 255),
            (byte)Math.Clamp(c.B * keep, 0, 255));
    }
}
