"""Export the confirmed mock art and data into the Unity repo (branch feature/starchild-sword-fx).
- Hit3 frames: baked white line sword erased (S = new thrust frames), written over the repo PNGs
- Heavy body frames, effect sheets, frame-list assets (CharacterAnimSet YAML), .meta files, generated C# data
"""
import os, re, json, hashlib, shutil, sys
import numpy as np
from PIL import Image
D = '/tmp/claude-0/-home-user/ab722ac5-c673-5710-be9a-9cef2fe908a3/scratchpad/'
REPO = '/home/user/astralkin/'
EH = REPO + 'Assets/_Test/SH/EmptyHand_TEMP/'
SS = REPO + 'Assets/_Test/SH/StarSword_TEMP/'
RES = SS + 'Resources/StarSword_TEMP/'
sys.path.insert(0, D + 'atk')
# build_atk.py measures the baked line sword in the ORIGINAL Hit3 frames, so put the originals back before running it (this script overwrites them below)
for _f in os.listdir(D + 'unity/hit3_orig'): shutil.copyfile(D + 'unity/hit3_orig/' + _f, EH + 'Attack/Hit3/' + _f)
# --- run build_atk.py, capturing the processed frames instead of data URLs
src = open(D + 'atk/build_atk.py', encoding='utf-8').read()
i = src.index('old = open(D +'); src = src[:i]            # everything before the HTML assembly
ARR = {}
def cap(a):
    k = 'T%d' % len(ARR); ARR[k] = np.array(a); return k
g = {'__name__': 'build_atk_export'}
src = src.replace("def durl(a):\n    b = io.BytesIO(); Image.fromarray(a).save(b, 'PNG', optimize=True); return 'data:image/png;base64,' + base64.b64encode(b.getvalue()).decode()", "def durl(a):\n    return CAP(a)")
assert 'CAP(a)' in src
g['CAP'] = cap
os.chdir(D + 'atk'); exec(compile(src, 'build_atk.py', 'exec'), g)
X, DATA = g['X'], g['DATA']
DN = {'s': 'south', 'se': 'south-east', 'e': 'east', 'ne': 'north-east', 'n': 'north'}
ORDER = ['s', 'se', 'e', 'ne', 'n']
def guid_for(path):
    return hashlib.md5(('astralkin-starsword:' + path).encode()).hexdigest()
PNG_META = open(EH + 'Attack/Hit1/south_00_TEMP.png.meta', encoding='utf-8').read()
FOLDER_META = open(EH + 'Attack/Hit1.meta', encoding='utf-8').read()
ASSET_META = open(EH + 'StarChild_T1_AnimSet_EmptyHand_TEMP.asset.meta', encoding='utf-8').read()
CS_META = open(REPO + 'Assets/_Test/SH/RollFx_TEMP/RollFx_TEMP.cs.meta', encoding='utf-8').read()
def setguid(meta, guid):
    out, n = re.subn(r'^guid: [0-9a-f]+', 'guid: ' + guid, meta, count=1, flags=re.M); assert n == 1; return out
def write_meta(path, tmpl, readable=False, pivot=None):
    rel = os.path.relpath(path, REPO); m = setguid(tmpl, guid_for(rel))
    if readable: assert 'isReadable: 0' in m; m = m.replace('isReadable: 0', 'isReadable: 1')
    if pivot: m = re.sub(r'spritePivot: \{x: [0-9.]+, y: [0-9.]+\}', 'spritePivot: {x: %s, y: %s}' % pivot, m)
    if not m.endswith('\n'): m += '\n'
    open(path + '.meta', 'w', encoding='utf-8', newline='\n').write(m); return guid_for(rel)
def mkdir(path):
    path = path.rstrip('/')
    if not os.path.isdir(path):
        mkdir(os.path.dirname(path)); os.mkdir(path)
    if not os.path.exists(path + '.meta'): write_meta(path, FOLDER_META)
def guid_of(path):
    return re.search(r'^guid: ([0-9a-f]+)', open(path + '.meta', encoding='utf-8').read(), re.M).group(1)
def save(a, path):
    Image.fromarray(a).save(path, 'PNG', optimize=True)
mkdir(RES)
# --- 1. Hit3 frames (144x144), overwrite in place
changed = 0
for k in ORDER:
    for i in range(10):
        p = EH + 'Attack/Hit3/%s_%02d_TEMP.png' % (DN[k], i); a = ARR[X['%s_3_%d' % (k, i)]]
        assert a.shape == (144, 144, 4), a.shape
        old = np.array(Image.open(p).convert('RGBA'))
        if old.shape != a.shape or (old != a).any(): changed += 1; save(a, p)
