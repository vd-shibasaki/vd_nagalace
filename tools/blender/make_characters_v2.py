"""
キャラの作り直し（docs/19 段階1）: 全種族で共通の型（同じ頂点の数・並び・UV）を、設定画の形に合わせて変形して作る。

  blender -b --factory-startup --python tools/blender/make_characters_v2.py -- [key ...] [--ortho] [--preview] [--export]

共通の型（部品ごとに頂点の数が決まっている。種族が変わっても並びは同じなので、頂点ごとに混ぜれば中間の形になる）:
  葉   … 葉の付け根を中心にした放射状の格子（角度 LEAF_ANGLES × 輪 LEAF_RINGS）の薄い板。表と裏の2枚
          ・輪郭は うしろの絵の切り抜き（葉だけが写っている）から取り、丸めない
          ・角度は輪郭の長さと曲がりに合わせて配る（葉先・切れ込みに多く）。どの種族も真下から反時計回り
          ・板は真ん中が厚く、ふちが薄い。左右へ行くほど前へ反る（体を包む）
  体   … 丸いかたまり（超楕円体。経度 BODY_LON × 緯度 BODY_LAT）
  足   … 小さな丸 2つ（経度 FOOT_LON × 緯度 FOOT_LAT）
UV も型で決まっている（葉の裏 = 左下、葉の表 = 右下、体 = 左上、足 = 右上）。色のテクスチャも同じ割合で混ぜられる。

出力は Unity の外（art_work/characters_v2/ と ../shots/models/v2/）。Unity への取り込みは確認のあと。
"""

import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import naga_common as nc  # noqa: E402
import make_characters as mc  # noqa: E402
import make_characters_hull as hull  # noqa: E402
from naga_common import Vector  # noqa: E402

OUT_DIR = os.path.join(nc.PROJECT, "art_work", "characters_v2")
PREVIEW_DIR = os.path.normpath(os.path.join(nc.PROJECT, "..", "shots", "models", "v2"))
FACE_DIR = os.path.join(nc.PROJECT, "Assets", "NagaRace", "Art", "Textures", "Faces")  # 読むだけ

# ---- 共通の型（全種族で同じ。変えると混ぜられなくなる）
LEAF_ANGLES = 128
LEAF_RINGS = 10
BODY_LON = 24
BODY_LAT = 14
FOOT_LON = 12
FOOT_LAT = 8
TEX = 1024

# ---- 種族ごとの設定（m）
#   leaf.origin   葉の付け根（放射の中心）の高さ（全体の高さに対する割合）
#   leaf.thick    板の厚み（真ん中, ふち）
#   leaf.curl_max 左右のふちが前へ反る強さの上限（反り = curl × x²）
#   leaf.reach    体の高さで、葉のふちが前へ出てよい所（体の中心から前へ。負ならうしろ）
#   body          中心 (x, z), 半径 (x, y, z), 角の丸さ（2 = 楕円、大きいほど四角）。前後の位置は横の絵の前のふちに合わせる
#   feet          左右の位置 x, 半径 (x, y, z)
SPECIES = {
    "akane": {
        "height": 1.1,
        "leaf": {"origin": 0.2, "thick": (0.06, 0.022), "curl_max": 4.0, "reach": -0.05, "vein_depth": 0.006, "bridge": 1.3},
        "body": {"center": (0.0, 0.36), "radii": (0.42, 0.27, 0.33), "top": 0.42, "power": 2.1, "lean": 0.2},
        "feet": {"x": 0.27, "radii": (0.115, 0.125, 0.095)},
        "face_size": 0.72,
    },
}


# ============================================================
# 絵の読み込み（Blender の Python には PIL がないので bpy で読む）
# ============================================================

def load_rgb(path):
    a = hull.load_rgba(path)  # 上の行が 0
    return a


def frame_of(mask, height):
    """切り抜きの範囲: (上の行, 下の行, 1画素の大きさ m, 左右の中心の列)"""
    import numpy as np
    rows = np.where(mask.any(axis=1))[0]
    cols = np.where(mask.any(axis=0))[0]
    top, bottom = rows.min(), rows.max()
    return top, bottom, height / (bottom - top), (cols.min() + cols.max()) * 0.5


