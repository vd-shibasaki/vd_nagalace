"""
実在の川の中心線から、コースの川の形（path / pathBefore / pathAfter）を作る（2026-11-27）。

データ: 国土地理院 ベクトルタイル「河川中心線」（experimental_rvrcl、ズーム16、GeoJSON）。
  出典表示が必要: 「出典：国土地理院ベクトルタイル（河川中心線）を加工して作成」（国土地理院コンテンツ利用規約 / PDL1.0）
  タイルは tools/cache/rvrcl/ にためて、同じタイルは二度取りに行かない。

やり方（タイルには川の名前が入っていないので、本流は網のつながりから選ぶ）:
  1. コースごとに、モデルの川の「上流のはし」「下流のはし」をおおよその緯度・経度で置く（RIVERS の from / to。
     用水路へ近道してしまう川は、本流の上の点を via に足す）
  2. その間（＋余白）のタイルを集め、「河川中心線（通常部）」の線をつないで網にする（タイルの境目・橋の下の切れ目は短い辺でつなぐ）
  3. いちばん長くつながった網（＝本流）だけを残し、from / to をその網に寄せて、間の最短経路をたどる
  4. メートルの平面（東 = x、北 = z）にして 20m ごとに並べ直し、なめらかにならす
  5. その中から「レースの区間」（実際の長さ = コースの距離 × scale）を、曲がりのいちばん多い所で選ぶ。
     前後の 900m（実際の長さ）を「上流」（pathBefore）・「下流」（pathAfter）にする
     ゲームではレースの区間をコースの距離に合わせて縮める（前後も同じ倍率）。勝敗は segments で決まるのでバランスは変わらない

使い方:
  python -I tools/fetch_river_paths.py plot [id ...]   # 網と選んだ線を ../shots/rivers/<id>.png に描く（確認用）
  python -I tools/fetch_river_paths.py write [id ...]  # コースの json に path / pathBefore / pathAfter / pathSource を書く
"""
import heapq
import json
import math
import os
import sys
import time
import urllib.error
import urllib.request

from PIL import Image, ImageDraw

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
CACHE = os.path.join(ROOT, "tools", "cache", "rvrcl")
COURSES = os.path.join(ROOT, "Assets", "NagaRace", "Data", "Courses")
PLOTS = os.path.normpath(os.path.join(ROOT, "..", "shots", "rivers"))
ZOOM = 16
TYPES = ("河川中心線（通常部）", "河川中心線（枯れ川部）")
SOURCE = "出典：国土地理院ベクトルタイル（河川中心線）を加工して作成"
# 前後に見せる川の長さ（実際の m）
LEAD = 900.0
# つなぐ線の端どうしの最大距離（m）
GAP = 80.0

# コースごとのモデルの川。from = 上流のはし、to = 下流のはし（おおよそ）。scale = レースの区間の実際の長さ ÷ コースの距離
RIVERS = {
    "togeshita": {"river": "江戸川（松戸〜市川）", "from": (35.768, 139.896), "to": (35.680, 139.915), "scale": 1.6},
    # 古都川（宇治川）は使わない: 宇治川の本流は国土地理院の河川中心線に入っていない所が多い（広い川・ダム湖は「水域」で、中心線がない）。
    # 2026-11-27 に 宇治〜淀・天ヶ瀬の峡谷を試したが、用水路へ逃げるか、ダム湖で線が切れた。手描きの形（宇治川〜三川合流）のまま使う
    "minatooka": {"river": "武庫川（宝塚〜仁川）", "from": (34.830, 135.330), "to": (34.760, 135.370), "scale": 1.6},
    "nakatsumiyako": {"river": "境川（豊明）", "from": (35.100, 137.030), "to": (35.010, 136.990), "scale": 1.6},
    "otomiyako": {"river": "多摩川（府中〜二子玉川）", "from": (35.650, 139.420), "to": (35.620, 139.600), "scale": 1.6},
    "most_higher_river": {"river": "最上川（碁点〜隼）", "from": (38.480, 140.380), "to": (38.580, 140.340), "scale": 1.4},
}


