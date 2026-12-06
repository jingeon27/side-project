from html.parser import HTMLParser
import unittest

from prepare import action_layers, board, expression_layers, illustrated_prop, paper_transform


class ExpressionFrames(HTMLParser):
    def __init__(self, markup):
        super().__init__()
        self.layers = []
        self.feed(markup)

    def handle_starttag(self, tag, attributes):
        if tag == 'img':
            self.layers.append(dict(attributes))

    def visible(self, at):
        return [
            layer['src'] for layer in self.layers
            if float(layer.get('data-from', 0)) <= at < float(layer.get('data-until', 1))
        ]


class ExpressionLayersTest(unittest.TestCase):
    def test_pose_at_first_frame_fades_out_at_its_end(self):
        face = [32, 64, 180, 240]
        shot = {
            'seconds': 2,
            'expressions': [
                {'art': 'rest', 'face': face, 'windows': [[0, None]]},
                {'art': 'speech', 'face': face, 'windows': [[0, .6]]},
                {'art': 'release', 'face': face, 'windows': [[.9, None]]},
            ],
        }
        assets = {pose: f'{pose}.webp' for pose in ('rest', 'speech', 'release')}
        frames = ExpressionFrames(expression_layers(shot, assets))
        self.assertEqual(frames.visible(0), ['rest.webp', 'speech.webp'])
        self.assertTrue(frames.layers[1]['style'].endswith('opacity:1'))
        self.assertTrue(frames.layers[2]['style'].endswith('opacity:0.5'))
        self.assertEqual(frames.visible(.3), ['rest.webp'])
        self.assertEqual(frames.visible(.5), ['rest.webp', 'release.webp'])


class ActionLayersTest(unittest.TestCase):
    def test_action_frames_transition_then_remain_in_order(self):
        shot = {'actionFrames': [{'art': 'flip', 'at': .25}, {'art': 'map', 'at': .4}]}
        frames = ExpressionFrames(action_layers(shot, {'flip': 'flip.webp', 'map': 'map.webp'}))
        self.assertEqual(frames.visible(.2), [])
        self.assertEqual(frames.visible(.25), ['flip.webp'])
        self.assertEqual(frames.visible(.4), ['flip.webp', 'map.webp'])
        self.assertEqual(frames.visible(.9), ['flip.webp', 'map.webp'])

    def test_temporary_overlay_gives_way_to_the_underlying_motion(self):
        shot = {'actionFrames': [{'art': 'hand', 'at': .2, 'until': .38, 'cut': True}]}
        frames = ExpressionFrames(action_layers(shot, {'hand': 'hand.webp'}))
        self.assertEqual(frames.visible(.21), ['hand.webp'])
        self.assertEqual(frames.visible(.38), [])
        shot['actionFrames'][0]['until'] = .19
        with self.assertRaisesRegex(ValueError, '종료 시각'):
            action_layers(shot, {'hand': 'hand.webp'})

    def test_reversed_action_frames_are_rejected(self):
        shot = {'actionFrames': [{'art': 'map', 'at': .4}, {'art': 'flip', 'at': .25}]}
        with self.assertRaises(ValueError):
            action_layers(shot, {})


class AnswerComparisonTest(unittest.TestCase):
    def test_answer_numbers_are_independent_and_blank_remains_visible(self):
        panel = illustrated_prop({
            'kind': 'answer-sheet', 'x': 50, 'y': 65, 'at': .12, 'until': .82,
            'questions': [[20, '④', 'plain']],
            'answers': [[19, '④', 'misplaced'], [20, '', 'empty']],
        })
        self.assertIn('data-from="0.12" data-until="0.82"', panel)
        self.assertIn('<h2>문제지</h2><ul><li class="answer-row plain"><b>20번</b><span>④', panel)
        self.assertIn('<h2>답안지</h2><ul><li class="answer-row misplaced"><b>19번</b><span>④', panel)
        self.assertIn('<li class="answer-row empty"><b>20번</b><span></span>', panel)