def bilinear(img, row, col):
    """img[h, w, c] を (row, col) の配列で引く。"""
    import numpy as np
    h, w = img.shape[:2]
    col = np.clip(col, 0, w - 1.001)
    row = np.clip(row, 0, h - 1.001)
    c0 = np.floor(col).astype(int)
    r0 = np.floor(row).astype(int)
    fc = (col - c0)[..., None]
    fr = (row - r0)[..., None]
    if img.ndim == 2:
        img = img[..., None]
    out = (img[r0, c0] * (1 - fc) * (1 - fr) + img[r0, c0 + 1] * fc * (1 - fr)
           + img[r0 + 1, c0] * (1 - fc) * fr + img[r0 + 1, c0 + 1] * fc * fr)
    return out


def gauss1d(a, sigma):
    import numpy as np
    if sigma <= 0:
        return a
    r = int(sigma * 3) + 1
    x = np.arange(-r, r + 1, dtype=np.float64)
    k = np.exp(-0.5 * (x / sigma) ** 2)
    k /= k.sum()
    return np.convolve(np.pad(a, r, mode="edge"), k, mode="valid")


def smax(a, b, k):
    import numpy as np
    h = np.clip(0.5 + 0.5 * (a - b) / k, 0.0, 1.0)
    return a * h + b * (1 - h) + k * h * (1 - h)


def smin(a, b, k):
    return -smax(-a, -b, k)


class Views:
    """4面の絵と切り抜き。世界の座標 (x, y, z) ⇔ 絵の画素の変換を持つ。"""

    def __init__(self, key, height):
        P = mc.PROJ_DIR
        self.H = height
        self.img, self.mask, self.vein, self.frame = {}, {}, {}, {}
        for name in ("front", "back", "left"):
            self.img[name] = load_rgb(os.path.join(P, f"{key}_{name}.png"))[:, :, :3]
            self.mask[name] = hull.smooth_mask(hull.load_mask(os.path.join(P, f"{key}_{name}_mask.png")), 1.5)
            self.vein[name] = load_rgb(os.path.join(P, f"{key}_{name}_vein.png"))[:, :, 0]
            self.frame[name] = frame_of(self.mask[name], height)

    def to_pixel(self, name, a, z):
        """a = 横の座標（front/back は x、left は y）。戻り値 (row, col)。"""
        top, bottom, px, mid = self.frame[name]
        sign = {"front": 1.0, "back": -1.0, "left": 1.0}[name]
        return bottom - z / px, mid + sign * a / px

    def inside(self, name, a, z):
        import numpy as np
        row, col = self.to_pixel(name, a, z)
        m = self.mask[name]
        r = np.clip(np.round(row).astype(int), 0, m.shape[0] - 1)
        c = np.clip(np.round(col).astype(int), 0, m.shape[1] - 1)
        ok = (row >= 0) & (row < m.shape[0]) & (col >= 0) & (col < m.shape[1])
        return m[r, c] & ok

    def sample(self, name, a, z, which="img"):
        row, col = self.to_pixel(name, a, z)
        src = {"img": self.img, "vein": self.vein}[which][name]
        return bilinear(src, row, col)


# ============================================================
# 葉
# ============================================================

