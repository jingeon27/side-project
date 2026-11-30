"""Draw the projection records from the same evidence used by the browser."""

import json
from itertools import combinations
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

WEB = Path(__file__).resolve().parent.parent / "apps/web"
ASSETS = WEB / "public/assets"
FONT = "/System/Library/Fonts/AppleSDGothicNeo.ttc"
PAPER = "#f6e9d0"
GOLD = "#ffd994"
INK = "#1c3237"
SLATE = "#15292f"
LINE = "#466168"


def label(draw, at, value, size, color=PAPER, anchor="la"):
    font = ImageFont.truetype(FONT, size, index=6)
    draw.text(at, str(value), fill=color, font=font, anchor=anchor)


def card(title):
    image = Image.new("RGB", (960, 640), SLATE)
    draw = ImageDraw.Draw(image)
    label(draw, (42, 36), title, 56)
    draw.line((43, 123, 917, 123), fill=LINE, width=3)
    return image, draw


def grid(draw, left, top, pitch, cells, board):
    for column, letter in enumerate(board["columns"]):
        label(draw, (left + column * pitch + pitch // 2, top - 21), letter, 36, anchor="mm")
    for row, number in enumerate(board["rows"]):
        y = top + row * pitch
        label(draw, (left - 25, y + pitch // 2), number, 36, anchor="mm")
        for column, letter in enumerate(board["columns"]):
            x = left + column * pitch
            cx, cy = x + pitch // 2, y + pitch // 2
            draw.rounded_rectangle((x, y, x + pitch - 4, y + pitch - 4), 7, fill="#29434a")
            if f"{letter}{number}" in cells:
                radius = pitch // 4
                draw.ellipse((cx - radius, cy - radius, cx + radius, cy + radius), fill=GOLD)


def record(board):
    image, draw = card("마지막 시험 영사")
    grid(draw, 412, 196, 100, board["screen"], board)
    label(draw, (62, 226), "밝았던 칸", 43)
    for index, point in enumerate(board["screen"]):
        label(draw, (65, 300 + index * 85), point, 65, GOLD)
    return image


def holder():
    image, draw = card("필름 두 장을 겹치는 끼우개")
    centers = (375, 545, 715)
    for index, holes in enumerate(((0, 1), (0, 2))):
        y = 215 + index * 130
        label(draw, (43, y), f"필름 {index + 1}", 41)
        draw.rounded_rectangle((322, y - 9, 823, y + 69), 12, fill=PAPER)
        for position, x in enumerate(centers):
            fill = GOLD if position in holes else "#b69972"
            draw.ellipse((x - 24, y + 4, x + 24, y + 52), fill=fill, outline=INK, width=3)
    draw.line((375, 416, 375, 466), fill=GOLD, width=8)
    draw.polygon(((375, 492), (354, 461), (396, 461)), fill=GOLD)
    label(draw, (450, 558), "두 장 모두 뚫린 칸만 빛이 지나감", 41, anchor="mm")
    return image


def films(board):
    image, draw = card("보관함의 필름 네 장")
    for index, (name, cells) in enumerate(board["films"].items()):
        left = 39 + index % 2 * 448
        top = 145 + index // 2 * 240
        draw.rounded_rectangle((left, top, left + 430, top + 223), 9, fill="#1d383e")
        label(draw, (left + 19, top + 80), f"{name}번", 53)
        grid(draw, left + 192, top + 44, 41, cells, board)
    return image


def example(board, pair, title):
    first, second = pair
    shared = set(board["films"][first]) & set(board["films"][second])
    image, draw = card(title)
    grid(draw, 133, 201, 71, board["screen"], board)
    grid(draw, 564, 201, 71, shared, board)
    label(draw, (146, 531), "영사 일지", 40)
    label(draw, (551, 531), f"{first}번 + {second}번 필름", 40, GOLD)
    return image


def main():
    board = json.loads((WEB / "src/last-projection/case.json").read_text(encoding="utf-8"))
    available = {f"{column}{row}" for column in board["columns"] for row in board["rows"]}
    assert len(board["screen"]) == 3 and set(board["screen"]) <= available
    assert all(len(set(holes)) == len(holes) == 5 and set(holes) <= available for holes in board["films"].values())
    matches = [
        pair for pair in combinations(board["films"], 2)
        if set(board["films"][pair[0]]) & set(board["films"][pair[1]]) == set(board["screen"])
    ]
    assert matches == [("1", "3")], f"Expected one matching pair, got {matches}"

    cards = {
        "log": record(board),
        "holder": holder(),
        "films": films(board),
        "sample": example(board, ("1", "2"), "점의 개수와 위치 비교"),
        "solution": example(board, matches[0], "같은 자리에 찍힌 세 점"),
    }
    for name, art in cards.items():
        art.save(ASSETS / f"last-projection-{name}.webp", format="WEBP", quality=91, method=6)
    print(f"Checked {len(list(combinations(board['films'], 2)))} pairs. Match: {matches[0]}")


if __name__ == "__main__":
    main()
