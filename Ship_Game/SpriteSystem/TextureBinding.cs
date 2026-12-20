using System;
using System.IO;
using System.Threading;
using Microsoft.Xna.Framework.Graphics;
using SDGraphics;

namespace Ship_Game.SpriteSystem;

/// <summary>
/// This enables Lazy-Loading for the textures
/// Contains all necessary information to load non-packed Textures or packed Atlas SubTextures
/// </summary>
public class TextureBinding
{
    SubTexture SubTex;
    public Texture2D Texture; // if set, this binding holds ownership of Texture
    readonly string UnpackedPath; // if set, this texture does not reference the main atlas
    public readonly string Name;
    readonly int X, Y;
    public readonly int Width, Height;
    readonly TextureAtlas Atlas; // always non-null
    readonly string SourcePath;

    public TextureBinding(TextureAtlas atlas, TextureInfo t)
    {
        SubTex = null;
        Name = t.Name;
        UnpackedPath = t.UnpackedPath;
        X = t.X;
        Y = t.Y;
        Width = t.Width;
        Height = t.Height;
        Atlas = atlas;
        SourcePath = t.SourcePath;
    }

    /// <summary>
    /// The sharper `name@2x` version from the same folder, if there is one (TextureAtlas links it):
    /// SubTexture.HiRes, drawn where this one is stretched well over its own size by the UI Scale
    /// </summary>
    internal TextureBinding HiRes;

    public SubTexture GetOrLoadTexture()
    {
        SubTexture t = GetOrLoadThis();
        // not on the shared placeholder that stands in for a file that would not load
        if (HiRes != null && t != null && t.HiRes == null && (UnpackedPath == null || Texture != null))
            t.HiRes = HiRes.GetOrLoadTexture();
        return t;
    }

    SubTexture GetOrLoadThis()
    {
        if (SubTex != null)
            return SubTex;

        if (UnpackedPath == null) // texture is packed into atlas
        {
            lock (Atlas)
            {
                if (UnpackedPath == null) // double-check locking
                {
                    Thread.MemoryBarrier();
                    SubTex = new(Name, X, Y, Width, Height, Atlas.GetAtlasTexture(), SourcePath);
                }
            }
        }
        // load the unpacked texture if we already didn't
        else if (Texture == null)
        {
            lock (Atlas)
            {
                if (Texture == null) // double-check locking
                {
                    Thread.MemoryBarrier();
                    (Texture, SubTex) = LoadTextureUnsafe();
                }
            }
        }
        return SubTex;
    }

    (Texture2D texture, SubTexture subTex) LoadTextureUnsafe()
    {
        var file = new FileInfo(UnpackedPath);
        // Missing or unreadable texture files (AV quarantine, partial install, disk
        // corruption, modder cleanup) used to surface as a fatal exception bubbling up
        // through LayoutParser → LoadContent → UpdateGame. Degrade to the established
        // x_red placeholder via DefaultTexture() so the game keeps running with a
        // visible "missing texture" marker. Stays a Log.Warning, not Sentry — this is
        // a user-environment issue we can't act on, and once survivable it would
        // otherwise spam every frame the texture is referenced.
        if (!file.Exists)
        {
            Log.Warning(ConsoleColor.Red, $"NonPacked Texture does not exist: {UnpackedPath}");
            return (null, ResourceManager.RootContent.DefaultTexture());
        }
        try
        {
            var texture = ResourceManager.RootContent.LoadUncachedTextureCacheFile(file);
            SubTexture subTex = new(Name, texture, SourcePath);
            return (texture, subTex);
        }
        catch (Exception e)
        {
            Log.Warning(ConsoleColor.Red, $"NonPacked Texture failed to load: {UnpackedPath} reason: {e.Message}");
            return (null, ResourceManager.RootContent.DefaultTexture());
        }
    }
}
