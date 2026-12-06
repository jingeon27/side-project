"""Build a Story Studio episode folder using the web card and an original storyboard."""

import argparse
import json
from html import escape
from pathlib import Path
import shutil
import subprocess
import tempfile

SHORTS = Path(__file__).resolve().parent
PROJECT = SHORTS.parent
WEB = PROJECT / 'apps/web'
CARDS = WEB / 'src/shared/episodes.json'


def read_json(path):
    return json.loads(path.read_text(encoding='utf8'))


def letter_content(insert):
    if not insert.get('typed'):
        return escape(insert['text'])
    words = insert['text'].split()
    return ' '.join(
        f'<span data-from="{insert.get("from", 0.12) + 0.04 + index * 0.044:.2f}">{escape(word)}</span>'
        for index, word in enumerate(words)
    )


def positioned(element):
    return f'--x:{float(element["x"]):g}%;--y:{float(element["y"]):g}%'


def expression_layers(shot, assets):
    panels = []
    for pose in shot.get('expressions', []):
        left, top, width, height = pose['face']
        if not (0 <= left < 1080 and 0 <= top < 1920 and 0 < width <= 1080 - left
                and 0 < height <= 1920 - top):
            raise ValueError('표정 영역은 1080 × 1920 화면 안에 있어야 합니다.')
        source = assets[pose['art']]
        mask = f'--face-position:{left}px {top}px;--face-size:{width}px {height}px'
        for start, end in pose['windows']:
            seconds = shot['seconds']
            stop = seconds if end is None else end
            if not (0 <= start < stop <= seconds and stop - start >= .12):
                raise ValueError('표정이 보이는 시간은 컷 안에 0.12초 이상 남겨 주세요.')
            frame = 1 / 30
            fade_in = ((start, start + frame, .5),) if start else ()
            fade_out = ((stop - frame, stop, .5),) if stop < seconds else ()
            opaque = (start + frame if fade_in else start, stop - frame if fade_out else None, 1)
            phases = (*fade_in, opaque, *fade_out)
            for low, high, opacity in phases:
                show = f' data-from="{low / seconds:.5f}"' if low else ''
                hide = '' if high is None else f' data-until="{high / seconds:.5f}"'
                panels.append(
                    f'<img class="picture expression" src="{escape(source)}" alt=""'
                    f'{show}{hide} style="{mask};opacity:{opacity}">'
                )
    return ''.join(panels)


def action_layers(shot, assets):
    steps = shot.get('actionFrames', [])
    times = [step['at'] for step in steps]
    if any(not .025 < at < 1 for at in times) or times != sorted(set(times)):
        raise ValueError('동작 전환은 컷 안에서 순서대로 지정하세요.')
    layers = []
    for step in steps:
        at = step['at']
        src = escape(assets[step['art']])
        if not step.get('cut'):
            layers.append(f'<img class="picture" src="{src}" alt="" data-from="{at - .025:.3f}" '
                          f'data-until="{at:g}" style="opacity:.45">')
        until = step.get('until')
        if until is not None and not at < until < 1:
            raise ValueError('동작 덧그림의 종료 시각은 컷 안에서 시작 뒤로 지정하세요.')
        hide = f' data-until="{until:g}"' if until is not None else ''
        layers.append(f'<img class="picture" src="{src}" alt="" data-from="{at:g}"{hide}>')
    return ''.join(layers)


def answer_sheet(prop):
    def render_column(label, rows):
        entries = []
        for number, mark, state in rows:
            if state not in ('plain', 'check', 'misplaced', 'empty'):
                raise ValueError('지원하는 답안 칸 강조를 선택하세요.')
            entries.append(f'<li class="answer-row {state}"><b>{int(number)}번</b>'
                           f'<span>{escape(mark)}</span></li>')
        return f'<div><h2>{label}</h2><ul>{"".join(entries)}</ul></div>'

    return (f'<aside class="answer-panel" style="{positioned(prop)}" data-from="{float(prop.get("at", 0)):g}"'
            f' data-until="{float(prop.get("until", 1)):g}">'
            f'{render_column("문제지", prop["questions"])}{render_column("답안지", prop["answers"])}'
            '</aside>')


