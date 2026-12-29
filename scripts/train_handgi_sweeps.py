# Tlachihuani — Angela López Mendoza · XAIHT
"""Fit two additional palm-down and two background checks on reviewed intervals.

These labels apply only to the paired 29 December logs in the verification note.
The source pictures and private logs stay outside the product.
"""
import argparse
import json
from pathlib import Path

import numpy as np
import torch

from train_handgi_palms import export, fit, table


def reviewed(folder):
    rows, positions = [], []
    counts = [0] * 6
    with (folder / 'points.jsonl').open(encoding='utf-8-sig') as points, \
            (folder / 'observations.jsonl').open(encoding='utf-8-sig') as labels:
        for p, q in zip(points, labels, strict=True):
            frame, result = json.loads(p), json.loads(q)
            clip, k, ticks = frame['id'], frame['k'], frame['t']
            if any(frame[key] != result[key] for key in ('id', 'k', 't')):
                raise ValueError('Misaligned tracking and recognition logs')
            if clip not in range(6) or k != counts[clip]:
                raise ValueError('Missing, duplicate or unknown picture')
            counts[clip] += 1
            # Exclude the fast sweep, close pass, touch, empty room and mixed signs.
            seconds = ticks / 10_000_000
            active = clip == 0 and 15 <= seconds <= 89.5
            idle = 0 <= seconds <= (14 if clip == 0 else 6.5) and clip <= 1
            if not (active or idle):
                continue
            for side, key in enumerate('lr'):
                hand = frame[key]
                if not hand:
                    continue
                g = np.array(hand['Landmarks'], dtype=np.float32).reshape(21, 3)
                g -= g[:1].copy()
                scale = np.linalg.norm(g[9])
                if not (np.isfinite(g).all() and 4 <= scale <= 1280):
                    raise ValueError('Invalid joint or scale')
                g /= scale
                if side == 0:
                    g[:, 0] *= -1
                positions.append(g)
                wrong_down = side == 1 and 'Palm-Down' in (result[key]['Sign'] or '')
                weight = (75 if wrong_down else 1) if active else 0
                support = hand['Handedness'] if side else 1 - hand['Handedness']
                rows.append([20 + clip, k, side, int(side == 0), weight, hand['Presence'],
                             support, hand['Ready'][0], active and seconds < 89.5, idle])
    if counts != [2844, 805, 1368, 54, 368, 6888]:
        raise ValueError('Unexpected clips or order')
    return np.array(rows, dtype=np.float32), np.array(positions, dtype=np.float32)


def fit_pair(meta, xyz):
    models = [fit(meta, xyz, i, []) for i in range(2)]
    if not all(np.isfinite(scores).all() for scores, _ in models):
        raise ValueError('Nonfinite predictions')
    return [params for _, params in models]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('previous', type=Path)
    parser.add_argument('six', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    torch.set_num_threads(1)
    torch.use_deterministic_algorithms(True)
    old, positions = table(args.previous)
    new, extra = reviewed(args.six)
    xyz = np.vstack((positions, extra))
    meta = np.vstack((old, new))
    active = new[:, 4] > 0
    false_tracks = (new[:, 9] == 1) & (new[:, 2] == 1)
    if (sum(active), sum(new[active, 3]), sum(false_tracks)) != (2218, 2140, 100):
        raise ValueError('These labels require the original reviewed tracking outputs')
    print('Sweep examples', sum(active), 'idle false tracks', sum(false_tracks))
    sweep = fit_pair(meta, xyz)

    # Learn to abstain on a recurring false right track. Preserve every earlier
    # assigned track, including difficult signs. Group 8 had only rejected crops.
    meta[:, 3:5] = 0
    meta[:len(old), 4] = old[:, 0] != 8
    recent = meta[len(old):]
    recent[(new[:, 8] == 1) & (new[:, 2] == 0) & (new[:, 6] >= .70), 4] = 1
    recent[false_tracks, 3:5] = [1, 10]
    export(args.output, sweep, background=fit_pair(meta, xyz))


if __name__ == '__main__':
    main()