print('Hit3 frames rewritten:', changed)
# --- 2. Heavy body frames (80x80 crops of the 112x112 mock bodies)
mkdir(EH + 'Heavy')
HV = {'s': ['sW', 'sA', 'sB'], 'se': ['seW', 'seA', 'seB'], 'e': ['eA', 'eB'], 'ne': ['neA', 'neB'], 'n': ['nA', 'nB']}
heavy_files = {}
for k, names in HV.items():
    heavy_files[k] = []
    for i, nm in enumerate(names):
        a = np.array(Image.open(D + 'heavy/body_%s.png' % nm).convert('RGBA')); assert a.shape == (112, 112, 4)
        out = a[16:96, 16:96].copy(); lost = int((a[..., 3] > 0).sum() - (out[..., 3] > 0).sum())
        if lost: print('heavy', nm, 'pixels outside 80x80:', lost)
        p = EH + 'Heavy/%s_%02d_TEMP.png' % (DN[k], i); save(out, p); write_meta(p, PNG_META); heavy_files[k].append(p)
# --- 3. effect sheets (readable so the code can copy pixels)
SHEETS = ['charge', 'hit', 'tw'] + ['sl_' + k for k in ORDER] + ['ss_' + k for k in ORDER]
for s in SHEETS:
    p = RES + 'fx_%s_TEMP.png' % s; shutil.copyfile(D + 'heavy/%s_pal.png' % s, p); write_meta(p, PNG_META, readable=True, pivot=('0.5', '0.5'))
# --- 4. frame lists as CharacterAnimSet assets (one clip each), loaded with Resources.Load
SCRIPT = '4b4a62cccbf975149bd08f7172ae9729'   # CharacterAnimSet.cs
def animset(name, action, files_by_dir):
    L = ['%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:', '--- !u!114 &11400000', 'MonoBehaviour:', '  m_ObjectHideFlags: 0', '  m_CorrespondingSourceObject: {fileID: 0}', '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}', '  m_GameObject: {fileID: 0}', '  m_Enabled: 1', '  m_EditorHideFlags: 0',
         '  m_Script: {fileID: 11500000, guid: %s, type: 3}' % SCRIPT, '  m_Name: ' + name, '  m_EditorClassIdentifier: Assembly-CSharp::AstralKin.Player.CharacterAnimSet', '  rotations: []', '  clips:', '  - action: %d' % action, '    fps: 25', '    loop: 0']
    for k in ORDER:
        L.append('    %s:' % k)
        for f in files_by_dir[k]: L.append('    - {fileID: 21300000, guid: %s, type: 3}' % guid_of(f))
    p = RES + name + '.asset'; open(p, 'w', encoding='utf-8', newline='\n').write('\n'.join(L) + '\n'); write_meta(p, ASSET_META)
import glob
for hit in (1, 2, 3):
    animset('Frames_Hit%d_TEMP' % hit, 3, {k: sorted(glob.glob(EH + 'Attack/Hit%d/%s_*_TEMP.png' % (hit, DN[k]))) for k in ORDER})
animset('Frames_Heavy_TEMP', 4, {k: ([heavy_files[k][0]] + heavy_files[k] if len(heavy_files[k]) == 2 else heavy_files[k]) for k in ORDER})
# --- 5. generated C# data
PH = {'ready': 'Ready', 'ready2': 'Ready2', 'swingA': 'SwingA', 'stopA': 'StopA', 'swingB': 'SwingB', 'swing': 'Swing', 'stop': 'Stop', 'follow': 'Follow', 'rec': 'Rec', 'rec2': 'Rec2'}
f = lambda v: ('%.2f' % v).rstrip('0').rstrip('.') + 'f'
V = lambda p: 'new Vector2(%s, %s)' % (f(p[0]), f(p[1]))
nframes = {k: {h: len(glob.glob(EH + 'Attack/Hit%d/%s_*_TEMP.png' % (h, DN[k]))) for h in (1, 2)} for k in ORDER}
C = ['// 자동 생성 파일 (TEMP). 웹 목업(기본 공격 별자리 검 v1, 강공격 10차)에서 잰 값을 그대로 옮긴 것이라 손으로 고치지 않는다.', '// 좌표는 80x80 몸 그림의 픽셀 (왼쪽 위가 0,0, 아래로 +y). 각도는 도, 화면 기준 (오른쪽 0, 아래 +90).',
     'using UnityEngine;', '', 'namespace AstralKin.TestSH', '{', '    public static class StarSwordData_TEMP', '    {',
     '        public enum Ph { Ready, Ready2, SwingA, StopA, SwingB, Swing, Stop, Follow, Rec, Rec2 }',
     '        public struct Tick { public int frame; public Ph ph; public Tick(int f, Ph p) { frame = f; ph = p; } }',
     '        public struct Arc { public float a0, a1, hitQ; public Vector2 fs, fe; }',
     '        /// <summary>3타의 한 장: 손잡이(g)와 칼끝(t). st는 검이 생기는 단계 (0 별만, 1 흐린 선, -1 완성).</summary>',
     '        public struct T3 { public bool has; public Vector2 g, t; public int st; }',
     '        public class Dir', '        {', '            public Vector2 aim;', '            public Arc arc1, arc2;', '            public Tick[] h1, h2;', '            public int beat;',
     '            /// <summary>장마다 잰 주먹 위치. x가 음수면 재지 않은 장이라 호를 따라 보간한다.</summary>', '            public Vector2[] fist1, fist2;', '            public T3[] t3;', '        }',
     '        public class Heavy', '        {', '            public float th, wdeg, w0;', '            public bool wind;', '            public Vector2 hand, wf, fa, fb;', '        }', '',
     '        /// <summary>방향 순서는 Dir5와 같다: S, SE, E, NE, N.</summary>', '        public static readonly Dir[] Atk =', '        {']
