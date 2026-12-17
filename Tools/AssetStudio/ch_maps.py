"""CH-05. Sadece yeni aday sürümünde, yerel GUID'lerle 1024 px içe aktarma."""
import re
import shutil
import uuid
from pathlib import Path


def limit_maps(repo, row, source, meta, man, target, inputs):
    base = row["technical"]["base"]
    if not re.fullmatch(r"(boss_[a-z_]+|enemy_anvil)", base) or source.parent.name != base:
        raise ValueError("CH atlası için geçersiz kimlik")
    folder = repo/"Assets/_Project/AstralSlice/Materials/Characters"/base
    mats = {}
    textures = {}

    def register(file, texture):
        if not file.resolve().is_relative_to(repo.resolve()) or file.name != Path(file.name).name:
            raise ValueError("Depo dışı CH kaynağı")
        filemeta = Path(str(file)+".meta")
        raw = filemeta.read_text(encoding="utf-8-sig")
        old = re.search(r"^guid: ([a-f0-9]{32})$", raw, re.M)[1]
        new = uuid.uuid5(uuid.NAMESPACE_URL, f"tempoblade/{row['id']}/{row['version']}/{old}").hex
        raw = raw.replace(old, new)
        if texture:
            raw, n = re.subn(r"maxTextureSize: (\d+)", lambda m:"maxTextureSize: "+str(min(1024,int(m[1]))), raw)
            if not n:
                raise ValueError("TextureImporter sınırı bulunamadı")
            shutil.copyfile(file, target/file.name)
        (target/filemeta.name).write_text(raw, encoding="utf8")
        inputs.extend([x.relative_to(repo).as_posix() for x in (file,filemeta)])
        return old,new

    for mat in man["materials"]:
        if not re.fullmatch(r"[A-Za-z0-9_]+",mat["slot"]):
            raise ValueError("Geçersiz malzeme adı")
        path = folder/("M_"+mat["slot"]+".mat")
        old,new = register(path,False)
        if old not in meta:
            raise ValueError(f"Model yuvası uyuşmuyor {path}")
        mats[old] = new
        text = path.read_text(encoding="utf-8-sig")
        for name in mat["textures"].values():
            if not re.fullmatch(r"Textures/[A-Za-z0-9_]+\.png",name):
                raise ValueError("Geçersiz karakter dokusu")
            if name not in textures:
                textures[name] = register(source.parent/name, True)
            guid, replacement = textures[name]
            text = text.replace(guid,replacement)
        bound = re.findall(r"m_Texture: .*?guid: ([a-f0-9]{32})",text)
        if not bound or not set(bound) <= {v for _,v in textures.values()}:
            raise ValueError(f"Harici doku kaldı {path}")
        (target/path.name).write_text(text,encoding="utf8")
    for guid,new in mats.items():
        meta = meta.replace(guid,new)
    return meta