def tile_xy(lat, lon, z=ZOOM):
    n = 2 ** z
    x = int((lon + 180.0) / 360.0 * n)
    y = int((1.0 - math.asinh(math.tan(math.radians(lat))) / math.pi) / 2.0 * n)
    return x, y


def fetch_tile(x, y):
    os.makedirs(CACHE, exist_ok=True)
    path = os.path.join(CACHE, f"{ZOOM}_{x}_{y}.geojson")
    if os.path.exists(path):
        with open(path, encoding="utf-8") as fp:
            text = fp.read()
        return json.loads(text) if text else None
    url = f"https://cyberjapandata.gsi.go.jp/xyz/experimental_rvrcl/{ZOOM}/{x}/{y}.geojson"
    try:
        data = urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "river-shape-tool"}), timeout=30).read().decode("utf-8")
    except urllib.error.HTTPError as e:
        if e.code != 404:
            raise
        data = ""
    with open(path, "w", encoding="utf-8") as fp:
        fp.write(data)
    time.sleep(0.03)
    return json.loads(data) if data else None


def collect_lines(a, b, margin=0.012):
    lat0, lat1 = sorted((a[0], b[0]))
    lon0, lon1 = sorted((a[1], b[1]))
    x0, y0 = tile_xy(lat1 + margin, lon0 - margin)
    x1, y1 = tile_xy(lat0 - margin, lon1 + margin)
    lines = []
    total = (x1 - x0 + 1) * (y1 - y0 + 1)
    print(f"  tiles {total}")
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            data = fetch_tile(x, y)
            if not data:
                continue
            for f in data["features"]:
                if f["properties"].get("type") not in TYPES:
                    continue
                g = f["geometry"]
                if g["type"] == "LineString":
                    lines.append(g["coordinates"])
                elif g["type"] == "MultiLineString":
                    lines.extend(g["coordinates"])
    return lines


def key(c):
    # タイルの境目で同じ点が少しずれていてもつながるように丸める（約1m）
    return (round(c[0], 5), round(c[1], 5))


def haversine(a, b):
    # a, b = (lon, lat)
    r = 6371000.0
    p1, p2 = math.radians(a[1]), math.radians(b[1])
    dp = p2 - p1
    dl = math.radians(b[0] - a[0])
    h = math.sin(dp / 2) ** 2 + math.cos(p1) * math.cos(p2) * math.sin(dl / 2) ** 2
    return 2 * r * math.asin(math.sqrt(h))


def build_graph(lines):
    graph = {}
    for line in lines:
        for a, b in zip(line, line[1:]):
            ka, kb = key(a), key(b)
            if ka == kb:
                continue
            d = haversine(ka, kb)
            graph.setdefault(ka, {})[kb] = d
            graph.setdefault(kb, {})[ka] = d
    # 線の端どうしが近いのにつながっていない所（タイルの境目・橋の下など）を、短い辺でつなぐ
    ends = [k for k, v in graph.items() if len(v) == 1]
    grid = {}
    for k in ends:
        grid.setdefault((round(k[0], 3), round(k[1], 3)), []).append(k)
    for k in ends:
        gx, gy = round(k[0], 3), round(k[1], 3)
        for dx in (-0.001, 0, 0.001):
            for dy in (-0.001, 0, 0.001):
                for o in grid.get((round(gx + dx, 3), round(gy + dy, 3)), []):
                    if o == k or o in graph[k]:
                        continue
                    d = haversine(k, o)
                    if d < GAP:
                        graph[k][o] = d * 1.5
                        graph[o][k] = d * 1.5
    return graph


def largest_component(graph):
    """いちばん長くつながった網（線の長さの合計）。本流とみなす。"""
    seen = set()
    best, best_len = None, -1.0
    for start in graph:
        if start in seen:
            continue
        comp = []
        stack = [start]
        seen.add(start)
        total = 0.0
        while stack:
            u = stack.pop()
            comp.append(u)
            for v, w in graph[u].items():
                total += w
                if v not in seen:
                    seen.add(v)
                    stack.append(v)
        if total > best_len:
            best, best_len = comp, total
    keep = set(best)
    return {k: {v: w for v, w in graph[k].items() if v in keep} for k in keep}


