# Tlachihuani — Angela López Mendoza · XAIHT
"""Fit the palm and open-claw comparison on the reviewed December recordings."""
import argparse
import json
from pathlib import Path

import numpy as np
import torch

from train_handgi_palms import fit, table, export


def comparisons(folder):
    records, joints = [], []
    counts = [0] * 6
    intervals = ((15, 89.5), (7.5, 22.75), (.5, 42.75))
    with (folder / 'points.jsonl').open(encoding='utf-8-sig') as points, \
            (folder / 'observations.jsonl').open(encoding='utf-8-sig') as reports:
        for a, b in zip(points, reports, strict=True):
            p, r = json.loads(a), json.loads(b)
            if any(p[key] != r[key] for key in ('id', 'k', 't')):
                raise ValueError('Unpaired measurements')
            clip, k = p['id'], p['k']
            if clip not in range(6) or counts[clip] != k:
                raise ValueError('Incorrect order')
            counts[clip] += 1
            sec = p['t'] / 10_000_000
            # Leave the fast and near sweeps, touch, empty room and mixed signs for replay.
            active = clip < len(intervals) and intervals[clip][0] <= sec <= intervals[clip][1]
            for lane, key in enumerate('lr'):
                h = p[key]
                if not h:
                    continue
                shape = np.asarray(h['Landmarks'], dtype=np.float32).reshape(21, 3)
                shape -= shape[:1].copy()
                scale = np.linalg.norm(shape[9])
                if not (4 <= scale <= 1280 and np.isfinite(shape).all()):
                    raise ValueError('Invalid joints')
                shape /= scale
                shape[:, 0] *= 2 * lane - 1
                joints.append(shape)
                o = r[key]
                target = int(lane == 0) if active else -1
                records.append([20 + clip, k, lane, target, float(active and clip == 0),
                                h['Presence'], h['Handedness'] if lane else 1 - h['Handedness'],
                                h['Ready'][0], '-Palm-Down' in (o['Sign'] or ''), o['ClawOpen']])
    if counts != [2844, 805, 1368, 54, 368, 6888]:
        raise ValueError('Unexpected recording lengths')
    return np.asarray(records, dtype=np.float32), np.asarray(joints, dtype=np.float32)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('previous', type=Path)
    parser.add_argument('six', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--validate', action='store_true', help='Also exclude groups of whole videos in turn')
    args = parser.parse_args()
    torch.set_num_threads(1)
    torch.use_deterministic_algorithms(True)
    old, old_joints = table(args.previous)
    recent, new_joints = comparisons(args.six)
    data = np.vstack((old, recent))
    xyz = np.vstack((old_joints, new_joints))
    # The model should still reject other known poses when the thumb is open.
    # A claw flag alone supplies no training target.
    weighted = (data[:, 9] > 0) & (data[:, 4] > 0)
    if (np.count_nonzero(data[:, 4]), np.count_nonzero(weighted)) != (31389, 7057):
        raise ValueError('These labels require the reviewed calibration measurements')
    if args.validate:
        # Refit the earlier sweep objective on the same split, including
        # its penalty for a wrong-lane down detection in the long sweep.
        original = data.copy()
        original[(data[:, 0] == 20) & (data[:, 4] > 0) &
                 (data[:, 2] == 1) & (data[:, 8] == 1), 4] = 75.
    data[weighted, 4] *= np.where(data[weighted, 3] == 1, 2., 5.)
    print('Fitting', int(sum(data[:, 4] > 0)), 'including open gaps', int(sum(weighted)))
    if not all(np.any((data[:, 0] == clip) & (data[:, 4] > 0)) for clip in range(21)):
        raise ValueError('A calibration group has no examples')
    if args.validate:
        # Group 19 contains the rendered training stills. Exclude each of
        # the 20 calibration videos exactly once. No fold weights are exported.
        for hold in ([0, 1, 2, 6, 7, 10, 11], [3, 4, 8, 12, 14, 16, 17], [5, 9, 13, 15, 18, 20]):
            excluded = weighted & np.isin(data[:, 0], hold)
            for name, objective in (('sweep', original), ('open gap', data)):
                scores = [fit(objective, xyz, i, hold)[0] for i in (0, 1)]
                if not np.isfinite(scores).all():
                    raise ValueError('Nonfinite fold output')
                support = np.minimum(*scores) >= 6
                for label in (0, 1):
                    subset = excluded & (data[:, 3] == label)
                    print('Excluded', hold, name, 'label', label, 'strong support',
                          sum(support & subset), '/', sum(subset))
    fitted = [fit(data, xyz, i, []) for i in (0, 1)]
    if not all(np.isfinite(score).all() for score, _ in fitted):
        raise ValueError('Nonfinite output')
    agree = np.minimum(fitted[0][0], fitted[1][0]) >= 6
    for clip in (14, 20, 21, 22):
        sample = (data[:, 0] == clip) & (data[:, 3] == 1) & (data[:, 9] == 1)
        print(clip, 'palm support on apparent claws', sum(agree & sample), '/', sum(sample))
    export(args.output, [params for _, params in fitted], specialist=True)


if __name__ == '__main__':
    main()
