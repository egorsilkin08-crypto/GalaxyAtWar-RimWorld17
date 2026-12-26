#!/usr/bin/env python3
"""Pure logic tests for the eight-pose AT-ST gait and safe per-pawn phase."""
from pathlib import Path
ROOT = Path(__file__).resolve().parent.parent
source = (ROOT / 'Source' / 'WalkerAnimation.cs').read_text(encoding='utf-8')

def frame_at(tick, thing_id, interval=4):
    cycle_length = 14
    cycle_ticks = interval * cycle_length
    phase = thing_id % cycle_ticks
    step = ((tick + phase) // interval) % cycle_length
    return step if step < 8 else cycle_length - step

checks = 0
errors = []
expected = list(range(8)) + list(range(6, 0, -1))
for thing_id in (1, 42, -7, -2147483648, 2147483647):
    phase = thing_id % 56
    actual = [frame_at((56 - phase) % 56 + t * 4, thing_id, 4) for t in range(14)]
    checks += 1
    if actual != expected: errors.append(f'ID {thing_id}: {actual} != {expected}')
    checks += 1
    if min(actual) < 0 or max(actual) > 7: errors.append(f'ID {thing_id}: frame outside 0..7')
for token in ('if (phase < 0L) phase += cycleTicks;', 'frame = gaitStep < poseCount ? gaitStep : cycleLength - gaitStep;', 'pawn.pather.Moving', 'frameInterval = 4', 'cycleLength = 14'):
    checks += 1
    if token not in source: errors.append(f'Missing implementation guard: {token}')
xml = (ROOT / 'Defs' / 'GalacticMobileDroids.xml').read_text(encoding='utf-8')
for token in ('<size>(2,2)</size>', '<drawSize>(2.8,2.8)</drawSize>', 'SWGalactic.Graphic_Multi_AnimatedWalker'):
    checks += 1
    if token not in xml: errors.append(f'Missing walker XML setting: {token}')
print(f'checks={checks}; errors={len(errors)}')
for error in errors: print('ERROR:', error)
raise SystemExit(1 if errors else 0)
