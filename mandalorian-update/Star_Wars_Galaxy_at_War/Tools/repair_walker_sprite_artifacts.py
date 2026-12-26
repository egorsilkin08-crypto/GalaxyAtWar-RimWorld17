#!/usr/bin/env python3
"""Remove detached lower-leg debris from authored AT-ST gait sprites.
Keeps the largest connected walker silhouette and removes detached fragments
in the lower half that read as floating shards in RimWorld's top-down view.
Original sprites are preserved in VISUAL_BACKUPS_20261225.
"""
from pathlib import Path
from PIL import Image
import numpy as np
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
FOLDER = ROOT / 'Textures' / 'SWGAW' / 'Droids'
changed = []
for direction in ('north', 'east', 'south', 'west'):
    for frame in range(8):
        path = FOLDER / f'Walker_{direction}_{frame}.png'
        image = Image.open(path).convert('RGBA')
        arr = np.array(image)
        alpha = arr[:, :, 3]
        labels, count = ndimage.label(alpha > 0, structure=np.ones((3, 3), dtype=np.uint8))
        if count <= 1:
            continue
        sizes = np.bincount(labels.ravel())
        largest = int(np.argmax(sizes[1:]) + 1)
        remove = np.zeros(labels.shape, dtype=bool)
        for label in range(1, count + 1):
            if label == largest:
                continue
            ys, xs = np.where(labels == label)
            if not len(ys):
                continue
            area = len(ys)
            cy = float(ys.mean())
            # Floating fragments around the feet / lower leg are not part of
            # the connected walker silhouette. Remove these visual artifacts.
            if (cy >= 145 and area >= 12) or area <= 3:
                remove |= labels == label
        if remove.any():
            arr[remove, 3] = 0
            Image.fromarray(arr, 'RGBA').save(path)
            changed.append(path.name)
print('repaired=' + ','.join(changed))
