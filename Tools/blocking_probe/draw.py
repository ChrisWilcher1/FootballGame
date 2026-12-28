#!/usr/bin/env python3
"""Draws one staged snap (Probe.cs film) from above: eight moments, the blockers' and carriers' paths behind them.
Usage: draw.py snap.json picture.png [first_second last_second]"""
import json, sys
from PIL import Image, ImageDraw

S, W, H, Z0 = 15, 34, 24, -10           # pixels a yard, yards across and up, lowest depth drawn
NAMES = ["C", "LG", "RG", "QB", "RB", "X", "Z"]


def main():
    d = json.load(open(sys.argv[1]))
    fr = d["frames"]
    t0 = float(sys.argv[3]) if len(sys.argv) > 3 else fr[0]["t"]
    t1 = float(sys.argv[4]) if len(sys.argv) > 4 else min(fr[-1]["t"], t0 + 4.5)
    im = Image.new("RGB", (4 * (W * S + 6), 2 * (H * S + 6) + 22), (20, 24, 28))
    g = ImageDraw.Draw(im)
    g.text((6, 4), f'{d["play"]} v {d["call"]}: {d["result"]}   {" | ".join(d["events"])}', fill=(255, 255, 255))
    for k in range(8):
        t = t0 + (t1 - t0) * k / 7
        i = min(range(len(fr)), key=lambda n: abs(fr[n]["t"] - t))
        ox, oy = (k % 4) * (W * S + 6), 22 + (k // 4) * (H * S + 6)
        at = lambda p: (ox + (p[0] + W / 2) * S, oy + (H - (p[1] - Z0)) * S)
        g.rectangle([ox, oy, ox + W * S, oy + H * S], fill=(38, 84, 46))
        g.line([at((-W / 2, 0)), at((W / 2, 0))], fill=(90, 150, 255), width=2)
        for n in range(7):
            path = [at(f["off"][n]) for f in fr[: i + 1]]
            if len(path) > 1:
                g.line(path, fill=(250, 220, 120) if n < 3 else (170, 200, 235), width=1)
        for n, p in enumerate(fr[i]["off"]):
            if p[3] >= 0:
                g.line([at(p), at(fr[i]["def"][p[3]])], fill=(255, 255, 255), width=1)
        for side, color in (("def", (215, 60, 50)), ("off", (245, 245, 245))):
            for n, p in enumerate(fr[i][side]):
                x, y = at(p)
                c = color if p[2] != 2 else (110, 110, 110)
                g.ellipse([x - 8, y - 8, x + 8, y + 8], fill=c, outline=(255, 200, 0) if p[2] == 1 else (0, 0, 0))
                g.text((x - 6, y - 5), NAMES[n] if side == "off" else str(n), fill=(0, 0, 0) if side == "off" else (255, 255, 255))
        x, y = at(fr[i]["ball"])
        g.ellipse([x - 4, y - 14, x + 4, y - 6], fill=(150, 80, 20), outline=(255, 255, 255))
        g.text((ox + 4, oy + 3), f'{fr[i]["t"]:.1f} s', fill=(255, 255, 255))
    im.save(sys.argv[2])


main()
