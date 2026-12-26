"""Generates every Layer Herder icon and logo size from the masters in assets/brand.

Masters (as supplied by Chris, 2026-10-08):
  logo.png         full logo: border collie herding layer-stack sheep + wordmark
  app-icon.png     mascot sheep, used for the installer, exe, app and ribbon icons
  ribbon-icon.png  white sheep glyph on slate; no longer used (a white glyph
                   disappears on AutoCAD's light theme)

Run from anywhere (needs Pillow): python scripts/generate-brand-assets.py
Outputs are committed, so a normal build never runs this.
"""

from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
BRAND = ROOT / "assets" / "brand"
INSTALLER = ROOT / "installer" / "assets"
RIBBON = ROOT / "src" / "AcLayerStandardizer" / "Resources"
RUST_UI = ROOT / "rust" / "crates" / "acad_layer_ui" / "assets"
DOCS = ROOT / "docs" / "assets"

ICO_SIZES = [16, 24, 32, 48, 64, 128, 256]


def content_bbox(img, threshold=240):
    """Bounding box of everything darker than near-white."""
    gray = img.convert("L").point(lambda v: 255 if v < threshold else 0)
    return gray.getbbox()


def pad_to_square(img, margin_ratio, fill=(0, 0, 0, 0)):
    side = int(max(img.size) * (1 + 2 * margin_ratio))
    canvas = Image.new("RGBA", (side, side), fill)
    canvas.paste(img, ((side - img.width) // 2, (side - img.height) // 2), img)
    return canvas


def cut_out(img, holes=(), paper=248, band=3):
    """The drawing with the white page around it made transparent.

    Only white reachable from the image edges, or from a point in holes, is
    removed, so white parts of the drawing (wool, eye) stay. Edge pixels are blends of ink and page:
    each takes the colour of the darkest pixel nearby and an alpha for how
    far it is from white, which avoids a white halo.
    """
    rgb = img.convert("RGB")
    w, h = rgb.size
    mask = Image.new("L", (w + 2, h + 2), 255)
    r, g, b = rgb.split()
    darkest = ImageChops.darker(ImageChops.darker(r, g), b)
    mask.paste(darkest.point(lambda v: 255 if v >= paper else 0), (1, 1))
    for x, y in ((-1, -1), *holes):
        ImageDraw.floodfill(mask, (x + 1, y + 1), 128)
    page = mask.crop((1, 1, w + 1, h + 1)).point(lambda v: 255 if v == 128 else 0)
    near = page.filter(ImageFilter.MaxFilter(2 * band + 1))

    out = rgb.convert("RGBA")
    src, dst = rgb.load(), out.load()
    page_px, near_px = page.load(), near.load()

    def lum(c):
        return 0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2]

    for y in range(h):
        for x in range(w):
            if not near_px[x, y]:
                continue
            ink = min(
                (src[i, j]
                 for j in range(max(0, y - band), min(h, y + band + 1))
                 for i in range(max(0, x - band), min(w, x + band + 1))),
                key=lum,
            )
            span = 255 - lum(ink)
            alpha = (255 - lum(src[x, y])) / span if span > 4 else 0
            if page_px[x, y] and alpha < 0.04:
                alpha = 0
            dst[x, y] = (*ink, max(0, min(255, round(alpha * 255))))
    return out


def app_icon_master():
    """Mascot sheep on a transparent ground.

    Its dark outline reads on light backgrounds and its white wool on dark
    ones, so it also serves as the AutoCAD ribbon button in both themes.
    """
    src = Image.open(BRAND / "app-icon.png").convert("RGB")
    # Crop inside the faint tile edge the supplied art is drawn on.
    left, top, right, bottom = content_bbox(src, threshold=235)
    art = src.crop((left - 4, top - 4, right + 4, bottom + 4))
    # The page showing between the legs is closed off by the drawing.
    sheep = cut_out(art, holes=[(464, 644)])
    sheep = sheep.crop(sheep.getchannel("A").point(lambda v: 255 if v > 8 else 0).getbbox())
    return pad_to_square(sheep, margin_ratio=0.02)


def save_ico(master, path):
    master.save(path, format="ICO", sizes=[(s, s) for s in ICO_SIZES])


def resized(img, size):
    return img.resize(size, Image.LANCZOS)


def sidebar(logo, width, height):
    """Installer sidebar: the full logo on a white panel.

    The wizard runs in "modern dark"; the logo's black wordmark needs a
    light ground, so the panel is white rather than transparent.
    """
    panel = Image.new("RGBA", (width, height), (255, 255, 255, 255))
    target_w = int(width * 0.9)
    scaled = resized(logo, (target_w, int(logo.height * target_w / logo.width)))
    panel.alpha_composite(scaled, ((width - scaled.width) // 2, (height - scaled.height) // 2))
    return panel


def main():
    icon = app_icon_master()
    logo_src = Image.open(BRAND / "logo.png").convert("RGBA")
    logo = logo_src.crop(content_bbox(logo_src, threshold=235))
    # Same near-white cleanup as the app icon, so padding doesn't show a box.
    logo = logo.point(lambda v: 255 if v >= 250 else v)
    logo = pad_to_square(logo, margin_ratio=0.04, fill=(255, 255, 255, 255))

    # AutoCAD ribbon button (embedded resources; file names are referenced
    # by RibbonSetup.cs and the csproj).
    resized(icon, (32, 32)).save(RIBBON / "ribbon32.png")
    resized(icon, (16, 16)).save(RIBBON / "ribbon16.png")

    # Installer: setup exe icon, uninstall entry icon, wizard images.
    save_ico(icon, INSTALLER / "LayerHerder.ico")
    resized(icon, (220, 220)).save(INSTALLER / "LayerHerder_header.png")
    sidebar(logo, 328, 628).save(INSTALLER / "LayerHerder_sidebar.png")

    # Rust UI: exe icon (embedded by build.rs) and window icon (raw RGBA,
    # so the crate needs no image decoder).
    RUST_UI.mkdir(parents=True, exist_ok=True)
    save_ico(icon, RUST_UI / "app_icon.ico")
    (RUST_UI / "app_icon_64.rgba").write_bytes(resized(icon, (64, 64)).tobytes())

    # Docs site.
    resized(logo, (600, 600)).save(DOCS / "logo.png", optimize=True)
    resized(icon, (256, 256)).save(DOCS / "app-icon.png", optimize=True)


if __name__ == "__main__":
    main()