class NightMarketMapTest(unittest.TestCase):
    def test_perspective_fits_each_paper_corner(self):
        corners = [[15, 35], [74, 29], [87, 77], [9, 70]]
        matrix = paper_transform(corners)
        a, d, _, g, b, e, _, h, _, _, _, _, c, f, _, _ = map(float, matrix[9:-1].split(','))
        for (x, y), (left, top) in zip(((0, 0), (640, 0), (640, 520), (0, 520)), corners):
            w = 1 + g * x + h * y
            self.assertAlmostEqual((a * x + b * y + c) / w, left * 10.8, places=2)
            self.assertAlmostEqual((d * x + e * y + f) / w, top * 19.2, places=2)
        with self.assertRaisesRegex(ValueError, '겹치지'):
            paper_transform([corners[0], corners[2], corners[1], corners[3]])

    def test_gray_and_dashed_editions_share_route_geometry_and_labels(self):
        map_prop = {
            'kind': 'night-market-map', 'corners': [[17, 35], [83, 35], [83, 68], [17, 68]],
            'frames': [{'mode': 'gray', 'until': .4}, {'mode': 'dashed', 'at': .4, 'trace': .6}],
        }
        rendered = illustrated_prop(map_prop)
        self.assertIn('night-market-map gray', rendered)
        self.assertIn('night-market-map dashed', rendered)
        self.assertEqual(rendered.count('class="market-walk" d="M122 340 L122 148 H507"'), 2)
        self.assertEqual(rendered.count('>야시장</text>'), 2)
        self.assertIn('stroke-dasharray="0.6 1"', rendered)
        self.assertNotIn('data-from="0"', rendered)
        self.assertNotIn('data-until="1"', rendered)
        self.assertEqual(rendered.count('data-until="0.4"'), 1)
        self.assertEqual(rendered.count('data-from="0.4"'), 1)
        map_prop['frames'][1]['mode'] = 'gray'
        with self.assertRaisesRegex(ValueError, '점선'):
            illustrated_prop(map_prop)

    def test_ink_only_map_can_leave_the_hand_in_front(self):
        markup = illustrated_prop({
            'kind': 'night-market-map', 'corners': [[10, 20], [90, 20], [90, 80], [10, 80]],
            'inkOnly': True, 'foregrounds': {'hand': [[100, 300], [160, 400], [90, 500]]},
            'frames': [{'mode': 'dashed', 'foreground': 'hand'}],
        })
        self.assertNotIn('class="market-paper"', markup)
        self.assertIn('M0 0H640V520H0Z M100 300 L160 400 L90 500 Z', markup)


class PhonePanelTest(unittest.TestCase):
    def test_voice_note_transitions_keep_the_phone_position_and_sound_state(self):
        corners = [[25, 31], [75, 32], [74, 72], [26, 71]]
        state = {'kind': 'voice-note', 'frames': [
            {'state': 'recording', 'corners': corners, 'at': .08, 'until': .42},
            {'state': 'sent', 'corners': corners, 'at': .42, 'until': .85},
        ]}
        markup = illustrated_prop(state)
        self.assertIn('voice-note recording" data-from="0.08" data-until="0.42"', markup)
        self.assertIn('voice-note sent" data-from="0.42" data-until="0.85"', markup)
        self.assertIn('<small>음성 메시지 보냄</small>', markup)
        self.assertEqual(markup.count(paper_transform(corners, 270, 540)), 2)
        state['frames'][0]['until'] = .03
        with self.assertRaisesRegex(ValueError, '컷 안에 지정'):
            illustrated_prop(state)

    def test_the_panel_background_follows_its_own_timing(self):
        markup = illustrated_prop({
            'kind': 'microphone', 'x': 50, 'y': 68, 'width': 60, 'at': .08, 'until': .37,
            'frames': [{'label': '오늘의 운세', 'value': '다른 사람 눈에는 어떻게 보일까요?'}],
        })
        self.assertIn('class="mic-panel" data-from="0.08" data-until="0.37"', markup)


