"""Rewrites a GLB so that Blender can read all of it: KTX2 textures become PNG, animations go.

  python3 -I glb_to_png_textures.py IN.glb OUT.glb WORKDIR [--keep-animations]

Pictures that lie beside the GLB (uri) are packed into it. --keep-animations is for a mount or
another animal that comes with clips of its own (mount_to_fbx.py); check their licence first.

Needs basisu (brew install basis_universal) when the file has KTX2 textures. WORKDIR holds the
unpacked pictures; use a folder of its own for each model. Everything else is copied unchanged.
"""
import json, struct, subprocess, sys, os, glob
src, dst, work = os.path.abspath(sys.argv[1]), sys.argv[2], sys.argv[3]
work = os.path.abspath(work); os.makedirs(work, exist_ok=True)
b = open(src, "rb").read()
n = struct.unpack("<I", b[12:16])[0]
j = json.loads(b[20:20 + n])
off = 20 + n
bn = struct.unpack("<I", b[off:off + 4])[0]
binc = bytearray(b[off + 8:off + 8 + bn])
for i, img in enumerate(j["images"]):
    if "uri" in img and not img["uri"].startswith("data:"):
        beside = os.path.realpath(os.path.join(os.path.dirname(src), img.pop("uri")))
        if not beside.startswith(os.path.realpath(os.path.dirname(src)) + os.sep):
            sys.exit(f"picture outside the model's folder: {beside}")
        data = open(beside, "rb").read()
        while len(binc) % 4:
            binc.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(binc), "byteLength": len(data)})
        binc += data
        img["bufferView"] = len(j["bufferViews"]) - 1
    if img.get("mimeType") != "image/ktx2":
        continue
    bv = j["bufferViews"][img["bufferView"]]
    data = binc[bv.get("byteOffset", 0):bv.get("byteOffset", 0) + bv["byteLength"]]
    k = os.path.join(work, f"img{i}.ktx2")
    open(k, "wb").write(data)
    for f in glob.glob(os.path.join(work, f"img{i}_*")):
        os.remove(f)
    subprocess.run(["basisu", "-unpack", "-no_ktx", "-format_only", "1", k], cwd=work, check=True,
                   stdout=subprocess.DEVNULL)
    pngs = sorted(glob.glob(os.path.join(work, f"img{i}_unpacked_rgba_*.png")))
    if not pngs:
        pngs = sorted(glob.glob(os.path.join(work, f"img{i}*rgba*.png")))
    png = open(pngs[0], "rb").read()
    while len(binc) % 4:
        binc.append(0)
    j["bufferViews"].append({"buffer": 0, "byteOffset": len(binc), "byteLength": len(png)})
    binc += png
    img["bufferView"] = len(j["bufferViews"]) - 1
    img["mimeType"] = "image/png"
for t in j.get("textures", []):
    ext = t.pop("extensions", {})
    if "KHR_texture_basisu" in ext:
        t["source"] = ext["KHR_texture_basisu"]["source"]
for key in ("extensionsUsed", "extensionsRequired"):
    if key in j:
        j[key] = [e for e in j[key] if e != "KHR_texture_basisu"]
if "--keep-animations" not in sys.argv:
    j.pop("animations", None)
for bv in j["bufferViews"]:
    m = bv.get("extensions", {}).get("EXT_meshopt_compression")
    if m and m.get("filter") == "NONE":
        del m["filter"]  # Blender 5.2 treats an explicit NONE filter as a missing decoder
j["buffers"][0]["byteLength"] = len(binc)
while len(binc) % 4:
    binc.append(0)
js = json.dumps(j, separators=(",", ":")).encode()
js += b" " * (-len(js) % 4)
out = struct.pack("<III", 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(binc))
out += struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(binc), 0x004E4942) + binc
open(dst, "wb").write(out)
print("wrote", dst, len(out), "png images", [im["mimeType"] for im in j["images"]])
