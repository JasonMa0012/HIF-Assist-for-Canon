"""Validate a tests/engine_render.cjs output folder against a pre-encode RGB reference hash."""
import argparse
import hashlib
import json
from pathlib import Path

import numpy as np

from writer_verify import check_wic, signals, planes


def compare(actual, rgb):
    assert actual.shape == rgb.shape
    hist = np.zeros(1024, np.int64)
    for y in range(0, len(rgb), 128):
        error = np.abs(actual[y:y+128].astype(np.int16) - rgb[y:y+128].astype(np.int16))
        hist += np.bincount(error.ravel(), minlength=1024)
    return dict(mean_abs_10bit=float(hist @ np.arange(1024) / hist.sum()),
                p99_abs_10bit=int(np.searchsorted(hist.cumsum(), hist.sum() * .99)),
                max_abs_10bit=int(hist.nonzero()[0][-1]))


def yuv_error(path, rgb, grid, chroma):
    """Recompute BT.709 planes independently from oriented 10-bit display codes."""
    tw, th = grid["tile_width"], grid["tile_height"]
    columns = grid["num_columns"]
    width, height = grid["image_width"], grid["image_height"]
    seen = set()
    errors = [0, 0, 0]
    for item, frame in planes(str(path), chroma=chroma):
        index = item - 2
        assert index not in seen and (frame.width, frame.height) == (tw, th)
        seen.add(index)
        y0, x0 = divmod(index, columns)
        yy = np.minimum(np.arange(th) + y0 * th, height - 1)
        xx = np.minimum(np.arange(tw) + x0 * tw, width - 1)
        r, g, b = rgb[np.ix_(yy, xx)].astype(np.float64).transpose(2, 0, 1)
        y = 0.2126 * r + 0.7152 * g + 0.0722 * b
        for i, expected in enumerate((y, (b-y)/1.8556 + 512, (r-y)/1.5748 + 512)):
            if chroma == 422 and i:
                expected = expected.reshape(th, -1, 2).mean(axis=2)
            expected = np.clip(np.floor(expected + .5), 0, 1023).astype(np.int16)
            plane = frame.planes[i]
            samples = np.frombuffer(plane, dtype="<i2").reshape(th, -1)[:, :plane.width]
            errors[i] = max(errors[i], int(np.max(abs(samples - expected))))
    assert seen == set(range(columns * grid["num_rows"]))
    return errors


def verify(directory, rgb_sha256=None):
    info = json.loads((directory / "frame.json").read_text())
    w, h = info["width"], info["height"]
    rgb = np.memmap(directory / "rgb.u16", dtype="<u2", mode="r", shape=(h, w, 3))
    assert info["counts"] == [w * h] * 6
    assert hashlib.sha256(rgb).hexdigest() == info["rgb10_sha256"]
    assert rgb.max() <= 1023
    if rgb_sha256:
        assert info["rgb10_sha256"] == rgb_sha256
    for chroma in (444, 422):
        path = directory / f"{chroma}.heic"
        if chroma == 422 and not path.exists():
            continue
        im = signals(path, (w, h), chroma=chroma)
        grid = im.info["tiling"]
        difference = compare(np.asarray(im), rgb)
        del im
        errors = yuv_error(path, rgb, grid, chroma)
        check_wic(path.read_bytes(), w, h)
        print(path.name, grid, "RGB vs original", difference, "YCbCr max", errors, flush=True)
        if chroma == 444:
            assert errors == [0, 0, 0]
            assert difference["max_abs_10bit"] <= 3


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    parser.add_argument("--rgb-sha256", help="expected oriented RGB, interleaved little-endian uint16")
    args = parser.parse_args()
    verify(args.directory, args.rgb_sha256)
