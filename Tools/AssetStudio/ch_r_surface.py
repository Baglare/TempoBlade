"""CH-R incelemesi için Comfy hacminden yalnız eşik kesen kenarlarda yüz çıkarır."""
from pathlib import Path
import sys
import numpy as np
from scipy.ndimage import gaussian_filter


def surface(volume, level=0.28):
    # Her kesişen kenar dört komşu hücreyi bağlar.
    field = np.pad(gaussian_filter(volume.astype(np.float32), 0.72), 1)
    solid = field > level
    cells, samples = [], []
    axes = np.eye(3, dtype=np.int32)
    for axis, step in enumerate(axes):
        start = np.argwhere(np.diff(solid, axis=axis)).astype(np.int32)
        a = field[tuple(start.T)]
        b = field[tuple((start + step).T)]
        xyz = start + ((level - a) / (b - a))[:, None] * step
        u, v = axes[(axis + 1) % 3], axes[(axis + 2) % 3]
        ring = start[:, None, :] - np.array([0 * u, u, u + v, v])
        # Eksen dönüşümünde sağ ve sol el koordinatları yer değiştirir.
        ring[a > level] = ring[a > level, ::-1]
        cells.append(np.ravel_multi_index(ring.transpose(2, 0, 1), field.shape))
        samples.append(xyz)

    _, indices = np.unique(np.concatenate(cells).ravel(), return_inverse=True)
    count = np.bincount(indices)
    points = np.repeat(np.concatenate(samples), 4, axis=0)
    vertices = np.column_stack([np.bincount(indices, weights=x) / count for x in points.T])
    vertices = (vertices[:, ::-1] - 1) * (2 / (volume.shape[0] - 1)) - 1
    triangles = indices.reshape(-1, 4)[:, [0, 1, 2, 0, 2, 3]].reshape(-1, 3)
    return vertices, triangles


if __name__ == "__main__":
    for filename in sys.argv[1:]:
        path = Path(filename)
        volume = np.load(path, allow_pickle=False)
        if volume.ndim != 3 or len(set(volume.shape)) != 1 or volume.shape[0] < 2:
            raise ValueError("Kübik hacim gerekli")
        v, f = surface(volume)
        if not len(f):
            raise ValueError("Eşik yüzey üretmedi")
        with path.with_suffix(".pilot.npz").open("xb") as out:
            np.savez(out, v=v, f=f)
        print(path.name, len(v), len(f))
