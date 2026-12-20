using Microsoft.Xna.Framework.Graphics;
using Ship_Game.Data;
using System;
using System.Text;
using Vector2 = SDGraphics.Vector2;
using SDUtils;

namespace Ship_Game.Graphics
{
    public class Font
    {
        public string Name { get; private set; }

        /// <summary>The atlas this font draws with. For a scaled font this can be the 2x atlas.</summary>
        public readonly SpriteFont XnaFont;

        /// <summary>
        /// Multiplier from XnaFont's atlas pixels to screen pixels, passed to SpriteBatch.DrawString.
        /// 1 for every unscaled font.
        /// </summary>
        public readonly float DrawScale;

        /// <summary>
        /// Size of this font relative to its unscaled base font: 2 means text twice as big as the base font.
        /// </summary>
        public readonly float PixelScale;

        public readonly int LineSpacing;
        public readonly float SpaceWidth; // width of a single whitespace " " character in fractions of a pixel

        /// <summary>
        /// From the top of a line to the middle of its capital letters. A line of text is centered on something
        /// by this, not by LineSpacing / 2: the line also holds room for descenders under the baseline,
        /// which would put text such as "New Game" visibly above the middle.
        /// </summary>
        public readonly float CapCenter;

        // How far to move text down when drawn from XnaFont, so its letters sit where the base font's would,
        // scaled: each bigger atlas is its own bake, and places its glyphs up to a few pixels higher or lower
        // in the line. Whole pixels, so text stays sharp. 0 for a base font.
        readonly float AtlasOffsetY;
        public int NumCharacters => XnaFont.Characters.Count;

        // Optional atlases baked at bigger point sizes (Fonts/<fontPath>_2x.xnb, _3x.xnb), smallest first,
        // used by Scaled() for crisp large text
        readonly HiResAtlas[] HiResAtlases;

        // `Scale` is how much bigger the atlas measures than XnaFont. Near 2 (or 3) but not exactly: a 24pt bake
        // is not exactly twice a 12pt one (and the 1x atlases are older XNA bakes), so it is measured, which keeps
        // scaled text exactly in proportion to the base font's measurements.
        readonly record struct HiResAtlas(SpriteFont Font, float Scale);
        static readonly (string Suffix, int Size)[] HiResSuffixes = { ("_2x", 2), ("_3x", 3) };
        const string AtlasScaleSample = "The quick brown fox jumps over the lazy dog 0123456789";
        readonly Font BaseFont; // the unscaled font, this for a base font
        Map<int, Font> ScaledFonts; // cache of Scaled() variants, owned by the base font

        public override string ToString() => $"{Name} LineHeight={LineSpacing} Scale={PixelScale}";

        public Font(GameContentManager content, string name, string fontPath)
            : this(content, name, fontPath, null)
        {
        }

        public Font(GameContentManager content, string name, string fontPath, float monoSpaceSpacing)
            : this(content, name, fontPath, (float?)monoSpaceSpacing)
        {
        }

        Font(GameContentManager content, string name, string fontPath, float? monoSpaceSpacing)
        {
            Name = name;
            XnaFont = LoadAtlas(content, fontPath, monoSpaceSpacing);
            var hiRes = new Array<HiResAtlas>();
            float sampleWidth = XnaFont.MeasureString(AtlasScaleSample).X;
            foreach ((string suffix, int size) in HiResSuffixes)
            {
                if (!HiResAtlasExists(content, fontPath, suffix))
                    continue;
                SpriteFont atlas = LoadAtlas(content, fontPath + suffix, monoSpaceSpacing * size);
                hiRes.Add(new(atlas, atlas.MeasureString(AtlasScaleSample).X / sampleWidth));
            }
            HiResAtlases = hiRes.ToArray();
            BaseFont = this;
            DrawScale = 1f;
            PixelScale = 1f;

            LineSpacing = XnaFont.LineSpacing;
            SpaceWidth = XnaFont.MeasureString(" ").X;
            CapCenter = MeasureCapCenter(XnaFont);
        }

        // the ink of 'H' in the atlas: where it starts under the line top, and how tall it is
        static float MeasureCapCenter(SpriteFont atlas)
        {
            if (!atlas.GetGlyphs().TryGetValue('H', out SpriteFont.Glyph h) || h.BoundsInTexture.Height <= 0)
                return atlas.LineSpacing / 2f;
            return h.Cropping.Y + h.BoundsInTexture.Height / 2f;
        }

