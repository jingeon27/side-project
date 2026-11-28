import unittest

from .audio import RATE, subtitle_spans
from .render import stamp
from .timing import FINAL_TAIL, FPS, FRAMES, LEAD, TAIL, plan_cuts, score_cues


class ReadingTimelineTest(unittest.TestCase):
    def test_original_can_allocate_sixty_seconds_with_a_valid_srt_minute_boundary(self):
        shots = [{'seconds': 5} for _ in range(12)]
        cuts = plan_cuts(shots, [2] * len(shots), seconds=60)
        self.assertEqual(sum(cut.frames for cut in cuts), 1800)
        self.assertEqual(cuts[-1].end, 60)
        self.assertEqual(stamp(1799), '00:00:59,967')
        self.assertEqual(stamp(1800), '00:01:00,000')

    def test_lettered_comic_exports_one_readable_caption_per_utterance(self):
        shot = {'seconds': 60, 'voiceLead': .3, 'caption': '아, 나간 주문도\n여기 있네.', 'burnCaption': False}
        cut, = plan_cuts([shot], [2], seconds=60)
        self.assertEqual(subtitle_spans(shot, cut, bytes(2 * RATE)), [(9, 69, shot['caption'])])

    def test_seven_second_reading_moves_a_five_second_picture_cut(self):
        shots = [{'seconds': n} for n in (5, 6, 5, 7, 7)]
        readings = [3, 5, 7.5, 4, 5]
        cuts = plan_cuts(shots, readings)
        self.assertEqual(sum(cut.frames for cut in cuts), FRAMES)
        self.assertEqual(cuts[0].first, 0)
        for i, cut in enumerate(cuts):
            self.assertEqual(cut.speech_seconds, readings[i])
            margin = FINAL_TAIL if i == len(cuts)-1 else TAIL
            self.assertGreaterEqual(cut.frames/FPS - LEAD - readings[i] + 1e-10, margin)
        for a, b in zip(cuts, cuts[1:]):
            self.assertEqual(a.first + a.frames, b.first)
        self.assertGreater(cuts[2].frames, 7.5 * FPS)
        episode = {'shots': shots, 'music': [{'at': 11}, {'at': 13.5}, {'at': 16}]}
        actual = [cue['at'] for cue in score_cues(episode, cuts)]
        for at, expected in zip(actual, [cuts[2].start, (cuts[2].start+cuts[2].end)/2, cuts[3].start]):
            self.assertAlmostEqual(at, expected, places=4)

    def test_an_overfull_reading_requires_a_shorter_script(self):
        with self.assertRaisesRegex(ValueError, '대사를 줄여'):
            plan_cuts([{'seconds': 15}, {'seconds': 15}], [14.9, 14.8])

    def test_delayed_reply_keeps_its_lead_without_a_synthetic_take_for_the_silent_cut(self):
        shots = [{'seconds': 5}, {'seconds': 5, 'voiceLead': 2}, {'seconds': 20}]
        silent, reply, end = plan_cuts(shots, [0, 4, 0])
        self.assertEqual(silent.speech_seconds, 0)
        self.assertGreaterEqual(reply.frames, (2 + 4 + TAIL) * FPS)
        self.assertEqual(end.speech_seconds, 0)
        self.assertEqual(silent.frames + reply.frames + end.frames, FRAMES)
