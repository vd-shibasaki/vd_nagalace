"""
川に浮かぶ物（花いかだ・泥のにごり）を本番コースに置く（2026-11-27）。

- 花いかだ（blossom）: 触れると少しの間速い。コースあたり 3 つ（序盤・中盤・終盤の長めの区間）
- 泥のにごり（mud）: 中にいる間は少し遅い。コースあたり 2 つ（中盤の広い区間）
- 岩・加速の帯・流木・水草と、区間の中で前後 25m 以内に重ならないように置く。横位置は区間ごとに左右へ散らす
- すでに置いてあれば何もしない（何度実行しても同じ）

使い方: python -I tools/place_floating_items.py
"""
import json
import os

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
COURSES = os.path.join(ROOT, "Assets", "NagaRace", "Data", "Courses")
TARGETS = ["togeshita", "kotogawa", "minatooka", "nakatsumiyako", "otomiyako", "most_higher_river"]
GAP = 25.0


def occupied(flow):
    spots = []
    for key in ("rocks", "boosts", "hazards"):
        for item in flow.get(key, []):
            spots.append(float(item.get("at", 0)))
    return spots


def free_at(segment, fraction, flow):
    length = float(segment["length"])
    spots = occupied(flow)
    for shift in (0, 0.08, -0.08, 0.16, -0.16, 0.24, -0.24):
        at = round(length * (fraction + shift))
        if at < 20 or at > length - 20:
            continue
        if all(abs(at - s) >= GAP for s in spots):
            return at
    return None


def dump(data):
    lines = ["{"]
    keys = list(data.keys())
    for i, key in enumerate(keys):
        comma = "," if i < len(keys) - 1 else ""
        value = data[key]
        if key == "segments":
            lines.append('  "segments": [')
            for j, seg in enumerate(value):
                lines.append("    " + json.dumps(seg, ensure_ascii=False) + ("," if j < len(value) - 1 else ""))
            lines.append("  ]" + comma)
        else:
            lines.append(f'  {json.dumps(key, ensure_ascii=False)}: {json.dumps(value, ensure_ascii=False)}{comma}')
    lines.append("}")
    return "\n".join(lines) + "\n"


def place(course_id):
    path = os.path.join(COURSES, f"{course_id}.json")
    with open(path, encoding="utf-8") as fp:
        data = json.load(fp)
    segments = data["segments"]
    if any(h.get("kind") in ("blossom", "mud") for s in segments for h in s.get("flow", {}).get("hazards", [])):
        print(course_id, "already placed")
        return
    # スタート直後とゴール前の区間は避け、長い区間から選ぶ
    candidates = [s for s in segments[1:-1] if float(s["length"]) >= 150] or segments[1:]
    candidates.sort(key=lambda s: -float(s["length"]))
    blossom_laterals = [0.45, -0.4, 0.15]
    placed_b = placed_m = 0
    for i, seg in enumerate(candidates):
        flow = seg.setdefault("flow", {})
        hazards = flow.setdefault("hazards", [])
        if placed_b < 3:
            at = free_at(seg, 0.35, flow)
            if at is not None:
                hazards.append({"kind": "blossom", "lateral": blossom_laterals[placed_b], "width": 1.8, "length": 1.8, "at": at})
                placed_b += 1
        if placed_m < 2 and float(seg.get("width", 20)) >= 20:
            at = free_at(seg, 0.7, flow)
            if at is not None:
                hazards.append({"kind": "mud", "lateral": -0.3 if placed_m == 0 else 0.3, "width": 3.4, "length": 7.0, "at": at})
                placed_m += 1
        if placed_b >= 3 and placed_m >= 2:
            break
    with open(path, "w", encoding="utf-8") as fp:
        fp.write(dump(data))
    print(course_id, "blossom", placed_b, "mud", placed_m)


if __name__ == "__main__":
    for c in TARGETS:
        place(c)