        // A scaled variant of baseFont, drawing from `atlas` which is `atlasScale` times the base point size
        Font(Font baseFont, SpriteFont atlas, float atlasScale, float pixelScale)
        {
            Name = baseFont.Name;
            XnaFont = atlas;
            HiResAtlases = baseFont.HiResAtlases;
            BaseFont = baseFont;
            PixelScale = pixelScale;
            DrawScale = pixelScale / atlasScale;

            LineSpacing = (int)Math.Round(baseFont.LineSpacing * pixelScale);
            SpaceWidth = XnaFont.MeasureString(" ").X * DrawScale;
            CapCenter = baseFont.CapCenter * pixelScale; // in proportion to the base font, as LineSpacing is
            AtlasOffsetY = MathF.Round(CapCenter - MeasureCapCenter(atlas) * DrawScale);
        }


        static SpriteFont LoadAtlas(GameContentManager content, string fontPath, float? monoSpaceSpacing)
        {
            var atlas = content.Load<SpriteFont>("Fonts/" + fontPath);
            atlas.DefaultCharacter = '?';
            if (monoSpaceSpacing != null)
                atlas.Spacing = monoSpaceSpacing.Value;
            return atlas;
        }

        // A bigger atlas is used only from where the font itself comes from: a mod that replaces a font
        // without giving its own _2x/_3x versions gets its font scaled up, never vanilla's sharp atlas
        // of a different typeface. (In unit tests there is no ResourceManager content root: vanilla only.)
        static bool HiResAtlasExists(GameContentManager content, string fontPath, string suffix)
        {
            string font = $"Fonts/{fontPath}.xnb";
            string hiRes = $"Fonts/{fontPath}{suffix}.xnb";
            if (GlobalStats.HasMod)
            {
                bool modFont = System.IO.File.Exists(GlobalStats.ModPath + font);
                bool modHiRes = System.IO.File.Exists(GlobalStats.ModPath + hiRes);
                if (modFont || modHiRes)
                    return modFont && modHiRes;
            }
            return System.IO.File.Exists(System.IO.Path.Combine(content.RootDirectory, hiRes));
        }

        /// <summary>
        /// This font drawn `scale` times bigger than its base font, e.g. 2 for text twice the size.
        /// Uses the 2x atlas when there is one and the scale is above 1, so large text stays sharp.
        /// Scales are rounded to 1/8 steps and the variants are cached, so this is cheap to call.
        /// </summary>
        public Font Scaled(float scale)
        {
            int key = (int)Math.Round(scale * 8f);
            if (key <= 0)
                key = 1;
            if (key == 8)
                return BaseFont;

            Font baseFont = BaseFont;
            lock (baseFont)
            {
                baseFont.ScaledFonts ??= new();
                if (!baseFont.ScaledFonts.TryGetValue(key, out Font scaled))
                {
                    float pixelScale = key / 8f;
                    scaled = pixelScale > 1f && baseFont.SharpestAtlas(pixelScale) is HiResAtlas hiRes
                        ? new Font(baseFont, hiRes.Font, hiRes.Scale, pixelScale)
                        : new Font(baseFont, baseFont.XnaFont, 1f, pixelScale);
                    baseFont.ScaledFonts.Add(key, scaled);
                }
                return scaled;
            }
        }

        // The smallest atlas at least as big as `pixelScale` (shrinking stays sharp), else the biggest there is
        HiResAtlas? SharpestAtlas(float pixelScale)
        {
            if (HiResAtlases.Length == 0)
                return null;
            foreach (HiResAtlas atlas in HiResAtlases)
                if (atlas.Scale >= pixelScale - 0.01f)
                    return atlas;
            return HiResAtlases[^1];
        }

        /// <summary>
        /// The atlas to draw this font with, and the scale to draw it at, inside a sprite batch already scaled
        /// `contextScale` times (UI.UIScale.Current). Above 1x this is the sharper atlas for the final size,
        /// so text in a scaled screen is as crisp as text drawn that big directly.
        /// </summary>
        /// `offsetY` moves the text down by that much (in the batch's units), so its letters land where this
        /// font's measurements (LineSpacing, CapCenter) put them, whichever atlas draws it.
        /// </summary>
        public SpriteFont AtlasFor(int contextScale, out float drawScale, out float offsetY)
        {
            if (contextScale <= 1)
            {
                drawScale = DrawScale;
                offsetY = AtlasOffsetY;
                return XnaFont;
            }
            Font final = Scaled(PixelScale * contextScale);
            drawScale = final.DrawScale / contextScale;
            offsetY = final.AtlasOffsetY / contextScale; // whole screen pixels
            return final.XnaFont;
        }

        /// <summary>
        /// Where to draw a line of this font for its capital letters to be centered on `centerY`: use this to
        /// center text on a button, bar or row, not `centerY - LineSpacing / 2`, which leaves some fonts a pixel
        /// or two high. On a whole screen pixel at the current UI Scale, so the text stays sharp.
        /// </summary>
        public float TextTop(float centerY) => UI.UIScale.Snap(centerY - CapCenter);

        public Vector2 MeasureString(string text)
        {
            try
            {
                return new Vector2(XnaFont.MeasureString(text)) * DrawScale;
            }
            catch
            {
                Log.Error($"Font {Name} MeasureString='{text}' failed");
                return new Vector2(SpaceWidth*text.Length, LineSpacing);
            }
        }

