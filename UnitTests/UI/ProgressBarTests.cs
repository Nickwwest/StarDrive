using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDGraphics;
using SDUtils;
using Ship_Game;
using Ship_Game.UI;

namespace UnitTests.UI;

[TestClass]
public class ProgressBarTests : StarDriveTest
{
    // the loading screens' bar: 300 wide, its "N/100" in the middle whatever N is
    [TestMethod]
    public void CenteredTextStaysInTheMiddleOfTheBar()
    {
        LoadAllGameData();
        var bar = new Rectangle(810, 1055, 300, 25);
        foreach (float progress in new[] { 0f, 57f, 100f })
        {
            var texts = new Array<UIScale.TextDraw>();
            UIScale.OnTextDrawn = t => texts.Add(t);
            try
            {
                var batch = Game.Manager.SpriteBatch;
                batch.SafeBegin();
                new ProgressBar(bar) { Max = 100f, Progress = progress, CenterText = true }.Draw(batch);
                batch.SafeEnd();
            }
            finally
            {
                UIScale.OnTextDrawn = null;
            }

            AssertEqual(1, texts.Count);
            AssertEqual($"{(int)progress}/100", texts[0].Text);
            float textCenter = texts[0].Rect.X + texts[0].Rect.W / 2f;
            Assert.AreEqual(bar.CenterX(), textCenter, 1f, $"\"{texts[0].Text}\" is centered in the bar");
        }
    }
}
