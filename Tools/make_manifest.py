"""Writes ASSET_MANIFEST.csv: one row per file below Assets/Pools/Art (run again after every rebuild, the hashes change)."""
import csv, hashlib, os, sys
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); os.chdir(ROOT); DATE = "2027-01-01"
def sha(p): return hashlib.sha256(open(p, "rb").read()).hexdigest()
ZIP = "SourceAssets/ambientCG/Concrete034/Concrete034_2K-JPG.zip"; ZIP_SHA = sha(ZIP)
OWN = ("this project", "Project-owned (original procedural work, no third-party input)", "generator source in this repository")
def row(p):
    n = os.path.basename(p); o = dict(path=p, file_sha256=sha(p), date=DATE, original_sha256="n/a (generated)", model="none (no AI image/audio/3D generator used)")
    if n.startswith("T_Concrete"):
        o.update(kind="texture", source_url_or_generator="https://ambientcg.com/get?file=Concrete034_2K-JPG.zip", author="ambientCG (Lennart Demes)", license="CC0 1.0", license_evidence="https://docs.ambientcg.com/license/ ; asset page https://ambientcg.com/view?id=Concrete034", original_sha256=ZIP_SHA, conditions="2K JPG set",
                 transformations={"B": "colour JPG re-saved as PNG", "N": "NormalGL JPG re-saved as PNG", "M": "channels packed: R AO=1, G smoothness=1-roughness, B joint=0, A height=1"}[n.split("_")[2][0]])
        return o
    a, l, e = OWN; o.update(author=a, license=l, license_evidence=e)
    if "/Textures/" in p: o.update(kind="texture", source_url_or_generator="Tools/generate_textures.py", conditions="fixed seeds: tile 11, mosaic 47; numpy", transformations="generated height > normal, AO, smoothness, joint mask")
    elif "/Audio/" in p: o.update(kind="sound", source_url_or_generator="Tools/generate_audio.py", conditions="deterministic synthesis, fixed seeds, 48 kHz", transformations="synthesised noise/resonator/bubble models, no recordings")
    elif "/Meshes/" in p: o.update(kind="mesh", source_url_or_generator="Assets/Pools/Editor/" + ("PoolsTestSection.cs" if "B_TestSection" in p else "PoolsLevel.cs"), conditions="1 unit = 1 m, dimensions in Docs/ART_BIBLE.md", transformations="generated geometry, bevels and lightmap UVs")
    elif "/Materials/" in p: o.update(kind="material", source_url_or_generator="Assets/Pools/Editor/PoolsAssets.cs", conditions="parameters in code", transformations="generated material")
    else: o.update(kind="other", source_url_or_generator="Assets/Pools/Editor", conditions="", transformations="generated")
    return o
files = sorted(os.path.join(d, f).replace("\\", "/") for d, _, fs in os.walk("Assets/Pools/Art") for f in fs if not f.endswith(".meta"))
cols = ["path", "kind", "source_url_or_generator", "author", "license", "license_evidence", "date", "original_sha256", "file_sha256", "transformations", "model", "conditions"]
with open("ASSET_MANIFEST.csv", "w", newline="\n", encoding="utf8") as f:
    w = csv.DictWriter(f, cols, lineterminator="\n"); w.writeheader(); w.writerows(row(p) for p in files)
print(len(files), "rows")