def nearest(graph, lat, lon):
    target = (lon, lat)
    return min(graph.keys(), key=lambda k: haversine(k, target))


def shortest(graph, a, b):
    dist = {a: 0.0}
    prev = {}
    queue = [(0.0, a)]
    while queue:
        d, u = heapq.heappop(queue)
        if u == b:
            break
        if d > dist.get(u, 1e18):
            continue
        for v, w in graph[u].items():
            nd = d + w
            if nd < dist.get(v, 1e18):
                dist[v] = nd
                prev[v] = u
                heapq.heappush(queue, (nd, v))
    if b not in dist:
        raise RuntimeError("上流と下流のはしが川の線でつながっていない")
    path = [b]
    while path[-1] != a:
        path.append(prev[path[-1]])
    return path[::-1]


def to_meters(coords, origin):
    lat0 = math.radians(origin[1])
    return [((c[0] - origin[0]) * 111320.0 * math.cos(lat0), (c[1] - origin[1]) * 110574.0) for c in coords]


def resample(points, step):
    """折れ線を step m ごとに並べ直す。"""
    out = [points[0]]
    carry = 0.0
    for a, b in zip(points, points[1:]):
        seg = math.dist(a, b)
        if seg <= 1e-9:
            continue
        t = step - carry
        while t <= seg:
            u = t / seg
            out.append((a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u))
            t += step
        carry = seg - (t - step)
    if math.dist(out[-1], points[-1]) > step * 0.3:
        out.append(points[-1])
    return out


def smooth(points, passes):
    pts = list(points)
    for _ in range(passes):
        pts = [pts[0]] + [((pts[i - 1][0] + 2 * pts[i][0] + pts[i + 1][0]) / 4, (pts[i - 1][1] + 2 * pts[i][1] + pts[i + 1][1]) / 4)
                          for i in range(1, len(pts) - 1)] + [pts[-1]]
    return pts


def turning(points, every=5):
    """
    曲がりの合計（度）と、いちばん急な曲がり（度）。細かいがたつきを数えないよう、every 点（20m × every）ごとの向きで測る。
    """
    pts = points[::every]
    total = 0.0
    sharpest = 0.0
    for a, b, c in zip(pts, pts[1:], pts[2:]):
        h1 = math.atan2(b[1] - a[1], b[0] - a[0])
        h2 = math.atan2(c[1] - b[1], c[0] - b[0])
        d = abs(math.degrees((h2 - h1 + math.pi) % (2 * math.pi) - math.pi))
        total += d
        sharpest = max(sharpest, d)
    return total, sharpest


# 100m ごとの向きの変わりがこれより大きい所（支流への飛び移り・線のつなぎ目のゆがみ）は選ばない
MAX_TURN = 50.0


def course_length(course_id):
    with open(os.path.join(COURSES, f"{course_id}.json"), encoding="utf-8") as fp:
        data = json.load(fp)
    # 分岐があるコースは主流（最初の next をたどる）の長さ
    segs = {s["id"]: s for s in data["segments"]}
    s = data["segments"][0]
    total = 0.0
    while s is not None:
        total += float(s["length"])
        nxt = s.get("next") or []
        s = segs.get(nxt[0]) if nxt else None
    return total


STEP = 20.0


