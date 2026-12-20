using Microsoft.VisualStudio.TestTools.UnitTesting;
using Ship_Game;
using Ship_Game.Graphics;

namespace UnitTests.UI;

[TestClass]
public class FontScaleTests : StarDriveTest
{
    const string Text = "New Game";

    [TestMethod]
    public void ScaleOneIsTheFontItself()
    {
        Assert.AreSame(Fonts.Arial12Bold, Fonts.Arial12Bold.Scaled(1f));
        Assert.AreSame(Fonts.Arial12Bold, Fonts.Arial12Bold.Scaled(0.99f), "scales round to 1/8 steps");
    }

    [TestMethod]
    public void DoubleSizeDrawsFromTheTwoTimesAtlas()
    {
        Font font = Fonts.Arial12Bold;
        Font big = font.Scaled(2f);

        Assert.AreNotSame(font.XnaFont, big.XnaFont, "Arial12Bold has a _2x atlas, so 2x text is drawn from it");
        Assert.IsTrue(big.DrawScale > 0.8f && big.DrawScale <= 1.1f, $"the 24pt atlas is drawn near its own size, was {big.DrawScale}");
        AssertEqual(2f, big.PixelScale);
        AssertEqual(font.LineSpacing * 2, big.LineSpacing);

        // the 2x atlas's own measure is corrected, so 2x text lays out exactly like twice the base font
        float ratio = big.MeasureString(Text).X / font.MeasureString(Text).X;
        Assert.IsTrue(ratio > 1.95f && ratio < 2.05f, $"2x text is twice as wide, was {ratio}");
    }

    [TestMethod]
    public void InBetweenScalesShrinkTheTwoTimesAtlas()
    {
        Font font = Fonts.Arial12Bold;
        Font mid = font.Scaled(1.5f);

        Assert.AreSame(font.Scaled(2f).XnaFont, mid.XnaFont, "above 1x the sharper 2x atlas is drawn smaller");
        Assert.IsTrue(mid.DrawScale < 1f, "the 2x atlas is shrunk, not stretched");
        AssertEqual(1.5f, mid.PixelScale);
        float ratio = mid.MeasureString(Text).X / font.MeasureString(Text).X;
        Assert.IsTrue(ratio > 1.45f && ratio < 1.55f, $"1.5x text is one and a half times as wide, was {ratio}");
    }

    [TestMethod]
    public void TripleSizeDrawsFromTheThreeTimesAtlas()
    {
        Font font = Fonts.Arial12Bold;
        Font big = font.Scaled(3f);

        Assert.AreNotSame(font.Scaled(2f).XnaFont, big.XnaFont, "Arial12Bold has a _3x atlas, so 3x text is not a stretched 2x atlas");
        Assert.IsTrue(big.DrawScale > 0.8f && big.DrawScale <= 1.05f, $"the 36pt atlas is drawn near its own size, was {big.DrawScale}");
        float ratio = big.MeasureString(Text).X / font.MeasureString(Text).X;
        Assert.IsTrue(ratio > 2.95f && ratio < 3.05f, $"3x text is three times as wide, was {ratio}");
    }

    [TestMethod]
    public void BelowOneTimesAFontShrinksItsOwnAtlas()
    {
        // every loaded font has a _2x atlas now; it is only ever used to make text bigger
        Font font = Fonts.Arial10;
        Font small = font.Scaled(0.5f);

        Assert.AreSame(font.XnaFont, small.XnaFont);
        AssertEqual(0.5f, small.DrawScale);
        AssertEqual(font.MeasureString(Text).X * 0.5f, small.MeasureString(Text).X);
    }

    [TestMethod]
    public void ScalesAreRelativeToTheBaseFontAndCached()
    {
        Font font = Fonts.Arial12Bold;
        Assert.AreSame(font.Scaled(2f), font.Scaled(2f), "variants are cached");
        Assert.AreSame(font.Scaled(2f), font.Scaled(1.5f).Scaled(2f), "a scaled font scales from its base, not from itself");
        Assert.AreSame(font, font.Scaled(2f).Scaled(1f));
    }
}