def paper_transform(corners, width=640, height=520):
    """Map the four clockwise corners of the drawing to board percentages."""
    points = [(x * 10.8, y * 19.2) for x, y in corners]
    if len(points) != 4 or any(not (0 <= x <= 1080 and 0 <= y <= 1920) for x, y in points):
        raise ValueError('지도는 화면 안의 네 모서리를 왼쪽 위부터 시계방향으로 지정하세요.')
    edges = [(end[0] - start[0], end[1] - start[1]) for start, end in zip(points, points[1:] + points[:1])]
    if any(x * next_y - y * next_x <= 0 for (x, y), (next_x, next_y) in zip(edges, edges[1:] + edges[:1])):
        raise ValueError('지도 모서리는 겹치지 않게 시계방향으로 지정하세요.')
    (x0, y0), (x1, y1), (x2, y2), (x3, y3) = points
    dx1, dx2, dx3 = x1 - x2, x3 - x2, x0 - x1 + x2 - x3
    dy1, dy2, dy3 = y1 - y2, y3 - y2, y0 - y1 + y2 - y3
    determinant = dx1 * dy2 - dx2 * dy1
    g = (dx3 * dy2 - dx2 * dy3) / determinant
    h = (dx1 * dy3 - dx3 * dy1) / determinant
    matrix = ((x1 - x0 + g * x1) / width, (y1 - y0 + g * y1) / width, 0, g / width,
              (x3 - x0 + h * x3) / height, (y3 - y0 + h * y3) / height, 0, h / height,
              0, 0, 1, 0, x0, y0, 0, 1)
    return 'matrix3d(' + ','.join(f'{value:.12f}' for value in matrix) + ')'


def night_market_map(prop):
    trail = 'M122 340 L122 148 H507'
    direction = (
        '<path class="market-shuttle" d="M122 340 L295 323 L484 295 L507 148"/>'
        f'<path class="market-walk" d="{trail}"/>'
    )
    paper = '' if prop.get('inkOnly') else '<rect class="market-paper" width="640" height="520"/>'
    frames = []
    for view in prop['frames']:
        mode = view['mode']
        if mode not in ('color', 'color-dashed', 'gray', 'dashed'):
            raise ValueError('지도의 색상 또는 선 모양을 지정하세요.')
        start, end = view.get('at', 0), view.get('until', 1)
        if not 0 <= start < end <= 1:
            raise ValueError('지도가 보이는 시간을 컷 안에 지정하세요.')
        points = view.get('corners', prop['corners'])
        style = 'transform:' + paper_transform(points)
        if foreground_key := view.get('foreground'):
            foreground = prop['foregrounds'][foreground_key]
            if len(foreground) < 3:
                raise ValueError('지도 앞의 소품 윤곽을 세 점 이상 지정하세요.')
            contour = ' L'.join(f'{float(x):g} {float(y):g}' for x, y in foreground)
            style += f";clip-path:path(evenodd,'M0 0H640V520H0Z M{contour} Z')"
        progress = float(view.get('trace', 0))
        if not 0 <= progress <= 1 or (progress and mode != 'dashed'):
            raise ValueError('걷는 길을 따라가는 표시는 점선 지도에서만 보여 주세요.')
        track = (f'<path class="market-trace" d="{trail}" pathLength="1" '
                 f'stroke-dasharray="{progress:g} 1"/>') if progress else ''
        destination = ' market-arrived' if progress == 1 else ''
        reveal = f' data-from="{start:g}"' if start else ''
        hide = f' data-until="{end:g}"' if end < 1 else ''
        frames.append(f'<svg class="night-market-map {mode}" role="img" aria-label="야시장 가는 길"'
                      f'{reveal}{hide} style="{escape(style)}" viewBox="0 0 640 520">{paper}'
                      '<text class="market-title" x="36" y="67">야시장 가는 길</text>'
                      '<path class="market-blocks" d="M36 133H578 M42 194H594 M72 298H608 M325 133V366 M435 133V358"/>'
                      f'{track}{direction}'
                      '<circle class="market-stop" cx="122" cy="340" r="13"/>'
                      f'<circle class="market-stop{destination}" cx="507" cy="148" r="13"/>'
                      '<text x="96" y="389">역</text><text x="530" y="156">야시장</text>'
                      '<path class="market-walk" d="M39 103H119"/><text x="138" y="113">걷는 길</text>'
                      '<path class="market-shuttle" d="M353 103H433"/><text x="452" y="113">셔틀 길</text>'
                      '</svg>')
    return ''.join(frames)



