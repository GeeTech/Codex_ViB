using SkiaSharp;
using System.Globalization;

namespace PhotoshopStrokeSkia;

enum StrokePosition { Outside, Center, Inside }
enum RenderView { Final, Sdf, StrokeOnly }

sealed record StrokeOptions(
    StrokePosition Position,
    float Size,
    float Hardness,
    SKColor Color,
    RenderView View);

static class Program
{
    static async Task<int> Main(string[] args)
    {
        if (args.Contains("--ui"))
        {
            await StrokeWebUi.RunAsync(args);
            return 0;
        }
        var input = GetArg(args, "--input");
        var output = GetArg(args, "--output") ?? "stroke-output.png";
        var demo = int.TryParse(GetArg(args, "--demo"), out var demoValue) ? demoValue : 1;
        var position = ParseEnum(GetArg(args, "--position"), StrokePosition.Outside);
        var view = ParseEnum(GetArg(args, "--view"), RenderView.Final);
        var size = ParseFloat(GetArg(args, "--size"), 12f);
        var hardness = Math.Clamp(ParseFloat(GetArg(args, "--hardness"), 95f) / 100f, 0f, 1f);
        var color = ParseColor(GetArg(args, "--color") ?? "#3B82F6");

        using var source = string.IsNullOrWhiteSpace(input)
            ? DemoImages.Create(demo)
            : LoadBitmap(input);

        var options = new StrokeOptions(position, size, hardness, color, view);
        using var rendered = StrokeRenderer.Render(source, options);
        SavePng(rendered, output);

        Console.WriteLine($"Rendered {source.Width}x{source.Height} {options.Position} stroke to {output}");
        return 0;
    }

    static string? GetArg(string[] args, string name)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == name && i + 1 < args.Length) return args[i + 1];
            if (args[i].StartsWith(name + "=", StringComparison.Ordinal)) return args[i][(name.Length + 1)..];
        }
        return null;
    }

    static T ParseEnum<T>(string? value, T fallback) where T : struct, Enum =>
        Enum.TryParse<T>(value?.Replace("-", string.Empty), ignoreCase: true, out var parsed) ? parsed : fallback;

    static float ParseFloat(string? value, float fallback) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;

    static SKColor ParseColor(string hex)
    {
        hex = hex.Trim().TrimStart('#');
        if (hex.Length != 6 || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
            throw new ArgumentException("Color must be a 6-digit hex value, for example #3B82F6.");
        return new SKColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }

    static SKBitmap LoadBitmap(string path)
    {
        using var stream = File.OpenRead(path);
        return SKBitmap.Decode(stream) ?? throw new InvalidOperationException($"Unable to decode image: {path}");
    }

    static void SavePng(SKBitmap bitmap, string path)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(path);
        data.SaveTo(stream);
    }
}

static class DemoImages
{
    public static SKBitmap Create(int type)
    {
        var bitmap = new SKBitmap(512, 512, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };

        if (type == 2) DrawCharacter(canvas, paint); else DrawGeometry(canvas, paint);
        return bitmap;
    }

    static void DrawGeometry(SKCanvas canvas, SKPaint paint)
    {
        paint.BlendMode = SKBlendMode.SrcOver;
        paint.Color = new SKColor(255, 91, 91);
        canvas.DrawCircle(256, 256, 110, paint);
        canvas.DrawRect(230, 80, 52, 350, paint);
        canvas.DrawRect(80, 230, 350, 52, paint);

        paint.BlendMode = SKBlendMode.Clear;
        canvas.DrawCircle(256, 256, 60, paint);
        using var triangle = new SKPath();
        triangle.MoveTo(256, 120); triangle.LineTo(290, 180); triangle.LineTo(222, 180); triangle.Close();
        canvas.DrawPath(triangle, paint);

        paint.BlendMode = SKBlendMode.SrcOver;
        paint.Color = new SKColor(255, 204, 0);
        canvas.DrawCircle(256, 256, 30, paint);
    }

    static void DrawCharacter(SKCanvas canvas, SKPaint paint)
    {
        paint.BlendMode = SKBlendMode.SrcOver;
        paint.Color = SKColors.White;
        canvas.DrawCircle(256, 220, 90, paint);
        DrawTriangle(canvas, paint, (170, 180), (130, 70), (210, 150));
        DrawTriangle(canvas, paint, (342, 180), (382, 70), (302, 150));

        paint.Color = new SKColor(255, 51, 102);
        DrawTriangle(canvas, paint, (256, 330), (200, 300), (200, 360));
        DrawTriangle(canvas, paint, (256, 330), (312, 300), (312, 360));
        paint.Color = new SKColor(255, 153, 170);
        canvas.DrawCircle(256, 330, 12, paint);

        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(128, 330), new SKPoint(128, 480),
            [SKColors.White, new SKColor(255, 255, 255, 102), SKColors.Transparent],
            [0f, 0.8f, 1f], SKShaderTileMode.Clamp);
        paint.Shader = shader;
        canvas.DrawOval(new SKRect(116, 380, 396, 540), paint);
        paint.Shader = null;
    }

    static void DrawTriangle(SKCanvas canvas, SKPaint paint, (float X, float Y) a, (float X, float Y) b, (float X, float Y) c)
    {
        using var path = new SKPath();
        path.MoveTo(a.X, a.Y); path.LineTo(b.X, b.Y); path.LineTo(c.X, c.Y); path.Close();
        canvas.DrawPath(path, paint);
    }
}

static class StrokeRenderer
{
    const byte AlphaThreshold = 5;
    const float Infinity = 1_000_000f;

