from html.parser import HTMLParser
import unittest

from prepare import expression_layers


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