class LetteredPropTest(unittest.TestCase):
    def test_card_pose_changes_use_the_same_word_without_empty_boundary_frames(self):
        corners = [[16, 53], [82, 56], [81, 76], [15, 74]]
        other = [[19, 57], [73, 55], [83, 69], [22, 76]]
        markup = illustrated_prop({
            'kind': 'word-card', 'value': 'BORROW',
            'frames': [{'corners': corners, 'until': .4}, {'corners': other, 'at': .4}],
        })
        self.assertEqual(markup.count('<strong>BORROW</strong>'), 2)
        self.assertIn('data-until="0.4"', markup)
        self.assertIn('data-from="0.4"', markup)
        self.assertNotIn('data-from="0"', markup)
        self.assertNotIn('data-until="1"', markup)
        self.assertIn(paper_transform(other, 640, 380), markup)

    def test_phone_title_and_destination_are_text_inside_the_screen(self):
        markup = illustrated_prop({
            'kind': 'phone-note', 'label': '오늘의 운세', 'value': '순서를 바꿔 보는 날',
            'frames': [{'corners': [[22, 48], [78, 48], [78, 72], [22, 72]], 'at': .14, 'until': .58}],
        })
        self.assertIn('class="lettered-prop phone-note" data-from="0.14" data-until="0.58"', markup)
        self.assertIn('<small>오늘의 운세</small><strong>순서를 바꿔 보는 날</strong>', markup)


    def test_a_handwritten_label_can_appear_in_order_as_the_marker_moves(self):
        corners = [[14, 38], [80, 37], [82, 66], [13, 64]]
        markup = illustrated_prop({
            'kind': 'word-card', 'value': '안내', 'markerInk': True,
            'frames': [{'corners': corners, 'inkCoverage': .5, 'at': .34, 'until': .62},
                       {'corners': corners, 'at': .62}],
        })
        self.assertIn('lettered-prop word-card marker', markup)
        self.assertIn('data-from="0.34" data-until="0.62"', markup)
        self.assertIn('<strong style="clip-path:inset(0 50% 0 0)">안내</strong>', markup)
        self.assertEqual(markup.count('>안내</strong>'), 2)


class NewspaperLetteringTest(unittest.TestCase):
    def test_printed_column_keeps_both_lines_at_the_paper_angle(self):
        markup = illustrated_prop({
            'kind': 'paper-note',
            'label': '오늘의 운세',
            'value': '귀를 기울이는 날',
            'frames': [{'corners': [[14, 46], [94, 39], [99, 54], [19, 61]]}],
        })
        self.assertIn('lettered-prop paper-note', markup)
        self.assertIn('width:800px;height:300px;transform:matrix3d(', markup)
        self.assertIn('<small>오늘의 운세</small><strong>귀를 기울이는 날</strong>', markup)


class DialogueBeatsTest(unittest.TestCase):
    def test_two_phrases_use_the_recording_windows_and_preserve_the_speaker_tail(self):
        shot = {
            'seconds': 5,
            'voiceLead': .45,
            'caption': '아직 멀쩡해. 뭐에 부딪힌 거지?',
            'balloon': {
                'x': 38, 'y': 19, 'tail': 'right', 'width': 400,
                'beats': [
                    {'text': '아직 멀쩡해.', 'from': .146, 'until': .358},
                    {'text': '뭐에 부딪힌 거지?', 'from': .358, 'until': .58},
                ],
            },
        }
        still = board(shot, 'still.webp', {'title': '첫 컵'}, None, None, comic=True)
        self.assertEqual(still.count('class="comic-dialogue right"'), 2)
        self.assertIn('data-from="0.14600" data-until="0.358"', still)
        self.assertIn('data-from="0.35800" data-until="0.58"', still)
        self.assertEqual(still.count('--dialogue-max:400px'), 2)
        self.assertIn('>아직 멀쩡해.</div>', still)
        self.assertIn('>뭐에 부딪힌 거지?</div>', still)
