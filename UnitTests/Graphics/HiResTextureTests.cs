using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Xna.Framework.Graphics;
using SDGraphics;
using Ship_Game;
using Ship_Game.SpriteSystem;
using Ship_Game.Utils;
using XnaColor = Microsoft.Xna.Framework.Color;

namespace UnitTests.Graphics;

/// <summary>
/// A `name@2x` image next to `name` is its sharper version, drawn when the UI Scale stretches `name`:
/// it is reached through `name` however `name` is fetched, and it is not one of the folder's textures,
/// which are counted, numbered (flags) and picked at random
/// </summary>
[TestClass]
public class HiResTextureTests : StarDriveTest
{
    // makes Content/Textures/<unique>/ with `names` as small PNGs, loads it as an atlas, and deletes it after
    void WithAtlas(string[] names, Action<TextureAtlas> test, (string File, string Text)[] extraFiles = null)
    {
        string folder = "Textures/HiResTest_" + Guid.NewGuid().ToString("N");
        string dir = Path.Combine("Content", folder);
        Directory.CreateDirectory(dir);
        try
        {
            foreach (string name in names)
            {
                int size = name.EndsWith("@2x") ? 32 : 16;
                using var tex = new Texture2D(Game.GraphicsDevice, size, size, false, SurfaceFormat.Color);
                tex.SetData(Enumerable.Repeat(XnaColor.Orange, size * size).ToArray());
                using FileStream fs = File.Create(Path.Combine(dir, name + ".png"));
                tex.SaveAsPng(fs, size, size);
            }
            foreach ((string file, string text) in extraFiles ?? Array.Empty<(string, string)>())
                File.WriteAllText(Path.Combine(dir, file), text);
            using TextureAtlas atlas = TextureAtlas.FromFolder(folder, useTextureCache: false);
            test(atlas);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [TestMethod]
    public void HiResVersionsAreNotCountedNumberedOrPickedAtRandom()
    {
        WithAtlas(new[] { "a", "a@2x", "b", "c", "c@2x" }, atlas =>
        {
            Assert.AreEqual(3, atlas.Count, "the folder has 3 textures, and 2 of them have sharper versions");
            string[] numbered = Enumerable.Range(0, atlas.Count).Select(i => atlas[i].Name).ToArray();
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, numbered, "numbered as without the sharper versions");
            for (int i = 0; i < 50; ++i)
                Assert.IsFalse(atlas.RandomTexture(new SeededRandom(i)).Name.EndsWith("@2x"), "a random pick is never a sharper version");
        });
    }

    // cloned without git-lfs, a `name@2x.png` is a small text file (an LFS pointer), not a picture:
    // the folder still loads, and `name` is drawn from its own art
    [TestMethod]
    public void AHiResVersionThatIsNotAPictureIsLeftOut()
    {
        WithAtlas(new[] { "a", "b" }, atlas =>
        {
            Assert.AreEqual(2, atlas.Count);
            Assert.IsTrue(atlas.TryGetTexture("a", out SubTexture a));
            Assert.IsNull(a.HiRes, "a pointer file is not a sharper version");
            Assert.AreEqual(16, a.Width, "the texture is its own art");
        },
        extraFiles: new[] { ("a@2x.png", "version https://git-lfs.github.com/spec/v1\noid sha256:4d7a214614ab2935c943f9e0ff69d22eadbb8f32b1258daaa5e2ca24d17e2393\nsize 12345\n") });
    }

    [TestMethod]
    public void AHiResVersionIsReachedThroughItsTextureHoweverItIsFetched()
    {
        WithAtlas(new[] { "a", "a@2x", "b" }, atlas =>
        {
            Assert.IsTrue(atlas.TryGetTexture("a", out SubTexture byName));
            Assert.AreEqual("a@2x", byName.HiRes?.Name, "fetched by name");
            Assert.AreEqual(32, byName.HiRes.Width, "the sharper version is the bigger image");
            Assert.AreEqual("a@2x", atlas[0].HiRes?.Name, "fetched by number, as flags are");
            Assert.IsNull(atlas[1].HiRes, "a texture with no sharper version has none");
            Assert.IsTrue(atlas.TryGetTexture("a@2x", out SubTexture direct) && direct.HiRes == null,
                          "the sharper version can still be fetched by its own name, and has no sharper one itself");
        });
    }
}
