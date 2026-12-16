import math
import numpy as np
from sdf import Sculpt, v3, euler, look_rotation, noise, fbm, smin, smax, smoothstep, inv_lerp, mix

MSkin, MLips, MHair, MBrow, MShirt, MTrousers, MShoes, MApron, MCoat = range(9)
MNails, MMouth, MTeeth, MBelt, MTie, MSole, MSocket = range(9, 16)
NMAT = 16

RIG = ["Hips", "Abdomen", "Torso", "Neck", "Head",
       "Shoulder.L", "UpperArm.L", "LowerArm.L", "Fist.L",
       "Shoulder.R", "UpperArm.R", "LowerArm.R", "Fist.R",
       "UpperLeg.L", "LowerLeg.L", "Foot.L", "UpperLeg.R", "LowerLeg.R", "Foot.R"]
NBONES = len(RIG)
BHips, BAbd, BTorso, BNeck, BHead = 0, 1, 2, 3, 4


def BSh(s): return 5 + 4 * s
def BUa(s): return 6 + 4 * s
def BLa(s): return 7 + 4 * s
def BFi(s): return 8 + 4 * s
def BUl(s): return 13 + 3 * s
def BLl(s): return 14 + 3 * s
def BFt(s): return 15 + 3 * s
def Sx(s): return -1.0 if s == 0 else 1.0


def norm(v):
    v = np.asarray(v, float)
    return v / max(np.linalg.norm(v), 1e-12)


def lerp(a, b, t):
    return np.asarray(a, float) + (np.asarray(b, float) - np.asarray(a, float)) * t