def lettered_prop(prop):
    kind = prop['kind']
    width, height = {'word-card': (640, 380), 'phone-note': (270, 540),
                     'paper-note': (800, 300)}[kind]
    ink = ' marker' if prop.get('markerInk') else ''
    views = []
    for frame in prop['frames']:
        start, end = frame.get('at', 0), frame.get('until', 1)
        coverage = frame.get('inkCoverage', 1)
        if not (0 <= start < end <= 1 and 0 < coverage <= 1):
            raise ValueError('소품의 글자가 보이는 시간과 범위를 확인하세요.')
        clip = f' style="clip-path:inset(0 {(1 - coverage) * 100:g}% 0 0)"' if coverage < 1 else ''
        label = f'<small>{escape(prop["label"])}</small>' if kind in ('phone-note', 'paper-note') else ''
        text = label + f'<strong{clip}>{escape(prop["value"])}</strong>'
        reveal = f' data-from="{start:g}"' if start else ''
        hide = f' data-until="{end:g}"' if end < 1 else ''
        matrix = paper_transform(frame['corners'], width, height)
        views.append(f'<div class="lettered-prop {kind}{ink}"{reveal}{hide} '
                     f'style="width:{width}px;height:{height}px;transform:{matrix}">{text}</div>')
    return ''.join(views)


def voice_note(prop):
    width, height = 270, 540
    bars = (21, 37, 54, 32, 65, 81, 43, 70, 51, 27, 46, 24)
    waveform = ''.join(f'<i style="--level:{value}px"></i>' for value in bars)
    labels = {'recording': '녹음 중', 'sent': '음성 메시지 보냄',
              'playing': '음성 메시지', 'reply': '답장 보냄'}
    views = []
    for item in prop['frames']:
        start, end = item['at'], item['until']
        if not 0 <= start < end <= 1:
            raise ValueError('음성 메시지 화면이 보이는 시간을 컷 안에 지정하세요.')
        state = item['state']
        if state not in labels:
            raise ValueError('음성 메시지 상태를 지정하세요.')
        transform = paper_transform(item['corners'], width, height)
        views.append(f'<div class="lettered-prop voice-note {escape(state)}" '
                     f'data-from="{start:g}" data-until="{end:g}" '
                     f'style="width:{width}px;height:{height}px;transform:{transform}">'
                     f'<small>{labels[state]}</small><div aria-hidden="true">{waveform}</div></div>')
    return ''.join(views)