def build(course_id, spec):
    print(course_id, spec["river"])
    lines = collect_lines(spec["from"], spec["to"])
    graph = largest_component(build_graph(lines))
    # via（途中で通る点）があれば順にたどる（用水路などへの近道を防ぐ）
    stops = [nearest(graph, *p) for p in [spec["from"]] + spec.get("via", []) + [spec["to"]]]
    route = [stops[0]]
    for a, b in zip(stops, stops[1:]):
        route.extend(shortest(graph, a, b)[1:])
    meters = smooth(resample(to_meters(route, route[0]), STEP), 8)
    total = (len(meters) - 1) * STEP
    race_len = course_length(course_id) * spec["scale"]
    n_race = int(round(race_len / STEP))
    n_lead = int(round(LEAD / STEP))
    if n_race + 2 * n_lead >= len(meters):
        raise RuntimeError(f"川の長さ {total:.0f}m が足りない（必要 {race_len + 2 * LEAD:.0f}m）。from / to を広げる")
    # レースの区間: 曲がりのいちばん多い所（前後の 900m が入るように）
    best_i, best_turn = None, -1.0
    for i in range(n_lead, len(meters) - n_race - n_lead):
        t, sharp = turning(meters[i - n_lead: i + n_race + n_lead + 1])
        if sharp > MAX_TURN:
            continue
        t, _ = turning(meters[i: i + n_race + 1])
        if t > best_turn:
            best_i, best_turn = i, t
    if best_i is None:
        raise RuntimeError("急な曲がりのない区間が見つからない")
    race = meters[best_i: best_i + n_race + 1]
    before = meters[best_i - n_lead: best_i + 1]
    after = meters[best_i + n_race: best_i + n_race + n_lead + 1]
    return lines, route, meters, best_i, n_race, n_lead, before, race, after, best_turn, total


PALE = os.path.join(ROOT, "tools", "cache", "pale")


def pale_map(lat0, lon0, lat1, lon1, z=14):
    """地理院タイル（淡色地図）をつないだ画像と、緯度経度 → 画素の変換。"""
    os.makedirs(PALE, exist_ok=True)
    x0, y0 = tile_xy(lat1, lon0, z)
    x1, y1 = tile_xy(lat0, lon1, z)
    img = Image.new("RGB", ((x1 - x0 + 1) * 256, (y1 - y0 + 1) * 256), (240, 240, 240))
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            path = os.path.join(PALE, f"{z}_{x}_{y}.png")
            if not os.path.exists(path):
                url = f"https://cyberjapandata.gsi.go.jp/xyz/pale/{z}/{x}/{y}.png"
                try:
                    data = urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "river-shape-tool"}), timeout=30).read()
                except urllib.error.HTTPError:
                    data = b""
                with open(path, "wb") as fp:
                    fp.write(data)
                time.sleep(0.03)
            if os.path.getsize(path) > 0:
                img.paste(Image.open(path).convert("RGB"), ((x - x0) * 256, (y - y0) * 256))

    def P(lon, lat):
        n = 2 ** z
        fx = (lon + 180.0) / 360.0 * n
        fy = (1.0 - math.asinh(math.tan(math.radians(lat))) / math.pi) / 2.0 * n
        return ((fx - x0) * 256, (fy - y0) * 256)

    return img, P


