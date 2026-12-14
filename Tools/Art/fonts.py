"""Open-licence fonts for generated textures (SIL OFL 1.1, see Tools/Fonts/OFL.txt)."""
from PIL import ImageFont
_LAT = "Tools/Fonts/NotoSans[wdth,wght].ttf"
_DEV = "Tools/Fonts/NotoSansDevanagari[wdth,wght].ttf"
def font(size, weight="Bold", condensed=False, deva=False):
    f = ImageFont.truetype(_DEV if deva else _LAT, size)
    try:
        f.set_variation_by_name(weight)
        if condensed:
            axes = f.get_variation_axes()
            f.set_variation_by_axes([75 if a["name"] in (b"Width", "Width") else (700 if weight == "Bold" else 400) for a in axes])
    except Exception:
        pass
    return f
