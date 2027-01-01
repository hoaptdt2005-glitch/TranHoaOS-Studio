"""Render a 1920x1080 UEFI-compliant 24-bit BI_RGB BMP boot logo for TranHoaDev."""
from __future__ import annotations

import struct
import subprocess
from pathlib import Path
from PIL import Image

OUT_DIR = Path(r"C:\Users\admin\.gemini\antigravity\scratch\DualBootLogo\assets")
EDGE_EXE = Path(r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe")

BOOT_HTML = r"""<!DOCTYPE html>
<html>
<head>
<meta charset="utf-8">
<style>
  * { margin: 0; padding: 0; box-sizing: border-box; }
  html, body {
    width: 1920px;
    height: 1080px;
    background: #000000;
    overflow: hidden;
    display: flex;
    align-items: center;
    justify-content: center;
    font-family: 'Montserrat', 'Segoe UI', system-ui, sans-serif;
  }
  .stage {
    display: flex;
    flex-direction: column;
    align-items: center;
    transform: translateY(-76px);
  }
  .emblem-wrap {
    position: relative;
    width: 220px;
    height: 220px;
    display: flex;
    align-items: center;
    justify-content: center;
    margin-bottom: 34px;
  }
  .glow {
    position: absolute;
    width: 300px;
    height: 300px;
    border-radius: 50%;
    background: radial-gradient(circle, rgba(0, 212, 255, 0.20) 0%, rgba(10, 132, 255, 0.06) 45%, rgba(0, 0, 0, 0) 72%);
  }
  .wordmark {
    display: flex;
    align-items: baseline;
    letter-spacing: 0.22em;
    font-size: 62px;
    line-height: 1;
    margin-left: 0.22em;
  }
  .wordmark .light {
    font-weight: 300;
    color: #F2F6FA;
  }
  .wordmark .bold {
    font-weight: 800;
    background: linear-gradient(135deg, #FFFFFF 0%, #7CE8FF 48%, #0A84FF 100%);
    -webkit-background-clip: text;
    -webkit-text-fill-color: transparent;
  }
  .divider {
    width: 180px;
    height: 2px;
    margin: 22px 0 18px 0;
    background: linear-gradient(90deg, rgba(0,229,255,0) 0%, rgba(0,229,255,0.75) 50%, rgba(0,229,255,0) 100%);
  }
  .tagline {
    font-size: 16px;
    font-weight: 500;
    letter-spacing: 0.42em;
    margin-left: 0.42em;
    color: #6B7C93;
    text-transform: uppercase;
  }
</style>
</head>
<body>
  <div class="stage">
    <div class="emblem-wrap">
      <div class="glow"></div>
      <svg viewBox="0 0 280 280" width="210" height="210" xmlns="http://www.w3.org/2000/svg" style="position:relative;z-index:2;">
        <defs>
          <linearGradient id="bgHex" x1="0%" y1="0%" x2="100%" y2="100%">
            <stop offset="0%" stop-color="#111E33"/>
            <stop offset="100%" stop-color="#04080F"/>
          </linearGradient>
          <linearGradient id="gLeft" x1="0%" y1="0%" x2="100%" y2="100%">
            <stop offset="0%" stop-color="#FFFFFF"/>
            <stop offset="48%" stop-color="#9BEFFF"/>
            <stop offset="100%" stop-color="#0099FF"/>
          </linearGradient>
          <linearGradient id="gRight" x1="0%" y1="0%" x2="100%" y2="100%">
            <stop offset="0%" stop-color="#00E5FF"/>
            <stop offset="55%" stop-color="#0A84FF"/>
            <stop offset="100%" stop-color="#4F46E5"/>
          </linearGradient>
          <linearGradient id="gCore" x1="0%" y1="0%" x2="100%" y2="100%">
            <stop offset="0%" stop-color="#FFFFFF"/>
            <stop offset="100%" stop-color="#00F5D4"/>
          </linearGradient>
        </defs>
        <polygon points="140,10 258,78 258,202 140,270 22,202 22,78" fill="url(#bgHex)" stroke="#00E5FF" stroke-opacity="0.65" stroke-width="3"/>
        <path d="M 38 72 L 154 44 L 134 86 L 94 96 L 94 218 L 58 194 L 58 104 L 38 109 Z" fill="url(#gLeft)"/>
        <path d="M 184 56 L 222 80 L 222 208 L 126 236 L 146 194 L 184 184 Z" fill="url(#gRight)"/>
        <polygon points="108,128 172,112 172,152 108,168" fill="url(#gCore)"/>
      </svg>
    </div>
    <div class="wordmark">
      <span class="light">TRANHOA</span><span class="bold">DEV</span>
    </div>
    <div class="divider"></div>
    <div class="tagline">SYSTEM STUDIO</div>
  </div>
</body>
</html>
"""


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    html_path = OUT_DIR / "_boot_logo_render.html"
    png_path = OUT_DIR / "splash_preview_1920x1080.png"
    bmp_path = OUT_DIR / "splash.bmp"

    html_path.write_text(BOOT_HTML, encoding="utf-8")
    subprocess.run([
        str(EDGE_EXE),
        "--headless=new",
        "--disable-gpu",
        "--hide-scrollbars",
        "--force-device-scale-factor=1",
        "--window-size=1920,1080",
        f"--screenshot={png_path}",
        html_path.as_uri(),
    ], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=25)

    img = Image.open(png_path).convert("RGB")
    if img.size != (1920, 1080):
        img = img.resize((1920, 1080), Image.Resampling.LANCZOS)
    img.save(bmp_path, format="BMP")

    # Binary verification of UEFI BGRT BMP header (54-byte BITMAPINFOHEADER, 24-bit BI_RGB)
    raw = bmp_path.read_bytes()
    magic = raw[0:2]
    pixel_offset = struct.unpack_from("<I", raw, 10)[0]
    dib_size = struct.unpack_from("<I", raw, 14)[0]
    w, h = struct.unpack_from("<ii", raw, 18)
    bpp = struct.unpack_from("<H", raw, 28)[0]
    comp = struct.unpack_from("<I", raw, 30)[0]
    assert magic == b"BM" and pixel_offset == 54 and dib_size == 40, "Invalid BMP header"
    assert w == 1920 and h == 1080 and bpp == 24 and comp == 0, "Invalid UEFI BMP format"
    assert len(raw) == 6220854, f"Unexpected BMP size: {len(raw)}"
    print(f"[OK] Generated verified UEFI BMP: {bmp_path} ({len(raw)} bytes, {w}x{h} {bpp}-bit BI_RGB)")


if __name__ == "__main__":
    main()
