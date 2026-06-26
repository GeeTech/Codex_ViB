# PhotoshopStrokeSkia

A .NET 10 / C# migration of the transparent PNG stroke demo.  The original browser sample used WebGL2 and Jump Flooding; this port renders with SkiaSharp and computes the signed-distance inputs on the CPU with an exact Euclidean distance transform, then composites Photoshop-style outside, center, or inside strokes.

## Usage

```bash
dotnet run -- --demo 1 --output stroke-output.png --position outside --size 12 --hardness 95 --color '#3B82F6'
```

Render your own transparent PNG:

```bash
dotnet run -- --input ./logo.png --output ./logo-stroke.png --position center --size 24 --hardness 80 --color '#FF3366'
```

## Operation UI

Start the browser-based operation interface:

```bash
dotnet run -- --ui
```

By default the app listens on `http://localhost:5077`. You can override this with `--port 5090` or `--url http://0.0.0.0:5090`. The UI lets you upload a transparent PNG, choose a built-in demo image, adjust stroke position/size/hardness/color, switch debug views, and preview the SkiaSharp-rendered PNG.

## Options

- `--input <png>`: Transparent source PNG. If omitted, a built-in demo image is used.
- `--demo <1|2>`: Built-in demo image (`1` geometry, `2` character).
- `--output <png>`: Output file path. Defaults to `stroke-output.png`.
- `--position <outside|center|inside>`: Stroke placement.
- `--size <px>`: Stroke size in pixels.
- `--hardness <0-100>`: Edge hardness/anti-alias falloff.
- `--color <#RRGGBB>`: Stroke color.
- `--view <final|sdf|strokeonly>`: Final composite, distance-field debug view, or stroke mask only.
- `--ui`: Start the browser-based operation interface instead of rendering a single file.
- `--port <port>` / `--url <url>`: Configure the operation UI listen address.