    public static SKBitmap Render(SKBitmap source, StrokeOptions options)
    {
        var width = source.Width;
        var height = source.Height;
        var solid = new bool[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            solid[y * width + x] = source.GetPixel(x, y).Alpha > AlphaThreshold;

        var distToSolid = DistanceTransform(solid, width, height, targetSolid: true);
        var distToTransparent = DistanceTransform(solid, width, height, targetSolid: false);
        var output = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var index = y * width + x;
            var sourceColor = source.GetPixel(x, y);
            var strokeAlpha = ComputeStrokeAlpha(solid[index], distToSolid[index], distToTransparent[index], options);
            output.SetPixel(x, y, options.View switch
            {
                RenderView.Sdf => SdfColor(solid[index], solid[index] ? distToTransparent[index] : distToSolid[index]),
                RenderView.StrokeOnly => PremulToColor(options.Color, strokeAlpha * (options.Position == StrokePosition.Inside ? sourceColor.Alpha / 255f : 1f)),
                _ => Composite(sourceColor, options.Color, strokeAlpha, options.Position)
            });
        }
        return output;
    }

    static float ComputeStrokeAlpha(bool isSolid, float outer, float inner, StrokeOptions options)
    {
        if (options.Position == StrokePosition.Outside && !isSolid) return StrokeRamp(outer, options.Size, options.Hardness);
        if (options.Position == StrokePosition.Inside && isSolid) return StrokeRamp(inner, options.Size, options.Hardness);
        if (options.Position == StrokePosition.Center)
        {
            var halfSize = options.Size * 0.5f;
            return StrokeRamp(isSolid ? inner : outer, halfSize, options.Hardness);
        }
        return 0f;
    }

    static float StrokeRamp(float distance, float size, float hardness) =>
        1f - SmoothStep(Math.Max(0f, size * hardness), size, distance);

    static SKColor Composite(SKColor source, SKColor stroke, float strokeAlpha, StrokePosition position)
    {
        var srcA = source.Alpha / 255f;
        var effStrokeA = position == StrokePosition.Inside ? strokeAlpha * srcA : strokeAlpha;
        if (position == StrokePosition.Outside) effStrokeA *= 1f - srcA;
        return AlphaOver(stroke, effStrokeA, source, srcA, strokeOnTop: position != StrokePosition.Outside);
    }

    static SKColor AlphaOver(SKColor stroke, float strokeA, SKColor source, float sourceA, bool strokeOnTop)
    {
        var fg = strokeOnTop ? stroke : source;
        var bg = strokeOnTop ? source : stroke;
        var fgA = strokeOnTop ? strokeA : sourceA;
        var bgA = strokeOnTop ? sourceA : strokeA;
        var outA = fgA + bgA * (1f - fgA);
        if (outA <= 0f) return SKColors.Transparent;
        byte blend(byte f, byte b) => (byte)Math.Clamp(MathF.Round(((f / 255f * fgA) + (b / 255f * bgA * (1f - fgA))) / outA * 255f), 0, 255);
        return new SKColor(blend(fg.Red, bg.Red), blend(fg.Green, bg.Green), blend(fg.Blue, bg.Blue), (byte)Math.Clamp(MathF.Round(outA * 255f), 0, 255));
    }

    static SKColor PremulToColor(SKColor color, float alpha)
    {
        var a = (byte)Math.Clamp(MathF.Round(alpha * 255f), 0, 255);
        return new SKColor(color.Red, color.Green, color.Blue, a);
    }

    static SKColor SdfColor(bool isSolid, float distance)
    {
        if (distance >= Infinity / 2) return SKColors.Transparent;
        var pattern = MathF.Sin(distance * 0.2f) * 0.5f + 0.5f;
        var intensity = (byte)Math.Clamp(MathF.Round(pattern * (1f - Math.Min(1f, distance / 150f)) * 255f), 0, 255);
        return isSolid ? new SKColor(intensity, 0, 0, 255) : new SKColor(0, 0, intensity, 255);
    }

    static float SmoothStep(float edge0, float edge1, float x)
    {
        if (Math.Abs(edge1 - edge0) < 0.0001f) return x >= edge1 ? 1f : 0f;
        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    static float[] DistanceTransform(bool[] solid, int width, int height, bool targetSolid)
    {
        var grid = new float[width * height];
        var hasTarget = false;
        for (var i = 0; i < grid.Length; i++)
        {
            hasTarget |= solid[i] == targetSolid;
            grid[i] = solid[i] == targetSolid ? 0f : Infinity;
        }
        if (!hasTarget) return grid;
        var temp = new float[width * height];
        var f = new float[Math.Max(width, height)];
        var d = new float[Math.Max(width, height)];

        for (var x = 0; x < width; x++)
        {
            for (var y = 0; y < height; y++) f[y] = grid[y * width + x];
            Transform1D(f, d, height);
            for (var y = 0; y < height; y++) temp[y * width + x] = d[y];
        }
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++) f[x] = temp[y * width + x];
            Transform1D(f, d, width);
            for (var x = 0; x < width; x++) grid[y * width + x] = MathF.Sqrt(d[x]);
        }
        return grid;
    }

    static void Transform1D(float[] f, float[] d, int n)
    {
        var v = new int[n];
        var z = new float[n + 1];
        var k = 0;
        v[0] = 0; z[0] = float.NegativeInfinity; z[1] = float.PositiveInfinity;
        for (var q = 1; q < n; q++)
        {
            float s;
            do
            {
                var r = v[k];
                s = ((f[q] + q * q) - (f[r] + r * r)) / (2f * q - 2f * r);
                if (s <= z[k]) k--;
            } while (s <= z[k]);
            k++; v[k] = q; z[k] = s; z[k + 1] = float.PositiveInfinity;
        }
        k = 0;
        for (var q = 0; q < n; q++)
        {
            while (z[k + 1] < q) k++;
            var delta = q - v[k];
            d[q] = delta * delta + f[v[k]];
        }
    }
}