class Leaf:
    """葉の輪郭（放射）と、板の曲がり方。"""

    def __init__(self, views, spec, body):
        import numpy as np
        self.v = views
        H = views.H
        L = spec["leaf"]
        self.oz = L["origin"] * H
        self.thick = L["thick"]
        self.vein_depth = L.get("vein_depth", 0.0)
        # 1. 細かい角度で、付け根から輪郭までの距離を測る（うしろの絵。最初に外へ出た所）
        n = 2048
        th = -math.pi / 2 + np.arange(n) / n * 2 * math.pi
        step = 0.0015
        rs = np.arange(0.0, H * 1.2, step)
        X = np.cos(th)[:, None] * rs[None, :]
        Z = self.oz + np.sin(th)[:, None] * rs[None, :]
        ins = views.inside("back", X, Z)
        out = ~ins
        out[:, 0] = False
        first_out = np.where(out.any(axis=1), out.argmax(axis=1), len(rs) - 1)
        R = np.maximum(rs[np.maximum(first_out - 1, 1)], 0.02)
        self.fine_th, self.fine_R = th, R
        # 切れ込みをならした輪郭（内側の輪に使う）。切れ込みの底より外へ出ないよう、ならしたあと元の距離で頭打ち
        sm = gauss1d(np.concatenate([R, R, R]), 160.0)[n:2 * n]
        self.smooth_R = gauss1d(np.concatenate([np.minimum(sm, R / 0.7)] * 3), 20.0)[n:2 * n]
        # 2. 輪郭の長さ＋曲がりで角度を配る（葉先・切れ込みに頂点を集める）
        px_ = np.cos(th) * R
        pz_ = np.sin(th) * R
        seg = np.hypot(np.diff(px_, append=px_[:1]), np.diff(pz_, append=pz_[:1]))
        d1 = np.stack([np.roll(px_, -1) - px_, np.roll(pz_, -1) - pz_], 1)
        d0 = np.stack([px_ - np.roll(px_, 1), pz_ - np.roll(pz_, 1)], 1)
        ang = np.abs(np.arctan2(d0[:, 0] * d1[:, 1] - d0[:, 1] * d1[:, 0], (d0 * d1).sum(1)))
        ang = gauss1d(np.concatenate([ang, ang, ang]), 2.0)[n:2 * n]
        w = seg + ang * 0.06
        cum = np.concatenate([[0.0], np.cumsum(w)])
        targets = np.arange(LEAF_ANGLES) / LEAF_ANGLES * cum[-1]
        idx = np.searchsorted(cum, targets, side="right") - 1
        frac = (targets - cum[idx]) / np.maximum(w[idx], 1e-9)
        self.theta = th[idx] + frac * (2 * math.pi / n)
        self.R = np.interp(self.theta, np.concatenate([th, [th[0] + 2 * math.pi]]), np.concatenate([R, [R[0]]]))
        # 葉先（輪郭の距離の山）の角度 = 主な葉脈の向き
        rr = gauss1d(np.concatenate([R, R, R]), 6.0)[n:2 * n]
        peaks = [i for i in range(n) if rr[i] >= rr[i - 1] and rr[i] >= rr[(i + 1) % n] and rr[i] > 0.25 * H]
        self.vein_th = th[peaks] if peaks else np.array([math.pi / 2])

        # 3. 板の曲がり: 中心の筋（横の絵のいちばんうしろ）と、左右の反り（高さごと）
        zs = np.linspace(0.0, H, 240)
        left = views.mask["left"]
        top, bottom, spx, smid = views.frame["left"]
        rear = np.full(len(zs), np.nan)
        front = np.full(len(zs), np.nan)
        for k, z in enumerate(zs):
            row = int(np.clip(round(bottom - z / spx), 0, left.shape[0] - 1))
            cols = np.where(left[row])[0]
            if len(cols):
                rear[k] = (cols.max() - smid) * spx
                front[k] = (cols.min() - smid) * spx
        ok = ~np.isnan(rear)
        rear = np.interp(zs, zs[ok], rear[ok])
        front = np.interp(zs, zs[ok], front[ok])
        rear = gauss1d(rear, 4.0)
        # 葉のふちが前へ出てよい所: 体の高さでは体の中心＋reach、体より上は横の絵の前のふち
        bx, by, bz, ax, ay, az = body
        tb = np.clip((zs - (bz + az * 0.55)) / (az * 0.6), 0.0, 1.0)
        tb = tb * tb * (3 - 2 * tb)
        limit = (by + L["reach"]) * (1 - tb) + (front + 0.03) * tb
        # 高さごとの葉の半幅（うしろの絵）
        half = np.zeros(len(zs))
        back = views.mask["back"]
        btop, bbot, bpx, bmid = views.frame["back"]
        for k, z in enumerate(zs):
            row = int(np.clip(round(bbot - z / bpx), 0, back.shape[0] - 1))
            cols = np.where(back[row])[0]
            if len(cols):
                half[k] = max(abs(cols.min() - bmid), abs(cols.max() - bmid)) * bpx
        half = gauss1d(np.maximum(half, 0.12), 6.0)
        # 反りの深さ（高さごと。葉の半幅の所で limit まで前へ出る）
        curl = np.clip(rear - self.thick[0] * 0.5 - limit, 0.0, None)
        curl = np.minimum(curl, L["curl_max"] * half ** 2)
        curl = gauss1d(curl, 8.0)
        self.zs, self.rear, self.curl, self.front, self.half = zs, rear, curl, gauss1d(front, 3.0), half
        self.body = body
        self.body_power = spec["body"]["power"]
        self.body_lean = spec["body"].get("lean", 0.0)
        self.body_top = spec["body"].get("top", body[5])
        self.bridge = L.get("bridge", 0.0)

    def polar(self, s, th):
        """放射の座標 → 葉の板の (x, z)。内側の輪は なめらかな輪郭（切れ込みをならしたもの）に沿わせ、
        外へ行くほど本当の輪郭に近づける（内側の輪が星形に波打つと、ふくらみに放射状の筋が出るため）。"""
        import numpy as np
        ths = np.concatenate([self.fine_th, [self.fine_th[0] + 2 * math.pi]])
        R = np.interp(th, ths, np.concatenate([self.fine_R, [self.fine_R[0]]]), period=2 * math.pi)
        Rs = np.interp(th, ths, np.concatenate([self.smooth_R, [self.smooth_R[0]]]), period=2 * math.pi)
        w = np.clip((s - 0.45) / 0.55, 0, 1)
        w = w * w * (3 - 2 * w)
        r = s * (Rs + (R - Rs) * w)
        return r * np.cos(th), self.oz + r * np.sin(th)

    def center(self, s, th):
        """放射の座標 (s: 0=付け根 1=ふち, th) → 板の中心の (x, y, z)。体のうしろへ回り込む所は体より後ろへ押し出す。"""
        import numpy as np
        x, z = self.polar(s, th)
        rear = np.interp(z, self.zs, self.rear)
        curl = np.interp(z, self.zs, self.curl)
        half = np.interp(z, self.zs, self.half)
        # 半幅の所で 1。それより外（葉先が半幅より外へ出た所）は前へ行き過ぎないよう頭打ちにする
        k = 1.5
        g = (1 - np.exp(-k * (x / half) ** 2)) / (1 - math.exp(-k))
        y = rear - self.thick[0] * 0.5 - curl * g
        # 体の背中より前に出ない（葉の裏から体が透けて見えないように）
        bx, by, bz, ax, ay, az = self.body
        p = self.body_power
        azz = np.where(z > bz, self.body_top, az)
        q = 1.0 - np.abs((x - bx) / (ax * 1.04)) ** p - np.abs((z - bz) / (azz * 1.04)) ** p
        back = by + ay * 1.04 * np.clip(q, 0, 1) ** (1 / p)
        back = np.where(q > 0, back, -9.0)
        y = smax(y, back + self.half_thickness(s, th) + 0.008, 0.04)
        return x, y, z

    def surface(self, s, th, side):
        """板の表（side=-1。前）または裏（+1。うしろ。葉脈の溝つき）の (x, y, z)。"""
        import numpy as np
        x, y, z = self.center(s, th)
        ht = self.half_thickness(s, th) * np.where(s >= 0.999, 0.0, 1.0)
        if side > 0:
            return x, y + ht - self.vein_groove(s, th), z
        yf = y - ht
        if self.bridge <= 0:
            return x, yf, z
        # 体のまわりの丸み: 体を大きくした丸い面まで、葉の表を前へふくらませる（顔が葉の真ん中に乗って見えるように。
        # 体のふちが葉の前で段にならない）。ふちの輪は板のまま
        bx, by, bz, ax, ay, az = self.body
        p = self.body_power
        sx, sz = self.bridge, self.bridge * 1.1
        azz = np.where(z > bz, self.body_top * sz, az * sx)
        q = 1.0 - np.abs((x - bx) / (ax * sx)) ** p - np.abs((z - bz) / azz) ** p
        up = np.clip((z - bz) / (self.body_top * sz), 0, 1)
        env = by - ay * np.clip(q, 0, 1) ** (1 / p) + self.body_lean * up ** 2 + 0.01
        env = np.where(q > 0, env, 9.0)
        fade = 1.0 - np.clip(s, 0, 1) ** 8
        env = env * fade + (yf + 1.0) * (1 - fade)
        return x, smin(yf, env, 0.06), z

    def half_thickness(self, s, th):
        """板の半分の厚み。真ん中が厚く、ふちは薄い。主な葉脈の上は少し盛り上がる（裏で溝に見える）"""
        import numpy as np
        t0, t1 = self.thick
        t = t1 + (t0 - t1) * (1 - s ** 2)
        # ふちは丸く（ぷっくりした板。いちばん外の輪だけで閉じる）
        return t * 0.5 * np.sqrt(np.clip(1 - s ** 10, 0, 1)) ** 0.5

    def vein_groove(self, s, th):
        """主な葉脈（付け根から葉先へ）に沿った溝の深さ。"""
        import numpy as np
        if self.vein_depth <= 0:
            return np.zeros_like(s)
        d = np.abs(((th[..., None] - self.vein_th[None, :]) + math.pi) % (2 * math.pi) - math.pi).min(axis=-1)
        width = 0.05
        return self.vein_depth * np.exp(-(d / width) ** 2) * np.clip(s * 4, 0, 1) * (1 - s ** 4)


