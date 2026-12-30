"""Build the geographic river, lake and glacier grid used by both game and renderer."""
import gzip
import hashlib
import sys
import tempfile
import urllib.request
from pathlib import Path

import numpy as np
import shapefile
from rasterio.features import rasterize
from rasterio.transform import from_bounds

ROOT = Path(__file__).resolve().parents[1]
LAYERS = {
    "rivers_lake_centerlines": "ded71b01870855ccfe19b51f2ec14c9bb48fae23c0e9f3c11974d426433b5c38",
    "lakes": "0803a06f9c3cb4671d89b68c48b142aad9366ba40f665245e12a913fbc61722a",
    "glaciated_areas": "de6ff396ab7eee8cbe2146030cc29278ef67c468e5675c748b1372e241ecbbff",
}
WIDTH, HEIGHT = 4320, 2160


def features(directory, layer):
    archive = directory / (layer + ".zip")
    if not archive.exists():
        url = f"https://naturalearth.s3.amazonaws.com/10m_physical/ne_10m_{layer}.zip"
        urllib.request.urlretrieve(url, archive)
    if hashlib.sha256(archive.read_bytes()).hexdigest() != LAYERS[layer]:
        raise RuntimeError(f"Unexpected Natural Earth version for {layer}")
    with shapefile.Reader(str(archive)) as dataset:
        for record in dataset.iterShapeRecords():
            kind = record.record.featurecla
            if kind == "River":
                value = max(50, 255 - 23 * record.record.scalerank)
            elif kind == "Lake":
                value = 255
            elif kind == "Glaciated areas":
                value = 255
            else:
                continue  # No modern reservoirs, canals, intermittent or alkaline lakes.
            yield record.shape.__geo_interface__, value


def grid(directory, layer):
    # Burn the highest-ranking channels last so tributaries cannot interrupt them.
    geometry = sorted(features(directory, layer), key=lambda item: item[1])
    return rasterize(geometry, out_shape=(2 * HEIGHT, 2 * WIDTH), dtype="uint8",
                     transform=from_bounds(-180, -90, 180, 90, 2 * WIDTH, 2 * HEIGHT))


def reduce_grid(layer):
    return layer.reshape(HEIGHT, 2, WIDTH, 2).sum(axis=(1, 3), dtype=np.uint16)


def build(directory):
    rivers = grid(directory, "rivers_lake_centerlines")
    # Width is exaggerated for a legible tributary network from orbit.
    water = np.maximum(reduce_grid(rivers) // 2, reduce_grid(grid(directory, "lakes")) // 4)
    glaciers = reduce_grid(grid(directory, "glaciated_areas")) // 4
    data = np.stack((np.minimum(255, water), glaciers), axis=2).astype("uint8").tobytes()
    target = ROOT / "src/Game.Session/Data/ne-water.rg8.gz"
    with target.open("wb") as stream, gzip.GzipFile(filename="", fileobj=stream, mode="wb", mtime=0) as codec:
        codec.write(data)
    print(len(data), hashlib.sha256(data).hexdigest(), target.stat().st_size)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as temp:
        build(Path(sys.argv[1]) if len(sys.argv) > 1 else Path(temp))
