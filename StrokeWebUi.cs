using SkiaSharp;

namespace PhotoshopStrokeSkia;

static class StrokeWebUi
{
    public static async Task RunAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args.Where(arg => arg != "--ui").ToArray());
        builder.WebHost.UseUrls(GetUrl(args));
        var app = builder.Build();

        app.MapGet("/", () => Results.Content(Html, "text/html; charset=utf-8"));
        app.MapGet("/demo/{id:int}", (int id) =>
        {
            using var demo = DemoImages.Create(id);
            return RenderBitmap(demo);
        });
        app.MapPost("/render", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            using var source = await ReadSourceBitmapAsync(form);
            var options = new StrokeOptions(
                ParseEnum(form["position"], StrokePosition.Outside),
                ParseFloat(form["size"], 12f),
                Math.Clamp(ParseFloat(form["hardness"], 95f) / 100f, 0f, 1f),
                ParseColor(form["color"].FirstOrDefault() ?? "#3B82F6"),
                ParseEnum(form["view"], RenderView.Final));

            using var result = StrokeRenderer.Render(source, options);
            return RenderBitmap(result);
        });

        Console.WriteLine($"操作界面已启动: {GetUrl(args)}");
        await app.RunAsync();
    }

    static string GetUrl(string[] args)
    {
        var url = GetArg(args, "--url");
        var port = GetArg(args, "--port") ?? "5077";
        return string.IsNullOrWhiteSpace(url) ? $"http://localhost:{port}" : url;
    }

    static async Task<SKBitmap> ReadSourceBitmapAsync(IFormCollection form)
    {
        var upload = form.Files.GetFile("image");
        if (upload is { Length: > 0 })
        {
            await using var stream = upload.OpenReadStream();
            return SKBitmap.Decode(stream) ?? throw new InvalidOperationException("无法解析上传的 PNG 图像。");
        }

        var demo = int.TryParse(form["demo"].FirstOrDefault(), out var demoId) ? demoId : 1;
        return DemoImages.Create(demo);
    }

    static IResult RenderBitmap(SKBitmap bitmap)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return Results.File(data.ToArray(), "image/png");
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

    static T ParseEnum<T>(Microsoft.Extensions.Primitives.StringValues value, T fallback) where T : struct, Enum =>
        Enum.TryParse<T>(value.FirstOrDefault()?.Replace("-", string.Empty), ignoreCase: true, out var parsed) ? parsed : fallback;

    static float ParseFloat(Microsoft.Extensions.Primitives.StringValues value, float fallback) =>
        float.TryParse(value.FirstOrDefault(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;

    static SKColor ParseColor(string hex)
    {
        hex = hex.Trim().TrimStart('#');
        if (hex.Length != 6 || !uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var rgb))
            return new SKColor(59, 130, 246);
        return new SKColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }

    const string Html = """
<!DOCTYPE html>
<html lang="zh-CN">
<head>
  <meta charset="UTF-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>SkiaSharp 透明图描边工具</title>
  <style>
    :root { color-scheme: dark; font-family: ui-sans-serif, system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif; }
    body { margin: 0; min-height: 100vh; background: #0f172a; color: #f1f5f9; }
    header { border-bottom: 1px solid #1e293b; padding: 18px 28px; background: rgba(15,23,42,.9); display: flex; justify-content: space-between; gap: 16px; align-items: center; }
    h1 { margin: 0; font-size: 20px; } p { margin: 4px 0 0; color: #94a3b8; font-size: 13px; }
    main { display: grid; grid-template-columns: 380px 1fr; min-height: calc(100vh - 78px); }
    aside { border-right: 1px solid #1e293b; padding: 24px; background: rgba(15,23,42,.55); }
    section { padding: 24px; display: grid; grid-template-rows: 1fr auto; gap: 16px; }
    label { display: block; font-size: 13px; color: #cbd5e1; margin: 16px 0 8px; font-weight: 700; }
    input, select, button { width: 100%; box-sizing: border-box; border: 1px solid #334155; border-radius: 10px; background: #020617; color: #f8fafc; padding: 10px 12px; }
    input[type="range"] { padding: 0; accent-color: #3b82f6; }
    input[type="color"] { height: 42px; padding: 4px; }
    button { cursor: pointer; background: #2563eb; border-color: #2563eb; font-weight: 800; margin-top: 18px; }
    button:hover { background: #1d4ed8; }
    .row { display: grid; grid-template-columns: 1fr 78px; gap: 10px; align-items: center; }
    .checker { border: 1px solid #1e293b; border-radius: 18px; display: flex; align-items: center; justify-content: center; min-height: 520px; padding: 20px; background-color: #0f172a; background-image: linear-gradient(45deg, #1e293b 25%, transparent 25%), linear-gradient(-45deg, #1e293b 25%, transparent 25%), linear-gradient(45deg, transparent 75%, #1e293b 75%), linear-gradient(-45deg, transparent 75%, #1e293b 75%); background-size: 20px 20px; background-position: 0 0, 0 10px, 10px -10px, -10px 0; }
    img { max-width: 100%; max-height: 68vh; filter: drop-shadow(0 24px 40px rgba(0,0,0,.45)); }
    .status { border: 1px solid #064e3b; color: #34d399; border-radius: 999px; padding: 7px 12px; font-size: 12px; background: rgba(16,185,129,.08); }
    .hint { border: 1px solid #1e293b; border-radius: 14px; padding: 14px; background: rgba(15,23,42,.8); color: #94a3b8; font-size: 13px; }
    @media (max-width: 900px) { main { grid-template-columns: 1fr; } aside { border-right: 0; border-bottom: 1px solid #1e293b; } }
  </style>
</head>
<body>
<header>
  <div><h1>Photoshop 栅格描边渲染引擎</h1><p>.NET 10 C# / SkiaSharp 操作界面</p></div>
  <div class="status">SkiaSharp 渲染已启用</div>
</header>
<main>
  <aside>
    <form id="controls">
      <label>导入透明图像 PNG</label>
      <input name="image" type="file" accept="image/png" />

      <label>内置演示图</label>
      <select name="demo"><option value="1">演示图 1（几何）</option><option value="2">演示图 2（角色）</option></select>

      <label>描边位置</label>
      <select name="position"><option value="outside">外部</option><option value="center">居中</option><option value="inside">内部</option></select>

      <label>描边宽度 <span id="sizeValue">12 px</span></label>
      <input id="size" name="size" type="range" min="1" max="96" value="12" />

      <label>硬度 / 抗锯齿 <span id="hardnessValue">95%</span></label>
      <input id="hardness" name="hardness" type="range" min="0" max="100" value="95" />

      <label>描边颜色</label>
      <div class="row"><input name="color" type="color" value="#3b82f6" /><input id="hex" value="#3B82F6" /></div>

      <label>调试通道</label>
      <select name="view"><option value="final">最终效果</option><option value="sdf">SDF 距离场</option><option value="stroke-only">纯描边通道</option></select>

      <button type="submit">重新渲染</button>
    </form>
  </aside>
  <section>
    <div class="checker"><img id="preview" alt="描边预览" src="/demo/1" /></div>
    <div class="hint">提示：选择 PNG 后点击“重新渲染”，界面会把参数提交给 .NET 后端，由 SkiaSharp 生成最终 PNG。</div>
  </section>
</main>
<script>
const form = document.getElementById('controls');
const preview = document.getElementById('preview');
const size = document.getElementById('size');
const hardness = document.getElementById('hardness');
const color = form.elements.color;
const hex = document.getElementById('hex');
size.addEventListener('input', () => document.getElementById('sizeValue').textContent = `${size.value} px`);
hardness.addEventListener('input', () => document.getElementById('hardnessValue').textContent = `${hardness.value}%`);
color.addEventListener('input', () => hex.value = color.value.toUpperCase());
hex.addEventListener('input', () => { if (/^#[0-9a-f]{6}$/i.test(hex.value)) color.value = hex.value; });
form.addEventListener('submit', async event => {
  event.preventDefault();
  const body = new FormData(form);
  const response = await fetch('/render', { method: 'POST', body });
  if (!response.ok) { alert(await response.text()); return; }
  const blob = await response.blob();
  const old = preview.src;
  preview.src = URL.createObjectURL(blob);
  if (old.startsWith('blob:')) URL.revokeObjectURL(old);
});
</script>
</body>
</html>
""";
}
