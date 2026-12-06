"""Draw the scale records and every observed tilt from the web case data."""

import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

PROJECT = Path(__file__).resolve().parent.parent
ASSETS = PROJECT / "apps/web/public/assets"
CASE = PROJECT / "apps/web/src/workshop-scale/case.json"
FONT = "/System/Library/Fonts/AppleSDGothicNeo.ttc"
INK = "#f9ecda"
MUTED = "#bfc6d0"
GOLD = "#f7be76"
PALE = "#a7cddd"
TILT = {"level": 0, "box": -1, "reference": 1}
NAMES = {"level": "수평", "box": "상자 쪽이 내려감", "reference": "기준추 쪽이 내려감"}
PHASES = {"first": "처음 위치", "moved": "한 칸 뒤"}


def text(draw, xy, value, size, fill=INK, anchor="lm"):
    font = ImageFont.truetype(FONT, size, index=6)
    draw.text(xy, value, font=font, fill=fill, anchor=anchor)


def plate(title):
    image = Image.new("RGB", (960, 570), "#171f2a")
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((12, 12, 948, 558), radius=24, outline="#505966", width=3)
    text(draw, (48, 61), title, 48)
    return image, draw


def tilt(case, record, phase):
    shift = 0 if phase == "first" else case["shift"]
    box = case["records"][record]
    reference = case["reference"]
    box_moment = box["grams"] * (box["slot"] - shift)
    reference_moment = reference["grams"] * (reference["slot"] - shift)
    if box_moment == reference_moment:
        return "level"
    return "box" if box_moment > reference_moment else "reference"


def beam_panel(draw, bounds, phase, result):
    left, top, right, bottom = bounds
    middle = (left + right) // 2
    draw.rounded_rectangle(bounds, radius=18, fill="#26313d")
    text(draw, (middle, top + 49), PHASES[phase], 37, INK, "mm")
    width = (right - left) // 2 - 43
    y = top + 196
    angle = 37 * TILT[result]
    draw.line((middle - width, y, middle + width, y), fill="#748392", width=2)
    draw.polygon(((middle, y - 1), (middle - 38, y + 84), (middle + 38, y + 84)), fill="#5d6b75")
    draw.line((middle - width, y - angle, middle + width, y + angle), fill=GOLD, width=14)
    draw.ellipse((middle - 9, y - 9, middle + 9, y + 9), fill="#1a232e", outline=GOLD, width=3)
    text(draw, (left + 28, top + 104), "상자", 31, GOLD)
    text(draw, (right - 28, top + 104), "기준추", 31, PALE, "rm")
    text(draw, (middle, bottom - 66), NAMES[result], 39, INK, "mm")


def pictures(title, states, *, first_only=False):
    image, draw = plate(title)
    if first_only:
        beam_panel(draw, (48, 119, 912, 518), "first", states["first"])
        return image
    beam_panel(draw, (48, 119, 462, 518), "first", states["first"])
    beam_panel(draw, (498, 119, 912, 518), "moved", states["moved"])
    return image


def notes(case):
    image, draw = plate("섞인 작업 메모")
    for x, heading in ((55, "메모"), (327, "상자 무게"), (640, "처음 위치")):
        text(draw, (x, 146), heading, 35, MUTED)
    for index, (key, record) in enumerate(case["records"].items()):
        y = 219 + index * 69
        draw.line((52, y - 36, 904, y - 36), fill="#475364", width=2)
        text(draw, (55, y), key + "번", 44, GOLD)
        text(draw, (327, y), str(record["grams"]) + "g", 44)
        text(draw, (640, y), str(record["slot"]) + "칸", 44)
    ref = case["reference"]
    text(draw, (55, 519), f"기준추 {ref['grams']}g은 처음에 {ref['slot']}칸", 33, PALE)
    return image


def main():
    case = json.loads(CASE.read_text(encoding="utf-8"))
    trials = {
        record: {phase: tilt(case, record, phase) for phase in PHASES}
        for record in case["records"]
    }
    correct = [record for record, states in trials.items() if states == case["observed"]]
    if len(correct) != 1:
        raise ValueError("두 사진을 함께 만족하는 메모가 하나여야 합니다.")
    cards = {
        "first": pictures("첫 사진 판독", case["observed"], first_only=True),
        "photos": pictures("저울 사진 판독", case["observed"]),
        "notes": notes(case),
        "trial-1-first": pictures("1번 메모로 시험", trials["1"], first_only=True),
        "trial-1": pictures("1번 메모로 시험", trials["1"]),
        "solution": pictures(f"{correct[0]}번 메모로 시험", trials[correct[0]]),
    }
    for name, image in cards.items():
        image.save(ASSETS / f"workshop-scale-{name}.webp", quality=88)


if __name__ == "__main__":
    main()
