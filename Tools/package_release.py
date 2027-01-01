"""usage: python Tools/package_release.py v1.0.0   Zips the Windows build and the raw benchmark frames into Builds/Release."""
import hashlib, os, sys, zipfile
v = sys.argv[1]; out = "Builds/Release"; os.makedirs(out, exist_ok=True)
def pack(name, root, prefix, keep):
    p = f"{out}/{name}"
    with zipfile.ZipFile(p, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for d, ds, fs in os.walk(root):
            ds[:] = [x for x in ds if "DontShip" not in x and "DoNotShip" not in x]
            for f in sorted(fs):
                full = os.path.join(d, f); rel = os.path.relpath(full, root).replace("\\", "/")
                if keep(rel): z.write(full, f"{prefix}/{rel}")
    with zipfile.ZipFile(p) as z: assert z.testzip() is None; n = len(z.namelist())
    print(f"{hashlib.sha256(open(p, 'rb').read()).hexdigest()}  {name}  {os.path.getsize(p) / 1048576:.1f} MB, {n} files")
pack(f"Poolrooms-{v}-win64.zip", "Builds/Windows", f"Poolrooms-{v}", lambda r: True)
pack(f"bench-raw-{v}.zip", "Bench", "Bench", lambda r: r.endswith("frames.csv"))
