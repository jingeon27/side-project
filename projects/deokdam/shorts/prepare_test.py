from html.parser import HTMLParser
import unittest

from prepare import action_layers, expression_layers, illustrated_prop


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
