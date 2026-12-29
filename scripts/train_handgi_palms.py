# Tlachihuani — Angela López Mendoza · XAIHT
"""Rebuild the two 29 December palm networks from local camera-off capture logs.

The indices, labels and weights below apply only to this calibration set.
See docs/verification/2026-12-29-handgi-networks.md for the input layout.
This offline tool has no access to HandGI's live session or personal model.
"""
import argparse
import json
from pathlib import Path

import numpy as np
import torch
from torch import nn


# Inclusive ranges. LD/RD mean left/right palm down, U means up, BD both
# down and - a comparison interval. Outside them use weak targets only.
INTERVALS = [
    (6, 0, 75, "LU"),
    (6, 98, 164, "LD"),
    (6, 192, 264, "RU"),
    (6, 314, 339, "RD"),
    (7, 90, 290, "LU"),
    (7, 318, 390, "RU"),
    (7, 404, 444, "RU"),
    (7, 458, 670, "RD"),
    (7, 703, 861, "LD"),
    (7, 890, 1148, "LU"),
    (8, 0, 474, "-"),
    (11, 94, 155, "LD"),
    (11, 210, 253, "LD"),
    (11, 270, 383, "LD"),
    (11, 498, 550, "LD"),
    (11, 575, 614, "LD"),
    (11, 638, 779, "LD"),
    (11, 786, 882, "LD"),
    (11, 908, 978, "LD"),
    (11, 990, 1018, "LD"),
    (13, 65, 100, "RD"),
    (13, 165, 244, "RD"),
    (13, 349, 390, "RD"),
    (13, 440, 483, "RD"),
    (13, 692, 788, "RU"),
    (13, 811, 1080, "RU"),
    (13, 1136, 1174, "RD"),
    (13, 1323, 1350, "LD"),
    (13, 1400, 1630, "LU"),
    (9, 0, 40, "-"),
    (9, 412, 525, "-"),
    (9, 1640, 1677, "-"),
    (10, 940, 1216, "-"),
    (11, 1030, 1300, "-"),
    (12, 0, 1073, "-"),
    (13, 7345, 7376, "-"),
    (14, 0, 1559, "LD"), (17, 935, 1025, "BD"), (17, 1468, 1503, "LD"),
]


def observations(root):
    for directory, offset in (("baseline14", 0), ("baseline5", 14), ("internet", 19)):
        folder = root / directory
        with (folder / 'points.jsonl').open(encoding='utf-8-sig') as points, \
                (folder / 'observations.jsonl').open(encoding='utf-8-sig') as results:
            counts = {}
            for line, orig in zip(points, results, strict=True):
                f, o = json.loads(line), json.loads(orig)
                if (f['id'], f['k'], f['t']) != (o['id'], o['k'], o['t']):
                    raise ValueError(f'Misaligned decisions in {directory}')
                if f['k'] != counts.get(f['id'], 0):
                    raise ValueError(f'Missing or repeated pictures in {directory}')
                counts[f['id']] = f['k'] + 1
                vid, k = (offset + f['id'], f['k']) if offset < 19 else (offset, f['id'])
                for side, key in enumerate('lr'):
                    if f[key]:
                        yield vid, k, side, f[key], o[key]
            expected = {'baseline14': (14, 18867), 'baseline5': (5, 16171), 'internet': (2520, 2520)}
            clips, frames = expected[directory]
            if set(counts) != set(range(clips)) or sum(counts.values()) != frames:
                raise ValueError(f'Unexpected calibration inputs in {directory}')
    # The no-track recording has no assigned positives. Use just the strongest
    # below-threshold proposal in each frame as a background example.
    rejected = {}
    for line in (root / 'empty' / 'rejects.jsonl').read_text(encoding='utf-8-sig').splitlines():
        p = json.loads(line)
        if p['Presence'] > rejected.get(p['k'], {}).get('Presence', 0):
            rejected[p['k']] = p
    if not rejected or min(rejected) < 0 or max(rejected) >= 475:
        raise ValueError('Invalid background proposal log')
    for k, p in rejected.items():
        yield 8, k, int(p['Handedness'] > .5), p, {}


def classify(v, k, side, o):
    target = next((s for i, a, b, s in INTERVALS if v == i and a <= k <= b), None)
    sign = o.get('Sign') or ''
    down = '-Palm-Down' in sign
    if target and target.endswith('D') and target[0] in ('LR'[side], 'B'):
        return 1, 1.
    if target and target != 'BD' and (target[0] == 'LR'[side] or v == 14 or target == '-' or down):
        # Hard negatives are rare wrong-side and unwanted down predictions.
        return 0, 75. if down else 1.
    if v in (0, 1, 2, 3, 4, 5, 8, 9, 10, 12, 15, 19):
        return 0, 1.
    # Preserve existing named poses in mixed recordings. These are model
    # labels, not independently annotated examples. Omit unknown transitions.
    if down and v in (6, 7, 11, 13, 17):
        return 1, 1.5
    if sign and not down and not o.get('Unclear'):
        return 0, .5
    return -1, 0.


