"""Convert NOAA ETOPO 2022 ice-surface elevations to the offline Earth B height field."""

import argparse
import gzip
import hashlib
from pathlib import Path
import shutil
import tempfile
import urllib.request

import numpy as np
import rasterio
from rasterio.windows import Window


SOURCE = (
    "https://www.ngdc.noaa.gov/mgg/global/relief/ETOPO2022/data/60s/"
    "60s_surface_elev_gtif/ETOPO_2022_v1_60s_N90W180_surface.tif"
)
SOURCE_SHA256 = "9d27d4b8ea8e76977e2988bca667d7c8fa68b927355feffcddd6b4875a7fd08e"
OUTPUT = Path(__file__).resolve().parents[1] / "src/Game.Session/Data/etopo-2022-5m.i16.gz"
WIDTH, HEIGHT, SCALE = 4320, 2160, 5


def digest(path):
    result = hashlib.sha256()
    with path.open("rb") as source:
        for data in iter(lambda: source.read(1024 * 1024), b""):
            result.update(data)
    return result.hexdigest()


def convert(path):
    if digest(path) != SOURCE_SHA256:
        raise ValueError("Unexpected ETOPO source. Check the NOAA version and checksum.")
    with rasterio.open(path) as dataset:
        if (dataset.width, dataset.height, dataset.count) != (WIDTH * SCALE, HEIGHT * SCALE, 1):
            raise ValueError("Unexpected raster dimensions")
        if tuple(dataset.bounds) != (-180, -90, 180, 90) or dataset.transform.e >= 0:
            raise ValueError("Expected global, north-first grid")
        meters = np.empty((HEIGHT, WIDTH), dtype="<i2")
        for row in range(0, HEIGHT, 40):
            window = Window(0, row * SCALE, dataset.width, 40 * SCALE)
            samples = dataset.read(1, window=window).reshape(40, SCALE, WIDTH, SCALE)
            if not np.isfinite(samples).all() or samples.min() < -12000 or samples.max() > 9000:
                raise ValueError("Missing or invalid elevation")
            # Preserve coastlines: deep water cannot drown a majority of low-lying land samples.
            land = samples > 0
            majority = land.sum(axis=(1, 3), keepdims=True) >= 13
            average = samples.mean(axis=(1, 3), where=land == majority, dtype=np.float64)
            rounded = np.rint(average)
            meters[row : row + 40] = np.where(average > 0, np.maximum(1, rounded), rounded)
    # Row-wise first differences have smaller magnitudes and compress well without losing precision.
    delta = np.diff(meters, axis=1, prepend=np.int16(0)).astype("<i2")
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=OUTPUT.parent) as folder:
        staged = Path(folder) / OUTPUT.name
        with staged.open("wb") as target:
            with gzip.GzipFile(filename="", mode="wb", fileobj=target, mtime=0, compresslevel=9) as archive:
                archive.write(delta.tobytes())
        staged.replace(OUTPUT)
    print(f"Source SHA-256: {SOURCE_SHA256}")
    print(f"{WIDTH} x {HEIGHT}, elevation: {meters.min()} .. {meters.max()} m")
    print(f"Decoded Int16 SHA-256: {hashlib.sha256(meters.tobytes()).hexdigest()}")
    print(f"{OUTPUT.name}: {OUTPUT.stat().st_size} bytes, SHA-256: {digest(OUTPUT)}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("geotiff", type=Path, nargs="?", help="Local copy of NOAA's 60-arc-second surface GeoTIFF")
    args = parser.parse_args()
    if args.geotiff:
        convert(args.geotiff)
    else:
        with tempfile.TemporaryDirectory() as temporary:
            source = Path(temporary) / "etopo.tif"
            with urllib.request.urlopen(SOURCE, timeout=90) as response, source.open("wb") as target:
                shutil.copyfileobj(response, target)
            convert(source)
