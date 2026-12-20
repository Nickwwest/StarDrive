using System;
using System.Collections.Generic;
using SDGraphics;
using SDUtils;
using Color = Microsoft.Xna.Framework.Color;
using XnaMatrix = Microsoft.Xna.Framework.Matrix;

namespace Ship_Game.UI
{
    /// <summary>
    /// The UI Scale option (1x, 2x, 3x) and the scale context a screen is handled in.
    ///
    /// A screen that opts in (GameScreen.ScalesWithUI) is laid out at the screen size divided by its scale,
    /// e.g. 1920x1080 on a 3840x2160 screen at 2x, and drawn through a matching transform, so all of its
    /// text, boxes and textures come out that many times bigger without changing its layout code.
    /// While ScreenManager loads, updates, handles input for or draws such a screen, Current is its scale:
    /// sprite batches, scissor rects, the mouse cursor, fonts and tooltips all follow it.
    /// </summary>
    public static class UIScale
    {
        public const int Max = 3;

        // the smallest layout a scaled screen is given; the game supports nothing smaller
        public const int MinLayoutWidth = 1280, MinLayoutHeight = 720;

        // per thread: a screen loaded on a worker (LoadGame loads the UniverseScreen in the background)
        // must not pick up the scale of the screen the main thread is drawing meanwhile
        [ThreadStatic] static int CurrentOnThread; // 0 until a scope sets it: 1x
        [ThreadStatic] static GameScreen CurrentScreenOnThread;

        /// <summary>The scale of the screen being handled right now on this thread, 1 outside any scaled screen</summary>
        public static int Current
        {
            get => CurrentOnThread == 0 ? 1 : CurrentOnThread;
            private set => CurrentOnThread = value;
        }

        /// <summary>
        /// The scale the game picks until the player chooses one: 2x from 1440 tall (1440p, 3440x1440 ultrawide, 4K),
        /// where the 2x layout is still at least MinLayoutHeight tall
        /// </summary>
        public static int DefaultFor(int screenWidth, int screenHeight) => screenHeight >= 2 * MinLayoutHeight ? 2 : 1;

        /// <summary>The UI Scale option: the player's choice, else the default for this screen</summary>
        public static int Setting
        {
            get
            {
                int chosen = GlobalStats.UIScale;
                return chosen is >= 1 and <= Max ? chosen : DefaultFor(GameBase.ScreenWidth, GameBase.ScreenHeight);
            }
        }

        /// <summary>
        /// The largest scale up to `wanted` that still leaves a layout of at least MinLayoutWidth x MinLayoutHeight,
        /// so a scale too big for the screen falls back to the biggest that fits
        /// </summary>
        public static int Fit(int wanted, int screenWidth, int screenHeight)
        {
            int scale = Math.Max(1, Math.Min(wanted, Max));
            while (scale > 1 && (screenWidth / scale < MinLayoutWidth || screenHeight / scale < MinLayoutHeight))
                --scale;
            return scale;
        }

        /// <summary>
        /// The scale screens that opt in get on this screen: the UI Scale option, at most what fits.
        /// For sizing that happens before a screen exists, e.g. in a constructor's base call.
        /// </summary>
        public static int ForScreens => Fit(Setting, GameBase.ScreenWidth, GameBase.ScreenHeight);

        /// <summary>The size a screen that opts in is laid out in</summary>
        public static int LayoutWidth  => GameBase.ScreenWidth  / ForScreens;
        public static int LayoutHeight => GameBase.ScreenHeight / ForScreens;

        /// <summary>The whole screen in the current scale's layout coordinates</summary>
        public static Vector2 ScreenSize => GameBase.ScreenSize / Current;

        /// <summary>The sprite transform for the current scale, or null at 1x</summary>
        public static XnaMatrix? Transform => Current > 1 ? XnaMatrix.CreateScale(Current, Current, 1f) : null;

        /// <summary>A rect in the current scale's layout coordinates, as screen pixels</summary>
        public static Rectangle ToScreen(in Rectangle r)
        {
            int s = Current;
            return s == 1 ? r : new Rectangle(r.X * s, r.Y * s, r.Width * s, r.Height * s);
        }

        /// <summary>A layout coordinate moved to the nearest whole screen pixel at the current scale, e.g. for sharp text</summary>
        public static float Snap(float layout)
        {
            int s = Current;
            return MathF.Round(layout * s) / s;
        }

        /// <summary>A point in the current scale's layout coordinates, as screen pixels</summary>
        public static Vector2 ToScreen(Vector2 pos) => Current == 1 ? pos : pos * Current;

