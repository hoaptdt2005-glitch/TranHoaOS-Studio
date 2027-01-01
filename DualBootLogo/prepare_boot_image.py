"""Prepare a 1920x1080 24-bit uncompressed BMP boot logo (and PNG preview)
from the user's source image.

Usage:
    python prepare_boot_image.py <input_image> <output_dir> [--keep-watermark]
"""

from __future__ import annotations

import argparse
import struct
import sys
from pathlib import Path
from PIL import Image, ImageEnhance, ImageFilter


TARGET_WIDTH = 1920
TARGET_HEIGHT = 1080
WATERMARK_CROP_RATIO = 0.11  # Bottom 11% of portrait image contains text watermark


def verify_bmp_24bit_uncompressed(bmp_path: Path) -> dict[str, int | str]:
    """Read raw BMP binary header to verify UEFI/BGRT compatibility."""
    data = bmp_path.read_bytes()
    if len(data) < 54 or data[:2] != b"BM":
        raise ValueError(f"Invalid BMP signature in {bmp_path}")

    file_size, _, _, pixel_offset = struct.unpack_from("<IHHI", data, 2)
    dib_size, width, height, planes, bpp, compression = struct.unpack_from(
        "<IiiHHI", data, 14
    )

    if bpp != 24:
        raise ValueError(f"Expected 24-bit BMP, got {bpp}-bit")
    if compression != 0:
        raise ValueError(f"Expected BI_RGB (0) uncompressed BMP, got {compression}")
    if width != TARGET_WIDTH or abs(height) != TARGET_HEIGHT:
        raise ValueError(f"Expected {TARGET_WIDTH}x{TARGET_HEIGHT}, got {width}x{abs(height)}")

    return {
        "file_size_bytes": file_size,
        "dib_header_size": dib_size,
        "width": width,
        "height": abs(height),
        "planes": planes,
        "bits_per_pixel": bpp,
        "compression": "BI_RGB (uncompressed)",
        "pixel_offset": pixel_offset,
    }


def crop_to_aspect_center(img: Image.Image, target_w: int, target_h: int) -> Image.Image:
    """Center-crop image to match target aspect ratio without distortion."""
    src_w, src_h = img.size
    target_ratio = target_w / target_h
    src_ratio = src_w / src_h

    if abs(src_ratio - target_ratio) < 1e-4:
        return img

    if src_ratio > target_ratio:
        new_w = int(round(src_h * target_ratio))
        left = (src_w - new_w) // 2
        return img.crop((left, 0, left + new_w, src_h))
    else:
        new_h = int(round(src_w / target_ratio))
        top = (src_h - new_h) // 2
        return img.crop((0, top, src_w, top + new_h))


def build_boot_logo(input_path: Path, output_dir: Path, keep_watermark: bool = False) -> tuple[Path, Path]:
    if not input_path.is_file():
        raise FileNotFoundError(f"Source image not found: {input_path}")

    output_dir.mkdir(parents=True, exist_ok=True)

    with Image.open(input_path) as raw:
        img = raw.convert("RGB")

        # Portrait source has character rotated 90 deg clockwise;
        # optionally trim bottom watermark strip before rotating upright.
        if not keep_watermark and img.height > img.width:
            crop_h = int(round(img.height * (1.0 - WATERMARK_CROP_RATIO)))
            img = img.crop((0, 0, img.width, crop_h))

        # Rotate 90 degrees counter-clockwise so character is upright in landscape
        if img.height > img.width:
            img = img.transpose(Image.Transpose.ROTATE_90)

        # Match 16:9 aspect ratio cleanly, then upscale with Lanczos + subtle clarity
        img = crop_to_aspect_center(img, TARGET_WIDTH, TARGET_HEIGHT)
        img = img.resize((TARGET_WIDTH, TARGET_HEIGHT), Image.Resampling.LANCZOS)
        img = img.filter(ImageFilter.UnsharpMask(radius=1.2, percent=90, threshold=3))
        img = ImageEnhance.Contrast(img).enhance(1.03)

        bmp_path = output_dir / "splash.bmp"
        png_path = output_dir / "splash_preview_1920x1080.png"

        # Save strictly as 24-bit RGB uncompressed BMP for UEFI BGRT
        img.save(bmp_path, format="BMP")
        img.save(png_path, format="PNG", optimize=True)

    return bmp_path, png_path


def main() -> int:
    parser = argparse.ArgumentParser(description="Prepare 1920x1080 24-bit BMP boot logo.")
    parser.add_argument("input_image", type=Path)
    parser.add_argument("output_dir", type=Path)
    parser.add_argument("--keep-watermark", action="store_true")
    args = parser.parse_args()

    bmp_path, png_path = build_boot_logo(args.input_image, args.output_dir, args.keep_watermark)
    header = verify_bmp_24bit_uncompressed(bmp_path)
    print(f"Created BMP : {bmp_path}")
    print(f"Created PNG : {png_path}")
    print(f"BMP Header  : {header}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
