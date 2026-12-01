#!/usr/bin/env python3
"""Asset Studio kaynak sirasi: agir isler (Unity batch, yapay zeka cikarimi) makinede ayni anda bir kez calisir.

Kullanim:
  py -3 Tools/AssetStudio/slot.py heavy   [--wait 5400] -- <komut> [arguman...]   # Unity / AI: 1 yuva
  py -3 Tools/AssetStudio/slot.py blender [--wait 3600] -- <komut> [arguman...]   # bassiz Blender: 2 yuva
  py -3 Tools/AssetStudio/slot.py status

Yuva dosyasi atomik olusturulur (O_EXCL) ve bu surecin PID'ini tasir. Sahibi olmus yuva kendiliginden bosaltilir;
hicbir surec oldurulmez. Cikis kodu calistirilan komutunkidir; sirada beklerken sure dolarsa 75.
"""
import ctypes
import json
import os
import subprocess
import sys
import time

ROOT = os.path.join(os.environ.get("TB_STUDIO_WORK", "D:/TempoBladeStudio"), "slots")
SLOTS = {"heavy": 1, "blender": 2}


def pid_alive(pid):
    if os.name != "nt":
        try:
            os.kill(pid, 0)
            return True
        except ProcessLookupError:
            return False
        except PermissionError:
            return True
    kernel = ctypes.windll.kernel32
    kernel.OpenProcess.restype = ctypes.c_void_p
    handle = kernel.OpenProcess(0x1000, False, pid)  # PROCESS_QUERY_LIMITED_INFORMATION
    if not handle:
        return kernel.GetLastError() == 5  # erisim yok = surec var
    code = ctypes.c_ulong()
    kernel.GetExitCodeProcess(ctypes.c_void_p(handle), ctypes.byref(code))
    kernel.CloseHandle(ctypes.c_void_p(handle))
    return code.value == 259  # STILL_ACTIVE


def read(path):
    try:
        with open(path, encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError):
        return None


def try_take(kind, command):
    os.makedirs(ROOT, exist_ok=True)
    for i in range(SLOTS[kind]):
        path = os.path.join(ROOT, "%s-%d.json" % (kind, i))
        info = read(path)
        if info and not pid_alive(int(info["pid"])):
            try:
                os.remove(path)
            except OSError:
                continue
        try:
            fd = os.open(path, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
        except FileExistsError:
            continue
        with os.fdopen(fd, "w", encoding="utf-8") as f:
            json.dump({"pid": os.getpid(), "since": time.strftime("%H:%M:%S"), "cmd": " ".join(command)[:300]}, f)
        return path
    return None


def main():
    args = sys.argv[1:]
    if not args or args[0] not in list(SLOTS) + ["status"]:
        print(__doc__)
        return 64
    if args[0] == "status":
        out = {}
        for kind, n in SLOTS.items():
            for i in range(n):
                name = "%s-%d" % (kind, i)
                info = read(os.path.join(ROOT, name + ".json"))
                out[name] = info if info and pid_alive(int(info["pid"])) else None
        print(json.dumps(out, ensure_ascii=False, indent=1))
        return 0
    if "--" not in args:
        print("komuttan once -- gerekli", file=sys.stderr)
        return 64
    cut = args.index("--")
    command = args[cut + 1:]
    options = args[1:cut]
    wait = float(options[options.index("--wait") + 1]) if "--wait" in options else 5400.0
    start = time.time()
    path = try_take(args[0], command)
    while path is None:
        if time.time() - start > wait:
            print("slot: %s yuvasi %d sn icinde bosalmadi" % (args[0], wait), file=sys.stderr)
            return 75
        time.sleep(5)
        path = try_take(args[0], command)
    try:
        return subprocess.call(command)
    finally:
        try:
            os.remove(path)
        except OSError:
            pass


if __name__ == "__main__":
    sys.exit(main())