# ============================================================
# 体
# ============================================================

def body_point(geo, spec_body, la, lo):
    """体の表面の点（la: 緯度 -π/2〜π/2、lo: 経度。lo=-π/2 が正面）。上ほど うしろへ反る（lean）。下は少し平ら。"""
    import numpy as np
    bx, by, bz, ax, ay, az = geo
    e = 2.0 / spec_body["power"]
    sg = lambda t: np.sign(t) * np.abs(t) ** e  # noqa: E731
    x = bx + ax * sg(np.cos(la)) * sg(np.cos(lo))
    y = by + ay * sg(np.cos(la)) * sg(np.sin(lo))
    azt = spec_body.get("top", az)
    sl = sg(np.sin(la))
    z = bz + np.where(sl > 0, azt, az) * sl
    up = np.clip((z - bz) / azt, 0, 1)
    # 前の面だけ上ほどうしろへ（背中は動かさない。葉の板を押し出さないように）
    y = y + spec_body.get("lean", 0.0) * up ** 2 * np.clip((1 - np.sin(lo)) * 0.5, 0, 1)
    floor = 0.05
    z = np.where(z < floor, floor + (z - floor) * 0.35, z)
    return x, y, z


# ============================================================
# 共通の型の形を作る
# ============================================================

def ring_s():
    import numpy as np
    j = np.arange(1, LEAF_RINGS + 1)
    return (j / LEAF_RINGS) ** 0.85


