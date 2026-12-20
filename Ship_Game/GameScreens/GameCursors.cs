using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Xna.Framework.Graphics;
using Color = Microsoft.Xna.Framework.Color;
using SDGraphics;
using Ship_Game.Data.Texture;
#pragma warning disable CA1060

namespace Ship_Game.GameScreens
{
    public class GameCursor
    {
        public Cursor OSCursor;
        public Texture2D SoftwareCursor;
        public Vector2 HotSpot;
        public float ImageScale = 1f; // 2 when it was loaded from the sharper `name@2x` file

        // what it was loaded from, to load it again at another UI Scale
        internal string FileName;
        internal bool Software;
        internal float HotSpotX, HotSpotY;

        // takes the images of `loaded`, the same cursor loaded again, so every reference to this one stays valid;
        // the old images are left to the caller to dispose, once nothing (the window) uses them
        internal (Cursor, Texture2D) ReplaceWith(GameCursor loaded)
        {
            var old = (OSCursor, SoftwareCursor);
            OSCursor = loaded.OSCursor;
            SoftwareCursor = loaded.SoftwareCursor;
            HotSpot = loaded.HotSpot;
            ImageScale = loaded.ImageScale;
            return old;
        }
    }

    public static class GameCursors
    {
        // fallback OS cursor
        public static GameCursor DefaultOSCursor;
        
        // The Standard game Cursors
        public static GameCursor Regular;
        public static GameCursor RegularNav; // WayPoints

        // Miniature cursor for Cinematic Universe View
        public static GameCursor Cinematic;

        // Aggressive Stance Cursor
        public static GameCursor Aggressive;
        public static GameCursor AggressiveNav;

        // StandGround Stance Cursor
        public static GameCursor StandGround;
        public static GameCursor StandGroundNav;

        static GameCursor CurrentCursor;
        static Cursor CurrentOSCursor;
        static Form TargetForm;

        // cursors are as big as the UI Scale screens get (UI.UIScale.ForScreens); reloaded when that changes
        static int LoadedScale = 1;

        public static void Initialize(GameBase game, bool software)
        {
            LoadedScale = UI.UIScale.ForScreens;
            DefaultOSCursor = LoadCursor(game, software:false, "Cursors/Regular.png");
            if (DefaultOSCursor == null)
                throw new NullReferenceException("GameCursors.Initialize: Default OS Cursor cannot be null! [Cursors/Cursor.png]");

            Regular    = LoadCursor(game, software, "Cursors/Regular.png");
            RegularNav = LoadCursor(game, software, "Cursors/RegularNav.png");
            Cinematic  = LoadCursor(game, software, "Cursors/Cinematic.png", 0.5f, 0.5f);

            Aggressive    = LoadCursor(game, software, "Cursors/Aggressive.png");
            AggressiveNav = LoadCursor(game, software, "Cursors/AggressiveNav.png");

            StandGround    = LoadCursor(game, software, "Cursors/StandGround.png");
            StandGroundNav = LoadCursor(game, software, "Cursors/StandGroundNav.png");

            TargetForm = game.Form;
            CurrentCursor = Regular;
            game.IsMouseVisible = !software;
        }

        public static void SetCurrentCursor(GameCursor cursor)
        {
            CurrentCursor = cursor;
        }

        public static void Draw(GameBase game, SpriteBatch batch, Vector2 cursorScreenPos, bool software)
        {
            if (DefaultOSCursor == null)
                return; // unit tests don't load cursors

            if (LoadedScale != UI.UIScale.ForScreens) // the UI Scale or the resolution changed
                Reload(game);

            // attempt to draw software cursor, if that fails, draw OS cursor instead
            if (software && CurrentCursor.SoftwareCursor?.IsDisposed == false)
            {
                game.IsMouseVisible = false;
                batch.SafeBegin();
                batch.Draw(CurrentCursor.SoftwareCursor, cursorScreenPos, null, Color.White, 0f, 
                           CurrentCursor.HotSpot, LoadedScale / CurrentCursor.ImageScale, SpriteEffects.None, 1f);
                batch.SafeEnd();
            }
            else
            {
                game.IsMouseVisible = true;
                var osCursor = CurrentCursor.OSCursor ?? DefaultOSCursor.OSCursor;
                if (CurrentOSCursor != osCursor)
                {
                    CurrentOSCursor = osCursor;
                    TargetForm.Cursor = osCursor;
                }
            }
        }