for k in ORDER:
    G = DATA[k]
    def arc(n):
        A = G['ARC'][n]; return 'new Arc { a0 = %s, a1 = %s, hitQ = %s, fs = %s, fe = %s }' % (f(A['a0']), f(A['a1']), f(A.get('hitQ', 1)), V(G['FIST'][A['fs']]), V(G['FIST'][A['fe']]))
    def ticks(lst): return 'new[] { ' + ', '.join('new Tick(%d, Ph.%s)' % (int(key.split('_')[1]), PH[ph]) for key, ph in lst) + ' }'
    def fists(h): return 'new[] { ' + ', '.join(V(G['FIST']['%d_%d' % (h, i)]) if '%d_%d' % (h, i) in G['FIST'] else 'new Vector2(-1f, -1f)' for i in range(nframes[k][h])) + ' }'
    t3 = []
    for t in G['T3']:
        if t is None: t3.append('new T3()')
        else: t3.append('new T3 { has = true, g = %s, t = %s, st = %d }' % (V([t['g'][0] - 32, t['g'][1] - 28]), V([t['t'][0] - 32, t['t'][1] - 28]), t.get('st', -1)))
    for key, ph in G['h1'] + G['h2']: assert int(key.split('_')[1]) < nframes[k][int(key[0])], (k, key)
    C += ['            new Dir // ' + DN[k], '            {', '                aim = %s,' % V(G['aim']), '                arc1 = %s,' % arc(1), '                arc2 = %s,' % arc(2),
          '                h1 = %s,' % ticks(G['h1']), '                h2 = %s,' % ticks(G['h2']), '                beat = %d,' % int(G['beat'].split('_')[1]),
          '                fist1 = %s,' % fists(1), '                fist2 = %s,' % fists(2), '                t3 = new[]', '                {'] + ['                    %s,' % x for x in t3] + ['                },', '            },']
C += ['        };', '', '        public static readonly Heavy[] Hv =', '        {']
js = open(D + 'heavy/mock.js', encoding='utf-8').read()
for k in ORDER:
    m = re.search(r'\n ' + k + r':\{(th:.*?)\}[,}]*;?\n', js).group(1)
    num = lambda key, d=None: float(re.search(key + r':(-?[0-9.]+)', m).group(1)) if re.search(key + r':(-?[0-9.]+)', m) else d
    vec = lambda key: [float(x) for x in re.search(key + r':\[(-?[0-9.]+),(-?[0-9.]+)\]', m).groups()] if re.search(key + r':\[', m) else [0, 0]
    C.append('            new Heavy { th = %s, wind = %s, wdeg = %s, w0 = %s, hand = %s, wf = %s, fa = %s, fb = %s }, // %s' % (f(num('th')), 'true' if "wind:'" in m else 'false', f(num('wdeg', 0)), f(num('w0', 0)), V(vec('hand')), V(vec('wf')), V(vec('fa')), V(vec('fb')), DN[k]))
C += ['        };', '    }', '}', '']
mkdir(SS)
p = SS + 'StarSwordData_TEMP.cs'; open(p, 'w', encoding='utf-8', newline='\n').write('\n'.join(C)); write_meta(p, CS_META)
print('ok', len(ARR))