def build_template(spec, views):
    """
    戻り値: (頂点 [n,3], 面 [[i..]], UV [n,2], マスク [n,2], 部品の範囲 dict, 補助情報)
    頂点の並びは spec によらない（共通の型）。
    """
    import numpy as np
    H = spec["height"]
    verts, uvs, masks, faces = [], [], [], []
    parts = {}

    def add(vs, us, ms):
        base = sum(len(v) for v in verts)
        verts.append(np.asarray(vs, np.float64))
        uvs.append(np.asarray(us, np.float64))
        masks.append(np.asarray(ms, np.float64))
        return base

    # ---- 体（前後の位置: 横の絵の、体の中心の高さでの前のふち＋半径）
    b = spec["body"]
    bx, bz = b["center"]
    ax, ay, az = b["radii"]
    top, bottom, spx, smid = views.frame["left"]
    row = int(round(bottom - bz / spx))
    cols = np.where(views.mask["left"][row])[0]
    by = (cols.min() - smid) * spx + ay
    body_geo = (bx, by, bz, ax, ay, az)

    leaf = Leaf(views, spec, body_geo)

    # ---- 葉（裏 = +Y 向き、表 = -Y 向き）
    s_r = ring_s()
    th = leaf.theta
    S, TH = np.meshgrid(s_r, th, indexing="ij")  # [ring, angle]
    for side, sign, uc in (("leaf_back", 1.0, (0.25, 0.25)), ("leaf_front", -1.0, (0.75, 0.25))):
        # ふちの輪（最後の輪）は表裏で同じ位置（厚み 0）にして閉じる
        x_, y_, z_ = leaf.surface(S, TH, sign)
        pts = np.stack([x_, y_, z_], -1).reshape(-1, 3)
        c = leaf.surface(np.zeros(1), np.zeros(1), sign)
        center = np.array([[c[0][0], c[1][0], c[2][0]]])
        uvp = np.stack([uc[0] + 0.24 * S * np.cos(TH), uc[1] + 0.24 * S * np.sin(TH)], -1).reshape(-1, 2)
        base = add(np.concatenate([center, pts]), np.concatenate([[uc], uvp]), np.tile([1.0, 0.0], (len(pts) + 1, 1)))
        A = LEAF_ANGLES
        vid = lambda j, i: base + 1 + j * A + (i % A)  # noqa: E731
        fs = []
        for i in range(A):
            fs.append([base, vid(0, i), vid(0, i + 1)])
        for j in range(LEAF_RINGS - 1):
            for i in range(A):
                fs.append([vid(j, i), vid(j + 1, i), vid(j + 1, i + 1), vid(j, i + 1)])
        # この並びのままだと面は -Y（前）を向く。裏（+Y を向く）は逆回りにする
        if sign > 0:
            fs = [f[::-1] for f in fs]
        faces.extend(fs)
        parts[side] = (base, base + 1 + len(pts))

    # ---- 体（超楕円体）
    lon = np.arange(BODY_LON + 1) / BODY_LON * 2 * math.pi            # つなぎ目のため1列多い
    lat = -math.pi / 2 + np.arange(1, BODY_LAT) / BODY_LAT * math.pi   # 極を除く
    LA, LO = np.meshgrid(lat, lon, indexing="ij")
    px, py, pz = body_point(body_geo, b, LA, LO)
    ring = np.stack([px, py, pz], -1).reshape(-1, 3)
    ruv = np.stack([LO / (2 * math.pi) * 0.5, 0.5 + (LA + math.pi / 2) / math.pi * 0.5], -1).reshape(-1, 2)
    poles = []
    pole_uv = []
    for zsign in (-1, 1):
        ppx, ppy, ppz = body_point(body_geo, b, np.array(zsign * math.pi / 2), np.array(0.0))
        for i in range(BODY_LON):
            poles.append([float(ppx), float(ppy), float(ppz)])
            pole_uv.append([(i + 0.5) / BODY_LON * 0.5, 0.5 if zsign < 0 else 1.0])
    base = add(np.concatenate([ring, poles]), np.concatenate([ruv, pole_uv]), np.zeros((len(ring) + len(poles), 2)))
    W = BODY_LON + 1
    rid = lambda j, i: base + j * W + i  # noqa: E731
    nb = BODY_LAT - 1
    pbase = base + len(ring)
    for j in range(nb - 1):
        for i in range(BODY_LON):
            faces.append([rid(j, i), rid(j, i + 1), rid(j + 1, i + 1), rid(j + 1, i)])
    for i in range(BODY_LON):
        faces.append([pbase + i, rid(0, i + 1), rid(0, i)])                          # 下の極
        faces.append([pbase + BODY_LON + i, rid(nb - 1, i), rid(nb - 1, i + 1)])     # 上の極
    parts["body"] = (base, base + len(ring) + len(poles))

    # ---- 足
    f = spec["feet"]
    rx, ry, rz = f["radii"]
    fy = by - ay * 0.45
    feet_info = []
    for n_, sx in enumerate((1, -1)):
        fx = sx * f["x"]
        lon = np.arange(FOOT_LON + 1) / FOOT_LON * 2 * math.pi
        lat = -math.pi / 2 + np.arange(1, FOOT_LAT) / FOOT_LAT * math.pi
        LA, LO = np.meshgrid(lat, lon, indexing="ij")
        ring = np.stack([fx + rx * np.cos(LA) * np.cos(LO), fy + ry * np.cos(LA) * np.sin(LO), rz + rz * np.sin(LA)], -1).reshape(-1, 3)
        u0 = 0.5 + 0.25 * n_
        ruv = np.stack([u0 + LO / (2 * math.pi) * 0.25, 0.5 + (LA + math.pi / 2) / math.pi * 0.25], -1).reshape(-1, 2)
        poles = [[fx, fy, 0.0]] * FOOT_LON + [[fx, fy, 2 * rz]] * FOOT_LON
        pole_uv = [[u0 + (i + 0.5) / FOOT_LON * 0.25, 0.5] for i in range(FOOT_LON)] + \
                  [[u0 + (i + 0.5) / FOOT_LON * 0.25, 0.75] for i in range(FOOT_LON)]
        base = add(np.concatenate([ring, poles]), np.concatenate([ruv, pole_uv]), np.zeros((len(ring) + len(poles), 2)))
        W = FOOT_LON + 1
        nb = FOOT_LAT - 1
        pbase = base + len(ring)
        for j in range(nb - 1):
            for i in range(FOOT_LON):
                faces.append([base + j * W + i, base + j * W + i + 1, base + (j + 1) * W + i + 1, base + (j + 1) * W + i])
        for i in range(FOOT_LON):
            faces.append([pbase + i, base + i + 1, base + i])
            faces.append([pbase + FOOT_LON + i, base + (nb - 1) * W + i, base + (nb - 1) * W + i + 1])
        parts[f"foot{n_}"] = (base, base + len(ring) + len(poles))
        feet_info.append((fx, fy, rz, max(rx, ry, rz)))

    info = {"leaf": leaf, "body": body_geo, "feet": feet_info}
    return np.concatenate(verts), faces, np.concatenate(uvs), np.concatenate(masks), parts, info