        // loads every cursor again at the current UI Scale, in place, so the one in use stays in use
        static void Reload(GameBase game)
        {
            LoadedScale = UI.UIScale.ForScreens;
            Cursor onWindow = TargetForm?.Cursor;
            Cursor onWindowReloaded = null;
            var replaced = new SDUtils.Array<(Cursor, Texture2D)>();

            var all = new[] { DefaultOSCursor, Regular, RegularNav, Cinematic, Aggressive, AggressiveNav, StandGround, StandGroundNav };
            foreach (GameCursor cursor in all.Distinct()) // a missing cursor file shares Regular
            {
                if (cursor?.FileName == null)
                    continue;
                GameCursor loaded = LoadCursor(game, cursor.Software, cursor.FileName, cursor.HotSpotX, cursor.HotSpotY);
                if (loaded == null || loaded == cursor)
                    continue;
                bool wasOnWindow = onWindow != null && cursor.OSCursor == onWindow;
                replaced.Add(cursor.ReplaceWith(loaded));
                if (wasOnWindow)
                    onWindowReloaded = cursor.OSCursor;
            }

            // the window may hold one of the old OS cursors, even with the software cursor drawn
            // (the loading screens show the OS one): give it the new one before the old ones go
            if (onWindowReloaded != null)
                TargetForm.Cursor = onWindowReloaded;
            foreach ((Cursor os, Texture2D software) in replaced)
            {
                os?.Dispose();
                software?.Dispose();
            }
            CurrentOSCursor = TargetForm?.Cursor; // as set above; the next draw sets the one it wants
        }

        // "Cursors/Regular.png" -> "Cursors/Regular@2x.png"
        public static string HiResFileName(string fileName)
            => Path.ChangeExtension(fileName, null) + Data.GameContentManager.HiResSuffix + Path.GetExtension(fileName);

        static GameCursor LoadCursor(GameBase game, bool software, string fileName, float hotSpotX=0f, float hotSpotY=0f)
        {
            FileInfo file = ResourceManager.GetModOrVanillaFile(fileName);
            if (file == null)
            {
                Log.Error($"GameCursors.LoadCursor failed: {fileName} not found!");
                return Regular;
            }

            // drawn 2x or bigger: the sharper `name@2x` version, if there is one
            float imageScale = 1f;
            if (LoadedScale >= 2 && ResourceManager.GetModOrVanillaFile(HiResFileName(fileName)) is FileInfo hiRes)
            {
                file = hiRes;
                imageScale = 2f;
            }

            var wrappedCursor = new GameCursor { FileName = fileName, Software = software, HotSpotX = hotSpotX, HotSpotY = hotSpotY, ImageScale = imageScale };
            if (software)
            {
                // Direct PNG load with premultiplyAlpha:true — software cursors are
                // drawn via SpriteBatch.AlphaBlend (premul math), so the cursor PNG
                // must be premul to avoid bright-and-transparent edges saturating to white.
                Texture2D texture = ImageUtils.LoadPng(game.GraphicsDevice, file.FullName, premultiplyAlpha:true);
                texture.Name = file.FullName;
                wrappedCursor.SoftwareCursor = texture;
                wrappedCursor.HotSpot = new Vector2(hotSpotX*texture.Width, hotSpotY*texture.Height);
            }
            else
            {
                Bitmap bitmap;
                try
                {
                    // useIcm: to use color correction for this Bitmap
                    bitmap = new Bitmap(file.FullName, useIcm: true);
                }
                catch
                {
                    try
                    {
                        bitmap = new Bitmap(file.FullName, useIcm: false);
                    }
                    catch
                    {
                        return null; // uhhh, is the file corrupted?
                    }
                }
                float scale = LoadedScale / imageScale;
                if (scale > 1f) // an OS cursor is shown at its own size, so it is made bigger
                {
                    var scaled = new Bitmap((int)(bitmap.Width * scale), (int)(bitmap.Height * scale));
                    using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(scaled))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                        g.DrawImage(bitmap, 0, 0, scaled.Width, scaled.Height);
                    }
                    bitmap.Dispose();
                    bitmap = scaled;
                }
                int hotX = (int)(bitmap.Width * hotSpotX);
                int hotY = (int)(bitmap.Height * hotSpotY);
                var cursor = CreateCursorNoResize(bitmap, hotX, hotY);
                wrappedCursor.OSCursor = cursor;
                wrappedCursor.HotSpot = new Vector2(hotX, hotY);
            }
            return wrappedCursor;
        }

        public struct IconInfo
        {
            public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetIconInfo(IntPtr hIcon, ref IconInfo pIconInfo);

        [DllImport("user32.dll")]
        static extern IntPtr CreateIconIndirect(ref IconInfo icon);

        /// <summary>
        /// Create a cursor from a bitmap without resizing and with the specified hot spot
        /// </summary>
        public static Cursor CreateCursorNoResize(Bitmap bmp, int xHotSpot, int yHotSpot)
        {
            IntPtr ptr = bmp.GetHicon();
            IconInfo tmp = new IconInfo();
            GetIconInfo(ptr, ref tmp);
            tmp.xHotspot = xHotSpot;
            tmp.yHotspot = yHotSpot;
            tmp.fIcon = false; // FALSE: cursor, TRUE: icon
            ptr = CreateIconIndirect(ref tmp);
            return new Cursor(ptr);
        }
    }
}
