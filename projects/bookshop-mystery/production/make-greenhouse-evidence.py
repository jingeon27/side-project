"""Draw the greenhouse evidence using the coordinates in the investigation."""

import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


PROJECT = Path(__file__).resolve().parent.parent
ASSETS = PROJECT / "apps/web/public/assets"
CASE = PROJECT / "apps/web/src/greenhouse-shadow/case.json"
FONT = "/System/Library/Fonts/AppleSDGothicNeo.ttc"
SIZE = (960, 570)
INK = "#f4ede0"
MUTED = "#a9c3be"
A = "#8de2c1"
B = "#ffc77f"


def label(draw, x, y, value, size, fill=INK, *, anchor="lm"):
    draw.text((x, y), value, font=ImageFont.truetype(FONT, size, index=6), fill=fill, anchor=anchor)


def dot(draw, point, radius, fill, outline=None):
    x, y = point
    draw.ellipse((x - radius, y - radius, x + radius, y + radius), fill=fill, outline=outline, width=3)


def plate():
    image = Image.new("RGB", SIZE, "#142523")
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((11, 11, 949, 559), radius=23, outline="#45605a", width=3)
    return image, draw


def tips(case, lamp):
    extension = case["rodHeight"] / (case["lampHeight"] - case["rodHeight"])
    return {
        rod: {axis: base[axis] + (base[axis] - lamp[axis]) * extension for axis in ("x", "y")}
        for rod, base in case["rods"].items()
    }


def footprint(plan, shadow, drain):
    return {
        "aSide": "left" if shadow["a"]["x"] < plan["a"]["x"] else "right",
        "bReachesDrain": shadow["b"]["y"] >= drain,
    }


def point(position):
    return (128 + position["x"] * 88, 98 + position["y"] * 48)


def dashed(draw, start, end, y):
    for x in range(start, end, 24):
        draw.line((x, y, min(x + 12, end), y), fill="#91ada9", width=4)


def floor(case, selected=None):
    image, draw = plate()
    label(draw, 48, 54, f"{selected}번 받침대" if selected else "점검등 받침대 배치도", 43)
    label(draw, 912, 54, "온실 안쪽", 32, MUTED, anchor="rm")
    draw.rectangle((128, 98, 832, 482), fill="#223c38", outline="#688982", width=3)
    for step in range(1, 8):
        x = 128 + step * 88
        y = 98 + step * 48
        draw.line((x, 98, x, 482), fill="#36554f", width=2)
        draw.line((128, y, 832, y), fill="#36554f", width=2)
    drain = 98 + case["drainY"] * 48
    dashed(draw, 128, 832, drain)
    label(draw, 910, drain, "배수선", 29, MUTED, anchor="rm")
    for stand, lamp in case["stands"].items():
        lamp_point = point(lamp)
        color = B if stand == selected else "#bfdbd6"
        dot(draw, lamp_point, 25, "#142523", color)
        label(draw, *lamp_point, stand, 32, color, anchor="mm")
    shadow = tips(case, case["stands"][selected]) if selected else None
    for rod, color in (("a", A), ("b", B)):
        base = point(case["rods"][rod])
        if shadow:
            tip = point(shadow[rod])
            draw.line((base, tip), fill="#0c1718", width=25)
            draw.line((base, tip), fill=color, width=8)
            dot(draw, tip, 10, color, "#101d1a")
        dot(draw, base, 23, "#142523", color)
        label(draw, *base, rod.upper(), 28, color, anchor="mm")
    label(draw, 912, 522, "출입구", 32, MUTED, anchor="rm")
    label(draw, 49, 522, "A봉", 30, A)
    label(draw, 145, 522, "B봉", 30, B)
    return image


def photo(case, shadow, *, first_only=False):
    image, draw = plate()
    label(draw, 47, 59, "23:48  사진 판독", 47)
    panel_width = 872 if first_only else 421
    draw.rounded_rectangle((44, 112, 44 + panel_width, 525), radius=18, fill="#203934")
    label(draw, 71, 160, "A봉", 42, A)
    center = 44 + panel_width // 2
    direction = -1 if footprint(case["rods"], shadow, case["drainY"])["aSide"] == "left" else 1
    tip = center + direction * round(panel_width * 0.28)
    draw.line((75, 327, 44 + panel_width - 31, 327), fill="#59766f", width=3)
    draw.line((center, 327, tip, 327), fill="#0c1718", width=23)
    draw.line((center, 327, tip, 327), fill=A, width=8)
    dot(draw, (tip, 327), 13, A)
    dot(draw, (center, 327), 22, "#142523", A)
    label(draw, 75, 474, "왼쪽", 35, MUTED)
    label(draw, 44 + panel_width - 31, 474, "오른쪽", 35, MUTED, anchor="rm")
    if first_only:
        return image

    draw.rounded_rectangle((495, 112, 916, 525), radius=18, fill="#203934")
    label(draw, 523, 160, "B봉", 42, B)
    dashed(draw, 523, 882, 394)
    base = (705, 275)
    tip_y = 394 if footprint(case["rods"], shadow, case["drainY"])["bReachesDrain"] else 334
    draw.line((base, (705, tip_y)), fill="#0c1718", width=23)
    draw.line((base, (705, tip_y)), fill=B, width=8)
    dot(draw, (705, tip_y), 13, B)
    dot(draw, base, 22, "#142523", B)
    label(draw, 879, 427, "배수선", 36, MUTED, anchor="rm")
    return image


def main():
    case = json.loads(CASE.read_text(encoding="utf-8"))
    for stand, lamp in case["stands"].items():
        floor(case, stand).save(ASSETS / f"greenhouse-shadow-stand-{stand}.webp", quality=88)
    shadows = [tips(case, lamp) for lamp in case["stands"].values()]
    expected = [shadow for shadow in shadows
                if footprint(case["rods"], shadow, case["drainY"]) == case["photo"]]
    if len(expected) != 1:
        raise ValueError("사진과 일치하는 등불 위치가 한 곳이어야 합니다.")
    floor(case).save(ASSETS / "greenhouse-shadow-floor.webp", quality=88)
    photo(case, expected[0]).save(ASSETS / "greenhouse-shadow-photo.webp", quality=88)
    photo(case, expected[0], first_only=True).save(ASSETS / "greenhouse-shadow-first.webp", quality=88)


if __name__ == "__main__":
    main()