# ============================================================
# テクスチャ（UV が型で決まっているので、画素から直接 形の上の点を求めて色を決める）
# ============================================================

def bake(views, spec, info, path):
    import numpy as np
    import bpy
    H = spec["height"]
    leaf = info["leaf"]
    bx, by, bz, ax, ay, az = info["body"]
    T = TEX
    rgba = np.zeros((T, T, 4), np.float32)
    v, u = np.meshgrid((np.arange(T) + 0.5) / T, (np.arange(T) + 0.5) / T, indexing="ij")  # v: 下から

    # ---- 葉。裏 = うしろの絵（葉の板の x, z はうしろの絵の位置そのもの）。
    #      表 = 正面の絵と横の絵を、面の向きで混ぜる（真ん中の生成りから、ふちの朱へのグラデーションは正面の絵のまま）
    for uc, side in (((0.25, 0.25), 1), ((0.75, 0.25), -1)):
        sel = (np.abs(u - uc[0]) < 0.25) & (np.abs(v - uc[1]) < 0.25)
        qx, qz = (u[sel] - uc[0]) / 0.24, (v[sel] - uc[1]) / 0.24
        s = np.clip(np.hypot(qx, qz), 0.0, 1.0) * 0.985
        th = np.arctan2(qz, qx)
        x, y, z = leaf.surface(s, th, side)
        if side > 0:
            col = views.sample("back", x, z)[:, :3]
            vein = views.sample("back", x, z, "vein")[:, 0]
        else:
            # 面の向き（差分で求める）
            e = 1e-3
            p0 = np.stack([x, y, z], -1)
            p1 = np.stack(leaf.surface(np.clip(s + e, 0, 1), th, side), -1)
            p2 = np.stack(leaf.surface(s, th + e, side), -1)
            n = np.cross(p1 - p0, p2 - p0)
            n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
            n *= np.where(n[:, 1:2] > 0, -1.0, 1.0)   # 表は -Y 側を向く
            wf = np.clip(-n[:, 1], 0, 1) ** 2
            ws = np.clip(np.abs(n[:, 0]), 0, 1) ** 2
            tot = np.maximum(wf + ws, 1e-6)
            cf = views.sample("front", x, z)[:, :3]
            vf = views.sample("front", x, z, "vein")[:, 0]
            # 横の絵は左面（+X 側から見た絵）。-X 側は左右対称として同じ絵を使う
            cs = views.sample("left", y, z)[:, :3]
            vs = views.sample("left", y, z, "vein")[:, 0]
            col = (cf * wf[:, None] + cs * ws[:, None]) / tot[:, None]
            vein = (vf * wf + vs * ws) / tot
        rgba[sel, :3] = col
        rgba[sel, 3] = vein

    # ---- 体（正面の絵と横の絵を面の向きで混ぜる。うしろ・下は体の地の色）
    sel = v >= 0.5
    lo = u[sel] / 0.5 * 2 * math.pi
    la = np.clip(-math.pi / 2 + (v[sel] - 0.5) / 0.5 * math.pi, -1.55, 1.55)
    x, y, z = body_point(info["body"], spec["body"], la, lo)
    e = 1e-3
    p0 = np.stack([x, y, z], -1)
    p1 = np.stack(body_point(info["body"], spec["body"], la + e, lo), -1)
    p2 = np.stack(body_point(info["body"], spec["body"], la, lo + e), -1)
    n = np.cross(p2 - p0, p1 - p0)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    n *= np.where(((p0 - np.array([bx, by, bz])) * n).sum(1, keepdims=True) < 0, -1.0, 1.0)  # 外向き
    cxs = np.linspace(-ax * 0.5, ax * 0.5, 21)
    czs = np.linspace(bz - az * 0.2, bz + az * 0.4, 21)
    CX, CZ = np.meshgrid(cxs, czs)
    ref = views.sample("front", CX.ravel(), CZ.ravel())[:, :3]
    lum_ref = ref.max(axis=1)
    base_col = ref[lum_ref >= np.percentile(lum_ref, 40)].mean(axis=0)
    wf = np.clip(-n[:, 1], 0, 1) ** 2
    ws = np.clip(np.abs(n[:, 0]), 0, 1) ** 2
    wb = np.clip(n[:, 1], 0, 1) ** 2 + np.clip(-n[:, 2], 0, 1) ** 2 * 0.5
    tot = np.maximum(wf + ws + wb, 1e-6)
    cf = views.sample("front", x, z)[:, :3]
    cs = views.sample("left", y, z)[:, :3]
    col = (cf * wf[:, None] + cs * ws[:, None] + base_col[None, :] * wb[:, None]) / tot[:, None]
    rgba[sel, :3] = col
    rgba[sel, 3] = 0.0

    # ---- 足（正面の絵の足の色。上ほど明るい）
    fx, fy, rz, _ = info["feet"][0]
    pts_x = np.linspace(-0.04, 0.04, 9) + abs(fx)
    pts_z = np.linspace(rz * 0.6, rz * 1.2, 9)
    PX, PZ = np.meshgrid(pts_x, pts_z)
    foot_col = views.sample("front", PX.ravel(), PZ.ravel())[:, :3].mean(axis=0)
    sel = (v < 0.75) & (v >= 0.5) & (u >= 0.5)
    t = (v[sel] - 0.5) / 0.25
    rgba[sel, :3] = foot_col[None, :] * (0.82 + 0.3 * t[:, None])
    rgba[sel, 3] = 0.0

    img = bpy.data.images.new(os.path.basename(path), T, T, alpha=True)
    img.pixels.foreach_set(np.clip(rgba, 0, 1).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save()
    print(f"  baked -> {path}")
    return img


# ============================================================
# 組み立て
# ============================================================

def make_object(name, verts, faces, uvs, masks):
    import bpy
    obj = nc.mesh_object(name, [tuple(p) for p in verts], [tuple(f) for f in faces])
    mesh = obj.data
    uv = mesh.uv_layers.new(name="UV")
    mk = mesh.uv_layers.new(name="Mask")
    for loop in mesh.loops:
        uv.data[loop.index].uv = uvs[loop.vertex_index]
        mk.data[loop.index].uv = masks[loop.vertex_index]
    mesh.uv_layers.active = uv
    nc.shade_smooth(obj)
    return obj


def build(key, args):
    import bpy
    nc.reset()
    spec = SPECIES[key]
    H = spec["height"]
    views = Views(key, H)
    verts, faces, uvs, masks, parts, info = build_template(spec, views)
    tris = sum(len(f) - 2 for f in faces)
    print(f"[{key}] verts={len(verts)} tris={tris} parts={ {k: v[1] - v[0] for k, v in parts.items()} }")
    obj = make_object("Body", verts, faces, uvs, masks)
    nc.paint(obj, lambda co, n: (1.0, 1.0, 1.0))

    # 顔の曲面（体だけに当てる。葉はうしろなので当たらない）
    face_table = hull.load_face_table()
    fcx, fcy, frx, fry = face_table.get(key, {}).get("front", face_table["default"]["front"])
    face_z = (1.0 - fcy) * H
    size = spec["face_size"]
    face = nc.face_patch(obj, (0.0, face_z), size, size, steps=28, offset=0.012)

    os.makedirs(OUT_DIR, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    mc.BAKED = bake(views, spec, info, os.path.join(OUT_DIR, f"tex_{key}.png"))
    mc.ATLAS_OVERRIDE = os.path.join(FACE_DIR, f"face_{key}.png")
    mc.PREVIEW_DIR = PREVIEW_DIR
    if "--ortho" in args:
        mc.render_ortho(key, obj, face)
    if "--preview" in args:
        render_preview(key, obj, face)
    nc.save_blend(os.path.join(OUT_DIR, f"chr_{key}.blend")) if "--blend" in args else None
    if "--export" in args:
        export(key, obj, face, info, H)


def render_preview(key, body, face):
    import bpy
    for o in list(bpy.data.objects):
        if o.type in ("CAMERA", "LIGHT") or o.name == "Ground":
            bpy.data.objects.remove(o)
    body.data.materials.clear()
    body.data.materials.append(mc.body_material())
    face.data.materials.clear()
    face.data.materials.append(nc.face_material(mc.atlas_path(key), cell=0))
    cam = nc.setup_preview_scene((720, 720))
    nc.render_views(cam, body, os.path.join(PREVIEW_DIR, key),
                    [("front", 0, 6), ("left", -90, 6), ("back", 180, 6), ("q34", -35, 18), ("race", 180, 28)], distance=6.0)


def export(key, body, face, info, H):
    import rig_character as rc
    from mathutils import Matrix
    flip = Matrix.Rotation(math.pi, 4, "Z")
    for o in (body, face):
        o.data.transform(flip)
        o.data.update()
    feet = [(-x, -y, z, r) for (x, y, z, r) in info["feet"]]
    fv = [v.co for v in face.data.vertices]
    face_center = (sum(v.y for v in fv) / len(fv), sum(v.z for v in fv) / len(fv))
    arm = rc.rig(body, face, H, feet, face_center)
    path = os.path.join(OUT_DIR, f"chr_{key}.fbx")
    rc.export_fbx(path, [body, face], arm)
    print(f"  rigged -> {path}")


def main():
    args = nc.args()
    keys = [k for k in args if not k.startswith("--")] or list(SPECIES.keys())
    for key in keys:
        build(key, args)


if __name__ == "__main__":
    main()