def g2l(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def srgb(r, g, b, s):
    return np.array([*g2l([r, g, b]), s])


PALETTE = {
    'Sasha': {MSkin: srgb(0.84, 0.66, 0.56, 0.3), MLips: srgb(0.72, 0.45, 0.42, 0.55), MHair: srgb(0.15, 0.1, 0.075, 0.34),
              MBrow: srgb(0.13, 0.09, 0.07, 0.3), MShirt: srgb(0.26, 0.31, 0.38, 0.12), MTrousers: srgb(0.15, 0.15, 0.17, 0.1),
              MShoes: srgb(0.14, 0.1, 0.08, 0.65), MApron: srgb(0.4, 0.27, 0.17, 0.22), MBelt: srgb(0.2, 0.13, 0.08, 0.5)},
    'Arkady': {MSkin: srgb(0.83, 0.67, 0.6, 0.27), MLips: srgb(0.68, 0.47, 0.45, 0.45), MHair: srgb(0.68, 0.67, 0.64, 0.4),
               MBrow: srgb(0.55, 0.53, 0.5, 0.3), MShirt: srgb(0.86, 0.85, 0.8, 0.15), MCoat: srgb(0.42, 0.33, 0.24, 0.1),
               MTrousers: srgb(0.3, 0.3, 0.31, 0.1), MShoes: srgb(0.32, 0.18, 0.09, 0.7), MTie: srgb(0.45, 0.1, 0.1, 0.2)},
    'Monster': {MSkin: srgb(0.5, 0.52, 0.46, 0.42), MLips: srgb(0.35, 0.25, 0.27, 0.6), MHair: srgb(0.12, 0.11, 0.1, 0.4),
                MBrow: srgb(0.12, 0.11, 0.1, 0.3), MTrousers: srgb(0.19, 0.17, 0.15, 0.12), MCoat: srgb(0.16, 0.14, 0.13, 0.1),
                MNails: srgb(0.18, 0.15, 0.09, 0.75), MMouth: srgb(0.035, 0.008, 0.008, 0.35), MTeeth: srgb(0.62, 0.56, 0.4, 0.6),
                MSocket: srgb(0.02, 0.012, 0.012, 0.3)},
}
DEFAULTS = {MNails: srgb(0.85, 0.7, 0.66, 0.75), MMouth: srgb(0.22, 0.06, 0.06, 0.6), MTeeth: srgb(0.85, 0.82, 0.72, 0.6),
            MSole: srgb(0.08, 0.07, 0.06, 0.2), MSocket: srgb(0.1, 0.06, 0.05, 0.4), MBelt: srgb(0.12, 0.08, 0.06, 0.5)}


def palette(look, mat):
    p = PALETTE[look]
    if mat in p:
        return p[mat]
    if mat in DEFAULTS:
        return DEFAULTS[mat]
    return p[MSkin]


def MAT_TYPE(mat):
    if mat in (MHair, MBrow):
        return 2.0
    if mat in (MShirt, MTrousers, MApron, MCoat):
        return 1.0
    if mat == MTie:
        return 4.0
    if mat in (MShoes, MNails, MMouth, MTeeth, MBelt, MSole, MSocket):
        return 3.0
    return 0.0


def blob(q, c, r):
    return np.exp(-np.sum((q - np.asarray(c)) ** 2, axis=1) / (r * r))


def lerpc(c, target, t):
    t = np.asarray(t, float)[:, None] if np.ndim(t) else t
    return c + (np.asarray(target) - c) * t


def vertex_color(look, mat, p, hp, part):
    n = len(p)
    c = np.tile(palette(look, mat), (n, 1))
    q = p - hp
    a = c[:, 3:4].copy()
    if mat == MSkin:
        if look == 'Monster':
            mott = fbm(p * 11.0)
            c = lerpc(c, srgb(0.42, 0.33, 0.38, 0), np.clip((mott - 0.45) * 2.2, 0, 1))
            vein = np.clip(1 - np.abs(noise(p * 26.0) - 0.5) * 22.0, 0, 1)
            c = lerpc(c, srgb(0.2, 0.24, 0.3, 0), vein * 0.75)
            rot = np.clip((fbm(p * 5.0 + 9.0) - 0.6) * 3.0, 0, 1)
            c = lerpc(c, srgb(0.3, 0.25, 0.16, 0), rot * 0.6)
            if part == 1:
                qa = np.stack([np.abs(q[:, 0]), q[:, 1], q[:, 2]], 1)
                c = lerpc(c, srgb(0.12, 0.08, 0.09, 0), blob(qa, [0.033, 0.083, 0.085], 0.028) * 0.85)
                c = lerpc(c, srgb(0.25, 0.12, 0.12, 0), blob(q, [0, -0.01, 0.095], 0.035) * 0.6)
            if part == 2:
                c = lerpc(c, srgb(0.3, 0.26, 0.24, 0), 0.35)
            c[:, 3:4] = a
            return c
        qa = np.stack([np.abs(q[:, 0]), q[:, 1], q[:, 2]], 1)
        c = c * (0.9 + fbm(p * 30.0) * 0.2)[:, None]
        mott = fbm(p * 9.0 + 3.0)
        c = lerpc(c, srgb(0.78, 0.48, 0.45, 0), np.clip((mott - 0.48) * 2.5, 0, 1) * 0.34)
        c = lerpc(c, srgb(0.84, 0.7, 0.55, 0), np.clip((0.45 - mott) * 2.5, 0, 1) * 0.22)
        pores = np.clip((noise(p * 420.0) - 0.6) * 3.0, 0, 1)
        c = c * (1.0 - pores * 0.06)[:, None]
        freck = np.clip((noise(p * 210.0) - 0.72) * 6.0, 0, 1)
        c = lerpc(c, srgb(0.62, 0.44, 0.36, 0), freck * 0.26)
        if part == 1:
            c = lerpc(c, srgb(0.85, 0.5, 0.46, 0), blob(q, [0, 0.045, 0.125], 0.012) * 0.3)
            c = lerpc(c, srgb(0.6, 0.47, 0.5, 0), blob(qa, [0.03, 0.06, 0.085], 0.012) * 0.3)
            c = lerpc(c, srgb(0.84, 0.54, 0.5, 0), blob(qa, [0.075, 0.07, -0.015], 0.03) * 0.3)
            c = lerpc(c, srgb(0.82, 0.6, 0.56, 0), blob(q, [0, 0.13, 0.08], 0.03) * 0.12)
            warm = srgb(0.86, 0.52, 0.47, 0)
            c = lerpc(c, warm, blob(qa, [0.045, 0.052, 0.075], 0.024) * 0.4)
            c = lerpc(c, warm, blob(q, [0, 0.035, 0.115], 0.014) * 0.35)
            c = lerpc(c, warm, blob(qa, [0.08, 0.06, -0.01], 0.025) * 0.45)
            c = lerpc(c, srgb(0.6, 0.47, 0.48, 0), blob(qa, [0.031, 0.068, 0.086], 0.011) * 0.5)
            c = lerpc(c, srgb(0.55, 0.42, 0.44, 0), blob(qa, [0.031, 0.093, 0.09], 0.01) * 0.25)
            brow = np.exp(-(((qa[:, 0] - 0.034) / 0.02) ** 2 + ((q[:, 1] - 0.1025 + 0.06 * (qa[:, 0] - 0.034) ** 2 * 40) / 0.0045) ** 2)) * inv_lerp(0.07, 0.09, q[:, 2])
            c = lerpc(c, palette(look, MBrow), brow * 0.35)
            if look == 'Sasha':
                jaw = inv_lerp(0.045, 0.012, q[:, 1]) * inv_lerp(-0.075, -0.035, q[:, 1])
                front = inv_lerp(0.0, 0.05, q[:, 2])
                lip = blob(q, [0, 0.003, 0.104], 0.018)
                stub = jaw * front * (1 - lip * 0.85) + blob(q, [0, 0.018, 0.11], 0.012) * 0.8
                c = lerpc(c, srgb(0.48, 0.42, 0.4, 0), np.clip(stub, 0, 1) * 0.38)
            if look == 'Arkady':
                spots = np.clip((noise(p * 140.0) - 0.78) * 5, 0, 1) * inv_lerp(0.08, 0.16, q[:, 1])
                c = lerpc(c, srgb(0.62, 0.46, 0.36, 0), spots * 0.5)
                c = lerpc(c, srgb(0.7, 0.5, 0.47, 0), blob(qa, [0.04, 0.045, 0.08], 0.02) * 0.25)
                jaw = inv_lerp(0.04, 0.012, q[:, 1]) * inv_lerp(-0.075, -0.035, q[:, 1]) * inv_lerp(0.0, 0.05, q[:, 2])
                c = lerpc(c, srgb(0.6, 0.52, 0.5, 0), jaw * 0.18)
                c = lerpc(c, srgb(0.78, 0.48, 0.45, 0), blob(qa, [0.012, 0.06, 0.1], 0.008) * 0.25)
        if part == 2:
            c = lerpc(c, srgb(0.86, 0.58, 0.52, 0), 0.12)
        if part == 0:
            c = lerpc(c, srgb(0.82, 0.58, 0.52, 0), np.clip((fbm(p * 5.0) - 0.45) * 2, 0, 1) * 0.15)
        gloss = 0.75 + fbm(p * 40.0 + 7.0) * 0.5
        if part == 1:
            gloss = gloss + blob(q, [0, 0.06, 0.115], 0.02) * 0.35 + blob(q, [0, 0.12, 0.09], 0.025) * 0.2
        c[:, 3:4] = a * gloss[:, None]
        return c
    if mat == MLips:
        edge = smoothstep(0.0, 0.006, np.abs(q[:, 0]) - 0.012)
        c = lerpc(c, palette(look, MSkin), edge * 0.5)
    if mat == MApron:
        stain = np.clip((fbm(p * 7.0) - 0.58) * 4, 0, 1)
        c = lerpc(c, srgb(0.22, 0.13, 0.08, 0), stain * 0.6)
    if mat in (MShirt, MTrousers, MCoat, MApron):
        c = c * (0.9 + fbm(p * 9.0) * 0.2)[:, None]
    if look == 'Monster' and mat in (MCoat, MTrousers):
        grime = np.clip((fbm(p * 6.0) - 0.45) * 2, 0, 1)
        c = lerpc(c, srgb(0.09, 0.06, 0.05, 0), grime * 0.7)
    if mat in (MHair, MBrow):
        c = c * (0.8 + noise(p * np.array([600.0, 40.0, 600.0])) * 0.4)[:, None]
    c[:, 3:4] = a
    return c


class Ctx:
    def __init__(self, look, P):
        self.look = look
        self.P = np.asarray(P, float)
        self.monster = look == 'Monster'
        self.hp = self.P[BHead]
        self.eyes = []
        self.mouth = None
        self.jaw_pivot = None
        self.lid = None

    def H(self, x, y, z):
        return self.hp + v3(x, y, z)


def human_body(s, c):
    P = c.P
    sasha = c.look == 'Sasha'
    bulk = 1.04 if sasha else 1.05
    belly = 0.0 if sasha else 0.012
    top = MShirt if sasha else MCoat
    ul = [P[BUl(0)], P[BUl(1)]]
    ulY = (ul[0][1] + ul[1][1]) * 0.5
    ulZ = ul[0][2]

    s.ellipsoid(v3(0, ulY, ulZ - 0.005), v3(0.146, 0.105, 0.11), BHips, MTrousers, 0.03)
    for i in range(2):
        sx = Sx(i)
        b = s.ellipsoid(v3(sx * 0.062, ulY - 0.055, ulZ - 0.055), v3(0.072, 0.08, 0.065), BHips, MTrousers, 0.03)
        b.weights = mix((BHips, 0.55), (BUl(i), 0.45))
    s.ellipsoid(v3(0, P[BAbd][1], -0.03), v3((0.146 if sasha else 0.155) * bulk, 0.125, 0.1 + belly), BAbd, top, 0.05)
    s.ellipsoid(v3(0, P[BTorso][1] + 0.06, -0.035), v3(0.15 * bulk, 0.17, 0.106 + belly * 0.4), BTorso, top, 0.04)
    for i in range(2):
        sx = Sx(i)
        s.ellipsoid(v3(sx * 0.062, P[BTorso][1] + 0.1, 0.025), v3(0.07, 0.058, 0.05), BTorso, top, 0.035)
        trap = s.cone(v3(sx * 0.035, P[BNeck][1] - 0.025, -0.035), v3(sx * 0.17, P[BUa(i)][1] + 0.008, -0.03), 0.055, 0.047, BTorso, top, 0.045)
        trap.weights = mix((BTorso, 0.6), (BSh(i), 0.4))
        delt = s.ellipsoid(P[BUa(i)] + v3(sx * 0.012, -0.005, 0), v3(0.052, 0.064, 0.056), BUa(i), top, 0.03)
        delt.weights = mix((BUa(i), 0.7), (BSh(i), 0.3))
    s.ellipsoid(v3(0, P[BTorso][1] + 0.14, -0.075), v3(0.14, 0.09, 0.065), BTorso, top, 0.04)

    for i in range(2):
        sx = Sx(i)
        ua, la, fi = P[BUa(i)], P[BLa(i)], P[BFi(i)]
        fa = norm(fi - la)
        if sasha:
            sl = s.cone(ua, la, 0.047, 0.043, BUa(i), MShirt, 0.02)
            sl.bump, sl.bump_freq = 0.0015, 60.0
            e = s.ellipsoid(la, np.ones(3) * 0.044, BLa(i), MShirt, 0.03)
            e.weights = mix((BLa(i), 0.5), (BUa(i), 0.5))
            roll = s.cone(la - fa * 0.005, la + fa * 0.06, 0.05, 0.046, BLa(i), MShirt, 0.006)
            roll.displace = lambda p, la=la, fa=fa: -0.0025 * np.abs(np.sin(((p - la) @ fa) * 160.0))
            roll.weights = mix((BLa(i), 0.8), (BUa(i), 0.2))
        else:
            s.cone(ua, la, 0.048, 0.042, BUa(i), MCoat, 0.02)
            e = s.ellipsoid(la, np.ones(3) * 0.043, BLa(i), MCoat, 0.03)
            e.weights = mix((BLa(i), 0.5), (BUa(i), 0.5))
            s.cone(la, fi - fa * 0.02, 0.042, 0.038, BLa(i), MCoat, 0.02)
            cuff = s.cone(fi - fa * 0.05, fi - fa * 0.005, 0.036, 0.036, BLa(i), MShirt, 0.004)
            cuff.bias = -0.002

        l, ft = P[BLl(i)], P[BFt(i)]
        thigh = s.cone(ul[i] + v3(0, 0.03, 0), l, 0.088, 0.058, BUl(i), MTrousers, 0.04)
        thigh.displace = lambda p, a=ul[i], b=l: cloth_folds(p, a, b, 0.0035)
        knee = s.ellipsoid(l + v3(0, 0, 0.008), v3(0.057, 0.062, 0.06), BLl(i), MTrousers, 0.03)
        knee.weights = mix((BLl(i), 0.5), (BUl(i), 0.5))
        s.ellipsoid(lerp(l, ft, 0.3) + v3(0, 0, -0.018), v3(0.054, 0.09, 0.055), BLl(i), MTrousers, 0.03)
        shin = s.cone(l, ft + v3(0, 0.012, -0.004), 0.055, 0.051, BLl(i), MTrousers, 0.03)
        shin.displace = lambda p, a=l, b=ft: cloth_folds(p, a, b, 0.003) - 0.004 * smoothstep(0.12, 0.0, p[:, 1] - b[1]) * np.abs(np.sin((p[:, 1] - b[1]) * 140.0))
        shoe(s, ft, i, MShoes)

    if sasha:
        apron = s.ellipsoid(v3(0, 0.93, -0.02), v3(0.19, 0.6, 0.15), BHips, MApron, 0.004)

        def aclip(p):
            w = 0.165 + (0.105 - 0.165) * inv_lerp(1.04, 1.14, p[:, 1])
            return np.maximum(np.maximum(0.035 - p[:, 2], p[:, 1] - 1.37), np.maximum(0.5 - p[:, 1], np.abs(p[:, 0]) - w))
        apron.clip = aclip

        def aw(p):
            t = inv_lerp(1.0, 0.55, p[:, 1])
            left = np.clip(0.5 - p[:, 0] * 4.0, 0, 1)
            hi = p[:, 1] > 1.0
            return [(BAbd, np.where(hi, 0.6, 0.0)), (BTorso, np.where(hi, 0.4, 0.0)),
                    (BHips, np.where(hi, 0.0, 1 - 0.22 * t)), (BUl(0), np.where(hi, 0.0, 0.22 * t * left)),
                    (BUl(1), np.where(hi, 0.0, 0.22 * t * (1 - left)))]
        apron.weights = aw
        apron.shell = 0.0065
        apron.bias = 0.004
        apron.displace = lambda p: -0.003 * np.sin(p[:, 0] * 55.0 + fbm(p * 8.0) * 4.0) * inv_lerp(0.95, 0.6, p[:, 1])
        tie = s.ellipsoid(v3(0, 1.0, -0.03), v3(0.152, 0.013, 0.112), BAbd, MApron, 0.004)
        tie.bias = 0.002
        for i in range(2):
            sx = Sx(i)
            strap = s.cone(v3(sx * 0.098, 1.36, 0.105), v3(sx * 0.065, 1.5, -0.015), 0.0075, 0.0075, BTorso, MApron, 0.003)
            strap.bias = 0.003
            s.cone(v3(sx * 0.052, 1.505, -0.045), v3(sx * 0.045, 1.47, 0.055), 0.012, 0.01, BTorso, MShirt, 0.006)
        s.cone(v3(-0.05, 1.51, -0.05), v3(0.05, 1.51, -0.05), 0.012, 0.012, BTorso, MShirt, 0.008)
        pocket = s.box(v3(0, 0.8, 0.112), v3(0.09, 0.06, 0.006), 0.004, BHips, MApron, 0.003)
        pocket.weights = mix((BHips, 0.7), (BUl(0), 0.15), (BUl(1), 0.15))
        belt = s.ellipsoid(v3(0, 0.985, -0.03), v3(0.15, 0.02, 0.11), BHips, MBelt, 0.004)
        belt.bias = 0.001
    else:
        def cutaway(p):
            w = 0.095 * inv_lerp(1.01, 0.8, p[:, 1]) ** 1.2 - 0.004
            return np.minimum(p[:, 2] - 0.05, w - np.abs(p[:, 0]))

        def waist(p):
            return 0.011 * np.exp(-((p[:, 1] - 1.04) / 0.08) ** 2) * inv_lerp(0.07, 0.15, np.abs(p[:, 0]))
        jacket = s.box(v3(0, 1.09, -0.041), v3(0.156, 0.29, 0.118 + belly), 0.08, BAbd, MCoat, 0.04)
        jacket.weights = lambda p: [(BTorso, np.where(p[:, 1] > 1.15, 0.6, 0.0)), (BAbd, np.where(p[:, 1] > 1.15, 0.4, 0.6)), (BHips, np.where(p[:, 1] > 1.15, 0.0, 0.4))]
        jacket.displace = waist
        jacket.clip = lambda p: np.maximum(0.8 - p[:, 1], cutaway(p))
        skirt = s.box(v3(0, 0.87, -0.046), v3(0.162, 0.09, 0.124 + belly * 0.4), 0.025, BHips, MCoat, 0.06)
        skirt.clip = lambda p: np.maximum(0.8 - p[:, 1], cutaway(p))
        skirt.displace = lambda p: waist(p) - 0.003 * np.maximum(np.sin(p[:, 0] * 38.0 + fbm(p * 6.0) * 3.0), 0) ** 2 * inv_lerp(0.95, 0.82, p[:, 1])
        skirt.weights = lambda p: [(BHips, 0.7), (BUl(0), np.where(p[:, 0] < 0, 0.3, 0.0)), (BUl(1), np.where(p[:, 0] >= 0, 0.3, 0.0))]
        for i in range(2):
            sx = Sx(i)
            seam = s.cut(s.box(v3(sx * 0.105, 0.86, -0.19), v3(0.0025, 0.07, 0.03), 0.001, BHips, MCoat, 0.002))
            seam.cut_band = 0.0015
        vv = s.box(v3(0, 1.4, 0.07), v3(0.035, 0.07, 0.012), 0.01, BTorso, MShirt, 0.006, euler(-14, 0, 0))
        vv.bias = 0.004
        knot = s.ellipsoid(v3(0, 1.455, 0.085), v3(0.012, 0.01, 0.008), BTorso, MTie, 0.002)
        knot.bias = 0.006
        tie = s.box(v3(0, 1.36, 0.094), v3(0.014, 0.085, 0.005), 0.004, BTorso, MTie, 0.003, euler(-12, 0, 0))
        tie.bias = 0.006
        under = [pr for pr in s.prims if pr not in (vv, knot, tie)]
        for i in range(2):
            sx = Sx(i)
            la, lb = v3(sx * 0.058, 1.47, 0.068), v3(sx * 0.02, 1.26, 0.118)
            mid = (la + lb) * 0.5 + v3(sx * 0.03, 0, 0)
            lapel = s.box(mid, v3(0.06, np.linalg.norm(lb - la) * 0.5 + 0.02, 0.07), 0.0, BTorso, MCoat, 0.004)
            surface = offset_surface(s, under, mid, 0.14)

            def lapel_uw(p, la=la, lb=lb, sx=sx):
                t = inv_lerp(lb[1], la[1], p[:, 1])
                u = (p[:, 0] - (lb[0] + (la[0] - lb[0]) * t)) * sx
                return u, 0.046 * t ** 0.75

            def lapel_shape(p, uw=lapel_uw, surface=surface, lapel=lapel):
                u, w = uw(p)
                roll = 0.0025 * inv_lerp(0.4, 0.0, u / np.maximum(w, 1e-4))
                return surface(p) - 0.0035 - roll - lapel.raw(p)

            def lapel_clip(p, uw=lapel_uw, la=la, lb=lb):
                u, w = uw(p)
                notch = np.minimum(np.abs(p[:, 1] - (la[1] - 0.045)) - 0.006, w * 0.55 - u)
                region = np.maximum(np.maximum(-u, u - w), np.maximum(lb[1] - p[:, 1], p[:, 1] - la[1]))
                return np.maximum(np.maximum(region, -notch), 0.02 - p[:, 2])
            lapel.displace = lapel_shape
            lapel.shell = 0.0028
            lapel.clip = lapel_clip
            lapel.bias = 0.004
            collar = s.cone(v3(sx * 0.05, 1.51, -0.045), v3(sx * 0.04, 1.48, 0.05), 0.011, 0.009, BTorso, MShirt, 0.006)
            collar.bias = 0.002
            pk = s.box(v3(sx * 0.1, 0.98, 0.115 + belly), v3(0.04, 0.004, 0.006), 0.003, BAbd, MCoat, 0.004)
            pk.bias = 0.003
        s.cone(v3(-0.05, 1.515, -0.05), v3(0.05, 1.515, -0.05), 0.012, 0.012, BTorso, MCoat, 0.008)
        for k in range(2):
            b = s.ellipsoid(v3(0.012, 1.13 - k * 0.1, 0.112 + belly), v3(0.008, 0.008, 0.004), BAbd, MBelt, 0.002)
            b.bias = 0.004


def offset_surface(s, prims, center, radius):
    keep = set(map(id, prims))
    cache = []

    def f(p):
        if not cache:
            cache.append([pr for pr in s.near(center, radius, 0.02) if id(pr) in keep])
        return Sculpt.eval_list(cache[0], p)
    return f


def cloth_folds(p, a, b, amp):
    ax = norm(b - a)
    t = (p - a) @ ax
    side = p - a - np.outer(t, ax)
    ang = np.arctan2(side[:, 0], side[:, 2])
    wob = fbm(p * 6.0)
    return -amp * np.maximum(np.sin(t * 38.0 + ang * 1.5 + wob * 5.0), 0) ** 3


def shoe(s, ft, side, mat):
    yaw = euler(0, Sx(side) * 7, 0)

    def F(x, y, z):
        return ft + yaw @ v3(x, y, z)
    b = BFt(side)
    s.ellipsoid(F(0, -0.035, -0.028), v3(0.04, 0.035, 0.05), b, mat, 0.02, yaw)
    s.box(F(0, -0.042, 0.055), v3(0.043, 0.029, 0.1), 0.026, b, mat, 0.03, yaw)
    s.ellipsoid(F(0, -0.047, 0.15), v3(0.042, 0.025, 0.052), b, mat, 0.02, yaw)
    sole = s.box(F(0, -0.066, 0.058), v3(0.047, 0.009, 0.13), 0.008, b, MSole, 0.004, yaw)
    sole.bias = 0.002
    for k in range(3):
        lace = s.cone(F(-0.02, -0.012 - k * 0.006, 0.03 + k * 0.025), F(0.02, -0.012 - k * 0.006, 0.03 + k * 0.025), 0.0022, 0.0022, b, MBelt, 0.002)
        lace.bias = 0.003
    collar = s.cone(F(0, -0.02, -0.005), F(0, 0.03, -0.01), 0.044, 0.042, b, mat, 0.02)
    collar.weights = mix((b, 0.6), (BLl(side), 0.4))


def veins(p, scale, amp, seed=0.0):
    v1 = np.clip(1 - np.abs(noise(p * scale + seed) - 0.5) * 16.0, 0, 1) ** 2
    v2 = np.clip(1 - np.abs(noise(p * scale * 1.7 + seed + 31.0) - 0.5) * 20.0, 0, 1) ** 2
    return -amp * np.maximum(v1, v2 * 0.6)


def limb_frame(a, b, front=None):
    along = norm(b - a)
    f = v3(0, 0, 1) if front is None else front
    f = norm(f - along * (f @ along))
    return along, f, look_rotation(f, along)


def monster_body(s, c):
    P = c.P
    ul = [P[BUl(0)], P[BUl(1)]]
    ulY, ulZ = ul[0][1], ul[0][2]
    ribY0 = P[BTorso][1] - 0.02
    neckY = P[BNeck][1]
    s.ellipsoid(v3(0, ulY + 0.02, ulZ), v3(0.2, 0.13, 0.14), BHips, MTrousers, 0.03)
    band = s.ellipsoid(v3(0, ulY + 0.12, ulZ + 0.002), v3(0.196, 0.03, 0.138), BHips, MTrousers, 0.01)
    band.weights = mix((BHips, 0.7), (BAbd, 0.3))
    for i in range(2):
        sx = Sx(i)
        il = s.ellipsoid(v3(sx * 0.14, ulY + 0.16, ulZ + 0.06), v3(0.03, 0.022, 0.04), BHips, MSkin, 0.02)
        il.weights = mix((BHips, 0.6), (BAbd, 0.4))
    belly = s.ellipsoid(v3(0, P[BAbd][1] + 0.02, -0.05), v3(0.165, 0.23, 0.108), BAbd, MSkin, 0.06)

    def abs_disp(p):
        front = inv_lerp(0.0, 0.045, p[:, 2])
        alba = np.exp(-(p[:, 0] / 0.007) ** 2)
        lines = sum(np.exp(-((p[:, 1] - y) / 0.007) ** 2) for y in (1.1, 1.2, 1.3))
        inner = inv_lerp(0.1, 0.075, np.abs(p[:, 0]))
        sunk = inv_lerp(0.04, 0.11, np.abs(p[:, 0])) * inv_lerp(1.0, 1.15, p[:, 1]) * inv_lerp(1.4, 1.3, p[:, 1])
        return front * (alba * 0.0045 + lines * inner * 0.003 + sunk * 0.006)
    belly.displace = abs_disp
    s.cut(s.ellipsoid(v3(0, 1.08, 0.056), v3(0.009, 0.011, 0.014), BAbd, MSkin, 0.006))
    for i in range(2):
        sx = Sx(i)
        obl = s.cone(v3(sx * 0.15, ribY0 - 0.02, -0.035), v3(sx * 0.155, ulY + 0.14, -0.02), 0.06, 0.05, BAbd, MSkin, 0.05)
        obl.weights = mix((BAbd, 0.6), (BHips, 0.2), (BTorso, 0.2))
    ribs = s.ellipsoid(v3(0, ribY0 + 0.17, -0.04), v3(0.225, 0.29, 0.155), BTorso, MSkin, 0.05)
    fit = [ribs, belly]

    def rib_disp(p):
        y = p[:, 1] - ribY0
        mask = inv_lerp(0.0, 0.07, y) * inv_lerp(0.36, 0.27, y) * inv_lerp(-0.12, -0.02, p[:, 2])
        rib = (0.5 + 0.5 * np.cos((y + np.abs(p[:, 0]) * 0.4) * math.pi * 2 / 0.036)) ** 2
        return -rib * mask * 0.006
    ribs.displace = rib_disp
    ribs.weights = lambda p: [(BTorso, inv_lerp(ribY0 - 0.05, ribY0 + 0.12, p[:, 1])), (BAbd, 1 - inv_lerp(ribY0 - 0.05, ribY0 + 0.12, p[:, 1]))]
    s.cone(v3(0, neckY - 0.08, 0.108), v3(0, ribY0 + 0.1, 0.116), 0.017, 0.013, BTorso, MSkin, 0.025)
    for k in range(12):
        y = 1.1 + k * 0.066
        bone = BAbd if y < P[BAbd][1] + 0.1 else BTorso if y < neckY - 0.05 else BNeck
        z = -0.153 if y < ribY0 else -0.193
        s.ellipsoid(v3(0, y, z), v3(0.014, 0.012, 0.016), bone, MSkin, 0.02)
    for i in range(2):
        sx = Sx(i)
        ua, la = P[BUa(i)], P[BLa(i)]
        pec = s.ellipsoid(v3(sx * 0.1, ribY0 + 0.27, 0.075), v3(0.1, 0.07, 0.042), BTorso, MSkin, 0.04, euler(0, 0, sx * 12))
        pec.weights = mix((BTorso, 0.75), (BSh(i), 0.25))
        fit.append(pec)
        pec.displace = lambda p: -0.0025 * np.abs(np.sin((p[:, 1] - p[:, 0] * 0.6) * 160.0))
        lat = s.ellipsoid(v3(sx * 0.185, ribY0 + 0.12, -0.075), v3(0.07, 0.19, 0.085), BTorso, MSkin, 0.05, euler(0, 0, -sx * 10))
        lat.weights = mix((BTorso, 0.8), (BSh(i), 0.2))
        fit.append(lat)
        for k in range(3):
            sr = s.ellipsoid(v3(sx * 0.212, ribY0 + 0.1 + k * 0.05, 0.04 - k * 0.004), v3(0.02, 0.015, 0.03), BTorso, MSkin, 0.015, euler(0, 0, sx * 25))
            sr.bias = 0.002
        sc = s.ellipsoid(v3(sx * 0.1, ribY0 + 0.27, -0.18), v3(0.07, 0.095, 0.028), BTorso, MSkin, 0.03, euler(0, 0, sx * 15))
        sc.weights = mix((BTorso, 0.7), (BSh(i), 0.3))
        fit.append(sc)
        trap = s.cone(v3(sx * 0.05, neckY - 0.01, -0.06), v3(sx * 0.23, ua[1] + 0.01, -0.04), 0.078, 0.056, BTorso, MSkin, 0.045)
        trap.weights = mix((BTorso, 0.6), (BSh(i), 0.4))
        fit.append(trap)
        clav = s.cone(v3(sx * 0.024, neckY - 0.07, 0.095), v3(sx * 0.23, ua[1] + 0.04, 0.025), 0.016, 0.014, BTorso, MSkin, 0.015)
        clav.weights = mix((BTorso, 0.5), (BSh(i), 0.5))
        delt = s.ellipsoid(ua + v3(sx * 0.02, 0.0, 0.0), v3(0.075, 0.088, 0.078), BUa(i), MSkin, 0.035)
        delt.weights = mix((BUa(i), 0.7), (BSh(i), 0.3))
        along, front, frame = limb_frame(ua, la)
        arm = s.cone(ua, la, 0.06, 0.045, BUa(i), MSkin, 0.025)
        arm.displace = lambda p, sd=i * 7.0: veins(p, 11.0, 0.0018, sd)
        bic = s.ellipsoid(lerp(ua, la, 0.5) + front * 0.03, v3(0.045, 0.12, 0.04), BUa(i), MSkin, 0.03, frame)
        bic.displace = lambda p, sd=i * 5.0: veins(p, 13.0, 0.0016, sd)
        s.ellipsoid(lerp(ua, la, 0.38) - front * 0.03, v3(0.048, 0.13, 0.042), BUa(i), MSkin, 0.03, frame)
        el = s.ellipsoid(la, v3(0.048, 0.048, 0.048), BLa(i), MSkin, 0.02)
        el.weights = mix((BLa(i), 0.5), (BUa(i), 0.5))
        olec = s.ellipsoid(la - front * 0.042, v3(0.02, 0.024, 0.02), BLa(i), MSkin, 0.015)
        olec.weights = mix((BLa(i), 0.5), (BUa(i), 0.5))
        sleeve = s.cone(ua + v3(sx * 0.01, 0.01, 0), lerp(ua, la, 0.55), 0.088, 0.07, BUa(i), MCoat, 0.01)
        sleeve.shell = 0.0045
        sleeve.displace = lambda p, ua=ua, la=la: cloth_folds(p, ua, la, 0.004)

        def sclip(p, ua=ua, along=along, ln=np.linalg.norm(la - ua), seed=i * 3.3):
            t = ((p - ua) @ along) / ln
            rag = 0.34 + (fbm(p * 22.0 + seed) - 0.5) * 0.35
            return np.maximum((t - rag) * 0.1, (0.32 - fbm(p * 14.0 + seed)) * 0.05)
        sleeve.clip = sclip
        sleeve.weights = lambda p, ua=ua, along=along, i=i: [(BUa(i), inv_lerp(-0.02, 0.06, (p - ua) @ along)), (BSh(i), 1 - inv_lerp(-0.02, 0.06, (p - ua) @ along))]
        sleeve.bias = 0.002

        l, ft = P[BLl(i)], P[BFt(i)]
        thigh = s.cone(ul[i] + v3(0, 0.03, 0), l, 0.11, 0.075, BUl(i), MTrousers, 0.04)
        thigh.displace = lambda p, a=ul[i], b=l: cloth_folds(p, a, b, 0.005)
        knee = s.ellipsoid(l, v3(0.074, 0.076, 0.074), BLl(i), MTrousers, 0.02)
        knee.weights = mix((BLl(i), 0.5), (BUl(i), 0.5))
        rag = s.cone(l, lerp(l, ft, 0.6), 0.08, 0.072, BLl(i), MTrousers, 0.01)
        rag.displace = lambda p, a=l, b=ft: cloth_folds(p, a, b, 0.004)
        seed = i * 13.1
        mid = l[1] + (ft[1] - l[1]) * 0.5
        rag.clip = lambda p, mid=mid, seed=seed: (mid + (fbm(np.stack([p[:, 0] * 40 + seed, p[:, 0] * 0, p[:, 2] * 40], 1)) - 0.5) * 0.12) - p[:, 1]
        s.ellipsoid(lerp(l, ft, 0.3) + v3(0, 0, -0.016), v3(0.05, 0.1, 0.05), BLl(i), MSkin, 0.03)
        shin = s.cone(l, ft + v3(0, 0.01, -0.01), 0.058, 0.036, BLl(i), MSkin, 0.03)
        shin.displace = lambda p, sd=i * 9.0: veins(p, 10.0, 0.0016, sd)
        bare_foot(s, ft, i)

    vest = s.box(v3(0, ribY0 + 0.08, -0.04), v3(0.25, 0.36, 0.18), 0.14, BTorso, MCoat, 0.008)
    vest.shell = 0.005
    vest.bias = 0.002

    def vclip(p):
        y = p[:, 1]
        fn = fbm(p * 18.0)
        top = y - (neckY - 0.03)
        bottom = (1.22 + (fbm(p * np.array([30.0, 4.0, 30.0])) - 0.5) * 0.2) - y
        w = 0.07 + 0.06 * inv_lerp(neckY - 0.1, 1.25, y) + (fn - 0.5) * 0.04
        front = np.minimum(p[:, 2] + 0.0, w - np.abs(p[:, 0]))
        holes = (0.3 - fbm(p * 9.0 + 4.0)) * 0.06
        return np.maximum(np.maximum(top, bottom), np.maximum(front, holes))
    vest.clip = vclip
    def vest_shape(p):
        d = fit[0].raw(p)
        for f in fit[1:]:
            d = smin(d, f.raw(p), 0.06)
        loose = 0.017 + 0.03 * inv_lerp(ribY0 + 0.12, 1.2, p[:, 1]) + (fbm(p * 6.0) - 0.5) * 0.01
        folds = -0.004 * np.maximum(np.sin(p[:, 0] * 45.0 + fbm(p * 7.0) * 5.0), 0) ** 2 * inv_lerp(1.5, 1.2, p[:, 1])
        return d - loose + folds - vest.raw(p)
    vest.displace = vest_shape

    def vw(p):
        t = inv_lerp(1.2, 1.55, p[:, 1])
        sh = inv_lerp(0.13, 0.2, np.abs(p[:, 0])) * inv_lerp(1.6, 1.75, p[:, 1]) * 0.35
        left = p[:, 0] < 0
        return [(BTorso, t * (1 - sh)), (BAbd, 1 - t), (BSh(0), np.where(left, sh * t, 0.0)), (BSh(1), np.where(left, 0.0, sh * t))]
    vest.weights = vw


def bare_foot(s, ft, side):
    yaw = euler(0, Sx(side) * 9, 0)

    def F(x, y, z):
        return ft + yaw @ v3(x, y, z)
    b = BFt(side)
    sx = Sx(side)
    s.ellipsoid(F(0, -0.04, -0.02), v3(0.034, 0.033, 0.045), b, MSkin, 0.02, yaw)
    s.box(F(0, -0.045, 0.06), v3(0.038, 0.02, 0.075), 0.018, b, MSkin, 0.03, yaw)
    for t in range(5):
        x = sx * (-0.026 + t * 0.014)
        ln = 0.05 - t * 0.006
        st = F(x, -0.052, 0.12 - t * 0.006)
        en = F(x * 1.15, -0.066, 0.12 - t * 0.006 + ln)
        s.cone(st, en, 0.0105 - t * 0.0008, 0.0075 - t * 0.0006, b, MSkin, 0.008)
        nail = s.ellipsoid(en + yaw @ v3(0, 0.004, -0.004), v3(0.006, 0.002, 0.007), b, MNails, 0.002, yaw)
        nail.bias = 0.002


def hand(s, c, side):
    P = c.P
    monster = c.monster
    sx = Sx(side)
    la, w = P[BLa(side)], P[BFi(side)]
    a = norm(w - la)
    t = v3(0, 0, 1) - a * a[2]
    t = norm(t)
    n = norm(np.cross(t, a))
    if n[0] * sx > 0:
        n = -n
    bh, bf = BFi(side), BLa(side)

    def H(al, th, pa):
        return w + a * al + t * th + n * pa
    frame = look_rotation(a, n)
    arm_start = la + a * 0.02 if c.look == 'Sasha' else (la - a * 0.01 if monster else w - a * 0.075)
    r0 = 0.054 if monster else 0.04
    fore = s.cone(arm_start, w + a * 0.01, r0, 0.029 if monster else 0.027, bf, MSkin, 0.02)
    if monster:
        fore.displace = lambda p, sd=side * 4.0: veins(p, 16.0, 0.0014, sd)

    def fw(p):
        k = inv_lerp(-0.04, 0.01, (p - w) @ a)
        return [(bf, 1 - 0.6 * k), (bh, 0.6 * k)]
    fore.weights = fw
    if c.look == 'Sasha':
        fl = s.ellipsoid(lerp(la, w, 0.3) + n * 0.006, v3(0.034, 0.028, 0.07), bf, MSkin, 0.03, frame)
        fl.soft = 0.03
    if monster:
        fl = s.ellipsoid(lerp(la, w, 0.28) + n * 0.006, v3(0.055, 0.045, 0.13), bf, MSkin, 0.035, frame)
        fl.soft = 0.03
        fl.displace = lambda p, sd=side * 6.0: veins(p, 18.0, 0.0013, sd)
        ext = s.ellipsoid(lerp(la, w, 0.25) - n * 0.01 + t * 0.015, v3(0.04, 0.04, 0.11), bf, MSkin, 0.035, frame)
        ext.soft = 0.03
    scale = 1.05 if monster else 1.0
    s.box(H(0.052 * scale, 0, 0.002), v3(0.04, 0.0145, 0.047 * scale), 0.013, bh, MSkin, 0.012, frame)
    s.ellipsoid(H(0.038, 0.022, 0.009), v3(0.018, 0.015, 0.028), bh, MSkin, 0.012, frame)
    s.ellipsoid(H(0.05, -0.03, 0.008), v3(0.013, 0.012, 0.03), bh, MSkin, 0.012, frame)
    for k in range(4):
        tendon = s.cone(H(0.02, 0.02 - k * 0.016, -0.012), H(0.085, 0.027 - k * 0.018, -0.012), 0.0035, 0.003, bh, MSkin, 0.006)
        tendon.bias = 0.001
    offs = [0.027, 0.009, -0.009, -0.026]
    lens = ([[0.07, 0.045, 0.035], [0.075, 0.05, 0.038], [0.072, 0.047, 0.035], [0.06, 0.04, 0.03]] if monster
            else [[0.042, 0.025, 0.02], [0.046, 0.029, 0.021], [0.043, 0.027, 0.02], [0.034, 0.02, 0.018]])
    curl = [25, 30, 30] if monster else [12, 26, 24]
    for f in range(4):
        rs = (0.86 if f == 3 else 1.0) * (0.8 if monster else 1.0)
        p0 = H(0.094 * scale - abs(offs[f]) * 0.12, offs[f], -0.001)
        ang = 0.0
        d = a
        cur = p0
        r = 0.0098 * rs
        s.ellipsoid(p0 - n * 0.004, v3(0.0085, 0.008, 0.009) * rs, bh, MSkin, 0.01, frame)
        for k in range(3):
            ang += curl[k] + f * 2
            d = norm(a * math.cos(math.radians(ang)) + n * math.sin(math.radians(ang)) + t * offs[f] * 0.6)
            nxt = cur + d * lens[f][k]
            rn = r * 0.86
            s.cone(cur, nxt, r, rn, bh, MSkin, 0.004)
            if k < 2:
                s.ellipsoid(nxt, v3(rn * 1.08, rn * 1.04, rn * 1.1), bh, MSkin, 0.004)
            cur = nxt
            r = rn
        tip = look_rotation(d, -n)
        nail = s.ellipsoid(cur - d * 0.007 - n * r * 0.72, v3(r * 0.78, 0.0018, 0.0075), bh, MNails, 0.002, tip)
        nail.bias = 0.0015
        if monster:
            claw = s.cone(cur - d * 0.004 - n * 0.002, cur + d * 0.026 + n * 0.008, 0.0055, 0.0008, bh, MNails, 0.003)
            claw.bias = 0.003
    t0 = H(0.022, 0.03, 0.012)
    d1 = norm(a * 0.62 + t * 0.55 + n * 0.5)
    t1 = t0 + d1 * (0.055 if monster else 0.042)
    d2 = norm(a * 0.8 + t * 0.25 + n * 0.55)
    t2 = t1 + d2 * (0.045 if monster else 0.033)
    m = 0.8 if monster else 1.0
    s.cone(t0, t1, 0.0135 * m, 0.011 * m, bh, MSkin, 0.01)
    s.cone(t1, t2, 0.011 * m, 0.0092 * m, bh, MSkin, 0.004)
    cr = np.cross(d2, t)
    side_n = norm(cr) * math.copysign(1.0, float(cr @ -n))
    tn = s.ellipsoid(t2 - d2 * 0.007 - side_n * 0.0068, v3(0.0072, 0.0018, 0.008), bh, MNails, 0.002, look_rotation(d2, -n))
    tn.bias = 0.0015
    if monster:
        claw = s.cone(t2, t2 + d2 * 0.024 + n * 0.008, 0.005, 0.0008, bh, MNails, 0.003)
        claw.bias = 0.003


def head(s, c):
    P = c.P
    H = c.H
    monster = c.monster
    old = c.look == 'Arkady'
    bh = BHead
    hp = c.hp
    neck_base = P[BNeck] + v3(0, -0.09, -0.01)
    neck = s.cone(neck_base, H(0, 0.035, -0.012), 0.074 if monster else 0.063, 0.056 if monster else 0.057, BNeck, MSkin, 0.03)

    def nw(p):
        t = (p[:, 1] - (P[BNeck][1] - 0.02)) / ((hp[1] + 0.02) - (P[BNeck][1] - 0.02))
        tc = np.clip(t, 0, 1)
        below = t < 0
        return [(BTorso, np.where(below, 1.0, np.clip(-t + 0.2, 0, 1))), (BNeck, np.where(below, 0.0, 1 - tc * 0.7)), (bh, np.where(below, 0.0, tc * 0.7))]
    neck.weights = nw
    neck.soft = 0.05
    for i in range(2):
        sx = Sx(i)
        scm = s.cone(H(sx * 0.05, 0.045, -0.02), v3(sx * 0.018, P[BNeck][1] - 0.005, P[BNeck][2] + (0.035 if monster else 0.048)), 0.019 if monster else 0.013, 0.015 if monster else 0.011, BNeck, MSkin, 0.02)
        scm.weights = mix((BNeck, 0.7), (bh, 0.3))
    ad = s.ellipsoid(H(0, -0.048, 0.04 if monster else 0.05), v3(0.011, 0.016, 0.011), BNeck, MSkin, 0.015)
    ad.weights = mix((BNeck, 0.6), (bh, 0.4))
    if monster:
        monster_head(s, c)
        return

    s.ellipsoid(H(0, 0.1, -0.012), v3(0.073, 0.097, 0.097), bh, MSkin, 0.02)
    s.ellipsoid(H(0, 0.122, 0.028), v3(0.066, 0.062, 0.07), bh, MSkin, 0.025)
    s.ellipsoid(H(0, 0.055, 0.038), v3(0.06, 0.055, 0.062), bh, MSkin, 0.025)
    for i in range(2):
        sx = Sx(i)
        s.ellipsoid(H(sx * 0.04, 0.048, 0.058), v3(0.024, 0.027, 0.028), bh, MSkin, 0.02)
        s.ellipsoid(H(sx * 0.05, 0.067, 0.062), v3(0.018, 0.012, 0.02), bh, MSkin, 0.015)
        s.cone(H(sx * 0.058, 0.025, -0.005), H(sx * 0.02, -0.027, 0.079), 0.012, 0.014, bh, MSkin, 0.025)
        if old:
            s.ellipsoid(H(sx * 0.047, 0.0, 0.058), v3(0.02, 0.022, 0.02), bh, MSkin, 0.02)
    s.ellipsoid(H(0, -0.024, 0.082), v3(0.025, 0.017, 0.016), bh, MSkin, 0.02)
    s.ellipsoid(H(0, 0.0, 0.035), v3(0.055, 0.04, 0.055), bh, MSkin, 0.03)
    s.ellipsoid(H(0, -0.02, 0.04), v3(0.04, 0.02, 0.045), bh, MSkin, 0.03)
    s.ellipsoid(H(0, 0.012, 0.085), v3(0.03, 0.022, 0.022), bh, MSkin, 0.02)
    for i in range(2):
        sx = Sx(i)
        s.ellipsoid(H(sx * 0.026, 0.0, 0.088), v3(0.012, 0.014, 0.012), bh, MSkin, 0.01)

    for i in range(2):
        sx = Sx(i)
        s.cut(s.ellipsoid(H(sx * 0.031, 0.0815, 0.093), v3(0.0158, 0.0112, 0.016), bh, -1, 0.008))
    lid_up = 0.0026 if old else 0.0044
    lid_dn = 0.0052
    c.lid = (lid_up, lid_dn, 0.12)
    for i in range(2):
        sx = Sx(i)
        e = H(sx * 0.031, 0.08, 0.079)
        c.eyes.append((e, 0.0122))
        ey = e[1]
        ex = e[0]
        upper = s.ellipsoid(e, np.ones(3) * 0.0136, bh, MSkin, 0.006)
        upper.clip = lambda p, ey=ey, ex=ex: (ey + lid_up + np.abs(p[:, 0] - ex) * 0.12) - p[:, 1]
        fold = s.ellipsoid(e + v3(0, 0.0025, 0.0005), np.ones(3) * 0.0142, bh, MSkin, 0.004)
        fold.clip = lambda p, ey=ey, ex=ex: np.maximum((ey + lid_up + 0.0042 + np.abs(p[:, 0] - ex) * 0.1) - p[:, 1], p[:, 1] - (ey + 0.0125))
        lower = s.ellipsoid(e, np.ones(3) * 0.0132, bh, MSkin, 0.006)
        lower.clip = lambda p, ey=ey: p[:, 1] - (ey - lid_dn)
        lash = s.ellipsoid(e, np.ones(3) * 0.0139, bh, MBrow, 0.002)
        lash.clip = lambda p, ey=ey, ex=ex, ez=e[2]: np.maximum(np.abs(p[:, 1] - (ey + lid_up + np.abs(p[:, 0] - ex) * 0.12 + 0.0004)) - 0.0007, ez + 0.004 - p[:, 2])
        lash.bias = 0.003
        s.cone(H(sx * 0.012, 0.1, 0.093), H(sx * 0.05, 0.1, 0.082), 0.0095, 0.0075, bh, MSkin, 0.012)
        s.ellipsoid(H(sx * 0.0185, 0.0745, 0.0885), v3(0.0045, 0.004, 0.0045), bh, MSkin, 0.005)
        if old:
            s.ellipsoid(H(sx * 0.031, 0.063, 0.088), v3(0.013, 0.005, 0.006), bh, MSkin, 0.006)

    s.cone(H(0, 0.083, 0.093), H(0, 0.04, 0.117), 0.0065, 0.0085, bh, MSkin, 0.01)
    s.ellipsoid(H(0, 0.033, 0.118 if old else 0.116), v3(0.011, 0.0105, 0.011) * (1.12 if old else 1.0), bh, MSkin, 0.008)
    for i in range(2):
        sx = Sx(i)
        s.ellipsoid(H(sx * 0.0125, 0.031, 0.105), v3(0.0075, 0.0066, 0.008), bh, MSkin, 0.008)
        s.cut(s.ellipsoid(H(sx * 0.0068, 0.0262, 0.111), v3(0.0036, 0.0022, 0.0046), bh, -1, 0.002))

    mouth_y = 0.0028
    lip_scale = 0.92 if old else 1.0
    lips = []
    for i in range(2):
        sx = Sx(i)
        lips.append(s.ellipsoid(H(sx * 0.0088, 0.0088, 0.1032), v3(0.0128, 0.0056, 0.0074) * lip_scale, bh, MLips, 0.004, euler(0, sx * 12, sx * 7)))
    lips.append(s.ellipsoid(H(0, 0.0074, 0.1072), v3(0.0062, 0.0042, 0.0042) * lip_scale, bh, MLips, 0.003))
    for i in range(2):
        lips.append(s.ellipsoid(H(Sx(i) * 0.0065, -0.0036, 0.1012), v3(0.0125, 0.0068, 0.0088) * (0.9 if old else 1.0), bh, MLips, 0.004, euler(0, Sx(i) * 10, 0)))
    for lp in lips:
        lp.bias = 0.0006
    for i in range(2):
        sx = Sx(i)
        s.ellipsoid(H(sx * 0.0215, 0.002, 0.094), v3(0.004, 0.004, 0.004), bh, MSkin, 0.004)
    for i in range(2):
        s.cone(H(Sx(i) * 0.0042, 0.025, 0.1085), H(Sx(i) * 0.0052, 0.0125, 0.1075), 0.0016, 0.0017, bh, MSkin, 0.003)
    s.cut(s.ellipsoid(H(0, -0.0145, 0.103), v3(0.016, 0.002, 0.006), bh, -1, 0.004))
    cav = s.cut(s.ellipsoid(H(0, 0.0, 0.083), v3(0.019, 0.011, 0.018), bh, MMouth, 0.003))
    slit = s.cut(s.ellipsoid(H(0, mouth_y, 0.103), v3(0.0218 * lip_scale, 0.0011, 0.016), bh, MMouth, 0.0012))
    slit.cut_band = 0.0012
    teeth_up = s.ellipsoid(H(0, mouth_y + 0.0042, 0.0935), v3(0.0165, 0.0048, 0.0065), bh, MTeeth, 0.002)
    teeth_up.clip = lambda p: (hp[1] + mouth_y + 0.0004) - p[:, 1]
    teeth_dn = s.ellipsoid(H(0, mouth_y - 0.0042, 0.0915), v3(0.0155, 0.0046, 0.006), bh, MTeeth, 0.002)
    teeth_dn.clip = lambda p: p[:, 1] - (hp[1] + mouth_y - 0.0004)
    tongue = s.ellipsoid(H(0, mouth_y - 0.007, 0.083), v3(0.014, 0.004, 0.014), bh, MMouth, 0.003)
    c.mouth = H(0, mouth_y, 0.104)
    c.jaw_pivot = H(0, 0.045, -0.002)

    for i in range(2):
        sx = Sx(i)
        tilt = euler(-12, sx * 18, 0)
        s.ellipsoid(H(sx * 0.075, 0.06, -0.012), v3(0.011, 0.031, 0.019), bh, MSkin, 0.008, tilt)
        helix = s.ellipsoid(H(sx * 0.0805, 0.062, -0.014), v3(0.0055, 0.03, 0.019), bh, MSkin, 0.003, tilt)
        helix.shell = 0.0012
        s.cut(s.ellipsoid(H(sx * 0.0865, 0.055, -0.007), v3(0.0042, 0.0115, 0.0075), bh, -1, 0.004, tilt))
        s.cut(s.ellipsoid(H(sx * 0.085, 0.072, -0.016), v3(0.0035, 0.012, 0.01), bh, -1, 0.003, tilt))
        s.ellipsoid(H(sx * 0.076, 0.034, -0.004), v3(0.006, 0.009, 0.007) * (1.25 if old else 1.0), bh, MSkin, 0.006)
        s.ellipsoid(H(sx * 0.079, 0.058, 0.003), v3(0.003, 0.006, 0.004), bh, MSkin, 0.003)

    if c.look == 'Sasha':
        hair_sasha(s, c)
    else:
        hair_arkady(s, c)


def hair_clip(q, front_y, front_z, slope):
    n = norm(v3(0, 1, slope))
    plane = -((q - v3(0, front_y, front_z)) @ n)
    ears = np.full(len(q), -1e9)
    for sx in (-1.0, 1.0):
        ears = np.maximum(ears, 0.026 - np.linalg.norm(q - v3(sx * 0.079, 0.058, -0.01), axis=1))
    return np.maximum(plane, ears)


def hair_cap(s, c, inflate, clip, displace):
    H = c.H
    a = s.ellipsoid(H(0, 0.1, -0.012), v3(0.073, 0.097, 0.097) + inflate, BHead, MHair, 0.02)
    b = s.ellipsoid(H(0, 0.122, 0.028), v3(0.066, 0.062, 0.07) + inflate, BHead, MHair, 0.02)
    for p in (a, b):
        p.clip = clip
        p.displace = displace
        p.bias = 0.003


def strand_grooves(q, flow_center, amp, freq):
    d = q - flow_center
    ang = np.arctan2(d[:, 0], d[:, 2] + 1e-6)
    el = np.arctan2(d[:, 1], np.hypot(d[:, 0], d[:, 2]))
    g = np.sin(ang * freq + noise(q * 40.0) * 3.0 + el * 2.0)
    return -amp * (0.5 + 0.5 * g) - (fbm(q * 36.0) - 0.5) * amp * 1.6


def hair_sasha(s, c):
    hp = c.hp
    H = c.H

    def clip(p):
        q = p - hp
        fringe = (noise(np.stack([q[:, 0] * 90.0, q[:, 0] * 0, np.full(len(q), 1.3)], 1)) - 0.5) * 0.016
        q2 = q.copy()
        q2[:, 1] += fringe
        return hair_clip(q2, 0.122, 0.08, -0.95)
    hair_cap(s, c, 0.0095, clip, lambda p: strand_grooves(p - hp, v3(0.01, 0.2, -0.03), 0.0035, 70.0))
    for i in range(2):
        sx = Sx(i)
        burn = s.box(H(sx * 0.073, 0.075, 0.026), v3(0.006, 0.02, 0.009), 0.005, BHead, MHair, 0.008)
        burn.bias = 0.002


def hair_arkady(s, c):
    hp = c.hp
    H = c.H

    def clip(p):
        q = p - hp
        temples = np.full(len(q), -1e9)
        for sx in (-1.0, 1.0):
            temples = np.maximum(temples, 0.018 - np.linalg.norm(q - v3(sx * 0.05, 0.145, 0.08), axis=1))
        return np.maximum(hair_clip(q, 0.14, 0.075, -1.05), temples)

    def disp(p):
        q = p - hp
        return -np.sin(q[:, 0] * 650.0 + noise(q * 30.0) * 4.0) * 0.0008 - (noise(q * 40.0) - 0.5) * 0.003
    hair_cap(s, c, 0.006, clip, disp)


def monster_head(s, c):
    H = c.H
    hp = c.hp
    bh = BHead
    s.ellipsoid(H(0, 0.12, -0.02), v3(0.07, 0.118, 0.1), bh, MSkin, 0.02)
    s.ellipsoid(H(0, 0.13, 0.025), v3(0.062, 0.075, 0.068), bh, MSkin, 0.025)
    s.ellipsoid(H(0, 0.06, 0.035), v3(0.056, 0.06, 0.06), bh, MSkin, 0.025)
    for i in range(2):
        sx = Sx(i)
        s.ellipsoid(H(sx * 0.05, 0.072, 0.06), v3(0.02, 0.013, 0.022), bh, MSkin, 0.012)
        s.cone(H(sx * 0.055, 0.03, -0.005), H(sx * 0.022, -0.06, 0.075), 0.011, 0.012, bh, MSkin, 0.02)
        s.cut(s.ellipsoid(H(sx * 0.05, 0.035, 0.06), v3(0.018, 0.028, 0.022), bh, -1, 0.015))
        s.cut(s.ellipsoid(H(sx * 0.032, 0.083, 0.09), v3(0.021, 0.018, 0.028), bh, MSocket, 0.008))
        e = H(sx * 0.032, 0.083, 0.07)
        c.eyes.append((e, 0.0085))
        s.cone(H(sx * 0.012, 0.106, 0.09), H(sx * 0.055, 0.103, 0.077), 0.0105, 0.0075, bh, MSkin, 0.02)
        ear = s.ellipsoid(H(sx * 0.07, 0.075, -0.02), v3(0.008, 0.038, 0.016), bh, MSkin, 0.008, euler(-25, sx * 25, 0))
        ear.bump, ear.bump_freq = 0.003, 90.0
    s.ellipsoid(H(0, -0.06, 0.075), v3(0.022, 0.016, 0.016), bh, MSkin, 0.02)
    s.ellipsoid(H(0, -0.03, 0.04), v3(0.048, 0.045, 0.05), bh, MSkin, 0.03)
    s.ellipsoid(H(0, 0.02, 0.083), v3(0.03, 0.03, 0.022), bh, MSkin, 0.02)
    s.cut(s.ellipsoid(H(0, 0.04, 0.103), v3(0.011, 0.016, 0.016), bh, MMouth, 0.004))
    s.cone(H(0, 0.09, 0.093), H(0, 0.06, 0.1), 0.006, 0.007, bh, MSkin, 0.01)
    s.cut(s.ellipsoid(H(0, -0.018, 0.1), v3(0.027, 0.032, 0.035), bh, MMouth, 0.006))
    for k in range(9):
        ang = (k - 4) * 0.33
        x = math.sin(ang) * 0.025
        z = 0.083 + math.cos(ang) * 0.018
        ln = 0.012 + (k % 2) * 0.006
        u = s.cone(H(x, 0.006, z - 0.006), H(x * 0.95, 0.006 - ln, z - 0.005), 0.003, 0.0006, bh, MTeeth, 0.002)
        u.bias = 0.003
        d = s.cone(H(x * 0.9, -0.044, z - 0.01), H(x * 0.88, -0.044 + ln * 0.9, z - 0.009), 0.0028, 0.0006, bh, MTeeth, 0.002)
        d.bias = 0.003
    c.mouth = H(0, -0.018, 0.1)
    c.jaw_pivot = H(0, 0.04, -0.005)
    wisps = s.ellipsoid(H(0, 0.125, -0.025), v3(0.074, 0.12, 0.103), bh, MHair, 0.01)
    wisps.clip = lambda p: np.maximum(hair_clip(p - hp, 0.16, 0.05, -1.1), (fbm((p - hp) * 35.0) - 0.42) * 0.05)
    wisps.displace = lambda p: -(fbm((p - hp) * 60.0) - 0.5) * 0.012
    wisps.bias = 0.002
