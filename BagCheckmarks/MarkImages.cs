// AI declaration: Copilot. Claude (Anthropic) writes, FrUct1s plans, reviews and tests. See README.md.

using System;
using System.Numerics;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Client.System.Memory;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Data.Files;

namespace BagCheckmarks;

/// <summary>
/// All images this plugin shows: a check mark and a glowing border in each color.
/// The golden and the green check mark are the game's own; the golden one is what tooltips show.
/// The rainbow check mark is the golden one, recolored. The borders are calculated.
/// </summary>
internal sealed unsafe class MarkImages
{
    private const int Colors = 3;

    // For each color: a check mark, a border, and a border for bags.
    private const int Images = 3 * Colors;

    // The game's textures with a check mark, and where it is in there. The game loads the
    // sharper "_hr1" version by itself when high resolution UI is on; the numbers stay the same.
    private const string GoldenTexture = "ui/uld/RecipeNoteBook";
    private const int GoldenLeft = 60, GoldenTop = 28, GoldenWidth = 28, GoldenHeight = 24;
    private const string GreenTexture = "ui/uld/ListIcon";
    private const int GreenLeft = 0, GreenTop = 25, GreenWidth = 24, GreenHeight = 23;

    // The size of the border images in pixels. They are stretched to fit the icon.
    private const int GlowSize = 80;

    /// <summary>How far the border images reach past each side of the icon, as a part of the icon's size.</summary>
    public const float GlowMargin = 0.1f;

    /// <summary>The images in the form the game's windows expect.</summary>
    public AtkUldPartsList* PartsList { get; private set; }

    public MarkImages(IDataManager dataManager, ITextureProvider textures)
    {
        // The game reads this memory, so it has to come from the game's own allocator.
        PartsList = Allocate<AtkUldPartsList>();
        PartsList->PartCount = Images;
        PartsList->Parts = Allocate<AtkUldPart>(Images);

        for (var i = 0; i < Images; i++)
        {
            PartsList->Parts[i].UldAsset = Allocate<AtkUldAsset>();
            PartsList->Parts[i].UldAsset->AtkTexture.Ctor();
        }

        UseGameTexture(CheckMark(MarkColor.Golden), GoldenTexture, GoldenLeft, GoldenTop, GoldenWidth, GoldenHeight);
        UseGameTexture(CheckMark(MarkColor.Green), GreenTexture, GreenLeft, GreenTop, GreenWidth, GreenHeight);

        var golden = dataManager.GetFile<TexFile>(GoldenTexture + "_hr1.tex")
            ?? throw new InvalidOperationException("The game's check mark texture is missing.");
        UsePixels(CheckMark(MarkColor.Rainbow), textures, RainbowCheckMark(golden), 2 * GoldenWidth, 2 * GoldenHeight);

        foreach (var color in Enum.GetValues<MarkColor>())
        {
            UsePixels(Glow(color), textures, GlowBorder(color, faintBottom: false), GlowSize, GlowSize);
            UsePixels(BagGlow(color), textures, GlowBorder(color, faintBottom: true), GlowSize, GlowSize);
        }
    }

    /// <summary>The number of a check mark in the list of images.</summary>
    public static ushort CheckMark(MarkColor color) => (ushort)color;

    /// <summary>The number of a glowing border in the list of images.</summary>
    public static ushort Glow(MarkColor color) => (ushort)(Colors + (int)color);

    /// <summary>
    /// The number of a glowing border for bags in the list of images. Its bottom line is
    /// thin and faint, because the item count is there.
    /// </summary>
    public static ushort BagGlow(MarkColor color) => (ushort)((2 * Colors) + (int)color);

    /// <summary>False for the images we made ourselves.</summary>
    public static bool IsFromGame(ushort image) => image < CheckMark(MarkColor.Rainbow);

    /// <summary>The size to show a check mark at.</summary>
    public static (ushort Width, ushort Height) CheckMarkSize(MarkColor color)
        => color == MarkColor.Green ? ((ushort)GreenWidth, (ushort)GreenHeight) : ((ushort)GoldenWidth, (ushort)GoldenHeight);

    /// <summary>Gives the memory back. Only call this once nothing shows the images any more.</summary>
    public void Free()
    {
        for (var i = 0; i < Images; i++)
        {
            var asset = PartsList->Parts[i].UldAsset;
            asset->AtkTexture.ReleaseTexture();
            IMemorySpace.Free(asset, (ulong)sizeof(AtkUldAsset));
        }

        IMemorySpace.Free(PartsList->Parts, (ulong)(sizeof(AtkUldPart) * Images));
        IMemorySpace.Free(PartsList, (ulong)sizeof(AtkUldPartsList));
        PartsList = null;
    }

    private void UseGameTexture(ushort image, string path, int left, int top, int width, int height)
    {
        PartsList->Parts[image].UldAsset->AtkTexture.LoadTextureWithDefaultVersion(path + ".tex");
        SetArea(image, left, top, width, height);
    }

    private void UsePixels(ushort image, ITextureProvider textures, byte[] pixels, int width, int height)
    {
        var texture = textures.CreateFromRaw(RawImageSpecification.Bgra32(width, height), pixels, "BagCheckmarks");

        ref var target = ref PartsList->Parts[image].UldAsset->AtkTexture;
        target.KernelTexture = (Texture*)textures.ConvertToKernelTexture(texture);
        target.TextureType = TextureType.KernelTexture;
        SetArea(image, 0, 0, width, height);
    }

