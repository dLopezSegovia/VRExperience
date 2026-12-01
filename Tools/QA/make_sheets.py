"""
Same Shore QA: comparison sheets (before / after) and a contact sheet of the QA views.
    python Tools/QA/make_sheets.py
Before = Logs/Overhaul/views_late (the build tested with the headset), after = Logs/Views + Logs/QA_Views (this pass).
Output: Docs/QA/*.jpg (tracked in git, referenced by QA_CHANGES_REPORT.md).
"""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Docs", "QA")
os.makedirs(OUT, exist_ok=True)
try:
    FONT = ImageFont.truetype("arial.ttf", 22)
    SMALL = ImageFont.truetype("arial.ttf", 17)
except Exception:
    FONT = SMALL = ImageFont.load_default()


def load(p, w=640):
    im = Image.open(p).convert("RGB")
    h = int(im.height * w / im.width)
    return im.resize((w, h), Image.LANCZOS)


def label(im, text, font=FONT):
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, im.width, 34], fill=(10, 14, 20))
    d.text((10, 5), text, fill=(250, 230, 200), font=font)
    return im


def pair(before, after, title, name):
    a, b = os.path.join(ROOT, before), os.path.join(ROOT, after)
    if not (os.path.exists(a) and os.path.exists(b)):
        print("skip", name, os.path.exists(a), os.path.exists(b))
        return None
    l, r = label(load(a), "BEFORE (headset test build)"), label(load(b), "AFTER (QA pass)")
    sheet = Image.new("RGB", (l.width + r.width + 12, max(l.height, r.height) + 50), (18, 22, 30))
    ImageDraw.Draw(sheet).text((10, 12), title, fill=(255, 255, 255), font=FONT)
    sheet.paste(l, (0, 50))
    sheet.paste(r, (l.width + 12, 50))
    path = os.path.join(OUT, name)
    sheet.save(path, quality=88)
    print("sheet", path)
    return path


def contact(folder, name, cols=3, w=520):
    d = os.path.join(ROOT, folder)
    files = sorted(f for f in os.listdir(d) if f.endswith(".png")) if os.path.isdir(d) else []
    if not files:
        print("no views in", folder)
        return
    ims = [label(load(os.path.join(d, f), w), f[:-4], SMALL) for f in files]
    rows = (len(ims) + cols - 1) // cols
    h = max(i.height for i in ims)
    sheet = Image.new("RGB", (cols * (w + 8), rows * (h + 8)), (18, 22, 30))
    for k, im in enumerate(ims):
        sheet.paste(im, ((k % cols) * (w + 8), (k // cols) * (h + 8)))
    path = os.path.join(OUT, name)
    sheet.save(path, quality=85)
    print("contact", path, len(ims))


B = "Logs/Overhaul/views_late/"
A = "Logs/Views/"
pair(B + "07_phone_framing.png", A + "07_phone_framing.png", "Phone: explicit shutter, framing checked, phone kept in a hip pocket", "cmp_phone.jpg")
pair(B + "10_hatchling_leaves_the_nest.png", A + "10_hatchling_leaves_the_nest.png", "Hatchling leaves the nest: one objective (Reach the Shore), nest-mates' trails, horizon glow, new UI", "cmp_nest.jpg")
pair(B + "11_lights_from_8cm.png", A + "11_lights_from_8cm.png", "Lights from 8 cm: lower posts (hooks 1.25 / 1.5 m), outline instead of rings", "cmp_lights.jpg")
pair(B + "12_cans_and_hole.png", A + "12_cans_and_hole.png", "Cans and hole: the hole is no longer an objective, it is part of the way", "cmp_hole.jpg")
pair(B + "13_jellyfish_bag.png", A + "13_jellyfish_bag.png", "The 'jellyfish': outlined, swallowed (disappears), red pain tint from the edges", "cmp_bag.jpg")
pair(B + "14_the_giant.png", A + "14_the_giant.png", "The giant from 8 cm: head attached to the neck (rig fix)", "cmp_giant.jpg")
pair(B + "15_end.png", A + "15_end.png", "End screen: redesigned panel, longer reading time", "cmp_end.jpg")
contact("Logs/QA_Views", "qa_views_contact.jpg")
contact("Logs/Views", "story_views_contact.jpg")
