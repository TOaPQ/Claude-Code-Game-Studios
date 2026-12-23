#!/usr/bin/env python3
"""브라우저판 meshes.json 의 뼈대 모델(…R 키)을 Godot 이 읽는 GLB 로 바꾼다.

브라우저판은 실제 사진과 뼈대 그림에서 잰 비율(prop.py)과 다리 뼈 보정(legfix.py)을
meshes.json 에 구워 두었다. 원본 Tripo GLB 가 아니라 이 파일에서 뽑아야 그 비율이
그대로 넘어온다. 숫자는 하나도 바꾸지 않는다.

  python3 tools/rig_to_glb.py <meshes.json> <출력 폴더> [키 ...]

좌표: 앞 = -z, 위 = +y (브라우저판과 같다). 꼭짓점은 면마다 따로 풀어 넣는다
(면 색이 꼭짓점마다 다르다). 안장 면(레이서 색으로 칠하는 면)은 꼭짓점 색의 알파를 0 으로 둔다.
"""
import base64
import json
import struct
import sys


def pad4(b: bytes, fill: bytes = b"\x00") -> bytes:
    return b + fill * ((4 - len(b) % 4) % 4)


def convert(key: str, d: dict, out_path: str) -> dict:
    idx = d["idx"]
    n = len(idx)
    has_tex = bool(d.get("tex")) and bool(d.get("uv"))
    sad = set(d.get("sad", []))
    pos = bytearray()
    col = bytearray()
    uv = bytearray()
    joints = bytearray()
    weights = bytearray()
    lo = [1e9] * 3
    hi = [-1e9] * 3
    for i, j in enumerate(idx):
        f = i // 3
        p = [d["pos"][j * 3 + k] / 1000.0 for k in range(3)]
        for k in range(3):
            lo[k] = min(lo[k], p[k])
            hi[k] = max(hi[k], p[k])
        pos += struct.pack("<3f", *p)
        saddle = f in sad
        if has_tex:
            c = (255, 255, 255)
        else:
            c = tuple(d["col"][f * 3 + k] for k in range(3))
        col += struct.pack("<4B", c[0], c[1], c[2], 0 if saddle else 255)
        if has_tex:
            uv += struct.pack("<2f", d["uv"][j * 2] / 1e4, d["uv"][j * 2 + 1] / 1e4)
        si = [d["si"][j * 4 + k] for k in range(4)]
        sw = [d["sw"][j * 4 + k] / 1000.0 for k in range(4)]
        tot = sum(sw) or 1.0
        sw = [w / tot for w in sw]
        si = [s if w > 0 else 0 for s, w in zip(si, sw)]
        joints += struct.pack("<4H", *si)
        weights += struct.pack("<4f", *sw)

    bones = d["bones"]
    ibm = bytearray()
    for b in bones:
        o = b["o"]
        ibm += struct.pack("<16f", 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -o[0], -o[1], -o[2], 1)

    views = []
    blob = bytearray()

    def add_view(data: bytes, target=None) -> int:
        nonlocal blob
        off = len(blob)
        blob += pad4(bytes(data))
        v = {"buffer": 0, "byteOffset": off, "byteLength": len(data)}
        if target:
            v["target"] = target
        views.append(v)
        return len(views) - 1

    accessors = []

    def add_acc(view, ctype, count, typ, **kw) -> int:
        a = {"bufferView": view, "componentType": ctype, "count": count, "type": typ}
        a.update(kw)
        accessors.append(a)
        return len(accessors) - 1

    a_pos = add_acc(add_view(pos, 34962), 5126, n, "VEC3", min=lo, max=hi)
    a_col = add_acc(add_view(col, 34962), 5121, n, "VEC4", normalized=True)
    a_jnt = add_acc(add_view(joints, 34962), 5123, n, "VEC4")
    a_wgt = add_acc(add_view(weights, 34962), 5126, n, "VEC4")
    attrs = {"POSITION": a_pos, "COLOR_0": a_col, "JOINTS_0": a_jnt, "WEIGHTS_0": a_wgt}
    if has_tex:
        attrs["TEXCOORD_0"] = add_acc(add_view(uv, 34962), 5126, n, "VEC2")
    a_ibm = add_acc(add_view(ibm), 5126, len(bones), "MAT4")

    material = {"name": key, "pbrMetallicRoughness": {"metallicFactor": 0.0, "roughnessFactor": 0.95}}
    gltf = {
        "asset": {"version": "2.0", "generator": "transform-race rig_to_glb.py"},
        "scene": 0,
        "scenes": [{"nodes": []}],
        "nodes": [],
        "meshes": [{"name": key, "primitives": [{"attributes": attrs, "material": 0, "mode": 4}]}],
        "materials": [material],
        "accessors": accessors,
        "bufferViews": views,
    }
    if has_tex:
        head, b64 = d["tex"].split(",", 1)
        mime = head.split(":")[1].split(";")[0]
        img_view = add_view(base64.b64decode(b64))
        gltf["images"] = [{"bufferView": img_view, "mimeType": mime, "name": key + "_tex"}]
        gltf["samplers"] = [{"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497}]
        gltf["textures"] = [{"source": 0, "sampler": 0}]
        material["pbrMetallicRoughness"]["baseColorTexture"] = {"index": 0}

    # 뼈 마디: 쉬는 자세의 회전은 없다 (브라우저판과 같다). 그래서 뼈의 x 회전이 곧 앞뒤 흔들기다.
    nodes = gltf["nodes"]
    for i, b in enumerate(bones):
        po = bones[b["p"]]["o"] if b["p"] >= 0 else [0, 0, 0]
        nodes.append({"name": "b%d_%s" % (i, b["n"]), "translation": [b["o"][k] - po[k] for k in range(3)]})
    for i, b in enumerate(bones):
        if b["p"] >= 0:
            nodes[b["p"]].setdefault("children", []).append(i)
    roots = [i for i, b in enumerate(bones) if b["p"] < 0]
    mesh_node = len(nodes)
    nodes.append({"name": key, "mesh": 0, "skin": 0})
    gltf["skins"] = [{"joints": list(range(len(bones))), "inverseBindMatrices": a_ibm, "skeleton": roots[0]}]
    gltf["scenes"][0]["nodes"] = roots + [mesh_node]
    gltf["buffers"] = [{"byteLength": len(blob)}]

    js = pad4(json.dumps(gltf, separators=(",", ":")).encode(), b" ")
    bin_chunk = pad4(bytes(blob))
    total = 12 + 8 + len(js) + 8 + len(bin_chunk)
    with open(out_path, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, total))
        f.write(struct.pack("<I4s", len(js), b"JSON"))
        f.write(js)
        f.write(struct.pack("<I4s", len(bin_chunk), b"BIN\x00"))
        f.write(bin_chunk)
    return {"key": key, "verts": n, "bones": len(bones), "tex": has_tex, "saddle_faces": len(sad),
            "size_m": [round(hi[k] - lo[k], 3) for k in range(3)], "bytes": total}


def main() -> None:
    src, out_dir = sys.argv[1], sys.argv[2]
    data = json.load(open(src))
    keys = sys.argv[3:] or [k for k in data if k.endswith("R") and "bones" in data[k]]
    for k in keys:
        print(convert(k, data[k], "%s/%s.glb" % (out_dir, k)))


if __name__ == "__main__":
    main()
