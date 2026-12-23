"""Rebuild the tavern skin with Python 3 + Pillow. The sidebar painting is
already shipped as bg_wood.jpg. Optionally place its master in art_src/tavern.png.
Keep dimensions and stretch boundaries from the original manifest.
"""
import json
from pathlib import Path
from PIL import Image, ImageColor, ImageDraw, ImageEnhance, ImageOps

ROOT = Path(__file__).resolve().parents[1]
UI = ROOT / "src/Assets/ui"
S = 3
GOLD = "fff0a1 c98738 75401c e2a64b"
STEEL = "96b9d1 536f89 263b59 537395"
ICE = "dbffff 5ce5ff 0972be 38caff"
PAINT = {
    "neutral": ("354e68 233952 15263c", STEEL),
    "gold": ("754822 472915 271711", GOLD),
    "red": ("673236 48202b 301622", "dc9571 985555 522434 b86755"),
    "blue": ("1787cd 075197 073167", ICE),
    "play": ("31c5ff 0674c8 10398b", GOLD),
    "nav": ("255988 153b66 102847", GOLD),
    "bar": ("284360 101e34 080f20", GOLD),
    "dark": ("0a1222 101e34 192d46", STEEL),
    "dim": ("2d3644 192332 131c29", "687483 474f59 242b31 414652"),
}


def gradient(w, h, colors):
    stops = [ImageColor.getrgb("#" + c) for c in colors.split()]
    strip = Image.new("RGB", (1, len(stops)))
    strip.putdata(stops)
    return strip.resize((w, h), Image.Resampling.BILINEAR)


def panel(size, kind, state, orb=False, cut=0.17):
    w, h = (v*S for v in size)
    im = Image.new("RGBA", (w, h))
    face, edge = PAINT[kind]

    def inset(amount, colors):
        a = round(amount*h)
        mask = Image.new("L", im.size)
        d = ImageDraw.Draw(mask)
        x, y = w-1-a, h-1-a
        r = max(2, round(h*cut - a*.55))
        if orb:
            d.ellipse((a,a,x,y), 255)
        else:
            d.polygon([(a+r,a),(x-r,a),(x,a+r),(x,y-r),(x-r,y),(a+r,y),(a,y-r),(a,a+r)],255)
        im.paste(gradient(w,h,colors), mask=mask)

    inset(.012, "060a13")
    inset(.039, edge)
    inset(.103 if orb or kind in ("bar","play") else .081, "101220")
    inset(.129 if orb or kind in ("bar","play") else .109, face)
    if kind == "play" and not orb:
        d = ImageDraw.Draw(im)
        for x in (int(h*.19), w-int(h*.19)):
            y, r = h//2, h//19
            d.polygon([(x-r,y),(x,y-2*r),(x+r,y),(x,y+2*r)],"#fff1a7")
    light = {"hover":1.32,"pressed":.70,"active":1.18}.get(state,1)
    return ImageEnhance.Brightness(im).enhance(light).resize(size, Image.Resampling.LANCZOS)


def jewel(logo):
    im = panel((256,256),"bar" if logo else "play","normal",True)
    d = ImageDraw.Draw(im)
    if logo:
        d.polygon([(70,63),(186,63),(170,99),(140,128),(170,160),(186,193),
                   (70,193),(86,160),(116,128),(86,99)],"#ffda77")
        d.polygon([(86,76),(170,76),(156,99),(128,128),(100,99)],"#49dcff")
        d.polygon([(128,128),(166,181),(90,181)],"#119ce4")
        for y in (58,187):
            d.rounded_rectangle((56,y,200,y+12),6,"#fff4bc")
    else:
        corners = [(128,30),(223,128),(128,222),(33,128),(128,30)]
        for i, col in enumerate(["#79fffc","#0673ee","#173cb6","#f2ffff"]):
            d.polygon([corners[i],corners[i+1],(121,108)],col)
    return im


def build():
    painting = ROOT / "art_src/tavern.png"
    if painting.exists():
        source = Image.open(painting).convert("RGB")
        side = ImageOps.fit(source,(370,1024))
        bg = Image.new("RGB",(512,1024),"#071021")
        bg.paste(side,(71,0))
        bg.save(UI/"launcher/bg_wood.jpg",quality=96)
    gradient(1024,1024,"172d47 0c1b30 060f20").save(UI/"launcher/bg_content.jpg",quality=95)
    logo = jewel(True)
    logo.save(UI.parent/"app.ico",sizes=[(n,n) for n in (16,24,32,48,64,128,256)])
    for group, entries in json.loads((UI/"manifest.json").read_text()).items():
        for name, meta in entries.items():
            size = meta["w"],meta["h"]
            key = Path(name).stem
            state = key.split("_")[-1]
            if key.startswith("btn_"):
                kind = {"bronze":"neutral","teal":"blue"}.get(key.split("_")[1],key.split("_")[1])
            elif key in ("nav_active","nav_hover"):
                kind = "nav" if state=="active" else "neutral"
            elif key.startswith("gem_"):
                kind = "dim" if state=="disabled" else ("blue" if "blue" in key else "nav")
            elif key.startswith("plaque_gold"):
                kind = "gold" if state!="active" else "play"
            elif key.startswith("plaque_teal"):
                kind = "dim" if state=="off" else "blue"
            elif key.startswith("medallion") or key in ("ping_bar","tooltip"):
                kind = "dark"
            elif key == "bar":
                kind = "bar"
            elif key.startswith("glyph_"):
                # Preserve existing glyph silhouettes, with a consistent ivory ink.
                path = UI/group/name
                alpha = Image.open(path).getchannel("A")
                glyph = Image.new("RGBA",size,"#fff6da")
                glyph.putalpha(alpha)
                glyph.save(path)
                continue
            elif key in ("logo","slider_knob"):
                jewel(key=="logo").resize(size,Image.Resampling.LANCZOS).save(UI/group/name)
                continue
            else:
                continue
            cut = .33 if key=="bar" else .17
            panel(size,kind,state,key.startswith("gem_"),cut).save(UI/group/name)


if __name__ == "__main__":
    build()