def plot(course_id, spec):
    lines, route, meters, i0, n_race, n_lead, before, race, after, turn, total = build(course_id, spec)
    w, h = 1400, 1000
    xs = [p[0] for p in meters]
    zs = [p[1] for p in meters]
    minx, maxx, minz, maxz = min(xs), max(xs), min(zs), max(zs)
    s = min((w - 80) / max(1.0, maxx - minx), (h - 80) / max(1.0, maxz - minz))

    def P(p):
        return (40 + (p[0] - minx) * s, h - 40 - (p[1] - minz) * s)

    img = Image.new("RGB", (w, h), (245, 245, 240))
    d = ImageDraw.Draw(img)
    origin = route[0]
    for line in lines:
        m = to_meters(line, origin)
        d.line([P(p) for p in m], fill=(195, 210, 225), width=2)
    d.line([P(p) for p in meters], fill=(120, 150, 200), width=3)
    d.line([P(p) for p in before], fill=(60, 120, 220), width=6)
    d.line([P(p) for p in after], fill=(60, 120, 220), width=6)
    d.line([P(p) for p in race], fill=(220, 60, 40), width=7)
    x, y = P(race[0])
    d.ellipse([x - 8, y - 8, x + 8, y + 8], fill=(0, 160, 0))
    x, y = P(race[-1])
    d.rectangle([x - 8, y - 8, x + 8, y + 8], fill=(0, 0, 0))
    d.text((10, 10), f"{course_id} {spec['river']} total {total:.0f}m  race {(len(race) - 1) * STEP:.0f}m (x{spec['scale']})  turn {turn:.0f}deg", fill=(0, 0, 0))
    os.makedirs(PLOTS, exist_ok=True)
    img.save(os.path.join(PLOTS, f"{course_id}.png"))
    # 淡色地図の上にも描く（川の名前で本流か確かめる）
    lats = [c[1] for c in route]
    lons = [c[0] for c in route]
    base, Q = pale_map(min(lats) - 0.01, min(lons) - 0.01, max(lats) + 0.01, max(lons) + 0.01)
    dd = ImageDraw.Draw(base)
    # 経路の点（緯度経度）を、川に沿った長さの割合で引く（並べ直した点と同じ割合）
    cum = [0.0]
    for p0, p1 in zip(route, route[1:]):
        cum.append(cum[-1] + haversine(p0, p1))

    def geo_at(frac):
        target = max(0.0, min(1.0, frac)) * cum[-1]
        k = 0
        while k < len(cum) - 2 and cum[k + 1] < target:
            k += 1
        span = cum[k + 1] - cum[k]
        u = (target - cum[k]) / span if span > 0 else 0.0
        return (route[k][0] + (route[k + 1][0] - route[k][0]) * u, route[k][1] + (route[k + 1][1] - route[k][1]) * u)
    total_m = (len(meters) - 1) * STEP
    s0 = i0 * STEP / total_m
    s1 = (i0 + n_race) * STEP / total_m
    seg = [Q(*geo_at(k / 400.0)) for k in range(401)]
    dd.line(seg, fill=(60, 120, 220), width=4)
    race_geo = [Q(*geo_at(s0 + (s1 - s0) * k / 200.0)) for k in range(201)]
    dd.line(race_geo, fill=(220, 40, 30), width=6)
    base.save(os.path.join(PLOTS, f"{course_id}_map.png"))
    print(f"  total {total:.0f}m race {(len(race) - 1) * STEP:.0f}m turn {turn:.0f}deg")


def write(course_id, spec):
    _, _, _, _, _, _, before, race, after, _, _ = build(course_id, spec)
    path = os.path.join(COURSES, f"{course_id}.json")
    with open(path, encoding="utf-8") as fp:
        text = fp.read()
    data = json.loads(text)
    r = lambda pts: [[round(p[0], 1), round(p[1], 1)] for p in pts]
    # 平面は 東 = x、北 = z（m）。ゲームの側で始点を原点にし、全体を下流（+Z）へ回して、コースの距離に合わせて縮める
    data["path"] = r(race)
    data["pathBefore"] = r(before)
    data["pathAfter"] = r(after)
    data["pathSource"] = f"{spec['river']} {SOURCE}"
    with open(path, "w", encoding="utf-8") as fp:
        fp.write(dump(data))
    print("  wrote", course_id)


def dump(data):
    """コースの json を、今の書き方（区間は1行ずつ）で書く。"""
    lines = ["{"]
    keys = list(data.keys())
    for i, k in enumerate(keys):
        comma = "," if i < len(keys) - 1 else ""
        value = data[k]
        if k == "segments":
            lines.append('  "segments": [')
            for j, seg in enumerate(value):
                lines.append("    " + json.dumps(seg, ensure_ascii=False) + ("," if j < len(value) - 1 else ""))
            lines.append("  ]" + comma)
        else:
            lines.append(f"  {json.dumps(k, ensure_ascii=False)}: {json.dumps(value, ensure_ascii=False)}{comma}")
    lines.append("}")
    return "\n".join(lines) + "\n"


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "plot"
    only = sys.argv[2:] or list(RIVERS)
    for course_id in only:
        spec = RIVERS[course_id]
        try:
            if mode == "plot":
                plot(course_id, spec)
            elif mode == "write":
                write(course_id, spec)
        except RuntimeError as e:
            print("  NG", e)


if __name__ == "__main__":
    main()
