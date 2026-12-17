"""CH adaylarını AS-05 ile paketle. Onay ve canlı kurulum içermez."""
import argparse
import production as p


def stage(job, count):
    plan = job / "plan.json"
    rows = p.st.load_json(plan)
    folders = [p.asset_path(a["id"], a["version"]) for a in rows]
    p.require(len(rows) == len(set(folders)) == count, "CH durum sayısı")
    for a in rows:
        p.require(a["id"].startswith("ch_") and a["kind"] == "character" and
                  a["licenseStatus"] == "pending", "CH adayı değil")
        recipe = p.st.load_json(p.inside(p.st.REPO, a["source"]))
        p.require(recipe["sourceSHA256"] == p.st.sha256_file(p.inside(p.st.REPO, recipe["source"]))
                  and recipe["version"] == a["version"] and recipe["technical"] == a["technical"],
                  "Kaynak ile tarif farklı")
    if not any(f.exists() for f in folders):
        p.pack(plan, job)
    for a, folder in zip(rows, folders):
        saved, state = p.verify(folder)
        p.require(all(saved[k] == a[k] for k in a if k != "technical") and
                  all(saved["technical"][k] == v for k, v in a["technical"].items()) and
                  all(p.st.sha256_file(p.inside(job, a[k])) == saved["exports"][dest]
                      for k, dest in (("model", a["id"]+".fbx"), ("manifest", a["id"]+".char.json"),
                                      ("inspection", "inspection.json"))), "Yeniden üretim yeni sürüm gerektirir")
        if state == "draft":
            p.review(folder, "draft", "pending", "CH toplu sanat ve hak incelemesi bekliyor.")
        else:
            p.require(state == "pending", "Durum değişti")
        p.send(folder)
    print(f"{count} CH adayı hazır. Yalnız yalıtılmış Asset Lab.")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("job")
    cli.add_argument("--count", type=int, default=89)
    args = cli.parse_args()
    stage(p.inside(p.st.WORK/"jobs", p.key(args.job)), args.count)