    private void SetArea(ushort image, int left, int top, int width, int height)
    {
        ref var part = ref PartsList->Parts[image];
        part.U = (ushort)left;
        part.V = (ushort)top;
        part.Width = (ushort)width;
        part.Height = (ushort)height;
    }

    /// <summary>The golden check mark with a rainbow from left to right.</summary>
    private static byte[] RainbowCheckMark(TexFile texture)
    {
        // Everything is twice as large in the high resolution version.
        const int width = 2 * GoldenWidth, height = 2 * GoldenHeight;
        const int left = 2 * GoldenLeft, top = 2 * GoldenTop;

        var source = texture.ImageData; // blue, green, red, alpha
        var pixels = new byte[width * height * 4];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var from = (((top + y) * texture.Header.Width) + left + x) * 4;
                float blue = source[from], green = source[from + 1], red = source[from + 2];

                // Keep how bright and how colorful each pixel is, so that the dark outline stays.
                var brightness = MathF.Max(red, MathF.Max(green, blue));
                var colorfulness = brightness == 0 ? 0 : 1 - (MathF.Min(red, MathF.Min(green, blue)) / brightness);

                // The mark itself is between pixel 14 and 40. From red to violet.
                var hue = 0.8f * Math.Clamp((x - 14) / 26f, 0, 1);
                var color = Vector3.Lerp(Vector3.One, Hue(hue), 0.8f * colorfulness);
                Write(pixels, (y * width) + x, color * brightness / 255, source[from + 3] / 255f);
            }
        }

        return pixels;
    }

    /// <summary>A thin line around the icon that softly fades out on both sides.</summary>
    private static byte[] GlowBorder(MarkColor color, bool faintBottom)
    {
        var pixels = new byte[GlowSize * GlowSize * 4];

        // Half the size of the icon in this image, and how round its corners are.
        const float half = GlowSize / (1 + (2 * GlowMargin)) / 2;
        const float corner = half * 0.16f;

        for (var y = 0; y < GlowSize; y++)
        {
            for (var x = 0; x < GlowSize; x++)
            {
                // The outermost pixels stay empty, so that the image has no visible edge.
                if (Math.Min(x, y) == 0 || Math.Max(x, y) == GlowSize - 1)
                    continue;

                // From the center of the image to this pixel.
                var position = new Vector2(x + 0.5f, y + 0.5f) - new Vector2(GlowSize / 2f);

                // How far it is from the edge of the icon: below 0 is inside, above 0 is outside.
                var past = Vector2.Abs(position) - new Vector2(half - corner);
                var distance = Vector2.Max(past, Vector2.Zero).Length() + MathF.Min(MathF.Max(past.X, past.Y), 0) - corner;
                distance /= GlowSize;

                // How strong the border is here: 1 is full. For bags it gets weaker towards the
                // bottom, starting a bit above the item count.
                var strength = faintBottom ? 1 - SmoothStep(0.45f, 0.85f, position.Y / half) : 1;

                var line = Fade(distance, float.Lerp(0.012f, 0.022f, strength));
                var glow = Fade(distance, distance > 0 ? 0.045f : 0.075f);
                var alpha = MathF.Min((float.Lerp(0.3f, 0.6f, strength) * line) + (float.Lerp(0.04f, 0.45f, strength) * glow), 1);

                Write(pixels, (y * GlowSize) + x, GlowColor(color, position), alpha);
            }
        }

        return pixels;
    }

    private static Vector3 GlowColor(MarkColor color, Vector2 position) => color switch
    {
        MarkColor.Golden => new Vector3(1, 0.76f, 0.25f),
        MarkColor.Green => new Vector3(0.4f, 0.95f, 0.35f),

        // The rainbow goes once around the icon.
        _ => Vector3.Lerp(Vector3.One, Hue(MathF.Atan2(position.Y, position.X) / MathF.Tau), 0.7f),
    };

    private static float Fade(float distance, float width) => MathF.Exp(-(distance / width) * (distance / width));

    /// <summary>Goes softly from 0 to 1 while the value goes from start to end.</summary>
    private static float SmoothStep(float start, float end, float value)
    {
        var t = Math.Clamp((value - start) / (end - start), 0, 1);
        return t * t * (3 - (2 * t));
    }

    /// <summary>A pure color: 0 is red, 1/3 green, 2/3 blue and 1 red again.</summary>
    private static Vector3 Hue(float hue)
    {
        float Channel(float offset) => Math.Clamp(MathF.Abs((((hue + offset) % 1 + 1) % 1 * 6) - 3) - 1, 0, 1);
        return new Vector3(Channel(0), Channel(2 / 3f), Channel(1 / 3f));
    }

    private static void Write(byte[] pixels, int pixel, Vector3 color, float alpha)
    {
        pixels[pixel * 4] = (byte)(color.Z * 255);
        pixels[(pixel * 4) + 1] = (byte)(color.Y * 255);
        pixels[(pixel * 4) + 2] = (byte)(color.X * 255);
        pixels[(pixel * 4) + 3] = (byte)(alpha * 255);
    }

    private static T* Allocate<T>(int count = 1) where T : unmanaged
    {
        var size = (ulong)(sizeof(T) * count);
        var memory = (T*)IMemorySpace.GetUISpace()->Malloc(size, 8);
        IMemorySpace.Memset(memory, 0, size);
        return memory;
    }
}