def illustrated_prop(prop):
    if prop['kind'] == 'voice-note':
        return voice_note(prop)
    if prop['kind'] in ('word-card', 'phone-note', 'paper-note'):
        return lettered_prop(prop)
    if prop['kind'] == 'night-market-map':
        return night_market_map(prop)
    if prop['kind'] == 'answer-sheet':
        return answer_sheet(prop)
    if prop['kind'] == 'turning-guide':
        return (f'<div class="guide-front" style="{positioned(prop)}" data-until="0.22">'
                f'<strong>{escape(prop["heading"])}</strong><p>{escape(prop["detail"])}</p></div>'
                f'<span class="guide-label guide-exit" data-from="0.43">{escape(prop["exit"])}</span>'
                f'<span class="guide-label guide-entrance" data-from="0.43">{escape(prop["entrance"])}</span>'
                f'<span class="guide-label guide-landmark" data-from="0.43">{escape(prop["landmark"])}</span>')
    if prop['kind'] == 'saving-map':
        frames = [(0, 34, 38), (.34, 38, 39), (.38, 43, 41), (.42, 48, 42),
                  (.46, 53, 43), (.50, 58, 43), (.54, 63, 42), (.58, 67, 42)]
        pins = []
        for index, (time, x, y) in enumerate(frames):
            begin = f' data-from="{time:g}"' if time else ''
            end = f' data-until="{frames[index + 1][0]:g}"' if index < len(frames) - 1 else ''
            pins.append(f'<i class="map-pin"{begin}{end} style="--x:{x}%;--y:{y}%"></i>')
        return (f'<div class="map-stops"><span>{escape(prop["start"])}</span>'
                f'<span>{escape(prop["finish"])}</span></div>{ "".join(pins) }'
                f'<strong class="map-saved" data-from="0.66">{escape(prop["notice"])}</strong>')
    if prop['kind'] == 'microphone':
        panels = []
        for view in prop['frames']:
            label = f'<small>{escape(view["label"])}</small>' if 'label' in view else ''
            start = f' data-from="{float(view["at"]):g}"' if 'at' in view else ''
            end = f' data-until="{float(view["until"]):g}"' if 'until' in view else ''
            state = escape(view.get('state', ''))
            panels.append(f'<div class="mic-view {state}"{start}{end}>{label}'
                          f'<strong>{escape(view["value"])}</strong></div>')
        if meters := prop.get('meters'):
            fills = ''.join(f'<b data-from="{float(peak["at"]):g}" data-until="{float(peak["until"]):g}"'
                            f' style="--level:{float(peak["strength"]):g}%"></b>' for peak in meters)
            panels.append(f'<div class="mic-meter" aria-hidden="true">{fills}</div>')
        start = f' data-from="{float(prop["at"]):g}"' if 'at' in prop else ''
        end = f' data-until="{float(prop["until"]):g}"' if 'until' in prop else ''
        return (f'<div class="mic-panel"{start}{end} style="{positioned(prop)};--width:{float(prop["width"]):g}%">'
                f'{ "".join(panels) }</div>')
    raise ValueError(f'지원하는 소품 움직임을 선택하세요. {prop["kind"]}')


def board(shot, artwork, card_data, intro, clip, comic=False, expression_art=None):
    title = card_data['title']
    focus_x, focus_y = shot.get('focus', (.5, .5))
    appearance = f' style="--focus-x:{focus_x * 100:.1f}%;--focus-y:{focus_y * 100:.1f}%"'
    transparent = ' data-transparent' if clip else ''
    if (background := shot.get('expressionBackground')) and expression_art:
        source = escape(expression_art[background['art']])
        picture = (f'<img class="picture expression-background" src="{source}" '
                   f'style="--panel-bottom:{background["bottom"]}px" alt="">') if clip else (
                       f'<img class="picture" src="{source}" alt="">'
                   )
    else:
        picture = '' if clip else f'<img class="picture" src="{escape(artwork)}" alt="">'
    expressions = expression_layers(shot, expression_art) if expression_art else ''
    action = action_layers(shot, expression_art) if expression_art else ''
    opening = ''
    if intro:
        heading = 'intro multiline' if '\n' in intro else 'intro'
        if shot.get('introOnDark'):
            heading += ' on-dark'
        hide_title = f' data-until="{float(shot["titleUntil"])}"' if 'titleUntil' in shot else ''
        opening = (f'<div class="series">덕담집 <span>창작 상황극</span></div>'
                   f'<h1 class="{heading}"{hide_title}>{escape(intro)}</h1>')
    detail = ''
    if insert := shot.get('insert'):
        reveal = f' data-from="{float(insert["from"])}"' if 'from' in insert else ''
        end = insert.get('until', shot.get('endcard'))
        hide = f' data-until="{float(end)}"' if end is not None else ''
        label = f'<span class="insert-label">{escape(insert["label"])}</span>' if 'label' in insert else ''
        detail = f'<div class="insert {escape(insert["kind"])}"{reveal}{hide}>{label}{letter_content(insert)}</div>'
    context = f'<div class="time-label">{escape(shot["timeLabel"])}</div>' if 'timeLabel' in shot else ''
    prop = illustrated_prop(shot['prop']) if 'prop' in shot else ''
    labels = ''.join(
        f'<div class="comic-label {escape(label["kind"])}" style="{positioned(label)}">'
        f'{escape(label["text"])}</div>' for label in shot.get('labels', [])
    )
    dialogue = ''
    if balloon := shot.get('balloon'):
        start = balloon.get('from', shot.get('voiceLead', .12) / shot['seconds'])
        after = balloon.get('until', shot.get('endcard'))
        parts = balloon.get('beats', [{'text': shot['caption'], 'from': start, 'until': after}])
        width = f';--dialogue-max:{int(balloon["width"])}px' if 'width' in balloon else ''
        timing = '.5f' if 'from' in balloon or 'beats' in balloon else '.4f'
        for part in parts:
            end = f' data-until="{float(part["until"]):g}"' if part['until'] is not None else ''
            dialogue += (f'<div class="comic-dialogue {escape(balloon.get("tail", "down"))}" '
                         f'data-from="{part["from"]:{timing}}"{end} '
                         f'style="{positioned(balloon)}{width}">{escape(part["text"])}</div>')
    card = ''
    if 'endcard' in shot:
        if shot.get('compactEndcard'):
            position = f' style="--action-top:{float(shot["actionTop"]):g}%"' if 'actionTop' in shot else ''
            size = " large" if shot.get("largeEndcard") else ""
            card = (f'<aside class="comic-action{size}" data-from="{float(shot["endcard"])}"{position}>'
                    '<strong>오늘의 덕</strong>'
                    f'<div>{escape(card_data["action"])}</div><small>프로필에서 회차 카드 열기</small></aside>')
        else:
            destination = (f'<span>{escape(shot["endcardLabel"])}</span>' if 'endcardLabel' in shot else
                           f'〈{escape(title)}〉 <span>프로필에서 열기</span>')
            card = (f'<aside class="card-link" data-from="{float(shot["endcard"])}">'
                    '<img class="card-image" src="assets/web-card.png" alt="">'
                    f'<div class="card-destination">{destination}</div></aside>')
    layout = ' comic' if comic else ''
    return f'''<section class="shot{layout}" data-shot{transparent}{appearance}>
{picture}{action}{expressions}<div class="shade"></div>
{opening}{context}{labels}{detail}{prop}{dialogue}{card}
</section>'''