        /// <summary>The screen being handled right now on this thread, null outside any screen (tooltips, the cursor)</summary>
        public static GameScreen CurrentScreen
        {
            get => CurrentScreenOnThread;
            private set => CurrentScreenOnThread = value;
        }

        /// <summary>
        /// Handles `screen` in its scale until disposed: `using (UIScale.Enter(screen)) screen.Draw(...)`.
        /// Scopes nest, a screen opened from a scaled screen is handled in its own scale.
        /// </summary>
        public static Scope Enter(GameScreen screen) => new(screen);

        public readonly struct Scope : IDisposable
        {
            readonly int PreviousScale;
            readonly GameScreen PreviousScreen;
            readonly InputState Input;

            internal Scope(GameScreen screen)
            {
                PreviousScale = Current;
                PreviousScreen = CurrentScreen;
                // the mouse belongs to the main thread: a screen loaded on a worker leaves it alone
                bool mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId == GameBase.MainThreadId;
                Input = mainThread ? screen?.Input : null;
                Current = screen?.LayoutScale ?? 1;
                CurrentScreen = screen;
                Input?.SetCursorScale(Current);
            }

            public void Dispose()
            {
                Current = PreviousScale;
                CurrentScreen = PreviousScreen;
                Input?.SetCursorScale(PreviousScale);
            }
        }

        ///////////////////////////////////////////////////////////////////////////////////////////
        // Debug overlay: Ctrl+Shift+F12 (GlobalStats.UIScaleDebug) draws text the UI Scale missed in
        // magenta, boxed, and logs each screen's misses once, so a walk through the menus lists them.

        public static readonly Color GapColor = Color.Magenta;
        const int MaxLoggedGapsPerScreen = 20;
        static readonly Map<string, HashSet<string>> LoggedGaps = new();


        /// <summary>
        /// TRUE if the debug overlay is on and `font` drawn now comes out smaller than the UI Scale wants.
        /// Logs it the first time per screen and text.
        /// </summary>
        public static bool IsGap(Graphics.Font font, string text)
        {
            if (!GlobalStats.UIScaleDebug)
                return false;
            int expected = ForScreens; // the size text is meant to be drawn at, as a multiple of its font
            if (expected <= 1 || font.PixelScale * Current >= expected - 0.01f)
                return false;

            string where = CurrentScreen?.GetType().Name ?? "<outside screens>";
            lock (LoggedGaps)
            {
                if (!LoggedGaps.TryGetValue(where, out HashSet<string> texts))
                    LoggedGaps.Add(where, texts = new());
                if (texts.Count < MaxLoggedGapsPerScreen && text.NotEmpty() && texts.Add(text))
                {
                    string sample = text.Length > 60 ? text.Substring(0, 60) + "..." : text;
                    Log.Write(ConsoleColor.Magenta, $"UIScale gap: {where} \"{sample.Replace('\n', ' ')}\" font={font.Name}x{font.PixelScale * Current:0.##} wants x{expected}");
                }
            }
            return true;
        }

        /// <summary>
        /// A piece of text as it lands on the screen: where, in screen pixels, and how many times bigger than
        /// its base font it is drawn. Reported to OnTextDrawn, for screen tests (UnitTests/UI/ScreenTests).
        /// Rect assumes no extra sprite batch transform beyond the UI Scale.
        /// </summary>
        public readonly record struct TextDraw(string Screen, string Text, string Font, float PixelScale, RectF Rect);

        /// <summary>When set, gets every text draw (see TextDraw). Only tests set it; null costs one check per draw.</summary>
        public static Action<TextDraw> OnTextDrawn;

        // `text` drawn with `font` at `pos` in the current layout, `extraScale` times bigger
        internal static void ReportText(Graphics.Font font, string text, Vector2 pos, float extraScale = 1f)
        {
            Action<TextDraw> report = OnTextDrawn;
            if (report == null || text.IsEmpty())
                return;
            int s = Current;
            Vector2 size = font.MeasureString(text) * (extraScale * s);
            report(new(CurrentScreen?.GetType().Name ?? "", text, font.Name, font.PixelScale * extraScale * s,
                       new RectF(pos.X * s, pos.Y * s, size.X, size.Y)));
        }

        /// <summary>Turns the debug overlay on or off, and starts its gap log over</summary>
        public static void ToggleDebug()
        {
            GlobalStats.UIScaleDebug = !GlobalStats.UIScaleDebug;
            lock (LoggedGaps)
                LoggedGaps.Clear();
            Log.Write(ConsoleColor.Magenta, $"UIScale debug overlay {(GlobalStats.UIScaleDebug ? "ON" : "OFF")}: UI Scale x{ForScreens}");
        }
    }
}