        public Vector2 MeasureString(StringBuilder text)
        {
            try
            {
                return new Vector2(XnaFont.MeasureString(text)) * DrawScale;
            }
            catch
            {
                Log.Error($"Font {Name} MeasureString='{text}' failed");
                return new Vector2(SpaceWidth*text.Length, LineSpacing);
            }
        }
        
        public Vector2 MeasureString(in LocalizedText text)
        {
            return MeasureString(text.Text);
        }

        public Vector2 MeasureLines(Array<string> lines)
        {
            var size = new Vector2();
            foreach (string line in lines)
            {
                size.X = Math.Max(size.X, MeasureString(line).X);
                size.Y += LineSpacing + 2;
            }
            return size;
        }

        public int TextWidth(string text)
        {
            return (int)MeasureString(text).X;
        }

        public int TextWidth(in LocalizedText text)
        {
            return (int)MeasureString(text.Text).X;
        }
        
        public int TextHeight(string text)
        {
            return (int)MeasureString(text).Y;
        }
        
        public int TextHeight(in LocalizedText text)
        {
            return (int)MeasureString(text.Text).Y;
        }

        public string ParseText(in LocalizedText text, float maxLineWidth)
        {
            return ParseText(text.Text, maxLineWidth);
        }

        static readonly char[] NewLineString = { '\n' };
        static readonly char[] TabString = { ' ', ' ', ' ', ' ' }; // 4 spaces

        static StringView NextTextToken(ref StringView view)
        {
            int start = view.Start;
            int current = start;
            int eos = start + view.Length;
            char[] chars = view.Chars;

            while (current < eos)
            {
                switch (chars[current]) // is delimiter?
                {
                    case ' ':
                        if (start == current)
                        {
                            view.Skip(1);
                            ++start;
                            break;
                        }
                        goto get_word;
                    case '\n':
                        if (start == current)
                        {
                            view.Skip(1);
                            return new(NewLineString);
                        }
                        goto get_word;
                    case '\t':
                        if (start == current)
                        {
                            view.Skip(1);
                            return new(TabString);
                        }
                        goto get_word;
                    case '\\':
                        // TODO: THIS IS LEGACY DEPRECATED "\\n" string support!
                        //       CAN BE REMOVED WHEN ALL LOC IS CONVERTED TO YAML
                        if ((current+1) < eos && 'n' == chars[current+1])
                        {
                            if (start != current)
                                goto get_word;
                            view.Skip(2);
                            return new(NewLineString);
                        }
                        break;
                }
                ++current;
            }

            get_word:
            int length = current - start;
            view.Skip(length);
            return new(chars, start, length);
        }

        static Array<StringView> TokenizeText(string text, out int approxLen)
        {
            var textView = new StringView(text.ToCharArray());
            var words = new Array<StringView>();
            int len = 0;
            while (textView.Length > 0)
            {
                StringView word = NextTextToken(ref textView);
                if (word.Length > 0)
                {
                    len += word.Length + 1;
                    words.Add(word);
                }
            }
            approxLen = len;
            return words;
        }

        public string ParseText(string text, float maxLineWidth)
        {
            Array<StringView> words = TokenizeText(text, out int approxLen);
            var result = new StringBuilder(approxLen);
            var tmp = new StringBuilder(32);

            float lineLength = 0f;
            for (int i = 0; i < words.Count; ++i)
            {
                StringView word = words[i];
                if (word.Length == 1 && word.Char0 == '\n')
                {
                    result.Append('\n');
                    lineLength = 0f;
                    continue;
                }

                tmp.Clear();
                tmp.Append(word.Chars, word.Start, word.Length);

                float wordLength = MeasureString(tmp).X;
                float newLength = lineLength + wordLength;

                // not the first char in line? Word is not WS and prev word is not WS?
                bool prependSpace = false;
                if (lineLength > 0f && (word.Char0 != ' ' && result[result.Length-1] != ' '))
                {
                    prependSpace = true;
                    newLength += SpaceWidth;
                }

                // wrap this word to next line, but only if this wasn't the first word
                if (lineLength > 0f && newLength > maxLineWidth)
                {
                    result.Append('\n');
                    lineLength = wordLength;
                    result.Append(word.Chars, word.Start, word.Length);
                }
                else // append text, and prepend space if needed
                {
                    if (prependSpace)
                        result.Append(' ');
                    lineLength = newLength;
                    result.Append(word.Chars, word.Start, word.Length);
                }
            }
            return result.ToString();
        }

        public string[] ParseTextToLines(string text, float maxLineWidth)
        {
            string parsed = ParseText(text, maxLineWidth);
            string[] lines = parsed.Split('\n');
            return lines;
        }
    }
}