def copy_audio(slug, name, assets):
    filename = Path(name)
    if filename.name != name or filename.suffix != '.flac':
        raise ValueError('오디오는 회차의 audio 폴더에 있는 FLAC 파일명으로 지정하세요.')
    shutil.copyfile(SHORTS / 'audio' / slug / filename, assets / filename)
    return f'assets/{filename}'


def prepare(slug, site_url, output, motion_dir=None):
    cards = {card['slug']: card for card in read_json(CARDS)}
    stories = read_json(SHORTS / 'storylines.json')
    if slug not in stories or slug not in cards:
        raise ValueError('웹 카드와 대본이 모두 있는 회차를 선택하세요.')
    card = cards[slug]
    story = stories[slug]
    motion_clips = {}
    if motion_dir is not None:
        motion_clips = {
            index: motion_dir / f'{index + 1:02}.mp4'
            for index, shot in enumerate(story['shots']) if 'motion' in shot
        }
        if not motion_clips:
            raise ValueError('움직임 지시가 있는 회차를 선택하세요.')
        for clip in motion_clips.values():
            if not clip.is_file() or clip.stat().st_size == 0:
                raise FileNotFoundError(f'먼저 이 컷을 생성하세요. {clip}')
    if output.exists():
        raise FileExistsError(f'이미 준비한 회차 폴더입니다. 새 경로를 선택하세요. {output}')

    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='deokdam-', dir=output.parent) as temporary:
        folder = Path(temporary) / slug
        folder.mkdir()
        assets = folder / 'assets'
        assets.mkdir()
        subprocess.run(['node', str(WEB / 'scripts/capture-card.ts'), slug, site_url, str(assets / 'web-card.png')],
                       cwd=WEB, check=True)
        panels = []
        shots = []
        copied_art = set()
        for index, shot in enumerate(story['shots']):
            art_ids = [
                shot['art'], *(pose['art'] for pose in shot.get('expressions', [])),
                *(step['art'] for step in shot.get('actionFrames', [])),
            ]
            background = shot.get('expressionBackground')
            if background:
                if not 0 < background['bottom'] < 1920:
                    raise ValueError('상단 패널의 끝 위치는 화면 안이어야 합니다.')
                art_ids.append(background['art'])
            art_paths = {art_id: f'{slug}-{art_id}.webp' for art_id in art_ids}
            for artwork in art_paths.values():
                if artwork not in copied_art:
                    shutil.copyfile(SHORTS / 'art' / artwork, assets / artwork)
                    copied_art.add(artwork)
            if shot.get('expressions') and index in motion_clips and not background:
                raise ValueError('움직임 위에 겹치는 표정 원화는 상단 패널의 끝 위치가 필요합니다.')
            clip = None
            if index in motion_clips:
                filename = f'motion-{index + 1:02}.mp4'
                shutil.copyfile(motion_clips[index], assets / filename)
                clip = {'file': 'assets/' + filename, 'box': [0, 0, 1080, 1920], 'fit': 'cover',
                        'layer': 'background', 'focus': shot.get('focus', [.5, .5])}
                if 'trimEnd' in shot['motion']:
                    clip['trimEnd'] = shot['motion']['trimEnd']
            intro = story.get('intro', story['cover']) if index == 0 else None
            art_sources = {art_id: f'assets/{filename}' for art_id, filename in art_paths.items()}
            panels.append(board(shot, art_sources[shot['art']], card, intro, clip,
                                story.get('layout') == 'comic', art_sources))
            fields = ('seconds', 'voice', 'caption', 'visual', 'speaker', 'voiceTake', 'voiceLead', 'camera')
            planned = {**{key: shot[key] for key in fields if key in shot}, 'head': shot['heading']}
            if 'recording' in shot:
                planned['recording'] = copy_audio(slug, shot['recording'], assets)
            if 'effects' in shot:
                planned['effects'] = [
                    {'file': copy_audio(slug, effect['file'], assets), 'at': effect['at']}
                    for effect in shot['effects']
                ]
            if 'balloon' in shot:
                planned['burnCaption'] = False
            if clip:
                planned['media'] = clip
            shots.append(planned)
        shutil.copyfile(SHORTS / 'boards.css', assets / 'boards.css')
        markup = ('<!doctype html><html lang="ko"><meta charset="utf-8">'
                  f'<link rel="stylesheet" href="assets/boards.css"><body data-episode="{escape(slug)}">'
                  + '\n'.join(panels) + '</body></html>')
        (folder / 'boards.html').write_text(markup, encoding='utf8')
        episode = {
            'kind': 'original', 'slug': slug, 'title': card['title'], 'cardPath': '/cards/' + slug,
            'series': '덕담집', 'theme': story.get('theme', 'cobalt'), 'tonic': story['tonic'],
            'cover': story['cover'], 'description': card['hook'] + '\n\n덕담집 창작 상황극이에요. '
            + '오늘의 덕은 ‘' + card['action'] + '’예요. 채널 프로필에서 〈' + card['title'] + '〉 카드를 열어보세요.',
            'comment': '〈' + card['title'] + '〉 카드는 채널 프로필에서 열 수 있어요.',
            'credits': story.get('credits', '덕담집 창작 시나리오, ImageGen 삽화, VoxCPM2 한국어 가상 화자, Story Studio 반주.'
            + (' 원화 영상화 Story Studio와 Wan2.2.' if motion_clips else '')),
            'sources': [], 'tags': ['덕담집', '오늘의덕', {'job': '취업준비', 'parent': '자녀응원', 'admission': '대입준비'}[card['topic']]],
            'shots': shots,
            'music': story['music'],
        }
        for field in ('durationSeconds', 'narrator'):
            if field in story:
                episode[field] = story[field]
        (folder / 'episode.json').write_text(json.dumps(episode, ensure_ascii=False, indent=2) + '\n', encoding='utf8')
        # Only move the complete input folder into place.
        folder.rename(output)
    return output


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('slug')
    parser.add_argument('--site', default='http://127.0.0.1:3460')
    parser.add_argument('--output', type=Path)
    parser.add_argument('--motion-dir', type=Path, help='animate.py로 만든 회차별 MP4 폴더')
    args = parser.parse_args()
    print(prepare(args.slug, args.site, args.output or PROJECT / '.data/shorts/inputs' / args.slug,
                  args.motion_dir))


if __name__ == '__main__':
    main()