def table(root):
    # Metadata columns: recording, frame, lane, label, weight, presence,
    # lane confidence, background probability, baseline down and open claw.
    # Only lane confidence and background probability are network inputs.
    rows = []
    for v, k, side, hand, result in observations(root):
        y, weight = classify(v, k, side, result)
        rows.append([v, k, side, y, weight, hand['Presence'],
                     hand['Handedness'] if side else 1 - hand['Handedness'],
                     hand.get('Ready', [1])[0], '-Palm-Down' in (result.get('Sign') or ''),
                     result.get('ClawOpen', False), *hand['Landmarks']])
    data = np.array(rows, dtype=np.float32)
    joints = data[:, 10:].reshape(-1, 21, 3)
    joints -= joints[:, :1].copy()
    scale = np.linalg.norm(joints[:, 9], axis=1)
    keep = np.isfinite(data).all(1) & (scale >= 4) & (scale <= 1280)
    joints[keep] /= scale[keep, None, None]
    joints[:, :, 0] *= (2 * data[:, 2] - 1)[:, None]
    return data[keep, :10], joints[keep]


JOINTS = ([2, 4, 5, 6, 8, 9, 12, 16, 17, 20], [1, 3, 4, 5, 7, 8, 9, 11, 13, 15, 17, 19])


def fit(metadata, positions, which, held_out):
    torch.manual_seed(721 + which)
    features = np.column_stack((positions[:, JOINTS[which]].reshape(len(metadata), -1), metadata[:, 6:8]))
    features = torch.tensor(features.clip(-3, 3), dtype=torch.float32)
    keep = np.flatnonzero((metadata[:, 4] > 0) & ~np.isin(metadata[:, 0], held_out))
    x = features[keep]
    y = torch.tensor(metadata[keep, 3])
    weights = torch.tensor(metadata[keep, 4])
    weights[y > 0] *= 4
    model = nn.Sequential(nn.Linear(x.shape[1], 16), nn.ReLU(), nn.Linear(16, 8),
                          nn.ReLU(), nn.Linear(8, 1))
    optim = torch.optim.AdamW(model.parameters(), lr=.006, weight_decay=.02)
    loss = nn.BCEWithLogitsLoss(reduction='none')
    for epoch in range(72):
        if epoch == 56:
            optim.param_groups[0]['lr'] = .001
        for batch in torch.randperm(len(x)).split(768):
            optim.zero_grad()
            xb = x[batch]
            pred = model(xb + torch.randn_like(xb) * .022).flatten()
            err = torch.mean(loss(pred, y[batch]) * weights[batch])
            err.backward()
            optim.step()
    with torch.no_grad():
        scores = model(features).flatten().numpy()
    return scores, [param.detach().numpy() for param in model.parameters()]


def export(root, fitted, *, background=None, specialist=False):
    script = 'train_handgi_palms' if background is None else 'train_handgi_sweeps'
    if specialist:
        script = "train_handgi_claw"
    lines = [
        '// Tlachihuani — Angela López Mendoza · XAIHT',
        f'// <auto-generated>Run scripts/{script}.py on the paired calibration logs.</auto-generated>',
        '// tlachihuani:trace-off (read-only numerical data)',
        'namespace HandGI.Core.Vision;',
        '',
        'internal static partial class PalmNetworks',
        '{',
    ]
    for i, params in enumerate(fitted if background is None else fitted + background):
        if specialist:
            name = f'Claw{i}'
        elif background is None:
            indices = ', '.join(map(str, JOINTS[i]))
            lines.append(f'    private static ReadOnlySpan<int> Joints{i} => [{indices}];')
            name = f'Weights{i}'
        else:
            name = f'Sweep{i}' if i < 2 else f'Background{i - 2}'
        lines.append(f'    private static ReadOnlySpan<float> {name} =>')
        lines.append('    [')
        for param in params:
            for row in np.atleast_2d(param):
                for j in range(0, len(row), 8):
                    values = ', '.join(f'{x:.9g}f' for x in row[j:j+8])
                    lines.append(f'        {values},')
        lines.extend(['    ];', ''])
    lines[-1] = '}'
    root.write_bytes(('\n'.join(lines) + '\n').encode('utf-8'))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('logs', type=Path)
    parser.add_argument('--validate', action='store_true', help='Also fit without selected recordings')
    parser.add_argument('--leave-one-out', action='store_true',
                        help='Hold each video out in turn before fitting all videos')
    args = parser.parse_args()
    torch.set_num_threads(1)
    torch.use_deterministic_algorithms(True)
    meta, xyz = table(args.logs)
    for v in range(20):
        sample = meta[(meta[:, 0] == v) & (meta[:, 4] > 0)]
        if len(sample) == 0:
            raise ValueError(f'No training examples in group {v}')
        print(v, 'rows', len(sample), 'distinct pictures', len(np.unique(sample[:, 1])),
              'positive', int(sample[:, 3].sum()))
    folds = [[v] for v in range(19)] if args.leave_one_out else []
    if args.validate:
        if not args.leave_one_out:
            folds.append([14])
        folds.append([6, 10, 11])
    for hold in folds + [[]]:
        models = [fit(meta, xyz, i, hold) for i in (0, 1)]
        a, b = (item[0] for item in models)
        if not np.isfinite(a).all() or not np.isfinite(b).all():
            raise ValueError('Non-finite network output')
        if not hold:
            # Only write to the calibration folder. Review before copying to Core.
            export(args.logs / 'PalmNetworks.g.cs', [item[1] for item in models])
        support = np.minimum(a, b) >= 4
        for video in hold or (6, 10, 11, 14):
            ids = (meta[:, 0] == video) & (meta[:, 4] > 0)
            pos = ids & (meta[:, 3] == 1)
            neg = ids & (meta[:, 3] == 0)
            print('excluded' if hold else 'fit', video, 'both support',
                  int(sum(pos & support)), '/', int(sum(pos)), 'positive,',
                  int(sum(neg & support)), '/', int(sum(neg)), 'negative')


if __name__ == '__main__':
    main()
